namespace CMS.API.Models;

/// <summary>
/// Body of PUT /api/auth/profile. Only UserName can be changed: the UserId always comes from the JWT,
/// and any other property in the body (userId, roleIds, ...) is ignored.
/// </summary>
public class UpdateProfileRequest
{
    public string? UserName { get; set; }
}
