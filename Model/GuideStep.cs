namespace SurviveWiki.Models;

public class GuideStep
{
    public int Id { get; set; }
    /// <summary>Which plan the step belongs to: "first-5-days" or "first-winter" (see GuidePlans).</summary>
    public string Plan { get; set; } = "first-5-days";
    public int DayNumber { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Instructions { get; set; } = string.Empty;
}