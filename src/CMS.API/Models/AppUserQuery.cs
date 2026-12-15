namespace CMS.API.Models;

/// <summary>Search DTO for dbo.AppUser.</summary>
public class AppUserQuery
{
    /// <summary>Matches UserId or UserName (contains).</summary>
    public string? Keyword { get; set; }

    public bool? IsActive { get; set; }

    /// <summary>Only users assigned to this role.</summary>
    public string? RoleId { get; set; }
}
