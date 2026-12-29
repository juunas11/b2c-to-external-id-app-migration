using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace Notes.Api.Tests;

/// <summary>
/// Runs the API with its real authentication setup, but with signing keys that the tests own
/// instead of the ones from the tenants' metadata.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    public const string B2CIssuer = "https://contosob2c.b2clogin.com/44444444-4444-4444-4444-444444444444/v2.0/";
    public const string B2CAudience = "11111111-1111-1111-1111-111111111111";
    public const string ExternalIdTenantId = "22222222-2222-2222-2222-222222222222";
    public const string ExternalIdIssuer = $"https://{ExternalIdTenantId}.ciamlogin.com/{ExternalIdTenantId}/v2.0";
    public const string ExternalIdAudience = "33333333-3333-3333-3333-333333333333";

    public static readonly SecurityKey B2CKey = new RsaSecurityKey(RSA.Create(2048)) { KeyId = "b2c" };
    public static readonly SecurityKey ExternalIdKey = new RsaSecurityKey(RSA.Create(2048)) { KeyId = "external-id" };

    private readonly string _databasePath = Path.Combine(Path.GetTempPath(), $"notes-tests-{Guid.NewGuid()}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Notes", $"Data Source={_databasePath};Pooling=False");

        builder.ConfigureServices(services =>
        {
            UseTestMetadata(services, AuthSchemes.AzureAdB2C, B2CIssuer, B2CKey);
            UseTestMetadata(services, AuthSchemes.EntraExternalId, ExternalIdIssuer, ExternalIdKey);
        });
    }

    public HttpClient CreateClientWithToken(string token)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", token);
        return client;
    }

    public static string CreateB2CToken(
        Guid objectId, SecurityKey? key = null, string audience = B2CAudience, params Claim[] extraClaims) =>
        CreateToken(B2CIssuer, audience, key ?? B2CKey,
            [new("sub", objectId.ToString()), new("tfp", "B2C_1_susi"), .. extraClaims]);

    public static string CreateExternalIdToken(
        Guid objectId, Guid? b2cObjectId = null, SecurityKey? key = null, string audience = ExternalIdAudience,
        string scope = "Notes.ReadWrite")
    {
        List<Claim> claims =
        [
            new("sub", "pairwise-value-that-is-not-an-object-id"),
            new("oid", objectId.ToString()),
            new("tid", ExternalIdTenantId),
        ];
        if (b2cObjectId is not null)
        {
            claims.Add(new(UserIdResolver.B2CObjectIdClaim, b2cObjectId.Value.ToString()));
        }

        return CreateToken(ExternalIdIssuer, audience, key ?? ExternalIdKey, claims, scope);
    }

    private static string CreateToken(
        string issuer, string audience, SecurityKey key, IEnumerable<Claim> claims, string scope = "Notes.ReadWrite") =>
        new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            Subject = new ClaimsIdentity([new("scp", scope), new("ver", "2.0"), .. claims]),
            Expires = DateTime.UtcNow.AddMinutes(5),
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.RsaSha256),
        });

    private static void UseTestMetadata(IServiceCollection services, string scheme, string issuer, SecurityKey key) =>
        services.PostConfigure<JwtBearerOptions>(scheme, options =>
        {
            var configuration = new OpenIdConnectConfiguration { Issuer = issuer };
            configuration.SigningKeys.Add(key);
            options.ConfigurationManager =
                new StaticConfigurationManager<OpenIdConnectConfiguration>(configuration);

            // The default validator would load the metadata from the authority
            options.TokenValidationParameters.IssuerValidator = null;
        });

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        File.Delete(_databasePath);
    }
}
