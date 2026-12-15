using CMS.API.Models;

namespace CMS.API.Repositories;

public interface IAppUserRepository
{
    Task<IEnumerable<AppUser>> GetAllAsync();
    Task<IEnumerable<AppUser>> QueryAsync(AppUserQuery query);
    Task<AppUser?> GetByIdAsync(string userId);
    Task<AppUser> CreateAsync(AppUserRequest request, string passwordHash);

    /// <summary>
    /// Updates the user and replaces its role assignment. A null <paramref name="passwordHash"/> keeps the
    /// current password. Returns false when no row with the given UserId exists.
    /// </summary>
    Task<bool> UpdateAsync(AppUserRequest request, string? passwordHash);

    /// <summary>Deletes the user and its role assignment. Returns false when the user does not exist.</summary>
    Task<bool> DeleteAsync(string userId);
}
