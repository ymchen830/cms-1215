using CMS.API.Infrastructure;
using CMS.API.Models;
using CMS.API.Repositories;
using Microsoft.AspNetCore.Mvc;

namespace CMS.API.Controllers;

/// <summary>The sidebar menu. Open to every signed-in user: each one gets only what their own roles may see.</summary>
[ApiController]
[Route("api/menus")]
[Produces("application/json")]
public class MenusController(
    IMenuGroupRepository groups,
    IMenuItemRepository items,
    IAppRoleMenuItemRepository authorizations) : ControllerBase
{
    /// <summary>The signed-in user's own sidebar: groups with their items, in display order.</summary>
    [HttpGet("mine")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<IEnumerable<MyMenuGroup>>> GetMine()
    {
        var mayBeSeen = await GetVisibilityRuleAsync();
        var visibleItems = (await items.GetAllAsync())
            .Where(i => i.IsActive && mayBeSeen(i))
            .OrderBy(i => i.SortOrder).ThenBy(i => i.Pkid)
            .ToLookup(i => i.MenuGroupPkid);

        return Ok((await groups.GetAllAsync())
            .Where(g => g.IsActive && visibleItems.Contains(g.Pkid))
            .OrderBy(g => g.SortOrder).ThenBy(g => g.Pkid)
            .Select(g => ToMyMenuGroup(g, visibleItems[g.Pkid])));
    }

    /// <summary>
    /// Admin sees every item; anyone else the items granted to at least one of their roles.
    /// Roles come from the JWT, like the [Authorize] checks and the client's adminGuard.
    /// This only decides what is shown: access to the pages and the API is checked separately.
    /// </summary>
    private async Task<Func<MenuItem, bool>> GetVisibilityRuleAsync()
    {
        if (User.IsInRole(AuthRoles.Admin))
        {
            return _ => true;
        }

        // RoleIds are case-insensitive keys in SQL Server, so AppUserRole and AppRoleMenuItem may differ in case.
        var roleIds = User.FindAll("role").Select(c => c.Value).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var granted = (await authorizations.GetAllAsync())
            .Where(a => roleIds.Contains(a.RoleId))
            .Select(a => a.MenuItemPkid)
            .ToHashSet();
        return item => granted.Contains(item.Pkid);
    }

    private static MyMenuGroup ToMyMenuGroup(MenuGroup group, IEnumerable<MenuItem> items) => new()
    {
        Pkid = group.Pkid,
        LabelEn = group.LabelEn,
        LabelZh = group.LabelZh,
        Icon = group.Icon,
        Items = items.Select(i => new MyMenuItem
        {
            Pkid = i.Pkid,
            LabelEn = i.LabelEn,
            LabelZh = i.LabelZh,
            Icon = i.Icon,
            Route = i.Route,
        }).ToList(),
    };
}
