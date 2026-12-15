using System.ComponentModel.DataAnnotations;

namespace CMS.API.Models;

/// <summary>Write DTO for dbo.AppUser. UserId is the primary key and identifies the row on update.</summary>
public class AppUserRequest
{
    [Required]
    [StringLength(200)]
    public string UserId { get; set; } = string.Empty;

    [Required]
    [StringLength(200)]
    public string UserName { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    /// <summary>Plain-text password. Required on create; on update, null/empty keeps the current password.</summary>
    [StringLength(100, MinimumLength = 8)]
    public string? Password { get; set; }

    /// <summary>Roles assigned to the user (dbo.AppUserRole). Replaces the existing assignment on update.</summary>
    public List<string> RoleIds { get; set; } = [];
}
