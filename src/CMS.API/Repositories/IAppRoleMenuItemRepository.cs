using CMS.API.Models;

namespace CMS.API.Repositories;

public interface IAppRoleMenuItemRepository
{
    /// <summary>Every role / menu item pair. Admin has none: it sees every active item.</summary>
    Task<IEnumerable<AppRoleMenuItem>> GetAllAsync();

    /// <summary>The role's items; null when there is no such role.</summary>
    Task<MenuAuthorization?> GetByRoleIdAsync(string roleId);

    /// <summary>
    /// Replaces the role's items; repeated ones count once. A change is recorded in the history of the AppRole row.
    /// False when there is no such role.
    /// </summary>
    Task<bool> ReplaceAsync(string roleId, IReadOnlyCollection<int> menuItemPkids);
}
