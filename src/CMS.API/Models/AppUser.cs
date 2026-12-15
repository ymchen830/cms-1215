namespace CMS.API.Models;

/// <summary>Response model for dbo.AppUser. The password hash is never exposed.</summary>
public class AppUser
{
    public int Pkid { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    /// <summary>Null until the password is changed for the first time (new users have the default password).</summary>
    public DateTime? PasswordUpdatedTime { get; set; }

    /// <summary>Number of roles assigned to this user (dbo.AppUserRole).</summary>
    public int RoleCount { get; set; }

    /// <summary>Roles assigned to this user (dbo.AppUserRole → dbo.AppRole).</summary>
    public List<AppRoleLookup> Roles { get; set; } = [];
}
