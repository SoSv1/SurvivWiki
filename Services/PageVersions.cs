using System.Text.Json;
using SurviveWiki.Models;

namespace SurviveWiki.Services;

/// <summary>
/// Pure helpers for page versions: copy a page into a version, compare two versions,
/// and write a version back onto a page. No database access, so they are easy to test.
/// </summary>
public static class PageVersions
{
    public record RecipeLine(int ItemId, string Name, int Quantity);

    /// <summary>One field that differs between two versions, as text a moderator can read.</summary>
    public record FieldChange(string Field, string Before, string After);

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public static string SerializeRecipe(IEnumerable<RecipeLine> lines) =>
        JsonSerializer.Serialize(lines.ToList(), JsonOptions);

    public static IReadOnlyList<RecipeLine> ParseRecipe(string? json) =>
        string.IsNullOrWhiteSpace(json)
            ? []
            : JsonSerializer.Deserialize<List<RecipeLine>>(json, JsonOptions) ?? [];

    /// <summary>The recipe as one line, e.g. "Twigs ×1, Flint ×1", or "Cannot be crafted".</summary>
    public static string RecipeText(IEnumerable<RecipeLine> lines)
    {
        var parts = lines.Select(line => $"{line.Name} ×{line.Quantity}").ToList();
        return parts.Count == 0 ? "Cannot be crafted" : string.Join(", ", parts);
    }

    /// <summary>The page's recipe lines. Needs the item's CraftedFrom and each IngredientItem loaded.</summary>
    public static IReadOnlyList<RecipeLine> RecipeOf(Item item) =>
        item.CraftedFrom
            .Select(recipe => new RecipeLine(recipe.IngredientItemId, recipe.IngredientItem?.Name ?? $"Item {recipe.IngredientItemId}", recipe.QuantityRequired))
            .ToList();

    /// <summary>A full copy of the page as it is now. Not saved; the caller decides what to do with it.</summary>
    public static PageRevision Snapshot(Item item, RevisionKind kind) => new()
    {
        ItemId = item.Id,
        Kind = kind,
        Name = item.Name,
        Category = item.Category,
        Description = item.Description,
        BeginnerTip = item.BeginnerTip,
        CraftingStation = item.CraftingStation,
        RecipeJson = SerializeRecipe(RecipeOf(item)),
    };

    /// <summary>The fields a reader would notice changing, in page order. An empty list means no visible change.</summary>
    public static IReadOnlyList<FieldChange> Compare(PageRevision before, PageRevision after)
    {
        var changes = new List<FieldChange>();

        void Check(string field, string? oldValue, string? newValue)
        {
            var a = (oldValue ?? string.Empty).Trim();
            var b = (newValue ?? string.Empty).Trim();
            if (!string.Equals(a, b, StringComparison.Ordinal))
            {
                changes.Add(new FieldChange(field, a, b));
            }
        }

        Check("Category", before.Category, after.Category);
        Check("What it does", before.Description, after.Description);
        Check("When to use it", before.BeginnerTip, after.BeginnerTip);
        Check("Crafting station", before.CraftingStation, after.CraftingStation);
        Check("Recipe", RecipeText(ParseRecipe(before.RecipeJson)), RecipeText(ParseRecipe(after.RecipeJson)));
        return changes;
    }

    /// <summary>
    /// Writes a version onto the page: its fields and its recipe. The name is never changed,
    /// because pages are found by name. The caller saves the context.
    /// </summary>
    public static void ApplyTo(Item item, PageRevision revision)
    {
        item.Category = revision.Category;
        item.Description = revision.Description;
        item.BeginnerTip = revision.BeginnerTip;
        item.CraftingStation = revision.CraftingStation;

        item.CraftedFrom.Clear();
        item.CraftedFrom.AddRange(ParseRecipe(revision.RecipeJson).Select(line => new RecipeIngredient
        {
            IngredientItemId = line.ItemId,
            QuantityRequired = line.Quantity,
        }));
    }
}
