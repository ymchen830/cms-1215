using System.ComponentModel.DataAnnotations;

namespace CMS.API.Models;

/// <summary>Write DTO for dbo.AppRole. RoleId is the primary key and identifies the row on update.</summary>
public class AppRoleRequest
{
    [Required]
    [StringLength(200)]
    public string RoleId { get; set; } = string.Empty;

    [Required]
    [StringLength(200)]
    public string RoleName { get; set; } = string.Empty;

    public int PermissionLevel { get; set; } = 100;

    [StringLength(400)]
    public string? Description { get; set; }
}
