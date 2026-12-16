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

    public Task<(MenuItemWriteResult Result, MenuItem? Item)> CreateAsync(MenuItemRequest request)
    {
        store.RunBeforeWrite();
        var refused = Refused(null, request);
        if (refused is not null) return Task.FromResult<(MenuItemWriteResult, MenuItem?)>((refused.Value, null));

        var row = new MenuItem { Pkid = store.Items.Select(i => i.Pkid).DefaultIfEmpty().Max() + 1 };
        Apply(row, request);
        store.Items.Add(row);
        return Task.FromResult<(MenuItemWriteResult, MenuItem?)>((MenuItemWriteResult.Done, Read(row)));
    }

    public Task<MenuItemWriteResult> UpdateAsync(MenuItemRequest request)
    {
        store.RunBeforeWrite();
        var row = store.Items.FirstOrDefault(i => i.Pkid == request.Pkid);
        if (row is null) return Task.FromResult(MenuItemWriteResult.NotFound);
        if (Refused(row, request) is { } refused) return Task.FromResult(refused);

        Apply(row, request);
        return Task.FromResult(MenuItemWriteResult.Done);
    }

    public Task<MenuItemWriteResult> DeleteAsync(int pkid)
    {
        store.RunBeforeWrite();
        var row = store.Items.FirstOrDefault(i => i.Pkid == pkid);
        if (row is null) return Task.FromResult(MenuItemWriteResult.NotFound);
        if (Read(row).IsProtected) return Task.FromResult(MenuItemWriteResult.Protected);

        store.Items.Remove(row);
        store.Grants.RemoveAll(a => a.MenuItemPkid == pkid); // ON DELETE CASCADE
        return Task.FromResult(MenuItemWriteResult.Done);
    }

    /// <summary>What the repository checks while writing; null when the item may be saved.</summary>
    private MenuItemWriteResult? Refused(MenuItem? row, MenuItemRequest request)
    {
        var group = store.Groups.FirstOrDefault(g => g.Pkid == request.MenuGroupPkid);
        if (group is null) return MenuItemWriteResult.GroupNotFound;
        if (store.Items.Any(i => i != row && i.Route.Equals(request.Route, StringComparison.OrdinalIgnoreCase)))
        {
            return MenuItemWriteResult.RouteInUse; // UQ_MenuItem_Route
        }

        return MenuEditorProtection.Allows(row is null ? null : Read(row), request, group.IsActive) ? null : MenuItemWriteResult.Protected;
    }

    private void Apply(MenuItem row, MenuItemRequest request)
    {
        if (row.MenuGroupPkid != request.MenuGroupPkid)
        {
            row.MenuGroupPkid = request.MenuGroupPkid!.Value;
            row.SortOrder = store.Items.Where(i => i != row && i.MenuGroupPkid == row.MenuGroupPkid).Select(i => i.SortOrder).DefaultIfEmpty().Max() + 1;
        }

        row.LabelEn = request.LabelEn.Trim();
        row.LabelZh = request.LabelZh.Trim();
        row.Route = request.Route;
        row.Icon = request.Icon;
        row.IsActive = request.IsActive!.Value;
    }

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
        IsProtected = MenuRoutes.IsMenuEditor(row.Route),
    };
}
