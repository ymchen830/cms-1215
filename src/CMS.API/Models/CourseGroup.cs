namespace CMS.API.Models;

/// <summary>Response model for dbo.CourseGroup.</summary>
public class CourseGroup
{
    public short Pkid { get; set; }
    public string Description { get; set; } = string.Empty;

    /// <summary>Number of courses in this group (dbo.Course.CourseGroup_pkid).</summary>
    public int CourseCount { get; set; }

    /// <summary>Number of partner course groups using this group (dbo.PartnerCourseGroup.CourseGroup_pkid).</summary>
    public int PartnerCourseGroupCount { get; set; }
}
