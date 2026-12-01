using Microsoft.EntityFrameworkCore;
using SurviveWiki.Models;
using SurviveWiki.Services;
using Outcome = SurviveWiki.Services.PageRevisionService.Outcome;

namespace SurviveWiki.Tests;

/// <summary>Review and history rules (tasks A1, A2, C2, C6) against a real SQLite database in memory.</summary>
public class PageRevisionServiceTests : IDisposable
{
    private readonly TestDatabase _database = new();
    private readonly int _axeId;
    private readonly int _twigsId;
    private readonly int _flintId;

    public PageRevisionServiceTests()
    {
        using var context = _database.NewContext();
        var twigs = new Item { Name = "Twigs", Status = PageStatus.Approved, SourceUrl = "https://example.test/Twigs" };
        var flint = new Item { Name = "Flint", Status = PageStatus.Approved, SourceUrl = "https://example.test/Flint" };
        var axe = new Item
        {
            Name = "Axe", Category = "Tools", Description = "Chops trees.", CraftingStation = "None",
            Status = PageStatus.Approved, SourceUrl = "https://example.test/Axe",
        };
        context.Items.AddRange(twigs, flint, axe);
        context.SaveChanges();
        context.RecipeIngredients.AddRange(
            new RecipeIngredient { ResultItemId = axe.Id, IngredientItemId = twigs.Id, QuantityRequired = 1 },
            new RecipeIngredient { ResultItemId = axe.Id, IngredientItemId = flint.Id, QuantityRequired = 1 });
        context.SaveChanges();
        (_axeId, _twigsId, _flintId) = (axe.Id, twigs.Id, flint.Id);
    }

    public void Dispose() => _database.Dispose();

    private int ProposeEdit(string description)
    {
        using var context = _database.NewContext();
        var edit = new PageRevision
        {
            ItemId = _axeId, Kind = RevisionKind.Edit, Status = PageStatus.Pending,
            Name = "Axe", Category = "Tools", CraftingStation = "None", Description = description,
            RecipeJson = PageVersions.SerializeRecipe([new(_twigsId, "Twigs", 2), new(_flintId, "Flint", 1)]),
            Reason = "Clearer", AuthorName = "kenji@example.test", CreatedAt = DateTime.UtcNow,
        };
        context.PageRevisions.Add(edit);
        context.SaveChanges();
        return edit.Id;
    }

    [Fact]
    public async Task Approving_an_edit_updates_the_page_and_keeps_the_original()
    {
        var editId = ProposeEdit("Chops down trees to get Logs.");

        using (var context = _database.NewContext())
        {
            Assert.Equal(Outcome.Done, await new PageRevisionService(context).ApproveAsync(editId, "alex"));
        }

        using var check = _database.NewContext();
        var axe = await check.Items.Include(item => item.CraftedFrom).SingleAsync(item => item.Id == _axeId);
        Assert.Equal("Chops down trees to get Logs.", axe.Description);
        Assert.Equal(2, axe.CraftedFrom.Single(recipe => recipe.IngredientItemId == _twigsId).QuantityRequired);

        var history = await check.PageRevisions.Where(revision => revision.ItemId == _axeId && revision.Status == PageStatus.Approved).ToListAsync();
        Assert.Contains(history, revision => revision.Kind == RevisionKind.Original && revision.Description == "Chops trees.");
        Assert.Contains(history, revision => revision.Kind == RevisionKind.Edit && revision.ReviewerName == "alex");
    }

    [Fact]
    public async Task Rejecting_needs_a_reason_and_leaves_the_page_alone()
    {
        var editId = ProposeEdit("Vandalism");
        using var context = _database.NewContext();
        var service = new PageRevisionService(context);

        Assert.Equal(Outcome.NoteRequired, await service.RejectAsync(editId, "alex", "   "));
        Assert.Equal(Outcome.Done, await service.RejectAsync(editId, "alex", "Not true in the game."));

        var edit = await context.PageRevisions.AsNoTracking().SingleAsync(revision => revision.Id == editId);
        Assert.Equal(PageStatus.Rejected, edit.Status);
        Assert.Equal("Not true in the game.", edit.ReviewNote);
        Assert.Equal("Chops trees.", (await context.Items.AsNoTracking().SingleAsync(item => item.Id == _axeId)).Description);
    }

    [Fact]
    public async Task A_decision_cannot_be_made_twice()
    {
        var editId = ProposeEdit("Chops down trees.");
        using var context = _database.NewContext();
        var service = new PageRevisionService(context);

        Assert.Equal(Outcome.Done, await service.ApproveAsync(editId, "alex"));
        Assert.Equal(Outcome.AlreadyDecided, await service.ApproveAsync(editId, "sam"));
        Assert.Equal(Outcome.AlreadyDecided, await service.RejectAsync(editId, "sam", "late"));
        Assert.Equal(Outcome.NotFound, await service.ApproveAsync(9999, "sam"));
    }

    [Fact]
    public async Task Restoring_the_original_undoes_a_bad_edit_and_is_recorded()
    {
        var editId = ProposeEdit("nonsense text");
        int originalId;
        using (var context = _database.NewContext())
        {
            await new PageRevisionService(context).ApproveAsync(editId, "alex");
            originalId = (await context.PageRevisions.SingleAsync(revision => revision.Kind == RevisionKind.Original)).Id;
        }

        using (var context = _database.NewContext())
        {
            Assert.Equal(Outcome.Done, await new PageRevisionService(context).RestoreAsync(originalId, "alex"));
        }

        using var check = _database.NewContext();
        var axe = await check.Items.Include(item => item.CraftedFrom).SingleAsync(item => item.Id == _axeId);
        Assert.Equal("Chops trees.", axe.Description);
        Assert.All(axe.CraftedFrom, recipe => Assert.Equal(1, recipe.QuantityRequired));
        Assert.Single(check.PageRevisions.Where(revision => revision.Kind == RevisionKind.Restore));
    }

    [Fact]
    public async Task A_new_page_goes_live_on_approval_and_can_be_put_back_in_the_queue()
    {
        int pageId, versionId;
        using (var context = _database.NewContext())
        {
            var page = new Item { Name = "Blow Dart", Category = "Weapons", Description = "A dart.", Status = PageStatus.Pending };
            var version = new PageRevision { Item = page, Kind = RevisionKind.NewPage, Name = "Blow Dart", AuthorName = "kenji", CreatedAt = DateTime.UtcNow };
            context.PageRevisions.Add(version);
            await context.SaveChangesAsync();
            (pageId, versionId) = (page.Id, version.Id);
        }

        using var service = _database.NewContext();
        var revisions = new PageRevisionService(service);
        Assert.Equal(Outcome.Done, await revisions.ApproveAsync(versionId, "alex"));
        Assert.Equal(PageStatus.Approved, (await service.Items.AsNoTracking().SingleAsync(item => item.Id == pageId)).Status);

        Assert.Equal(Outcome.Done, await revisions.ReopenNewPageAsync(versionId));
        Assert.Equal(PageStatus.Pending, (await service.Items.AsNoTracking().SingleAsync(item => item.Id == pageId)).Status);
    }
}
