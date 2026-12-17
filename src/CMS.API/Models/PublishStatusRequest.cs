using System.ComponentModel.DataAnnotations;

namespace CMS.API.Models;

/// <summary>
/// Write DTO for dbo.PublishStatus. Pkid is a user-assigned tinyint (not IDENTITY):
/// it is supplied on create and identifies the row on update.
/// </summary>
public class PublishStatusRequest
{
    [Required]
    [Range(0, 255)]
    public byte? Pkid { get; set; }

    [Required]
    [StringLength(50)]
    public string Description { get; set; } = string.Empty;

    /// <summary>Nullable so that leaving it out is reported as missing, not saved as false.</summary>
    [Required]
    public bool? IsDraft { get; set; }

    [Required]
    public bool? IsPublished { get; set; }

    [Required]
    public bool? IsDiscontinued { get; set; }
}
