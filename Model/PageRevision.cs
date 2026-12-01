namespace SurviveWiki.Models;

/// <summary>Why a version of a page exists.</summary>
public enum RevisionKind
{
    /// <summary>The page as imported from the source wiki, saved the first time it is changed.</summary>
    Original,
    /// <summary>A new page written by a contributor (task C1).</summary>
    NewPage,
    /// <summary>A change to an existing page (task C2).</summary>
    Edit,
    /// <summary>A moderator brought back an older version (task A2).</summary>
    Restore,
}

/// <summary>
/// One version of an item page: a full copy of its fields and recipe, who wrote it and why,
/// and how the review went. Pending versions are proposals; approved ones form the page history.
/// </summary>
public class PageRevision
{
    public int Id { get; set; }

    public int ItemId { get; set; }
    public Item Item { get; set; } = null!;

    public RevisionKind Kind { get; set; }
    public PageStatus Status { get; set; } = PageStatus.Pending;

    // A full copy of the page, so any version can be shown or restored on its own.
    public string Name { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string BeginnerTip { get; set; } = string.Empty;
    public string CraftingStation { get; set; } = "None";

    /// <summary>The recipe as JSON: [{"itemId":1,"name":"Twigs","quantity":2}]. See Services/PageVersions.cs.</summary>
    public string RecipeJson { get; set; } = "[]";

    /// <summary>The contributor's own words: what changed and why.</summary>
    public string Reason { get; set; } = string.Empty;

    public string? AuthorId { get; set; }
    public string AuthorName { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }

    public string? ReviewerName { get; set; }
    public DateTime? ReviewedAt { get; set; }

    /// <summary>The moderator's note, required when a version is rejected (shown to its author, task C6).</summary>
    public string? ReviewNote { get; set; }
}
