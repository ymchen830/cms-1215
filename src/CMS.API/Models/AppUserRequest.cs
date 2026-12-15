using System.ComponentModel.DataAnnotations;

namespace CMS.API.Models;

/// <summary>
/// Write DTO for dbo.AppUser. UserId is the primary key and identifies the row on update.
/// There is deliberately no password field: PasswordHash is set by the backend only.
/// </summary>
public class AppUserRequest
{
    [Required]
    [StringLength(200)]
    public string UserId { get; set; } = string.Empty;

    [Required]
    [StringLength(200)]
    public string UserName { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    /// <summary>Roles assigned to the user (dbo.AppUserRole). Replaces the existing assignment on update.</summary>
    public List<string> RoleIds { get; set; } = [];
}
