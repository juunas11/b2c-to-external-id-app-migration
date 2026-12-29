using System.Security.Claims;
using Microsoft.EntityFrameworkCore;

namespace Notes.Api;

public class UserIdResolver(NotesDbContext db)
{
    // The name given to the claim in Attributes & Claims on the API's enterprise application
    public const string B2CObjectIdClaim = "b2c_object_id";

    public async Task<Guid> GetUserIdAsync(ClaimsPrincipal user, CancellationToken cancellationToken)
    {
        return user.Identity?.AuthenticationType switch
        {
            // By default, sub contains the object ID in Azure AD B2C
            AuthSchemes.AzureAdB2C => GetRequiredGuid(user, "sub"),
            AuthSchemes.EntraExternalId => await GetExternalIdUserIdAsync(user, cancellationToken),
            _ => throw new InvalidOperationException("The user was authenticated with an unknown scheme."),
        };
    }

    private async Task<Guid> GetExternalIdUserIdAsync(ClaimsPrincipal user, CancellationToken cancellationToken)
    {
        var objectId = GetRequiredGuid(user, "oid");

        var userId = await FindUserIdAsync(objectId, cancellationToken);
        if (userId is not null)
        {
            return userId.Value;
        }

        // Migrated users keep their old ID, users who signed up in External ID get a new one
        var login = new ExternalIdLogin
        {
            ObjectId = objectId,
            UserId = user.HasClaim(c => c.Type == B2CObjectIdClaim)
                ? GetRequiredGuid(user, B2CObjectIdClaim)
                : Guid.NewGuid(),
        };
        db.ExternalIdLogins.Add(login);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return login.UserId;
        }
        catch (DbUpdateException)
        {
            db.Entry(login).State = EntityState.Detached;

            // Another request may have added the same login at the same time
            userId = await FindUserIdAsync(objectId, cancellationToken);
            if (userId is not null)
            {
                return userId.Value;
            }

            if (await db.ExternalIdLogins.AnyAsync(l => l.UserId == login.UserId, cancellationToken))
            {
                throw new UserAlreadyLinkedException(objectId, login.UserId);
            }

            throw;
        }
    }

    private Task<Guid?> FindUserIdAsync(Guid objectId, CancellationToken cancellationToken) =>
        db.ExternalIdLogins
            .Where(l => l.ObjectId == objectId)
            .Select(l => (Guid?)l.UserId)
            .SingleOrDefaultAsync(cancellationToken);

    private static Guid GetRequiredGuid(ClaimsPrincipal user, string claimType) =>
        Guid.TryParse(user.FindFirstValue(claimType), out var value)
            ? value
            : throw new InvalidOperationException($"The token does not contain a valid {claimType} claim.");
}

/// <summary>Another account in Entra External ID is already connected to the same Azure AD B2C user.</summary>
public class UserAlreadyLinkedException(Guid objectId, Guid userId)
    : Exception($"External ID user {objectId} cannot use user ID {userId}, as another account is linked to it.");
