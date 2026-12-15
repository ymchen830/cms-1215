using Microsoft.AspNetCore.Identity;

namespace CMS.API.Infrastructure;

public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string passwordHash, string password);
}

/// <summary>
/// Salted PBKDF2 hashing via ASP.NET Core Identity's PasswordHasher (format: base64, ~84 chars).
/// Swap this implementation if another system that reads dbo.AppUser.PasswordHash expects a different format.
/// </summary>
public class Pbkdf2PasswordHasher : IPasswordHasher
{
    private static readonly object User = new();
    private readonly PasswordHasher<object> _inner = new();

    public string Hash(string password) => _inner.HashPassword(User, password);

    public bool Verify(string passwordHash, string password)
    {
        try
        {
            return _inner.VerifyHashedPassword(User, passwordHash, password) != PasswordVerificationResult.Failed;
        }
        catch (FormatException)
        {
            // Hash written by another system in a different format.
            return false;
        }
    }
}
