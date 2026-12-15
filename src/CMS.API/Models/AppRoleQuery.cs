namespace CMS.API.Models;

/// <summary>Search DTO for dbo.AppRole.</summary>
public class AppRoleQuery
{
    /// <summary>Matches RoleId, RoleName or Description (contains).</summary>
    public string? Keyword { get; set; }

    public int? PermissionLevelMin { get; set; }

    public int? PermissionLevelMax { get; set; }
}
