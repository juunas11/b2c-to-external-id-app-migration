using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Mvc.ApplicationModels;
using Microsoft.Identity.Web;
using Microsoft.IdentityModel.JsonWebTokens;

var builder = WebApplication.CreateBuilder(args);

// AzureAdB2C before the switch, EntraExternalId after it
var identityProvider = builder.Configuration["IdentityProvider"]
    ?? throw new InvalidOperationException("IdentityProvider is not configured.");
var notesApi = builder.Configuration.GetRequiredSection($"NotesApi:{identityProvider}");

builder.Services.AddAuthentication(OpenIdConnectDefaults.AuthenticationScheme)
    .AddMicrosoftIdentityWebApp(builder.Configuration.GetRequiredSection(identityProvider))
    .EnableTokenAcquisitionToCallDownstreamApi(notesApi.GetSection("Scopes").Get<string[]>())
    .AddDownstreamApi("NotesApi", notesApi)
    .AddInMemoryTokenCaches();

// Sessions from the old identity provider are not used after the switch
builder.Services.Configure<CookieAuthenticationOptions>(
    CookieAuthenticationDefaults.AuthenticationScheme,
    options => options.Cookie.Name = $"Notes.{identityProvider}");

// Shows the claims in the ID token as they are, with their original names
builder.Services.Configure<OpenIdConnectOptions>(OpenIdConnectDefaults.AuthenticationScheme, options =>
{
    options.TokenHandler = new JsonWebTokenHandler { MapInboundClaims = false };
    options.ClaimActions.Clear();
});

builder.Services.AddAuthorization(options => options.FallbackPolicy = options.DefaultPolicy);
builder.Services.AddRazorPages(options =>
    // Signs the user in again if there is no token in the cache, for example after a restart
    options.Conventions.ConfigureFilter(new AuthorizeForScopesAttribute
    {
        ScopeKeySection = $"NotesApi:{identityProvider}:Scopes:0",
    }));

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets().AllowAnonymous();
app.MapRazorPages().WithStaticAssets();
app.MapGet("/signed-out", () => "You have signed out.").AllowAnonymous();

app.Run();
