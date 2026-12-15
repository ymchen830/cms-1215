namespace CMS.API.Models;

/// <summary>Search DTO for dbo.PublishStatus.</summary>
public class PublishStatusQuery
{
    /// <summary>Matches Description (contains).</summary>
    public string? Keyword { get; set; }

    public bool? IsDraft { get; set; }

    public bool? IsPublished { get; set; }

    public bool? IsDiscontinued { get; set; }
}
