namespace CMS.API.Models;

/// <summary>Search DTO for dbo.Partner.</summary>
public class PartnerQuery
{
    /// <summary>Matches Name, AppKey, NameOnPartnerMenu, NameOnCourseDetailPage or ImageFilename (contains).</summary>
    public string? Keyword { get; set; }
}
