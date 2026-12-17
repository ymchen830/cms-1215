namespace CMS.API.Models;

/// <summary>
/// Body of POST /api/auth/change-default-password (anonymous). The user proves who they are with the
/// default password they just signed in with; passwords are plain text over HTTPS and hashed by the API.
/// </summary>
public class ChangeDefaultPasswordRequest
{
    public string? UserId { get; set; }
    public string? CurrentPassword { get; set; }
    public string? NewPassword { get; set; }
    public string? ConfirmNewPassword { get; set; }
}
