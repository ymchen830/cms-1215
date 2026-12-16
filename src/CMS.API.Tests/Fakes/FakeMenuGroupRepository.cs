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
            IsProtected = items.Any(i => i.Route == MenuRoutes.MenuEditor),
        };
    }
}
