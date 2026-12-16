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
    /// NotFound when there is no such role, Conflict when one of the items no longer exists; then nothing changes.
    /// </summary>
    Task<MenuWriteResult> ReplaceAsync(string roleId, IReadOnlyCollection<int> menuItemPkids);
}
