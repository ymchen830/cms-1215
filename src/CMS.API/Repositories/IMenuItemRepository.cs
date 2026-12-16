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

    /// <summary>Puts the items of one group in this order. False, with nothing changed: the list is not exactly the group's current items.</summary>
    Task<bool> ReorderAsync(int menuGroupPkid, IReadOnlyList<int> pkids);
}
