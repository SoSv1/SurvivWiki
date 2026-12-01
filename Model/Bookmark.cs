namespace SurviveWiki.Models;

/// <summary>A page a signed-in player saved to find again quickly (task N7).</summary>
public class Bookmark
{
    public int Id { get; set; }

    public string UserId { get; set; } = string.Empty;

    public int ItemId { get; set; }
    public Item Item { get; set; } = null!;

    public DateTime CreatedAt { get; set; }
}
