using System.Text.Json;
using System.Text.RegularExpressions;

namespace SurviveWiki.Services;

/// <summary>
/// Task N5: the creatures a new player meets early, read from Data/creatures.json,
/// and the filter that narrows them down from what the player saw.
/// The data is reference text, not wiki pages, so it is not stored in the database.
/// </summary>
public partial class CreatureGuide
{
    public record Creature(
        string Name,
        string Slug,
        string? ImageUrl,
        string Looks,
        string Size,
        IReadOnlyList<string> Colors,
        IReadOnlyList<string> Places,
        IReadOnlyList<string> Times,
        string Danger,
        string Behaviour,
        string Advice,
        IReadOnlyList<string> Drops);

    /// <summary>What the player picked; null or empty means "any".</summary>
    public record Filter(string? Size, string? Color, string? Place, string? Time);

    public static readonly string[] Sizes = ["small", "medium", "large", "huge"];
    public static readonly string[] Colors = ["black", "brown", "grey", "white", "red", "green", "yellow", "blue", "pink", "purple"];
    public static readonly string[] Places = ["forest", "grassland", "savanna", "swamp", "pond", "rocky", "caves", "shore"];
    public static readonly string[] Times = ["day", "dusk", "night", "rain", "summer", "winter"];

    /// <summary>Most dangerous first, so the creatures to run from are seen first.</summary>
    public static readonly string[] DangerOrder = ["run", "dangerous", "careful", "harmless"];

    public IReadOnlyList<Creature> All { get; }

    public CreatureGuide(IWebHostEnvironment environment, ILogger<CreatureGuide> logger)
    {
        var path = Path.Combine(environment.ContentRootPath, "Data", "creatures.json");
        if (!File.Exists(path))
        {
            logger.LogWarning("No creature data at {Path}; the creature page will be empty.", path);
            All = [];
            return;
        }

        var file = JsonSerializer.Deserialize<CreatureFile>(
            File.ReadAllText(path), new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidDataException($"Could not read the creature data at {path}.");

        All = file.Creatures
            .Where(entry => !string.IsNullOrWhiteSpace(entry.Name))
            .Select(entry =>
            {
                var slug = Slug(entry.Name);
                var image = Path.Combine(environment.WebRootPath, "images", "creatures", $"{slug}.png");
                return new Creature(
                    entry.Name.Trim(), slug,
                    File.Exists(image) ? $"/images/creatures/{slug}.png" : null,
                    entry.Looks, entry.Size.ToLowerInvariant(),
                    entry.Colors.Select(Lower).ToList(), entry.Places.Select(Lower).ToList(), entry.Times.Select(Lower).ToList(),
                    entry.Danger.ToLowerInvariant(), entry.Behaviour, entry.Advice, entry.Drops);
            })
            .ToList();
    }

    /// <summary>
    /// The creatures that match every picked trait. "anywhere" and "anytime" match any place or time,
    /// and a night pick also matches creatures listed for dusk.
    /// </summary>
    public static IReadOnlyList<Creature> Apply(IEnumerable<Creature> creatures, Filter filter)
    {
        static bool Picked(string? value) => !string.IsNullOrWhiteSpace(value);

        return creatures
            .Where(c => !Picked(filter.Size) || c.Size == filter.Size!.ToLowerInvariant())
            .Where(c => !Picked(filter.Color) || c.Colors.Contains(filter.Color!.ToLowerInvariant()))
            .Where(c => !Picked(filter.Place) || c.Places.Contains(filter.Place!.ToLowerInvariant()) || c.Places.Contains("anywhere"))
            .Where(c => !Picked(filter.Time) || c.Times.Contains(filter.Time!.ToLowerInvariant()) || c.Times.Contains("anytime")
                        || (filter.Time!.Equals("night", StringComparison.OrdinalIgnoreCase) && c.Times.Contains("dusk")))
            .OrderBy(c => DangerRank(c.Danger))
            .ThenBy(c => c.Name)
            .ToList();
    }

    private static int DangerRank(string danger)
    {
        var rank = Array.IndexOf(DangerOrder, danger);
        return rank < 0 ? DangerOrder.Length : rank;
    }

    /// <summary>
    /// Creatures with a word in their name that starts with the search, for the site search.
    /// Matching word starts, not any part of the name, keeps "night" from finding Clockwork Knight.
    /// </summary>
    public IReadOnlyList<Creature> Search(string? query)
    {
        var term = query?.Trim();
        if (string.IsNullOrEmpty(term) || term.Length < 3) return [];
        return All.Where(c => NameWordStarts(c.Name).Any(start => start.StartsWith(term, StringComparison.OrdinalIgnoreCase))).ToList();
    }

    /// <summary>The name from each of its words onward: "Red Hound" gives "Red Hound" and "Hound".</summary>
    private static IEnumerable<string> NameWordStarts(string name) =>
        name.Select((ch, index) => (ch, index))
            .Where(pair => pair.index == 0 || name[pair.index - 1] is ' ' or '-')
            .Select(pair => name[pair.index..]);

    public static string DangerLabel(string danger) => danger switch
    {
        "run" => "Run!",
        "dangerous" => "Dangerous",
        "careful" => "Be careful",
        _ => "Harmless",
    };

    public static string Slug(string name) => NotSlug().Replace(name.ToLowerInvariant(), "-").Trim('-');

    private static string Lower(string value) => value.Trim().ToLowerInvariant();

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NotSlug();

    private sealed class CreatureFile
    {
        public List<CreatureEntry> Creatures { get; set; } = new();
    }

    private sealed class CreatureEntry
    {
        public string Name { get; set; } = string.Empty;
        public string Looks { get; set; } = string.Empty;
        public string Size { get; set; } = "medium";
        public List<string> Colors { get; set; } = new();
        public List<string> Places { get; set; } = new();
        public List<string> Times { get; set; } = new();
        public string Danger { get; set; } = "careful";
        public string Behaviour { get; set; } = string.Empty;
        public string Advice { get; set; } = string.Empty;
        public List<string> Drops { get; set; } = new();
    }
}
