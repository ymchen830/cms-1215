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
    private const string OutdatedOrderMessage = "此群組的項目已有變動，請重新整理後再調整順序";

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

    /// <summary>Save the order of the items in one group. The list must hold every current item of the group exactly once.</summary>
    [HttpPut("order")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Reorder([FromBody] MenuItemOrderRequest request) =>
        await repository.ReorderAsync(request.MenuGroupPkid!.Value, request.Pkids!)
            ? NoContent()
            : BadRequest(new { message = OutdatedOrderMessage });
}
