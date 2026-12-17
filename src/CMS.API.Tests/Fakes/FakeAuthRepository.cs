using CMS.API.Infrastructure;
using CMS.API.Models;
using CMS.API.Repositories;

namespace CMS.API.Tests.Fakes;

/// <summary>In-memory dbo.AppUser / dbo.AppUserRole for login and profile tests.</summary>
public class FakeAuthRepository : IAuthRepository
{
    public const string AlicePassword = "Alice-Pa55!";
    public const string BobPassword = "Bob-Pa55!";
    public const string CarolPassword = "Carol-Pa55!";

    public static readonly string AliceHash = DefaultPasswordProvider.Sha256Hex(AlicePassword);

    public List<LoginCredential> Users { get; } =
    [
        new() { UserId = "alice@example.com", UserName = "Alice Chen", IsActive = true, PasswordHash = AliceHash },
        // stored in lower-case hex: the comparison must not depend on hex casing
        new() { UserId = "bob@example.com", UserName = "Bob Lin", IsActive = true, PasswordHash = DefaultPasswordProvider.Sha256Hex(BobPassword).ToLowerInvariant() },
        new() { UserId = "carol@example.com", UserName = "Carol Wang", IsActive = false, PasswordHash = DefaultPasswordProvider.Sha256Hex(CarolPassword) },
    ];

    public Dictionary<string, List<string>> Roles { get; } = new(StringComparer.OrdinalIgnoreCase)
    {
        ["alice@example.com"] = ["Admin", "User"],
        ["carol@example.com"] = ["User"],
    };

    // Mimics SQL Server's default case-insensitive collation, so the controller's exact-match check is exercised.
    public Task<LoginCredential?> GetCredentialAsync(string userId) =>
        Task.FromResult(Users.FirstOrDefault(u => string.Equals(u.UserId, userId.TrimEnd(), StringComparison.OrdinalIgnoreCase)));

    public Task<IReadOnlyList<string>> GetRoleIdsAsync(string userId) =>
        Task.FromResult<IReadOnlyList<string>>(Roles.GetValueOrDefault(userId) ?? []);

    /// <summary>PasswordUpdatedTime per UserId, set by <see cref="UpdatePasswordAsync"/> (GETDATE() in SQL).</summary>
    public Dictionary<string, DateTime> PasswordUpdatedTimes { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Every UpdatePasswordAsync call's auditUserName (null = the request's user), in call order.</summary>
    public List<string?> PasswordAuditUserNames { get; } = [];

    public Task<bool> UpdatePasswordAsync(string userId, string passwordHash, string? auditUserName = null)
    {
        PasswordAuditUserNames.Add(auditUserName);
        var user = Users.FirstOrDefault(u => string.Equals(u.UserId, userId, StringComparison.OrdinalIgnoreCase));
        if (user is not null)
        {
            user.PasswordHash = passwordHash;
            PasswordUpdatedTimes[user.UserId] = DateTime.Now;
        }

        return Task.FromResult(user is not null);
    }

    public Task<bool> UpdateUserNameAsync(string userId, string userName)
    {
        var user = Users.FirstOrDefault(u => string.Equals(u.UserId, userId, StringComparison.OrdinalIgnoreCase));
        if (user is not null)
        {
            user.UserName = userName;
        }

        return Task.FromResult(user is not null);
    }
}
