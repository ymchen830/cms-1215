using CMS.API.Models;

namespace CMS.API.Repositories;

public interface IMenuItemRepository
{
    /// <summary>All items, inactive ones included, in no particular order.</summary>
    Task<IEnumerable<MenuItem>> GetAllAsync();

    Task<MenuItem?> GetByIdAsync(int pkid);

    /// <summary>Adds the item last in its group. Item is null unless the result is Done.</summary>
    Task<(MenuItemWriteResult Result, MenuItem? Item)> CreateAsync(MenuItemRequest request);

    /// <summary>The item keeps its place, or goes last when it moves to another group.</summary>
    Task<MenuItemWriteResult> UpdateAsync(MenuItemRequest request);

    /// <summary>Also deletes the roles' authorizations for the item. Protected: it is the Menu Editor item.</summary>
    Task<MenuItemWriteResult> DeleteAsync(int pkid);
}
