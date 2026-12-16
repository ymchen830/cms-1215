using CMS.API.Models;
using CMS.API.Repositories;

namespace CMS.API.Tests.Fakes;

/// <summary>In-memory stand-in for the Dapper repository. Admin has no rows, as in the database.</summary>
public class FakeAppRoleMenuItemRepository : IAppRoleMenuItemRepository
{
    private readonly List<AppRoleMenuItem> _pairs =
    [
        new() { RoleId = "User", MenuItemPkid = 1 },   // FeaturedPromoItem
        new() { RoleId = "User", MenuItemPkid = 5 },   // Partner
        new() { RoleId = "User", MenuItemPkid = 4 },   // PublishStatus: inactive item
        new() { RoleId = "User", MenuItemPkid = 8 },   // Seminar: inactive group
        new() { RoleId = "Editor", MenuItemPkid = 5 }, // Partner, also granted to User
        new() { RoleId = "Editor", MenuItemPkid = 7 }, // Course
    ];

    public Task<IEnumerable<AppRoleMenuItem>> GetAllAsync() =>
        Task.FromResult<IEnumerable<AppRoleMenuItem>>(_pairs.ToList());
}
