namespace CMS.API.Models;

/// <summary>
/// Body of POST /api/auth/change-password. Plain-text passwords over HTTPS; the API hashes them.
/// The UserId always comes from the JWT, never from the body.
/// </summary>
public class ChangePasswordRequest
{
    public string? CurrentPassword { get; set; }
    public string? NewPassword { get; set; }
    public string? ConfirmNewPassword { get; set; }
}
