namespace SurviveWiki.Services;

/// <summary>
/// The step-by-step plans shown on the road page: the first five days (task N3)
/// and getting ready for the first winter (task N6). Each plan has five stages;
/// its steps come from Data/guide-steps.json, tagged with the plan's key.
/// </summary>
public static class GuidePlans
{
    public record Stage(string FlagLabel, string Theme, string DoneTitle);

    public record Plan(
        string Key,
        string TabLabel,
        string Title,
        string Lead,
        string ScoreLabel,
        string StorageKey,
        IReadOnlyList<Stage> Stages);

    public const string FirstDays = "first-5-days";
    public const string FirstWinter = "first-winter";

    public static readonly IReadOnlyList<Plan> All =
    [
        new(
            FirstDays,
            "First 5 days",
            "The First 5 Days",
            "Follow the road. Tap a flag to see that day's jobs, and tick them off as you do them in the game.",
            "days survived",
            // The key the first plan has always used, so ticks saved before plans existed are kept.
            "survivewiki.guide.doneSteps",
            [
                new("Day 1", "Tools and your first night", "Day 1 survived!"),
                new("Day 2", "Unlock better recipes", "Day 2 survived!"),
                new("Day 3", "Set up camp and gear", "Day 3 survived!"),
                new("Day 4", "Secure your food", "Day 4 survived!"),
                new("Day 5", "Prepare for what comes next", "Day 5 survived!"),
            ]),
        new(
            FirstWinter,
            "First winter",
            "Your First Winter",
            "Winter starts around day 21 and the cold kills. Work through these stages during autumn, then follow the last two once the snow falls.",
            "stages ready",
            "survivewiki.guide.first-winter.doneSteps",
            [
                new("Days 6–10", "Stock up while things still grow", "Stocked up!"),
                new("Days 11–15", "Food that lasts", "Food is sorted!"),
                new("Days 16–20", "Warm gear", "Dressed for the cold!"),
                new("Day 21", "Winter arrives", "Ready for the snow!"),
                new("Winter", "Get through to spring", "You made it to spring!"),
            ]),
    ];

    public static Plan? Find(string? key) =>
        All.FirstOrDefault(plan => string.Equals(plan.Key, key ?? FirstDays, StringComparison.OrdinalIgnoreCase));
}
