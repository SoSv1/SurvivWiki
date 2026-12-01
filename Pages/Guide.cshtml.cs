using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SurviveWiki.Data;
using SurviveWiki.Models;
using SurviveWiki.Services;
using Microsoft.AspNetCore.Mvc;

namespace SurviveWiki.Pages;

/// <summary>
/// Tasks N3 and N6: an ordered plan the player ticks off, either the first five days
/// or getting ready for the first winter (see Services/GuidePlans.cs).
/// The server only supplies the steps. Progress is kept in the player's browser
/// (see wwwroot/js/guide.js) so no account is needed.
/// </summary>
public partial class GuideModel : PageModel
{
    private readonly SurviveWikiContext _context;

    public GuideModel(SurviveWikiContext context)
    {
        _context = context;
    }

    /// <summary>A piece of instruction text. ItemName is set when the piece links to an item page.</summary>
    public record Segment(string Text, string? ItemName);

    public record StepView(int Id, string Title, IReadOnlyList<Segment> Instructions);

    public record DayView(int Number, string Theme, string FlagLabel, string DoneTitle, IReadOnlyList<StepView> Steps);

    public GuidePlans.Plan Plan { get; private set; } = GuidePlans.All[0];

    public List<DayView> Days { get; private set; } = new();

    public int TotalSteps => Days.Sum(day => day.Steps.Count);

    // Matches [[Item Name]] and [[Item Name|shown text]].
    [GeneratedRegex(@"\[\[([^\]|]+)(?:\|([^\]]+))?\]\]")]
    private static partial Regex WikiLink();

    public async Task<IActionResult> OnGetAsync(string? plan)
    {
        var chosen = GuidePlans.Find(plan);
        if (chosen is null) return NotFound();
        Plan = chosen;

        var steps = await _context.GuideSteps
            .AsNoTracking()
            .Where(step => step.Plan == chosen.Key)
            .OrderBy(step => step.DayNumber)
            .ThenBy(step => step.Id)
            .ToListAsync();

        // Only link to items that really have an approved page, so a step never leads to a 404.
        var mentionedNames = steps
            .SelectMany(step => WikiLink().Matches(step.Instructions))
            .Select(match => match.Groups[1].Value.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var linkableNames = (await _context.Items
                .AsNoTracking()
                .Where(item => item.Status == PageStatus.Approved && mentionedNames.Contains(item.Name))
                .Select(item => item.Name)
                .ToListAsync())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        Days = steps
            .Where(step => step.DayNumber >= 1 && step.DayNumber <= chosen.Stages.Count)
            .GroupBy(step => step.DayNumber)
            .Select(day =>
            {
                var stage = chosen.Stages[day.Key - 1];
                return new DayView(
                    day.Key,
                    stage.Theme,
                    stage.FlagLabel,
                    stage.DoneTitle,
                    day.Select(step => new StepView(
                        step.Id,
                        step.Title,
                        ParseInstructions(step.Instructions, linkableNames))).ToList());
            })
            .ToList();
        return Page();
    }

    private static List<Segment> ParseInstructions(string text, HashSet<string> linkableNames)
    {
        var segments = new List<Segment>();
        var position = 0;

        foreach (Match match in WikiLink().Matches(text))
        {
            if (match.Index > position)
            {
                segments.Add(new Segment(text[position..match.Index], null));
            }

            var itemName = match.Groups[1].Value.Trim();
            var shownText = match.Groups[2].Success ? match.Groups[2].Value.Trim() : itemName;
            segments.Add(new Segment(shownText, linkableNames.Contains(itemName) ? itemName : null));

            position = match.Index + match.Length;
        }

        if (position < text.Length)
        {
            segments.Add(new Segment(text[position..], null));
        }

        return segments;
    }
}
