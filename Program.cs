using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.Collections.Concurrent;
using System.ComponentModel.DataAnnotations;
using System.Collections.Generic;
using System.Linq;

var builder = WebApplication.CreateBuilder(args);

// Add services for Swagger and validation
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

// Enable Swagger in development
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// In-memory list to store users
var users = new List<User>();

// Dictionary to track route hits
var routeHitCounts = new ConcurrentDictionary<string, int>();

// Logging middleware + route counter
app.Use(async (context, next) =>
{
    var logger = context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("RequestLogger");

    var path = context.Request.Path.ToString().ToLower();
    routeHitCounts.AddOrUpdate(path, 1, (_, count) => count + 1);

    logger.LogInformation("Route hit: {Path} | Total hits: {Count}", path, routeHitCounts[path]);

    try
    {
        await next();
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Error processing request: {Message}", ex.Message);
        context.Response.StatusCode = 500;
        await context.Response.WriteAsJsonAsync(new { error = "Internal server error", details = ex.Message });
    }
});

// Route hit statistics
app.MapGet("/route-stats", () => Results.Ok(routeHitCounts))
   .WithName("GetRouteStats")
   .WithSummary("Returns hit counts for each route.");

// Create a user
app.MapPost("/users", (User user, ILogger<Program> logger) =>
{
    var validationResults = ValidateModel(user);
    if (validationResults.Any())
        return Results.BadRequest(validationResults);

    if (users.Any(u => u.Username.Equals(user.Username, StringComparison.OrdinalIgnoreCase)))
        return Results.Conflict(new { message = $"Username '{user.Username}' already exists." });

    users.Add(user);
    logger.LogInformation("User created: {Username}", user.Username);

    return Results.Created($"/users/{user.Username}", user);
})
.WithName("CreateUser")
.WithSummary("Creates a new user.");

// Read all users
app.MapGet("/users", () =>
{
    return Results.Ok(users);
})
.WithName("GetAllUsers")
.WithSummary("Retrieves all users.");

// Read a single user by username
app.MapGet("/users/{username}", (string username) =>
{
    var user = users.Find(u => u.Username.Equals(username, StringComparison.OrdinalIgnoreCase));
    return user is not null ? Results.Ok(user) : Results.NotFound(new { message = $"User '{username}' not found." });
})
.WithName("GetUserByUsername")
.WithSummary("Gets a user by their username.");

// Update a user by username
app.MapPut("/users/{username}", (string username, User updatedUser, ILogger<Program> logger) =>
{
    var validationResults = ValidateModel(updatedUser);
    if (validationResults.Any())
        return Results.BadRequest(validationResults);

    var existingUser = users.Find(u => u.Username.Equals(username, StringComparison.OrdinalIgnoreCase));
    if (existingUser is null)
        return Results.NotFound(new { message = $"User '{username}' not found." });

    // Prevent username change
    if (!string.Equals(updatedUser.Username, username, StringComparison.OrdinalIgnoreCase))
        return Results.BadRequest(new { message = "Username cannot be changed." });

    users.Remove(existingUser);
    users.Add(updatedUser);

    logger.LogInformation("User updated: {Username}", updatedUser.Username);
    return Results.Ok(updatedUser);
})
.WithName("UpdateUser")
.WithSummary("Updates an existing user.");

// Delete a user by username
app.MapDelete("/users/{username}", (string username, ILogger<Program> logger) =>
{
    var user = users.Find(u => u.Username.Equals(username, StringComparison.OrdinalIgnoreCase));
    if (user is null)
        return Results.NotFound(new { message = $"User '{username}' not found." });

    users.Remove(user);
    logger.LogInformation("User deleted: {Username}", username);

    return Results.NoContent();
})
.WithName("DeleteUser")
.WithSummary("Deletes a user by their username.");

// Helper: Validation logic
static List<string> ValidateModel(User user)
{
    var results = new List<ValidationResult>();
    var context = new ValidationContext(user);
    Validator.TryValidateObject(user, context, results, true);
    return results.Select(r => r.ErrorMessage ?? "Invalid input").ToList();
}

app.Run();

// User model with validation attributes
public record User(
    [property: Required(ErrorMessage = "Username is required")]
    [property: StringLength(50, MinimumLength = 2, ErrorMessage = "Username must be between 2 and 50 characters.")]
    string Username,

    [property: Range(1, 120, ErrorMessage = "UserAge must be between 1 and 120.")]
    int UserAge
);
