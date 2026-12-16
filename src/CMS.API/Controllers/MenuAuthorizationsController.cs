using CMS.API.Infrastructure;
using CMS.API.Models;
using CMS.API.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CMS.API.Controllers;

/// <summary>Which menu items each role sees. This only decides what the sidebar shows, not what a role may use.</summary>
[ApiController]
[Route("api/menuAuthorizations")]
[Produces("application/json")]
[Authorize(Roles = AuthRoles.Admin)] // Admin only: 403 for any other signed-in user.
public class MenuAuthorizationsController(IAppRoleMenuItemRepository repository, IMenuItemRepository items) : ControllerBase
{
    /// <summary>The menu items one role sees.</summary>
    [HttpGet("{roleId}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<MenuAuthorization>> GetByRoleId(string roleId)
    {
        // Routing decodes every escaped character except the slash.
        var authorization = await repository.GetByRoleIdAsync(
            roleId.Replace("%2F", "/", StringComparison.OrdinalIgnoreCase));
        return authorization is null ? NotFound() : Ok(authorization);
    }

    /// <summary>Replace the menu items one role sees (RoleId taken from the body). Rejected for Admin, which sees them all.</summary>
    [HttpPut]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<MenuAuthorization>> Update([FromBody] MenuAuthorizationRequest request)
    {
        // Decide on the stored role, not on the RoleId sent: SQL Server also matches it in another case.
        var current = await repository.GetByRoleIdAsync(request.RoleId);
        if (current is null)
        {
            return NotFound();
        }

        if (current.SeesAllItems)
        {
            return Conflict(new { message = $"AppRole '{current.RoleId}' sees every menu item; its authorization cannot be changed." });
        }

        var known = (await items.GetAllAsync()).Select(i => i.Pkid).ToHashSet();
        var unknown = request.MenuItemPkids!.Where(pkid => !known.Contains(pkid)).Distinct().ToList();
        if (unknown.Count > 0)
        {
            ModelState.AddModelError(nameof(request.MenuItemPkids), $"Unknown menu item(s): {string.Join(", ", unknown)}");
            return ValidationProblem(ModelState);
        }

        if (!await repository.ReplaceAsync(current.RoleId, request.MenuItemPkids!))
        {
            return NotFound();
        }

        return Ok(await repository.GetByRoleIdAsync(current.RoleId));
    }
}
