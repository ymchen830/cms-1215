namespace CMS.API.Models;

/// <summary>The signed-in user's own profile (GET/PUT /api/auth/profile). Never carries password data.</summary>
public class UserProfile
{
    public string UserId { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public IReadOnlyList<string> RoleIds { get; set; } = [];
}
