using CMS.API.Models;
using CMS.API.Repositories;

namespace CMS.API.Tests.Fakes;

/// <summary>In-memory stand-in for the Dapper repository.</summary>
public class FakeAppRoleMenuItemRepository(FakeMenuStore store) : IAppRoleMenuItemRepository
{
    public Task<IEnumerable<AppRoleMenuItem>> GetAllAsync() =>
        Task.FromResult<IEnumerable<AppRoleMenuItem>>(store.Grants.ToList());
}
