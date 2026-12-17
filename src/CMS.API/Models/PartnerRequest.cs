using System.ComponentModel.DataAnnotations;

namespace CMS.API.Models;

/// <summary>
/// Write DTO for dbo.Partner. Pkid is IDENTITY: ignored on create, identifies the row on update.
/// </summary>
public class PartnerRequest
{
    /// <summary>Optional: ignored on create; on update a missing pkid is 0, which matches no row.</summary>
    public short? Pkid { get; set; }

    [Required]
    [StringLength(50)]
    public string Name { get; set; } = string.Empty;

    [Required]
    [StringLength(10)]
    public string AppKey { get; set; } = string.Empty;

    [Required]
    [StringLength(200)]
    public string NameOnPartnerMenu { get; set; } = string.Empty;

    [Required]
    [StringLength(50)]
    public string NameOnCourseDetailPage { get; set; } = string.Empty;

    /// <summary>Nullable so that leaving it out is reported as missing, not saved as 0.</summary>
    [Required]
    public int? DisplayOrder { get; set; }

    [StringLength(50)]
    public string? ImageFilename { get; set; }
}
