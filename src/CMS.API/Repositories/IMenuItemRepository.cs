using CMS.API.Models;

namespace CMS.API.Repositories;

public interface IMenuItemRepository
{
    /// <summary>All items, inactive ones included, in no particular order.</summary>
    Task<IEnumerable<MenuItem>> GetAllAsync();

    Task<MenuItem?> GetByIdAsync(int pkid);

    /// <summary>Puts the items of one group in this order. False, with nothing changed: the list is not exactly the group's current items.</summary>
    Task<bool> ReorderAsync(int menuGroupPkid, IReadOnlyList<int> pkids);
}
