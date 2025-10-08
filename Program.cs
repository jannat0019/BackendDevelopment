using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using System.Collections.Concurrent;
using System.Collections.Generic;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

// In-memory list to store users
var users = new List<User>();

var routeHitcounts = new ConcurrentDictionary<string, int>();

app.Use(async (context, next) =>
{
    var path = context.Request.Path.ToString().ToLower();
    routeHitcounts.AddOrUpdate(path, 1, (_, count) => count + 1);
    await next();
});
app.MapGet("/route-stats", () => Results.Ok(routeHitcounts));
// Create a user
app.MapPost("/users", (User user) =>
{
    users.Add(user);
    return Results.Created($"/users/{user.Username}", user);
});

// Read all users
app.MapGet("/users", () =>
{
    return Results.Ok(users);
});

// Read a single user by username
app.MapGet("/users/{username}", (string username) =>
{
    var user = users.Find(u => u.Username == username);
    return user is not null ? Results.Ok(user) : Results.NotFound();
});

// Update a user by username
app.MapPut("/users/{username}", (string username, User updatedUser) =>
{
    var index = users.FindIndex(u => u.Username == username);
    if (index == -1) return Results.NotFound();

    users[index] = updatedUser;
    return Results.Ok(updatedUser);
});

// Delete a user by username
app.MapDelete("/users/{username}", (string username) =>
{
    var user = users.Find(u => u.Username == username);
    if (user is null) return Results.NotFound();

    users.Remove(user);
    return Results.NoContent();
});

app.Run();

// User model
record User(string Username, int UserAge);