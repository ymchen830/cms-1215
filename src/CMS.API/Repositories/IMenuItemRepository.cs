using CMS.API.Models;

namespace CMS.API.Repositories;

public interface IMenuItemRepository
{
    /// <summary>All items, inactive ones included, in no particular order.</summary>
    Task<IEnumerable<MenuItem>> GetAllAsync();

    Task<MenuItem?> GetByIdAsync(int pkid);
}
