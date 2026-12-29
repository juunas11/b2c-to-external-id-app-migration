using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using static Notes.Api.Tests.ApiFactory;

namespace Notes.Api.Tests;

public class MigrationTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Migrated_user_sees_notes_created_with_b2c_account()
    {
        var b2cObjectId = Guid.NewGuid();
        await CreateNoteAsync(CreateB2CToken(b2cObjectId), "Created before the migration");

        var token = CreateExternalIdToken(Guid.NewGuid(), b2cObjectId);

        Assert.Equal(["Created before the migration"], await GetNotesAsync(token));
    }

    [Fact]
    public async Task Both_accounts_work_during_transition()
    {
        var b2cObjectId = Guid.NewGuid();
        var b2cToken = CreateB2CToken(b2cObjectId);
        var externalIdToken = CreateExternalIdToken(Guid.NewGuid(), b2cObjectId);

        await CreateNoteAsync(externalIdToken, "From External ID");
        await CreateNoteAsync(b2cToken, "From B2C");

        string[] expected = ["From External ID", "From B2C"];
        Assert.Equal(expected, await GetNotesAsync(b2cToken));
        Assert.Equal(expected, await GetNotesAsync(externalIdToken));
    }

    [Fact]
    public async Task New_external_id_user_gets_own_stable_user_id()
    {
        await CreateNoteAsync(CreateB2CToken(Guid.NewGuid()), "Someone else's note");
        var token = CreateExternalIdToken(Guid.NewGuid());

        Assert.Empty(await GetNotesAsync(token));
        await CreateNoteAsync(token, "My note");
        Assert.Equal(["My note"], await GetNotesAsync(token));
    }

    [Fact]
    public async Task Two_external_id_accounts_cannot_use_the_same_b2c_account()
    {
        var b2cObjectId = Guid.NewGuid();
        await CreateNoteAsync(CreateExternalIdToken(Guid.NewGuid(), b2cObjectId), "Private");

        var response = await factory.CreateClientWithToken(CreateExternalIdToken(Guid.NewGuid(), b2cObjectId))
            .GetAsync("/notes");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Parallel_first_requests_use_the_same_user_id()
    {
        var token = CreateExternalIdToken(Guid.NewGuid());

        await Task.WhenAll(Enumerable.Range(0, 20).Select(i => CreateNoteAsync(token, $"Note {i}")));

        Assert.Equal(20, (await GetNotesAsync(token)).Length);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public async Task Note_without_text_is_rejected(string? text)
    {
        var response = await factory.CreateClientWithToken(CreateB2CToken(Guid.NewGuid()))
            .PostAsJsonAsync("/notes", new CreateNoteRequest(text));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task B2c_token_cannot_choose_user_with_migration_claim()
    {
        var victim = Guid.NewGuid();
        await CreateNoteAsync(CreateB2CToken(victim), "Private");

        var token = CreateB2CToken(
            Guid.NewGuid(), extraClaims: new Claim(UserIdResolver.B2CObjectIdClaim, victim.ToString()));

        Assert.Empty(await GetNotesAsync(token));
    }

    public static TheoryData<string> InvalidTokens => new()
    {
        "not-a-token",
        "a.b.c",
        CreateB2CToken(Guid.NewGuid(), key: ExternalIdKey),
        CreateExternalIdToken(Guid.NewGuid(), key: B2CKey),
        CreateB2CToken(Guid.NewGuid(), audience: ExternalIdAudience),
        CreateExternalIdToken(Guid.NewGuid(), audience: B2CAudience),
    };

    [Theory]
    [MemberData(nameof(InvalidTokens))]
    public async Task Invalid_tokens_are_rejected(string token)
    {
        var response = await factory.CreateClientWithToken(token).GetAsync("/notes");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Missing_token_is_rejected()
    {
        var response = await factory.CreateClient().GetAsync("/notes");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Missing_scope_is_forbidden()
    {
        var token = CreateExternalIdToken(Guid.NewGuid(), scope: "Other.Scope");

        var response = await factory.CreateClientWithToken(token).GetAsync("/notes");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private async Task CreateNoteAsync(string token, string text)
    {
        var response = await factory.CreateClientWithToken(token)
            .PostAsJsonAsync("/notes", new CreateNoteRequest(text));
        response.EnsureSuccessStatusCode();
    }

    private async Task<string[]> GetNotesAsync(string token)
    {
        var notes = await factory.CreateClientWithToken(token).GetFromJsonAsync<NoteResponse[]>("/notes");
        return [.. notes!.Select(n => n.Text)];
    }
}

