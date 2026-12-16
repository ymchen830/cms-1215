namespace CMS.API.Models;

/// <summary>
/// The dbo.AppUser columns needed to check a login. Server-side only: it holds PasswordHash,
/// so it must never be returned from a controller.
/// </summary>
public class LoginCredential
{
    public string UserId { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public string PasswordHash { get; set; } = string.Empty;
}
