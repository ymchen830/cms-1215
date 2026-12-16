using CMS.API.Infrastructure;
using CMS.API.Models;
using CMS.API.Repositories;

namespace CMS.API.Tests.Fakes;

/// <summary>In-memory stand-in for the Dapper repository.</summary>
public class FakeMenuItemRepository(FakeMenuStore store) : IMenuItemRepository
{
    public Task<IEnumerable<MenuItem>> GetAllAsync() =>
        Task.FromResult<IEnumerable<MenuItem>>(store.Items.Select(Read).ToList());

    public Task<MenuItem?> GetByIdAsync(int pkid) =>
        Task.FromResult(store.Items.Where(i => i.Pkid == pkid).Select(Read).FirstOrDefault());

    public Task<bool> ReorderAsync(int menuGroupPkid, IReadOnlyList<int> pkids)
    {
        store.RunBeforeWrite();
        var rows = store.Items.Where(i => i.MenuGroupPkid == menuGroupPkid).ToList();
        if (!rows.Select(i => i.Pkid).Order().SequenceEqual(pkids.Order())) return Task.FromResult(false);

        rows.ForEach(i => i.SortOrder = pkids.ToList().IndexOf(i.Pkid) + 1);
        return Task.FromResult(true);
    }

    /// <summary>A copy of the row with its calculated columns, like the repository's SELECT.</summary>
    private MenuItem Read(MenuItem row) => new()
    {
        Pkid = row.Pkid,
        MenuGroupPkid = row.MenuGroupPkid,
        LabelEn = row.LabelEn,
        LabelZh = row.LabelZh,
        Route = row.Route,
        Icon = row.Icon,
        SortOrder = row.SortOrder,
        IsActive = row.IsActive,
        AuthorizedRoleCount = store.Grants.Count(a =>
            a.MenuItemPkid == row.Pkid && !a.RoleId.Equals(AuthRoles.Admin, StringComparison.OrdinalIgnoreCase)),
        IsProtected = row.Route == MenuRoutes.MenuEditor,
    };
}
