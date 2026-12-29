# Azure AD B2C to Entra External ID app migration sample

A small notes application that shows how to move an ASP.NET Core web app and API from Azure AD B2C to Microsoft Entra External ID, without existing users losing access to their data.

- `src/Notes.Api`: accepts access tokens from both Azure AD B2C and Entra External ID, and maps users from both to the same user ID
- `src/Notes.Web`: signs users in with one of them, chosen with the `IdentityProvider` setting, and shows the claims in the ID token (`uid` and `utid` are added by Microsoft.Identity.Web)
- `tests/Notes.Api.Tests`: tests for the API, using tokens signed with local keys. No tenants are needed.

## Run the tests

```powershell
dotnet test
```

## Run the application

You need an Azure AD B2C tenant, an Entra External ID tenant, and a user that has been migrated between them.

1. Register the web app and the API in both tenants. The API needs a `Notes.ReadWrite` scope, and the web app needs admin consent for it. Add `https://localhost:7100/signin-oidc` and `https://localhost:7100/signout-callback-oidc` as redirect URIs for the web app.
2. In the External ID tenant, set `requestedAccessTokenVersion` to `2` in the **API's** manifest. With v1.0 access tokens, the issuer is different and the API returns a 401.
3. Create a sign-up and sign-in user flow in both tenants. In External ID, add the web app to the user flow. In B2C, turn on self-service password reset in the user flow, as the sample does not handle the older `AADB2C90118` error.
4. In the External ID tenant, store the user's Azure AD B2C object ID in a custom user attribute. Do not add the attribute to the sign-up user flow.
5. [Add the attribute as a claim](https://learn.microsoft.com/en-us/entra/external-id/customers/how-to-add-attributes-to-token) named `b2c_object_id` to the **API**, as it has to be in the access token.
6. Replace the placeholders in both `appsettings.json` files. `EntraExternalId:Issuer` must match the `issuer` in the tenant's OpenID Connect metadata, which uses `ciamlogin.com` also when you have a custom domain.
7. Store the web app's client secrets with user secrets:

   ```powershell
   dotnet user-secrets init --project src/Notes.Web
   dotnet user-secrets set "AzureAdB2C:ClientSecret" "<secret>" --project src/Notes.Web
   dotnet user-secrets set "EntraExternalId:ClientSecret" "<secret>" --project src/Notes.Web
   ```

8. Run both projects with the `https` launch profile, and add a note with a B2C user.
9. Change `IdentityProvider` in the web app to `EntraExternalId`, restart it, and sign in as the same user. The note should still be there.

If you don't have a custom domain, use `https://<tenant-subdomain>.ciamlogin.com/` as the authority.

## Shortcuts

This is a sample, so it uses client secrets, an in-memory token cache, and a SQLite database created at startup. In production, prefer a Managed Identity as a federated credential or a certificate, a distributed token cache, and database migrations.

## License

[MIT](LICENSE)
