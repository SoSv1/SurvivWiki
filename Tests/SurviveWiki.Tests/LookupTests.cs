using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using SurviveWiki.Data;
using SurviveWiki.Services;

namespace SurviveWiki.Tests;

/// <summary>Search topics (N2), creature filters (N5), guide plans (N3, N6), cleaned wiki text and moderator settings.</summary>
public class LookupTests
{
    private static readonly ProjectEnvironment Environment = new();

    [Theory]
    [InlineData("night", "Night is coming?")]
    [InlineData("how not to die in the dark", "Night is coming?")]
    [InlineData("I'm hungry", "Getting hungry?")]
    [InlineData("first night", "Night is coming?")]
    public void Problem_words_find_their_quick_answer(string query, string title)
    {
        var topics = new SearchTopics(Environment, NullLogger<SearchTopics>.Instance);

        Assert.Equal(title, topics.Match(query)?.Title);
    }

    [Theory]
    [InlineData("meat")]
    [InlineData("axe")]
    [InlineData("")]
    public void Item_names_and_parts_of_words_do_not_trigger_a_topic(string query)
    {
        var topics = new SearchTopics(Environment, NullLogger<SearchTopics>.Instance);

        Assert.Null(topics.Match(query));
    }

    [Fact]
    public void Creature_filter_narrows_by_everything_picked()
    {
        var guide = new CreatureGuide(Environment, NullLogger<CreatureGuide>.Instance);

        var matches = CreatureGuide.Apply(guide.All, new CreatureGuide.Filter("small", "black", null, "night"));

        Assert.Contains(matches, creature => creature.Name == "Spider");
        Assert.DoesNotContain(matches, creature => creature.Name == "Beefalo");
        Assert.All(matches, creature => Assert.Equal("small", creature.Size));
    }

    [Fact]
    public void Creatures_found_anywhere_match_any_place_and_the_most_dangerous_come_first()
    {
        var guide = new CreatureGuide(Environment, NullLogger<CreatureGuide>.Instance);

        var swamp = CreatureGuide.Apply(guide.All, new CreatureGuide.Filter(null, null, "swamp", null));

        Assert.Contains(swamp, creature => creature.Name == "Hound");
        var ranks = swamp.Select(creature => Array.IndexOf(CreatureGuide.DangerOrder, creature.Danger)).ToList();
        Assert.Equal(ranks.OrderBy(rank => rank), ranks);
    }

    [Theory]
    [InlineData("night", new string[0])]
    [InlineData("knight", new[] { "Clockwork Knight" })]
    [InlineData("red hound", new[] { "Red Hound" })]
    [InlineData("spid", new[] { "Spider", "Spider Warrior" })]
    public void Creature_search_matches_the_start_of_a_word_in_the_name(string query, string[] expected)
    {
        var guide = new CreatureGuide(Environment, NullLogger<CreatureGuide>.Instance);

        Assert.Equal(expected.Order(), guide.Search(query).Select(creature => creature.Name).Order());
    }

    [Fact]
    public void Every_creature_has_advice_and_a_known_danger_level()
    {
        var guide = new CreatureGuide(Environment, NullLogger<CreatureGuide>.Instance);

        Assert.NotEmpty(guide.All);
        Assert.All(guide.All, creature =>
        {
            Assert.False(string.IsNullOrWhiteSpace(creature.Advice));
            Assert.Contains(creature.Danger, CreatureGuide.DangerOrder);
        });
    }

    [Fact]
    public void Guide_plans_have_five_stages_and_the_first_plan_is_the_default()
    {
        Assert.Equal(GuidePlans.FirstDays, GuidePlans.Find(null)?.Key);
        Assert.Equal(GuidePlans.FirstWinter, GuidePlans.Find("FIRST-WINTER")?.Key);
        Assert.Null(GuidePlans.Find("no-such-plan"));
        Assert.All(GuidePlans.All, plan => Assert.Equal(5, plan.Stages.Count));
    }

    [Theory]
    [InlineData("thumb|300px", "")]
    [InlineData("thumb|right|120px Silk is a resource.", "Silk is a resource.")]
    [InlineData("Refuelable, bright, portable.|dischargeRate=32px|link=Fuel", "Refuelable, bright, portable.")]
    [InlineData("-|Generic=", "")]
    [InlineData("Chop down trees!", "Chop down trees!")]
    public void Wiki_markup_is_removed_from_descriptions(string raw, string expected)
    {
        Assert.Equal(expected, WikiText.Clean(raw));
    }

    [Fact]
    public void Moderator_list_ignores_case_and_blank_entries()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Moderators:0"] = " Alex@Example.test ",
                ["Moderators:1"] = "",
            })
            .Build();

        Assert.True(ModeratorRoles.IsConfiguredModerator(configuration, "alex@example.test"));
        Assert.False(ModeratorRoles.IsConfiguredModerator(configuration, "kenji@example.test"));
        Assert.False(ModeratorRoles.IsConfiguredModerator(configuration, null));
        Assert.Single(ModeratorRoles.ConfiguredEmails(configuration));
    }
}
