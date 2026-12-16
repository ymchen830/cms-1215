using System.ComponentModel.DataAnnotations;

namespace CMS.API.Models;

/// <summary>Write DTO for dbo.AppRoleMenuItem: replaces everything the role may see.</summary>
public class MenuAuthorizationRequest
{
    [Required]
    [StringLength(200)]
    public string RoleId { get; set; } = string.Empty;

    /// <summary>Menu items, not groups; repeated ones count once. Nullable so that leaving it out is an error, not "none".</summary>
    [Required]
    public List<int>? MenuItemPkids { get; set; }
}
