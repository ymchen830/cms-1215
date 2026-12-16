using CMS.API.Infrastructure;
using CMS.API.Models;
using CMS.API.Repositories;

namespace CMS.API.Tests.Fakes;

/// <summary>In-memory stand-in for the Dapper repository.</summary>
public class FakeMenuGroupRepository(FakeMenuStore store) : IMenuGroupRepository
{
    public Task<IEnumerable<MenuGroup>> GetAllAsync() =>
        Task.FromResult<IEnumerable<MenuGroup>>(store.Groups.Select(Read).ToList());

    public Task<MenuGroup?> GetByIdAsync(int pkid) =>
        Task.FromResult(store.Groups.Where(g => g.Pkid == pkid).Select(Read).FirstOrDefault());

    public Task<MenuGroup> CreateAsync(MenuGroupRequest request)
    {
        var row = new MenuGroup
        {
            Pkid = store.Groups.Max(g => g.Pkid) + 1,
            LabelEn = request.LabelEn.Trim(),
            LabelZh = request.LabelZh.Trim(),
            Icon = request.Icon,
            SortOrder = store.Groups.Max(g => g.SortOrder) + 1,
            IsActive = request.IsActive!.Value,
        };
        store.Groups.Add(row);
        return Task.FromResult(Read(row));
    }

    public Task<MenuWriteResult> UpdateAsync(MenuGroupRequest request)
    {
        store.RunBeforeWrite();
        var row = store.Groups.FirstOrDefault(g => g.Pkid == request.Pkid);
        if (row is null) return Task.FromResult(MenuWriteResult.NotFound);
        if (Read(row).IsProtected && request.IsActive == false) return Task.FromResult(MenuWriteResult.Conflict);

        row.LabelEn = request.LabelEn.Trim();
        row.LabelZh = request.LabelZh.Trim();
        row.Icon = request.Icon;
        row.IsActive = request.IsActive!.Value;
        return Task.FromResult(MenuWriteResult.Done);
    }

    public Task<bool> ReorderAsync(IReadOnlyList<int> pkids)
    {
        store.RunBeforeWrite();
        if (!store.Groups.Select(g => g.Pkid).Order().SequenceEqual(pkids.Order())) return Task.FromResult(false);

        store.Groups.ForEach(g => g.SortOrder = pkids.ToList().IndexOf(g.Pkid) + 1);
        return Task.FromResult(true);
    }

    public Task<MenuWriteResult> DeleteAsync(int pkid)
    {
        store.RunBeforeWrite();
        if (store.Items.Any(i => i.MenuGroupPkid == pkid)) return Task.FromResult(MenuWriteResult.Conflict); // FK_MenuItem_MenuGroup
        return Task.FromResult(store.Groups.RemoveAll(g => g.Pkid == pkid) > 0 ? MenuWriteResult.Done : MenuWriteResult.NotFound);
    }

    /// <summary>A copy of the row with its calculated columns, like the repository's SELECT.</summary>
    private MenuGroup Read(MenuGroup row)
    {
        var items = store.Items.Where(i => i.MenuGroupPkid == row.Pkid).ToList();
        return new MenuGroup
        {
            Pkid = row.Pkid,
            LabelEn = row.LabelEn,
            LabelZh = row.LabelZh,
            Icon = row.Icon,
            SortOrder = row.SortOrder,
            IsActive = row.IsActive,
            ItemCount = items.Count,
            IsProtected = items.Any(i => MenuRoutes.IsMenuEditor(i.Route)),
        };
    }
}
