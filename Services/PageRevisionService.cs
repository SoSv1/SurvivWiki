using Microsoft.EntityFrameworkCore;
using SurviveWiki.Data;
using SurviveWiki.Models;

namespace SurviveWiki.Services;

/// <summary>
/// Everything that changes a page through review: approving and rejecting proposals (A1),
/// and restoring an older version (A2). Every change to a live page leaves a version behind,
/// so it can always be undone from the page history.
/// </summary>
public class PageRevisionService
{
    private readonly SurviveWikiContext _context;

    public PageRevisionService(SurviveWikiContext context)
    {
        _context = context;
    }

    public enum Outcome { Done, NotFound, AlreadyDecided, NoteRequired }

    public Task<Item?> LoadItemAsync(int itemId) =>
        _context.Items
            .Include(item => item.CraftedFrom)
                .ThenInclude(recipe => recipe.IngredientItem)
            .FirstOrDefaultAsync(item => item.Id == itemId);

    public async Task<Outcome> ApproveAsync(int revisionId, string reviewer)
    {
        var revision = await _context.PageRevisions.FirstOrDefaultAsync(candidate => candidate.Id == revisionId);
        if (revision is null) return Outcome.NotFound;
        if (revision.Status != PageStatus.Pending) return Outcome.AlreadyDecided;

        var item = await LoadItemAsync(revision.ItemId);
        if (item is null) return Outcome.NotFound;

        if (revision.Kind == RevisionKind.Edit)
        {
            await EnsureHistoryStartsAsync(item);
            PageVersions.ApplyTo(item, revision);
        }
        else
        {
            item.Status = PageStatus.Approved;
        }

        Decide(revision, PageStatus.Approved, reviewer, note: null);
        await _context.SaveChangesAsync();
        return Outcome.Done;
    }

    public async Task<Outcome> RejectAsync(int revisionId, string reviewer, string? note)
    {
        if (string.IsNullOrWhiteSpace(note)) return Outcome.NoteRequired;

        var revision = await _context.PageRevisions.Include(candidate => candidate.Item)
            .FirstOrDefaultAsync(candidate => candidate.Id == revisionId);
        if (revision is null) return Outcome.NotFound;
        if (revision.Status != PageStatus.Pending) return Outcome.AlreadyDecided;

        if (revision.Kind == RevisionKind.NewPage)
        {
            revision.Item.Status = PageStatus.Rejected;
        }

        Decide(revision, PageStatus.Rejected, reviewer, note.Trim());
        await _context.SaveChangesAsync();
        return Outcome.Done;
    }

    /// <summary>
    /// Puts a new page decided by mistake back in the queue. Edits are undone by restoring
    /// the previous version from the page history instead, so that the history stays honest.
    /// </summary>
    public async Task<Outcome> ReopenNewPageAsync(int revisionId)
    {
        var revision = await _context.PageRevisions.Include(candidate => candidate.Item)
            .FirstOrDefaultAsync(candidate => candidate.Id == revisionId && candidate.Kind == RevisionKind.NewPage);
        if (revision is null) return Outcome.NotFound;
        if (revision.Status == PageStatus.Pending) return Outcome.AlreadyDecided;

        revision.Status = PageStatus.Pending;
        revision.ReviewerName = null;
        revision.ReviewedAt = null;
        revision.ReviewNote = null;
        revision.Item.Status = PageStatus.Pending;
        await _context.SaveChangesAsync();
        return Outcome.Done;
    }

    /// <summary>Makes an older approved version the live page again, recorded as a new version.</summary>
    public async Task<Outcome> RestoreAsync(int revisionId, string moderator)
    {
        var old = await _context.PageRevisions.FirstOrDefaultAsync(candidate =>
            candidate.Id == revisionId && candidate.Status == PageStatus.Approved);
        if (old is null) return Outcome.NotFound;

        var item = await LoadItemAsync(old.ItemId);
        if (item is null) return Outcome.NotFound;

        await EnsureHistoryStartsAsync(item);
        PageVersions.ApplyTo(item, old);

        var restored = PageVersions.Snapshot(item, RevisionKind.Restore);
        // The snapshot above reads the recipe from the page, whose new rows have no names yet: copy them from the old version.
        restored.RecipeJson = old.RecipeJson;
        restored.Status = PageStatus.Approved;
        restored.Reason = $"Restored the version from {old.CreatedAt:d MMM yyyy, HH:mm} (UTC)";
        restored.AuthorName = moderator;
        restored.CreatedAt = DateTime.UtcNow;
        restored.ReviewerName = moderator;
        restored.ReviewedAt = restored.CreatedAt;
        _context.PageRevisions.Add(restored);

        await _context.SaveChangesAsync();
        return Outcome.Done;
    }

    /// <summary>
    /// An imported page has no versions until its first change. Before that change,
    /// save the page as it was, so the history can always go back to the original.
    /// </summary>
    private async Task EnsureHistoryStartsAsync(Item item)
    {
        var hasApprovedVersion = await _context.PageRevisions.AnyAsync(revision =>
            revision.ItemId == item.Id && revision.Status == PageStatus.Approved);
        if (hasApprovedVersion) return;

        var original = PageVersions.Snapshot(item, RevisionKind.Original);
        original.Status = PageStatus.Approved;
        original.AuthorName = string.IsNullOrEmpty(item.SourceUrl) ? "Original page" : "Imported from the Don't Starve Wiki";
        original.Reason = "The page before its first change";
        original.CreatedAt = DateTime.UtcNow.AddSeconds(-1);
        _context.PageRevisions.Add(original);
    }

    private static void Decide(PageRevision revision, PageStatus status, string reviewer, string? note)
    {
        revision.Status = status;
        revision.ReviewerName = reviewer;
        revision.ReviewedAt = DateTime.UtcNow;
        revision.ReviewNote = note;
    }
}
