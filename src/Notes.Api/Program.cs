using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Identity.Web;
using Notes.Api;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddB2CAndExternalId(builder.Configuration);
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .RequireScope("Notes.ReadWrite")
        .Build());

builder.Services.AddDbContext<NotesDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("Notes")));
builder.Services.AddScoped<UserIdResolver>();
builder.Services.AddProblemDetails();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    // Keeps the sample simple. Use migrations in a real application.
    scope.ServiceProvider.GetRequiredService<NotesDbContext>().Database.EnsureCreated();
}

app.UseExceptionHandler(new ExceptionHandlerOptions
{
    StatusCodeSelector = exception => exception is UserAlreadyLinkedException
        ? StatusCodes.Status403Forbidden
        : StatusCodes.Status500InternalServerError,
});
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/notes", async (
    ClaimsPrincipal user, UserIdResolver userIds, NotesDbContext db, CancellationToken cancellationToken) =>
{
    var userId = await userIds.GetUserIdAsync(user, cancellationToken);
    return await db.Notes
        .Where(n => n.UserId == userId)
        .Select(n => new NoteResponse(n.Id, n.Text))
        .ToListAsync(cancellationToken);
});

app.MapPost("/notes", async (
    CreateNoteRequest request, ClaimsPrincipal user, UserIdResolver userIds, NotesDbContext db,
    CancellationToken cancellationToken) =>
{
    if (string.IsNullOrWhiteSpace(request.Text))
    {
        return Results.Problem("The note must have text.", statusCode: StatusCodes.Status400BadRequest);
    }

    var note = new Note
    {
        UserId = await userIds.GetUserIdAsync(user, cancellationToken),
        Text = request.Text,
    };
    db.Notes.Add(note);
    await db.SaveChangesAsync(cancellationToken);
    return Results.Ok(new NoteResponse(note.Id, note.Text));
});

app.Run();

public record CreateNoteRequest(string? Text);

public record NoteResponse(int Id, string Text);

public partial class Program;
