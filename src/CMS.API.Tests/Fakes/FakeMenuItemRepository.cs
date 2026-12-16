using CMS.API.Models;
using CMS.API.Repositories;

namespace CMS.API.Tests.Fakes;

/// <summary>In-memory stand-in for the Dapper repository. Rows are deliberately not in display order.</summary>
public class FakeMenuItemRepository : IMenuItemRepository
{
    private readonly List<MenuItem> _items =
    [
        // Active, but its group (Archive) is not.
        new() { Pkid = 8, MenuGroupPkid = 4, LabelEn = "Seminar", LabelZh = "講座", Route = "/seminars", Icon = "pi pi-users", SortOrder = 1, IsActive = true },
        // CourseGroup and Partner share a SortOrder, so pkid decides.
        new() { Pkid = 6, MenuGroupPkid = 3, LabelEn = "CourseGroup", LabelZh = "課程群組", Route = "/course-groups", Icon = "pi pi-sitemap", SortOrder = 2, IsActive = true },
        new() { Pkid = 5, MenuGroupPkid = 3, LabelEn = "Partner", LabelZh = "合作廠商", Route = "/partners", Icon = "pi pi-building", SortOrder = 2, IsActive = true },
        new() { Pkid = 7, MenuGroupPkid = 3, LabelEn = "Course", LabelZh = "課程", Route = "/courses", Icon = "pi pi-graduation-cap", SortOrder = 1, IsActive = true },
        new() { Pkid = 4, MenuGroupPkid = 2, LabelEn = "PublishStatus", LabelZh = "發布狀態", Route = "/publish-statuses", Icon = "pi pi-flag", SortOrder = 3, IsActive = false },
        new() { Pkid = 3, MenuGroupPkid = 2, LabelEn = "AppUser", LabelZh = "使用者", Route = "/app-users", Icon = "pi pi-user", SortOrder = 2, IsActive = true },
        new() { Pkid = 2, MenuGroupPkid = 2, LabelEn = "AppRole", LabelZh = "角色", Route = "/app-roles", Icon = "pi pi-id-card", SortOrder = 1, IsActive = true },
        new() { Pkid = 1, MenuGroupPkid = 1, LabelEn = "FeaturedPromoItem", LabelZh = "上稿作業", Route = "/featured-promo-items", Icon = "pi pi-megaphone", SortOrder = 1, IsActive = true },
    ];

    public Task<IEnumerable<MenuItem>> GetAllAsync() => Task.FromResult<IEnumerable<MenuItem>>(_items.ToList());
}
