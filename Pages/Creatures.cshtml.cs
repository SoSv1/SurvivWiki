using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SurviveWiki.Services;

namespace SurviveWiki.Pages;

/// <summary>
/// Task N5: "What attacked me?" The player picks what they saw (size, colour, where, when)
/// and the list narrows to the creatures that match, with how dangerous each one is
/// and whether to fight or run. Works as a plain GET form, so it also works without JavaScript.
/// </summary>
public class CreaturesModel : PageModel
{
    private readonly CreatureGuide _guide;

    public CreaturesModel(CreatureGuide guide)
    {
        _guide = guide;
    }

    [BindProperty(SupportsGet = true)] public string? Size { get; set; }
    [BindProperty(SupportsGet = true)] public string? Color { get; set; }
    [BindProperty(SupportsGet = true)] public string? Place { get; set; }
    [BindProperty(SupportsGet = true)] public string? Time { get; set; }

    public IReadOnlyList<CreatureGuide.Creature> Matches { get; private set; } = [];

    public int Total => _guide.All.Count;

    public bool Filtered => new[] { Size, Color, Place, Time }.Any(value => !string.IsNullOrWhiteSpace(value));

    public void OnGet()
    {
        // Ignore values that are not on the lists, so a hand-edited address cannot hide everything.
        Size = Keep(Size, CreatureGuide.Sizes);
        Color = Keep(Color, CreatureGuide.Colors);
        Place = Keep(Place, CreatureGuide.Places);
        Time = Keep(Time, CreatureGuide.Times);

        Matches = CreatureGuide.Apply(_guide.All, new CreatureGuide.Filter(Size, Color, Place, Time));
    }

    private static string? Keep(string? value, string[] allowed) =>
        value is not null && allowed.Contains(value.ToLowerInvariant()) ? value.ToLowerInvariant() : null;
}
