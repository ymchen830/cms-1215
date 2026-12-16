namespace CMS.API.Infrastructure;

/// <summary>RoleIds (dbo.AppRole) used in [Authorize(Roles = ...)]. Matched exactly against the JWT "role" claims.</summary>
public static class AuthRoles
{
    /// <summary>System administrators: AppRole / AppUser / PublishStatus / menu maintenance.</summary>
    public const string Admin = "Admin";
}
