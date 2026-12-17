using System.ComponentModel.DataAnnotations;

namespace CMS.API.Models;

/// <summary>
/// Write DTO for dbo.Course. Pkid is IDENTITY: ignored on create, identifies the row on update.
/// </summary>
public class CourseRequest
{
    /// <summary>Optional: ignored on create; on update a missing pkid is 0, which matches no row.</summary>
    public int? Pkid { get; set; }

    [Required]
    [StringLength(200)]
    public string Title { get; set; } = string.Empty;

    [StringLength(300)]
    public string? OfficialTitle { get; set; }

    [Required]
    [StringLength(50)]
    public string CourseId { get; set; } = string.Empty;

    [Required]
    [StringLength(50)]
    public string ProdCourseId { get; set; } = string.Empty;

    [Required]
    [StringLength(100)]
    public string FriendlyUrl { get; set; } = string.Empty;

    /// <summary>Nullable so that leaving it out is reported as missing, not saved as 0.</summary>
    [Required]
    public int? DisplayOrder { get; set; }

    [Required]
    public short? PartnerPkid { get; set; }

    /// <summary>Optional: null means the course belongs to no group.</summary>
    public short? CourseGroupPkid { get; set; }

    [Required]
    public byte? PublishStatusPkid { get; set; }

    [Required]
    public DateOnly? ScheduleOn { get; set; }

    [Required]
    public DateOnly? ScheduleOff { get; set; }

    [Range(0, short.MaxValue)]
    public short Hour { get; set; }

    [Range(0, 999999999)]
    public decimal ListPrice { get; set; }

    [Range(0.0, 99999999.9)]
    public decimal LearningCredit { get; set; }

    [StringLength(500)]
    public string? Material { get; set; }

    [StringLength(4000)]
    public string? Objective { get; set; }

    [StringLength(500)]
    public string? Target { get; set; }

    [StringLength(4000)]
    public string? Prerequisites { get; set; }

    public string? Outline { get; set; }

    public string? TowardCertOrExam { get; set; }

    [StringLength(4000)]
    public string? Note { get; set; }

    [StringLength(4000)]
    public string? OtherInfo { get; set; }

    /// <summary>Nullable so that leaving it out is reported as missing, not saved as false.</summary>
    [Required]
    public bool? CanRepeat { get; set; }
}
