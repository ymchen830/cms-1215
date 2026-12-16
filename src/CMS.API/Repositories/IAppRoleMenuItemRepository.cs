using CMS.API.Models;

namespace CMS.API.Repositories;

public interface IAppRoleMenuItemRepository
{
    /// <summary>Every role / menu item pair. Admin has none: it sees every active item.</summary>
    Task<IEnumerable<AppRoleMenuItem>> GetAllAsync();
}
