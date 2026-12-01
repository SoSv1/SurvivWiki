using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SurviveWiki.Data;
using SurviveWiki.Models;
using SurviveWiki.Services;

namespace SurviveWiki.Pages;

/// <summary>
/// Task A2: every approved version of a page, newest first, with what changed from the version before.
/// A moderator can make an older version live again, for example after vandalism.
/// Anyone can read the history; only moderators can restore.
/// </summary>
public class HistoryModel : PageModel
{
    private readonly SurviveWikiContext _context;
    private readonly PageRevisionService _revisions;

    public HistoryModel(SurviveWikiContext context, PageRevisionService revisions)
    {
        _context = context;
        _revisions = revisions;
    }

    public record VersionView(PageRevision Revision, IReadOnlyList<PageVersions.FieldChange> Changes, bool IsLive);

    public Item? CurrentItem { get; private set; }

    public List<VersionView> Versions { get; private set; } = new();

    public bool CanRestore => User.IsInRole(ModeratorRoles.Moderator);

    [TempData]
    public string? Notice { get; set; }

    public async Task<IActionResult> OnGetAsync(string name)
    {
        CurrentItem = await _context.Items.AsNoTracking()
            .FirstOrDefaultAsync(item => item.Name.ToLower() == name.ToLower() && item.Status == PageStatus.Approved);
        if (CurrentItem is null) return NotFound();

        var approved = await _context.PageRevisions.AsNoTracking()
            .Where(revision => revision.ItemId == CurrentItem.Id && revision.Status == PageStatus.Approved)
            .ToListAsync();

        // Oldest first to compare each version with the one before it, then shown newest first.
        var ordered = approved.OrderBy(revision => revision.ReviewedAt ?? revision.CreatedAt).ThenBy(revision => revision.Id).ToList();
        Versions = ordered
            .Select((revision, index) => new VersionView(
                revision,
                index == 0 ? [] : PageVersions.Compare(ordered[index - 1], revision),
                IsLive: index == ordered.Count - 1))
            .Reverse()
            .ToList();
        return Page();
    }

    public async Task<IActionResult> OnPostRestoreAsync(string name, int id)
    {
        // Razor Pages ignore [Authorize] on a single handler, so the role is checked here.
        if (!User.IsInRole(ModeratorRoles.Moderator)) return Forbid();

        var outcome = await _revisions.RestoreAsync(id, User.Identity?.Name ?? "Moderator");
        Notice = outcome == PageRevisionService.Outcome.Done
            ? "Restored. The page shows that version again, and the change is listed at the top."
            : "That version could not be found. The history below is up to date.";
        return RedirectToPage(new { name });
    }

    public static string KindLabel(RevisionKind kind) => kind switch
    {
        RevisionKind.Original => "Original",
        RevisionKind.NewPage => "New page",
        RevisionKind.Edit => "Edit",
        RevisionKind.Restore => "Restore",
        _ => kind.ToString(),
    };
}
