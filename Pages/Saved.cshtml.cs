using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SurviveWiki.Data;
using SurviveWiki.Models;

namespace SurviveWiki.Pages;

/// <summary>
/// Task N7: the pages a player saved, so they can open them again quickly next session.
/// Saved per account, so they follow the player from the phone to the PC.
/// </summary>
[Authorize]
public class SavedModel : PageModel
{
    private readonly SurviveWikiContext _context;

    public SavedModel(SurviveWikiContext context)
    {
        _context = context;
    }

    public List<Item> SavedItems { get; private set; } = new();

    public async Task OnGetAsync()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        SavedItems = await _context.Bookmarks.AsNoTracking()
            .Where(bookmark => bookmark.UserId == userId && bookmark.Item.Status == PageStatus.Approved)
            .OrderByDescending(bookmark => bookmark.CreatedAt)
            .Select(bookmark => bookmark.Item)
            .ToListAsync();
    }

    public async Task<IActionResult> OnPostRemoveAsync(int itemId)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var bookmark = await _context.Bookmarks.FirstOrDefaultAsync(candidate => candidate.UserId == userId && candidate.ItemId == itemId);
        if (bookmark is not null)
        {
            _context.Bookmarks.Remove(bookmark);
            await _context.SaveChangesAsync();
        }

        return RedirectToPage();
    }
}
