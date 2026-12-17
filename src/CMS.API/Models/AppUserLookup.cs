namespace CMS.API.Models;

/// <summary>Slim AppUser used for dropdowns (GET /api/lookups/appUsers).</summary>
public class AppUserLookup
{
    public string UserId { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
}
