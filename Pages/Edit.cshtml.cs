using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SurviveWiki.Data;
using SurviveWiki.Models;
using SurviveWiki.Services;

namespace SurviveWiki.Pages;

/// <summary>
/// Task C2: a signed-in contributor proposes a change to an existing page, with a reason.
/// The live page does not change until a moderator approves the edit (task A1).
/// The page name cannot be changed here, because pages are found by name.
/// </summary>
[Authorize]
public class EditModel : PageModel
{
    private readonly SurviveWikiContext _context;

    public EditModel(SurviveWikiContext context)
    {
        _context = context;
    }

    public class EditInput
    {
        [Required(ErrorMessage = "Choose a category.")]
        public string Category { get; set; } = string.Empty;

        [Required(ErrorMessage = "Choose where the item is crafted.")]
        [Display(Name = "Crafting station")]
        public string CraftingStation { get; set; } = "None";

        public List<ContributeModel.IngredientInput> Ingredients { get; set; } = new();

        [Required(ErrorMessage = "Describe what the item does.")]
        [StringLength(600, MinimumLength = 10, ErrorMessage = "The description must be 10 to 600 characters.")]
        [Display(Name = "What it does")]
        public string Description { get; set; } = string.Empty;

        [StringLength(200, ErrorMessage = "Keep the tip under 200 characters.")]
        [Display(Name = "When to use it")]
        public string? BeginnerTip { get; set; }

        [Required(ErrorMessage = "Say what you changed and why, so the moderator can check it.")]
        [StringLength(200, MinimumLength = 5, ErrorMessage = "Write 5 to 200 characters.")]
        [Display(Name = "What did you change, and why?")]
        public string Reason { get; set; } = string.Empty;
    }

    [BindProperty]
    public EditInput Input { get; set; } = new();

    public Item? CurrentItem { get; private set; }

    /// <summary>An edit by anyone that is already waiting; a second one would clash with it.</summary>
    public PageRevision? WaitingEdit { get; private set; }

    public List<string> IngredientOptions { get; private set; } = new();

    public IReadOnlyList<string> CategoryOptions { get; private set; } = [];

    public IReadOnlyList<(string Value, string Label)> StationOptions { get; private set; } = [];

    /// <summary>Set after Preview: what the edit would change on the live page.</summary>
    public IReadOnlyList<PageVersions.FieldChange>? PreviewChanges { get; private set; }

    public async Task<IActionResult> OnGetAsync(string name)
    {
        if (!await LoadPageAsync(name)) return NotFound();

        var item = CurrentItem!;
        Input = new EditInput
        {
            Category = item.Category,
            CraftingStation = item.CraftingStation,
            Description = item.Description,
            BeginnerTip = item.BeginnerTip,
            Ingredients = item.CraftedFrom
                .Select(recipe => new ContributeModel.IngredientInput { Name = recipe.IngredientItem.Name, Quantity = recipe.QuantityRequired })
                .ToList(),
        };
        EnsureIngredientRows();
        return Page();
    }

    public async Task<IActionResult> OnPostPreviewAsync(string name)
    {
        if (!await LoadPageAsync(name)) return NotFound();

        var proposed = await BuildProposalAsync();
        if (proposed is not null)
        {
            PreviewChanges = PageVersions.Compare(PageVersions.Snapshot(CurrentItem!, RevisionKind.Original), proposed);
            if (PreviewChanges.Count == 0)
            {
                ModelState.AddModelError(string.Empty, "Nothing is different from the live page yet. Change a field first.");
                PreviewChanges = null;
            }
        }

        EnsureIngredientRows();
        return Page();
    }

    public async Task<IActionResult> OnPostSubmitAsync(string name)
    {
        if (!await LoadPageAsync(name)) return NotFound();

        if (WaitingEdit is not null)
        {
            ModelState.AddModelError(string.Empty, "Another edit to this page is already waiting for review. Try again after it is reviewed.");
        }

        var proposed = await BuildProposalAsync();
        if (proposed is not null &&
            PageVersions.Compare(PageVersions.Snapshot(CurrentItem!, RevisionKind.Original), proposed).Count == 0)
        {
            ModelState.AddModelError(string.Empty, "Nothing is different from the live page yet. Change a field first.");
        }

        if (proposed is null || !ModelState.IsValid)
        {
            EnsureIngredientRows();
            return Page();
        }

        proposed.Reason = Input.Reason.Trim();
        proposed.AuthorId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        proposed.AuthorName = User.Identity?.Name ?? "Unknown";
        proposed.CreatedAt = DateTime.UtcNow;
        _context.PageRevisions.Add(proposed);
        await _context.SaveChangesAsync();

        TempData["ItemNotice"] = "Thanks! Your edit was sent for review. You can follow it under My submissions.";
        return RedirectToPage("/Item", new { name = CurrentItem!.Name });
    }

    /// <summary>
    /// Validates the form and turns it into a pending Edit version, or returns null with errors in ModelState.
    /// </summary>
    private async Task<PageRevision?> BuildProposalAsync()
    {
        if (!CategoryOptions.Contains(Input.Category))
        {
            ModelState.AddModelError("Input.Category", "Choose a category from the list.");
        }

        if (!StationOptions.Any(station => station.Value == Input.CraftingStation))
        {
            ModelState.AddModelError("Input.CraftingStation", "Choose a crafting station from the list.");
        }

        var lines = new List<PageVersions.RecipeLine>();
        if (Input.Ingredients.Count > ContributeModel.MaxIngredients)
        {
            ModelState.AddModelError(string.Empty, $"A recipe can have at most {ContributeModel.MaxIngredients} ingredients.");
        }
        else
        {
            for (var row = 0; row < Input.Ingredients.Count; row++)
            {
                var ingredientName = Input.Ingredients[row].Name?.Trim();
                if (string.IsNullOrEmpty(ingredientName)) continue; // Empty rows are ignored.

                var nameKey = $"Input.Ingredients[{row}].Name";
                var quantity = Input.Ingredients[row].Quantity;
                if (quantity is null)
                {
                    ModelState.AddModelError($"Input.Ingredients[{row}].Quantity", "Enter an amount.");
                    continue;
                }

                if (string.Equals(ingredientName, CurrentItem!.Name, StringComparison.OrdinalIgnoreCase))
                {
                    ModelState.AddModelError(nameKey, "An item cannot be an ingredient of itself.");
                    continue;
                }

                var ingredient = await _context.Items.AsNoTracking()
                    .FirstOrDefaultAsync(item => item.Status == PageStatus.Approved && item.Name.ToLower() == ingredientName.ToLower());
                if (ingredient is null)
                {
                    ModelState.AddModelError(nameKey, $"\"{ingredientName}\" is not an item in the wiki. Pick one of the suggestions.");
                    continue;
                }

                if (lines.Any(line => line.ItemId == ingredient.Id))
                {
                    ModelState.AddModelError(nameKey, $"{ingredient.Name} is listed twice. Use one row and change the amount.");
                    continue;
                }

                lines.Add(new PageVersions.RecipeLine(ingredient.Id, ingredient.Name, quantity.Value));
            }
        }

        if (!ModelState.IsValid) return null;

        return new PageRevision
        {
            ItemId = CurrentItem!.Id,
            Kind = RevisionKind.Edit,
            Status = PageStatus.Pending,
            Name = CurrentItem.Name,
            Category = Input.Category,
            CraftingStation = Input.CraftingStation,
            Description = Input.Description.Trim(),
            BeginnerTip = Input.BeginnerTip?.Trim() ?? string.Empty,
            RecipeJson = PageVersions.SerializeRecipe(lines),
        };
    }

    /// <summary>Loads the live page and the form's option lists. False when there is no approved page by that name.</summary>
    private async Task<bool> LoadPageAsync(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return false;

        CurrentItem = await _context.Items
            .AsNoTracking()
            .Include(item => item.CraftedFrom)
                .ThenInclude(recipe => recipe.IngredientItem)
            .FirstOrDefaultAsync(item => item.Name.ToLower() == name.ToLower() && item.Status == PageStatus.Approved);
        if (CurrentItem is null) return false;

        WaitingEdit = await _context.PageRevisions.AsNoTracking()
            .FirstOrDefaultAsync(revision => revision.ItemId == CurrentItem.Id
                                             && revision.Kind == RevisionKind.Edit
                                             && revision.Status == PageStatus.Pending);

        // Imported pages use many more categories and stations than the contributor form offers;
        // keep the page's own value selectable so an edit never forces a change it did not intend.
        CategoryOptions = ContributeModel.Categories.Contains(CurrentItem.Category)
            ? ContributeModel.Categories
            : [CurrentItem.Category, .. ContributeModel.Categories];
        StationOptions = ContributeModel.Stations.Any(station => station.Value == CurrentItem.CraftingStation)
            ? ContributeModel.Stations
            : [(CurrentItem.CraftingStation, CurrentItem.CraftingStation), .. ContributeModel.Stations];

        IngredientOptions = await _context.Items.AsNoTracking()
            .Where(item => item.Status == PageStatus.Approved)
            .OrderBy(item => item.Name)
            .Select(item => item.Name)
            .ToListAsync();
        return true;
    }

    private void EnsureIngredientRows()
    {
        while (Input.Ingredients.Count < 2)
        {
            Input.Ingredients.Add(new ContributeModel.IngredientInput());
        }
    }
}
