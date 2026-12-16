using CMS.API.Models;

namespace CMS.API.Tests.Fakes;

/// <summary>
/// The three menu tables, shared by the menu fakes so that a change made through one is seen by the others.
/// Rows are deliberately not in display order. Counts and IsProtected are worked out by the fakes on reading.
/// </summary>
public class FakeMenuStore
{
    /// <summary>Runs once, just before the next item create, or any update, delete or replacement: another user's change after the controller's check.</summary>
    public Action? BeforeWrite { get; set; }

    public void RunBeforeWrite()
    {
        var action = BeforeWrite;
        BeforeWrite = null;
        action?.Invoke();
    }

    public List<MenuGroup> Groups { get; } =
    [
        new() { Pkid = 4, LabelEn = "Archive", LabelZh = "封存", Icon = "pi pi-box", SortOrder = 4, IsActive = false },
        new() { Pkid = 2, LabelEn = "Admin", LabelZh = "系統管理", Icon = "pi pi-shield", SortOrder = 3, IsActive = true },
        new() { Pkid = 3, LabelEn = "Course", LabelZh = "課程管理", Icon = "pi pi-book", SortOrder = 2, IsActive = true },
        new() { Pkid = 1, LabelEn = "Home", LabelZh = "首頁", Icon = "pi pi-home", SortOrder = 1, IsActive = true },
    ];

    public List<MenuItem> Items { get; } =
    [
        // Active, but its group (Archive) is not.
        new() { Pkid = 8, MenuGroupPkid = 4, LabelEn = "Seminar", LabelZh = "講座", Route = "/seminars", Icon = "pi pi-users", SortOrder = 1, IsActive = true },
        // CourseGroup and Partner share a SortOrder, so pkid decides.
        new() { Pkid = 6, MenuGroupPkid = 3, LabelEn = "CourseGroup", LabelZh = "課程群組", Route = "/course-groups", Icon = "pi pi-sitemap", SortOrder = 2, IsActive = true },
        new() { Pkid = 5, MenuGroupPkid = 3, LabelEn = "Partner", LabelZh = "合作廠商", Route = "/partners", Icon = "pi pi-building", SortOrder = 2, IsActive = true },
        new() { Pkid = 7, MenuGroupPkid = 3, LabelEn = "Course", LabelZh = "課程", Route = "/courses", Icon = "pi pi-graduation-cap", SortOrder = 1, IsActive = true },
        new() { Pkid = 9, MenuGroupPkid = 2, LabelEn = "Menu Editor", LabelZh = "選單編輯", Route = "/menu-editor", Icon = "pi pi-list", SortOrder = 4, IsActive = true },
        new() { Pkid = 4, MenuGroupPkid = 2, LabelEn = "PublishStatus", LabelZh = "發布狀態", Route = "/publish-statuses", Icon = "pi pi-flag", SortOrder = 3, IsActive = false },
        new() { Pkid = 3, MenuGroupPkid = 2, LabelEn = "AppUser", LabelZh = "使用者", Route = "/app-users", Icon = "pi pi-user", SortOrder = 2, IsActive = true },
        new() { Pkid = 2, MenuGroupPkid = 2, LabelEn = "AppRole", LabelZh = "角色", Route = "/app-roles", Icon = "pi pi-id-card", SortOrder = 1, IsActive = true },
        new() { Pkid = 1, MenuGroupPkid = 1, LabelEn = "FeaturedPromoItem", LabelZh = "上稿作業", Route = "/featured-promo-items", Icon = "pi pi-megaphone", SortOrder = 1, IsActive = true },
    ];

    /// <summary>Admin has no rows, as in the database.</summary>
    public List<AppRoleMenuItem> Grants { get; } =
    [
        new() { RoleId = "User", MenuItemPkid = 1 },   // FeaturedPromoItem
        new() { RoleId = "User", MenuItemPkid = 5 },   // Partner
        new() { RoleId = "User", MenuItemPkid = 4 },   // PublishStatus: inactive item
        new() { RoleId = "User", MenuItemPkid = 8 },   // Seminar: inactive group
        new() { RoleId = "Editor", MenuItemPkid = 5 }, // Partner, also granted to User
        new() { RoleId = "Editor", MenuItemPkid = 7 }, // Course
    ];
}
