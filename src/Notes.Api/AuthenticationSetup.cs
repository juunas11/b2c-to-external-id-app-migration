using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Identity.Web;
using Microsoft.IdentityModel.JsonWebTokens;

namespace Notes.Api;

public static class AuthSchemes
{
    public const string Selector = "IssuerSelector";
    public const string AzureAdB2C = "AzureAdB2C";
    public const string EntraExternalId = "EntraExternalId";
}

public static class AuthenticationSetup
{
    public static void AddB2CAndExternalId(this IServiceCollection services, IConfiguration configuration)
    {
        var externalIdIssuer = configuration["EntraExternalId:Issuer"]
            ?? throw new InvalidOperationException("EntraExternalId:Issuer is not configured.");

        var authentication = services.AddAuthentication(AuthSchemes.Selector);

        authentication.AddPolicyScheme(AuthSchemes.Selector, displayName: null, options =>
        {
            options.ForwardDefaultSelector = context =>
                ReadUnvalidatedIssuer(context.Request) == externalIdIssuer
                    ? AuthSchemes.EntraExternalId
                    : AuthSchemes.AzureAdB2C;
        });

        authentication.AddMicrosoftIdentityWebApi(
            configuration.GetSection("AzureAdB2C"), AuthSchemes.AzureAdB2C);
        authentication.AddMicrosoftIdentityWebApi(
            configuration.GetSection("EntraExternalId"), AuthSchemes.EntraExternalId);

        foreach (var scheme in new[] { AuthSchemes.AzureAdB2C, AuthSchemes.EntraExternalId })
        {
            services.Configure<JwtBearerOptions>(scheme, options =>
            {
                options.MapInboundClaims = false;
                options.TokenValidationParameters.AuthenticationType = scheme;
            });
        }
    }

    // Only used to choose the scheme. The scheme then validates the signature, issuer, audience, and lifetime.
    private static string? ReadUnvalidatedIssuer(HttpRequest request)
    {
        var header = request.Headers.Authorization.ToString();
        if (!header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        try
        {
            return new JsonWebToken(header["Bearer ".Length..].Trim()).Issuer;
        }
        catch (ArgumentException)
        {
            return null;
        }
    }
}
