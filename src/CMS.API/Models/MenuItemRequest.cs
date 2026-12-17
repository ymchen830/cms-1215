using System.ComponentModel.DataAnnotations;
using CMS.API.Infrastructure;

namespace CMS.API.Models;

/// <summary>
/// Write DTO for dbo.MenuItem. Pkid is IDENTITY: ignored on create, identifies the row on update.
/// SortOrder is not here: a new item, or one moved to another group, goes last in that group.
/// </summary>
public class MenuItemRequest
{
    /// <summary>Optional: ignored on create; on update a missing pkid is 0, which matches no row.</summary>
    public int? Pkid { get; set; }

    /// <summary>Nullable so that leaving it out is reported as missing, not as an unknown group 0.</summary>
    [Required]
    public int? MenuGroupPkid { get; set; }

    [Required]
    [StringLength(100)]
    public string LabelEn { get; set; } = string.Empty;

    [Required]
    [StringLength(100)]
    public string LabelZh { get; set; } = string.Empty;

    /// <summary>Path of a page in the client, e.g. "/courses". Never another site; whether the page exists is not checked.</summary>
    [Required]
    [StringLength(200)]
    [RegularExpression("(/[A-Za-z0-9_-]+)+")] // the attribute always matches the whole value
    public string Route { get; set; } = string.Empty;

    /// <summary>PrimeIcons class, e.g. "pi pi-home".</summary>
    [Required]
    [StringLength(50)]
    [RegularExpression(IconClass.Pattern)]
    public string Icon { get; set; } = string.Empty;

    /// <summary>Nullable so that leaving it out is a 400 instead of silently hiding the item.</summary>
    [Required]
    public bool? IsActive { get; set; }
}
