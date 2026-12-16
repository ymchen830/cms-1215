namespace CMS.API.Models;

/// <summary>Body of POST /api/auth/login.</summary>
public class LoginRequest
{
    public string UserId { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}
