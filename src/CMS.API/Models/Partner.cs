namespace CMS.API.Models;

/// <summary>Response model for dbo.Partner.</summary>
public class Partner
{
    public short Pkid { get; set; }
    public string Name { get; set; } = string.Empty;
    public string AppKey { get; set; } = string.Empty;
    public string NameOnPartnerMenu { get; set; } = string.Empty;
    public string NameOnCourseDetailPage { get; set; } = string.Empty;
    public int DisplayOrder { get; set; }
    public string? ImageFilename { get; set; }

    /// <summary>Number of courses offered by this partner (dbo.Course.Partner_pkid).</summary>
    public int CourseCount { get; set; }

    /// <summary>Number of certifications of this partner (dbo.Certification.Partner_pkid).</summary>
    public int CertificationCount { get; set; }

    /// <summary>Number of partner course groups (dbo.PartnerCourseGroup.Partner_pkid).</summary>
    public int PartnerCourseGroupCount { get; set; }
}
