using System.Text.RegularExpressions;
using System.Text.Json;

var builder = WebApplication.CreateBuilder(args);

// Add logging services
builder.Logging.ClearProviders();
builder.Logging.AddConsole();

var app = builder.Build();

// 1. Error-handling middleware (first in the chain)
app.Use(async (context, next) =>
{
    try
    {
        // Pass the request to the next middleware
        await next();
    }
    catch (Exception ex)
    {
        // Log the exception
        Console.WriteLine($"Unhandled Exception: {ex.Message}");

        // Return a standardized error response
        context.Response.ContentType = "application/json";
        context.Response.StatusCode = 500; // Internal Server Error
        var errorResponse = new { error = "Internal server error." };
        await context.Response.WriteAsync(JsonSerializer.Serialize(errorResponse));
    }
});

// 2. Authentication middleware (next in the chain)
app.Use(async (context, next) =>
{
    // Check if the Authorization header is present
    if (!context.Request.Headers.TryGetValue("Authorization", out var token) || string.IsNullOrWhiteSpace(token))
    {
        context.Response.StatusCode = 401; // Unauthorized
        await context.Response.WriteAsync(JsonSerializer.Serialize(new { error = "Unauthorized: Missing token." }));
        return;
    }

    // Validate the token (for simplicity, we use a hardcoded token here)
    const string validToken = "Bearer my-secure-token";
    if (token != validToken)
    {
        context.Response.StatusCode = 401; // Unauthorized
        await context.Response.WriteAsync(JsonSerializer.Serialize(new { error = "Unauthorized: Invalid token." }));
        return;
    }

    // If the token is valid, proceed to the next middleware
    await next();
});

// 3. Logging middleware (last in the chain)
app.Use(async (context, next) =>
{
    // Log the HTTP method and request path
    var method = context.Request.Method;
    var path = context.Request.Path;
    Console.WriteLine($"Incoming Request: {method} {path}");

    // Call the next middleware in the pipeline
    await next();

    // Log the response status code
    var statusCode = context.Response.StatusCode;
    Console.WriteLine($"Outgoing Response: {statusCode}");
});

// In-memory user storage
var users = new Dictionary<int, User>
{
    { 1, new User { Id = 1, Name = "Alice", Email = "alice@example.com", Department = "HR" } },
    { 2, new User { Id = 2, Name = "Bob", Email = "bob@example.com", Department = "IT" } },
    { 3, new User { Id = 3, Name = "Charlie", Email = "charlie@example.com", Department = "Finance" } }
};

// GET: Retrieve all users
app.MapGet("/users", () =>
{
    return Results.Ok(users.Values);
});

// GET: Retrieve a specific user by ID
app.MapGet("/users/{id:int}", (int id) =>
{
    if (users.TryGetValue(id, out var user))
    {
        return Results.Ok(user);
    }
    return Results.NotFound(new { error = $"User with ID {id} not found." });
});

// POST: Add a new user
app.MapPost("/users", (User newUser) =>
{
    if (!IsValidUser(newUser, out var errorMessage))
    {
        return Results.BadRequest(new { error = errorMessage });
    }

    if (users.ContainsKey(newUser.Id))
    {
        return Results.Conflict(new { error = $"User with ID {newUser.Id} already exists." });
    }

    users[newUser.Id] = newUser;
    return Results.Created($"/users/{newUser.Id}", newUser);
});

// PUT: Update an existing user's details
app.MapPut("/users/{id:int}", (int id, User updatedUser) =>
{
    if (!IsValidUser(updatedUser, out var errorMessage))
    {
        return Results.BadRequest(new { error = errorMessage });
    }

    if (!users.ContainsKey(id))
    {
        return Results.NotFound(new { error = $"User with ID {id} not found." });
    }

    users[id] = updatedUser;
    return Results.Ok(updatedUser);
});

// DELETE: Remove a user by ID
app.MapDelete("/users/{id:int}", (int id) =>
{
    if (!users.Remove(id))
    {
        return Results.NotFound(new { error = $"User with ID {id} not found." });
    }
    return Results.NoContent();
});

app.Run();

// Function to validate the entire user object
bool IsValidUser(User user, out string errorMessage)
{
    // Define validation rules for each field
    var validationRules = new Dictionary<string, Func<string, bool>>
    {
        { "Name", field => !string.IsNullOrWhiteSpace(field) },
        { "Email", field => !string.IsNullOrWhiteSpace(field) && Regex.IsMatch(field, @"^[^@\s]+@[^@\s]+\.[^@\s]+$") },
        { "Department", field => !string.IsNullOrWhiteSpace(field) }
    };

    // Validate each field dynamically
    foreach (var rule in validationRules)
    {
        var fieldName = rule.Key;
        var fieldValue = typeof(User).GetProperty(fieldName)?.GetValue(user)?.ToString();

        if (!rule.Value(fieldValue))
        {
            errorMessage = $"{fieldName} is invalid.";
            return false;
        }
    }

    errorMessage = null;
    return true;
}

public class User
{
    public int Id { get; set; }
    public string Name { get; set; }
    public string Email { get; set; }
    public string Department { get; set; }
}
