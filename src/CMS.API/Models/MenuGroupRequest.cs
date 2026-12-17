using System.ComponentModel.DataAnnotations;
using CMS.API.Infrastructure;

namespace CMS.API.Models;

/// <summary>
/// Write DTO for dbo.MenuGroup. Pkid is IDENTITY: ignored on create, identifies the row on update.
/// SortOrder is not here: a new group goes last, and an update keeps its place.
/// </summary>
public class MenuGroupRequest
{
    /// <summary>Optional: ignored on create; on update a missing pkid is 0, which matches no row.</summary>
    public int? Pkid { get; set; }

    [Required]
    [StringLength(100)]
    public string LabelEn { get; set; } = string.Empty;

    [Required]
    [StringLength(100)]
    public string LabelZh { get; set; } = string.Empty;

    /// <summary>PrimeIcons class, e.g. "pi pi-home".</summary>
    [Required]
    [StringLength(50)]
    [RegularExpression(IconClass.Pattern)]
    public string Icon { get; set; } = string.Empty;

    /// <summary>Nullable so that leaving it out is a 400 instead of silently hiding the group.</summary>
    [Required]
    public bool? IsActive { get; set; }
}
