using Microsoft.EntityFrameworkCore;

namespace Notes.Api;

public class NotesDbContext(DbContextOptions<NotesDbContext> options) : DbContext(options)
{
    public DbSet<Note> Notes => Set<Note>();
    public DbSet<ExternalIdLogin> ExternalIdLogins => Set<ExternalIdLogin>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Note>().HasIndex(n => n.UserId);

        modelBuilder.Entity<ExternalIdLogin>(login =>
        {
            login.HasKey(l => l.ObjectId);
            login.Property(l => l.ObjectId).ValueGeneratedNever();
            login.HasIndex(l => l.UserId).IsUnique();
        });
    }
}

public class Note
{
    public int Id { get; set; }

    /// <summary>For users who existed before the migration, this is their Azure AD B2C object ID.</summary>
    public Guid UserId { get; set; }

    public required string Text { get; set; }
}

/// <summary>Connects a user in the Entra External ID tenant to a user ID in this application.</summary>
public class ExternalIdLogin
{
    public Guid ObjectId { get; set; }
    public Guid UserId { get; set; }
}
