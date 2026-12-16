using CMS.API.Models;

namespace CMS.API.Repositories;

public interface IAuthRepository
{
    /// <summary>The credential row for the UserId, or null when the user does not exist.</summary>
    Task<LoginCredential?> GetCredentialAsync(string userId);

    /// <summary>Every RoleId assigned to the user in dbo.AppUserRole.</summary>
    Task<IReadOnlyList<string>> GetRoleIdsAsync(string userId);

    /// <summary>Sets dbo.AppUser.UserName for the user. False when the user does not exist.</summary>
    Task<bool> UpdateUserNameAsync(string userId, string userName);

    /// <summary>Sets PasswordHash and PasswordUpdatedTime = now for the user. False when the user does not exist.</summary>
    Task<bool> UpdatePasswordAsync(string userId, string passwordHash);
}
