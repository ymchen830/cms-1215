using CMS.API.Models;

namespace CMS.API.Repositories;

public interface IAppRoleRepository
{
    Task<IEnumerable<AppRole>> GetAllAsync();
    Task<IEnumerable<AppRole>> QueryAsync(AppRoleQuery query);
    Task<AppRole?> GetByIdAsync(string roleId);

    /// <summary>Slim list for dropdowns, ordered by RoleId.</summary>
    Task<IEnumerable<AppRoleLookup>> GetLookupAsync();
    Task<AppRole> CreateAsync(AppRoleRequest request);

    /// <summary>Returns false when no row with the given RoleId exists.</summary>
    Task<bool> UpdateAsync(AppRoleRequest request);

    /// <summary>Returns false when no row with the given RoleId exists.</summary>
    Task<bool> DeleteAsync(string roleId);
}
