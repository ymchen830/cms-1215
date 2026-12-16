using CMS.API.Models;
using CMS.API.Repositories;

namespace CMS.API.Tests.Fakes;

/// <summary>In-memory stand-in for the Dapper repository. The roles are those of the role fake.</summary>
public class FakeAppRoleMenuItemRepository(FakeMenuStore store, IAppRoleRepository roles) : IAppRoleMenuItemRepository
{
    public Task<IEnumerable<AppRoleMenuItem>> GetAllAsync() =>
        Task.FromResult<IEnumerable<AppRoleMenuItem>>(store.Grants.ToList());

    public async Task<MenuAuthorization?> GetByRoleIdAsync(string roleId)
    {
        var role = await roles.GetByIdAsync(roleId);
        return role is null ? null : new MenuAuthorization
        {
            Pkid = role.Pkid,
            RoleId = role.RoleId,
            MenuItemPkids = store.Grants.Where(a => IsFor(a, role.RoleId)).Select(a => a.MenuItemPkid).Order().ToList(),
        };
    }

    public async Task<MenuWriteResult> ReplaceAsync(string roleId, IReadOnlyCollection<int> menuItemPkids)
    {
        store.RunBeforeWrite();
        var role = await roles.GetByIdAsync(roleId);
        if (role is null)
        {
            return MenuWriteResult.NotFound;
        }

        if (menuItemPkids.Any(pkid => store.Items.All(i => i.Pkid != pkid)))
        {
            return MenuWriteResult.Conflict; // FK_AppRoleMenuItem_MenuItem
        }

        store.Grants.RemoveAll(a => IsFor(a, role.RoleId));
        store.Grants.AddRange(menuItemPkids.Distinct().Select(pkid => new AppRoleMenuItem { RoleId = role.RoleId, MenuItemPkid = pkid }));
        return MenuWriteResult.Done;
    }

    private static bool IsFor(AppRoleMenuItem grant, string roleId) =>
        grant.RoleId.Equals(roleId, StringComparison.OrdinalIgnoreCase);
}
