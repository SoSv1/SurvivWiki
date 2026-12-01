using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SurviveWiki.Data;
using SurviveWiki.Models;

namespace SurviveWiki.Pages.Account;

/// <summary>
/// Task C6: a contributor sees every page and edit they sent, its status,
/// and the moderator's reason when it was rejected, so a silent rejection never happens.
/// </summary>
[Authorize]
public class SubmissionsModel : PageModel
{
    private readonly SurviveWikiContext _context;

    public SubmissionsModel(SurviveWikiContext context)
    {
        _context = context;
    }

    public List<PageRevision> Submissions { get; private set; } = new();

    public async Task OnGetAsync()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        Submissions = await _context.PageRevisions.AsNoTracking()
            .Where(revision => revision.AuthorId == userId
                               && (revision.Kind == RevisionKind.NewPage || revision.Kind == RevisionKind.Edit))
            .OrderByDescending(revision => revision.CreatedAt)
            .ToListAsync();
    }
}
