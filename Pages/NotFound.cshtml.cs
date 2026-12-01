using Microsoft.AspNetCore.Mvc.RazorPages;

namespace SurviveWiki.Pages;

/// <summary>
/// Shown for any address that does not exist, including an item name with no page.
/// Program.cs re-executes 404 responses to this page.
/// </summary>
public class NotFoundModel : PageModel
{
    /// <summary>The last part of the missing address, offered as a search, e.g. "Fire Pitt".</summary>
    public string Guess { get; private set; } = string.Empty;

    public void OnGet()
    {
        var feature = HttpContext.Features.Get<Microsoft.AspNetCore.Diagnostics.IStatusCodeReExecuteFeature>();
        var path = feature?.OriginalPath ?? string.Empty;
        var lastPart = path.TrimEnd('/').Split('/').LastOrDefault() ?? string.Empty;
        Guess = Uri.UnescapeDataString(lastPart).Trim();
        if (Guess.Length > 60)
        {
            Guess = Guess[..60];
        }
    }
}
