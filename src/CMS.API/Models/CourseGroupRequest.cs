using System.ComponentModel.DataAnnotations;

namespace CMS.API.Models;

/// <summary>
/// Write DTO for dbo.CourseGroup. Pkid is IDENTITY: ignored on create, identifies the row on update.
/// </summary>
public class CourseGroupRequest
{
    /// <summary>Optional: ignored on create; on update a missing pkid is 0, which matches no row.</summary>
    public short? Pkid { get; set; }

    [Required]
    [StringLength(100)]
    public string Description { get; set; } = string.Empty;
}
