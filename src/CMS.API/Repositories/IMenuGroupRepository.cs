using CMS.API.Models;

namespace CMS.API.Repositories;

public interface IMenuGroupRepository
{
    /// <summary>All groups, inactive ones included, in no particular order.</summary>
    Task<IEnumerable<MenuGroup>> GetAllAsync();

    Task<MenuGroup?> GetByIdAsync(int pkid);

    /// <summary>Adds the group after all others.</summary>
    Task<MenuGroup> CreateAsync(MenuGroupRequest request);

    /// <summary>Conflict: the request deactivates the group that holds the Menu Editor item.</summary>
    Task<MenuWriteResult> UpdateAsync(MenuGroupRequest request);

    /// <summary>Puts the groups in this order. False, with nothing changed: the list is not exactly the current groups.</summary>
    Task<bool> ReorderAsync(IReadOnlyList<int> pkids);

    /// <summary>Conflict: the group still has items.</summary>
    Task<MenuWriteResult> DeleteAsync(int pkid);
}
