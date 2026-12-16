using CMS.API.Models;

namespace CMS.API.Repositories;

public interface IMenuGroupRepository
{
    /// <summary>All groups, inactive ones included, in no particular order.</summary>
    Task<IEnumerable<MenuGroup>> GetAllAsync();

    Task<MenuGroup?> GetByIdAsync(int pkid);
}
