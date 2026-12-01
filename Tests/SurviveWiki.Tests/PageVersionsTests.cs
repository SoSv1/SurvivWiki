using SurviveWiki.Models;
using SurviveWiki.Services;

namespace SurviveWiki.Tests;

public class PageVersionsTests
{
    private static PageRevision Version(string description, params PageVersions.RecipeLine[] recipe) => new()
    {
        Category = "Tools",
        Description = description,
        BeginnerTip = "Make it on day 1.",
        CraftingStation = "None",
        RecipeJson = PageVersions.SerializeRecipe(recipe),
    };

    [Fact]
    public void Recipe_survives_a_round_trip_through_json()
    {
        var lines = new[] { new PageVersions.RecipeLine(1, "Twigs", 2), new PageVersions.RecipeLine(2, "Flint", 1) };

        var parsed = PageVersions.ParseRecipe(PageVersions.SerializeRecipe(lines));

        Assert.Equal(lines, parsed);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Empty_recipe_text_means_no_recipe(string? json)
    {
        Assert.Empty(PageVersions.ParseRecipe(json));
    }

    [Fact]
    public void Recipe_text_reads_like_the_page()
    {
        Assert.Equal("Twigs ×1, Flint ×1", PageVersions.RecipeText([new(1, "Twigs", 1), new(2, "Flint", 1)]));
        Assert.Equal("Cannot be crafted", PageVersions.RecipeText([]));
    }

    [Fact]
    public void Compare_lists_only_the_fields_that_changed()
    {
        var before = Version("Chops trees.", new PageVersions.RecipeLine(1, "Twigs", 1));
        var after = Version("Chops down trees to get Logs.", new PageVersions.RecipeLine(1, "Twigs", 2));

        var changes = PageVersions.Compare(before, after);

        Assert.Equal(["What it does", "Recipe"], changes.Select(change => change.Field));
        Assert.Equal("Twigs ×1", changes[1].Before);
        Assert.Equal("Twigs ×2", changes[1].After);
    }

    [Fact]
    public void Compare_ignores_spaces_around_text()
    {
        var before = Version("Chops trees.");
        var after = Version("  Chops trees.  ");

        Assert.Empty(PageVersions.Compare(before, after));
    }

    [Fact]
    public void ApplyTo_copies_fields_and_recipe_but_keeps_the_name()
    {
        var item = new Item { Id = 9, Name = "Axe", Category = "Old", Description = "Old" };
        item.CraftedFrom.Add(new RecipeIngredient { IngredientItemId = 5, QuantityRequired = 4 });
        var version = Version("New text", new PageVersions.RecipeLine(1, "Twigs", 1), new PageVersions.RecipeLine(2, "Flint", 1));
        version.Name = "Something else";

        PageVersions.ApplyTo(item, version);

        Assert.Equal("Axe", item.Name);
        Assert.Equal("Tools", item.Category);
        Assert.Equal("New text", item.Description);
        Assert.Equal([(1, 1), (2, 1)], item.CraftedFrom.Select(recipe => (recipe.IngredientItemId, recipe.QuantityRequired)));
    }
}
