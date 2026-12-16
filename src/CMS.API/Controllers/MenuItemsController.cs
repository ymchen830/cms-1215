using CMS.API.Infrastructure;
using CMS.API.Models;
using CMS.API.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CMS.API.Controllers;

[ApiController]
[Route("api/menuItems")]
[Produces("application/json")]
[Authorize(Roles = AuthRoles.Admin)] // Admin only: 403 for any other signed-in user.
public class MenuItemsController(IMenuItemRepository repository) : ControllerBase
{
    /// <summary>The items of every menu group, by SortOrder then pkid, inactive ones included.</summary>
    [HttpGet]
    public async Task<ActionResult<IEnumerable<MenuItem>>> GetAll() =>
        Ok((await repository.GetAllAsync()).OrderBy(i => i.SortOrder).ThenBy(i => i.Pkid));

    /// <summary>Single menu item by pkid.</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<MenuItem>> GetById(int id)
    {
        var item = await repository.GetByIdAsync(id);
        return item is null ? NotFound() : Ok(item);
    }
}
