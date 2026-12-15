namespace CMS.API.Models;

/// <summary>Search DTO for dbo.CourseGroup.</summary>
public class CourseGroupQuery
{
    /// <summary>Matches Description (contains).</summary>
    public string? Keyword { get; set; }
}
