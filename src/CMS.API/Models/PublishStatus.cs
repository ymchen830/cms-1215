namespace CMS.API.Models;

/// <summary>Response model for dbo.PublishStatus.</summary>
public class PublishStatus
{
    public byte Pkid { get; set; }
    public string Description { get; set; } = string.Empty;
    public bool IsDraft { get; set; }
    public bool IsPublished { get; set; }
    public bool IsDiscontinued { get; set; }

    /// <summary>Number of courses using this status (dbo.Course.PublishStatus_pkid).</summary>
    public int CourseCount { get; set; }

    /// <summary>Number of promotions using this status (dbo.Promotion2.PublishStatus_pkid).</summary>
    public int Promotion2Count { get; set; }
}
