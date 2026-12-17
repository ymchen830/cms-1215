using CMS.API.Models;

namespace CMS.API.Repositories;

public interface IAppUserRepository
{
    Task<IEnumerable<AppUser>> GetAllAsync();
    Task<IEnumerable<AppUser>> QueryAsync(AppUserQuery query);
    Task<AppUser?> GetByIdAsync(string userId);

    /// <summary>Every user, active or not, as {UserId, UserName} ordered by UserId (for dropdowns).</summary>
    Task<IEnumerable<AppUserLookup>> GetLookupAsync();
    Task<AppUser> CreateAsync(AppUserRequest request, string passwordHash);

    /// <summary>
    /// Updates the user and replaces its role assignment; never touches PasswordHash.
    /// Returns false when no row with the given UserId exists.
    /// </summary>
    Task<bool> UpdateAsync(AppUserRequest request);

    /// <summary>
    /// Replaces PasswordHash and stamps PasswordUpdatedTime. Returns false when the user does not exist.
    /// </summary>
    Task<bool> ResetPasswordAsync(string userId, string passwordHash);

    /// <summary>
    /// Deletes the user and its role assignment. InUse, with nothing changed: other rows still refer to the user,
    /// such as its agent token usage, which is kept as cost history.
    /// </summary>
    Task<AppUserDeleteResult> DeleteAsync(string userId);
}
