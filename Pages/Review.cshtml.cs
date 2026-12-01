using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SurviveWiki.Data;
using SurviveWiki.Models;
using SurviveWiki.Services;

namespace SurviveWiki.Pages;

/// <summary>
/// Task A1: a moderator reviews what contributors sent: new pages (C1) and edits to
/// existing pages (C2). An edit is shown as the fields it changes, current against proposed.
/// Rejecting needs a short reason, which the author sees under "My submissions" (C6).
/// Pages imported from the source wiki never enter this queue unless someone edits them.
/// </summary>
[Authorize(Roles = ModeratorRoles.Moderator)]
public class ReviewModel : PageModel
{
    private const int RecentlyReviewedShown = 15;

    private readonly SurviveWikiContext _context;
    private readonly PageRevisionService _revisions;

    public ReviewModel(SurviveWikiContext context, PageRevisionService revisions)
    {
        _context = context;
        _revisions = revisions;
    }

    /// <summary>A waiting proposal and, for an edit, what it would change on the live page.</summary>
    public record Proposal(PageRevision Revision, IReadOnlyList<PageVersions.FieldChange> Changes);

    public List<Proposal> Pending { get; private set; } = new();

    public List<PageRevision> RecentlyReviewed { get; private set; } = new();

    /// <summary>Feedback about the last action, shown once after the redirect.</summary>
    [TempData]
    public string? Notice { get; set; }

    /// <summary>A new page that was just decided, so the notice can offer Undo.</summary>
    [TempData]
    public int? UndoRevisionId { get; set; }

    /// <summary>The proposal whose reject form was sent without a reason; shown open with a message.</summary>
    public int? RejectErrorFor { get; private set; }

    public async Task OnGetAsync() => await LoadAsync();

    public async Task<IActionResult> OnPostApproveAsync(int id)
    {
        var outcome = await _revisions.ApproveAsync(id, Reviewer);
        return AfterDecision(outcome, id, "Approved. Players can see it now.");
    }

    public async Task<IActionResult> OnPostRejectAsync(int id, string? note)
    {
        var outcome = await _revisions.RejectAsync(id, Reviewer, note);
        if (outcome == PageRevisionService.Outcome.NoteRequired)
        {
            RejectErrorFor = id;
            await LoadAsync();
            return Page();
        }

        return AfterDecision(outcome, id, "Rejected. The author can read your reason under My submissions.");
    }

    public async Task<IActionResult> OnPostReopenAsync(int id)
    {
        var outcome = await _revisions.ReopenNewPageAsync(id);
        Notice = outcome == PageRevisionService.Outcome.Done
            ? "Moved back to the queue."
            : "That page is already in the queue or no longer exists.";
        return RedirectToPage();
    }

    private IActionResult AfterDecision(PageRevisionService.Outcome outcome, int id, string done)
    {
        Notice = outcome switch
        {
            PageRevisionService.Outcome.Done => done,
            PageRevisionService.Outcome.AlreadyDecided => "That proposal was already reviewed, perhaps in another tab. The queue below is up to date.",
            _ => "That proposal no longer exists. The queue below is up to date.",
        };
        UndoRevisionId = outcome == PageRevisionService.Outcome.Done ? id : null;
        return RedirectToPage();
    }

    private string Reviewer => User.Identity?.Name ?? "Moderator";

    private async Task LoadAsync()
    {
        var waiting = await _context.PageRevisions
            .AsNoTracking()
            .Where(revision => revision.Status == PageStatus.Pending)
            .OrderBy(revision => revision.CreatedAt)
            .ToListAsync();

        var editedIds = waiting
            .Where(revision => revision.Kind == RevisionKind.Edit)
            .Select(revision => revision.ItemId)
            .Distinct()
            .ToList();

        var liveItems = await _context.Items
            .AsNoTracking()
            .Include(item => item.CraftedFrom)
                .ThenInclude(recipe => recipe.IngredientItem)
            .Where(item => editedIds.Contains(item.Id))
            .ToDictionaryAsync(item => item.Id);

        Pending = waiting
            .Select(revision => new Proposal(
                revision,
                revision.Kind == RevisionKind.Edit && liveItems.TryGetValue(revision.ItemId, out var live)
                    ? PageVersions.Compare(PageVersions.Snapshot(live, RevisionKind.Original), revision)
                    : []))
            .ToList();

        RecentlyReviewed = await _context.PageRevisions
            .AsNoTracking()
            .Where(revision => revision.Status != PageStatus.Pending
                               && (revision.Kind == RevisionKind.NewPage || revision.Kind == RevisionKind.Edit))
            .OrderByDescending(revision => revision.ReviewedAt)
            .Take(RecentlyReviewedShown)
            .ToListAsync();
    }
}
