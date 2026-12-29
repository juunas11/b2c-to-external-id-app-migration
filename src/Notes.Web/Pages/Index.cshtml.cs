using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Identity.Abstractions;

namespace Notes.Web.Pages;

public class IndexModel(IDownstreamApi api) : PageModel
{
    public IReadOnlyList<Note> Notes { get; private set; } = [];

    // Keeps the text if the user has to sign in again before the note can be saved
    [TempData]
    public string? UnsavedText { get; set; }

    public async Task OnGetAsync()
    {
        Notes = await api.GetForUserAsync<Note[]>("NotesApi", o => o.RelativePath = "notes") ?? [];
    }

    public async Task<IActionResult> OnPostAsync(string? text)
    {
        if (!string.IsNullOrWhiteSpace(text))
        {
            UnsavedText = text;
            await api.PostForUserAsync("NotesApi", new { text }, o => o.RelativePath = "notes");
            UnsavedText = null;
        }

        return RedirectToPage();
    }

    public IActionResult OnPostSignOut() =>
        SignOut(
            new AuthenticationProperties { RedirectUri = "/signed-out" },
            CookieAuthenticationDefaults.AuthenticationScheme,
            OpenIdConnectDefaults.AuthenticationScheme);

    public record Note(int Id, string Text);
}
