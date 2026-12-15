namespace CMS.API.Models;

/// <summary>Response model for dbo.AppRole.</summary>
public class AppRole
{
    public int Pkid { get; set; }
    public string RoleId { get; set; } = string.Empty;
    public string RoleName { get; set; } = string.Empty;
    public int PermissionLevel { get; set; }
    public string? Description { get; set; }

    /// <summary>Number of users assigned to this role (dbo.AppUserRole).</summary>
    public int UserCount { get; set; }
}
