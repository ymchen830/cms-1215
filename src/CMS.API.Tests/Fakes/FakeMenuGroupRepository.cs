using CMS.API.Models;
using CMS.API.Repositories;

namespace CMS.API.Tests.Fakes;

/// <summary>In-memory stand-in for the Dapper repository. Rows are deliberately not in display order.</summary>
public class FakeMenuGroupRepository : IMenuGroupRepository
{
    private readonly List<MenuGroup> _groups =
    [
        new() { Pkid = 4, LabelEn = "Archive", LabelZh = "封存", Icon = "pi pi-box", SortOrder = 4, IsActive = false },
        new() { Pkid = 2, LabelEn = "Admin", LabelZh = "系統管理", Icon = "pi pi-shield", SortOrder = 3, IsActive = true },
        new() { Pkid = 3, LabelEn = "Course", LabelZh = "課程管理", Icon = "pi pi-book", SortOrder = 2, IsActive = true },
        new() { Pkid = 1, LabelEn = "Home", LabelZh = "首頁", Icon = "pi pi-home", SortOrder = 1, IsActive = true },
    ];

    public Task<IEnumerable<MenuGroup>> GetAllAsync() => Task.FromResult<IEnumerable<MenuGroup>>(_groups.ToList());
}
