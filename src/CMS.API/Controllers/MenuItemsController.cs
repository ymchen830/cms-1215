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
public class MenuItemsController(IMenuItemRepository repository, IMenuGroupRepository groups) : ControllerBase
{
    private const string RouteInUseMessage = "此頁面已在選單中";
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

    /// <summary>Create an item, placed last in its group. The pkid is IDENTITY; any value in the body is ignored.</summary>
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<MenuItem>> Create([FromBody] MenuItemRequest request)
    {
        var refused = await CheckAsync(null, request);
        if (refused != MenuItemWriteResult.Done)
        {
            return Refusal(refused, request);
        }

        // The repository checks again while writing: the menu may have changed since.
        var (result, created) = await repository.CreateAsync(request);
        return result == MenuItemWriteResult.Done
            ? CreatedAtAction(nameof(GetById), new { id = created!.Pkid }, created)
            : Refusal(result, request);
    }

    /// <summary>Update an item (pkid taken from the body). Moving it to another group places it last there. The Menu Editor item must stay reachable.</summary>
    [HttpPut]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<MenuItem>> Update([FromBody] MenuItemRequest request)
    {
        var before = await repository.GetByIdAsync(request.Pkid.GetValueOrDefault());
        if (before is null)
        {
            return NotFound();
        }

        var result = await CheckAsync(before, request);
        if (result == MenuItemWriteResult.Done)
        {
            result = await repository.UpdateAsync(request);
        }

        return result == MenuItemWriteResult.Done
            ? Ok(await repository.GetByIdAsync(request.Pkid.GetValueOrDefault()))
            : Refusal(result, request);
    }

    /// <summary>Save the order of the items in one group. The list must hold every current item of the group exactly once.</summary>
    [HttpPut("order")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Reorder([FromBody] MenuItemOrderRequest request) =>
        await repository.ReorderAsync(request.MenuGroupPkid!.Value, request.Pkids!)
            ? NoContent()
            : BadRequest(new { message = OutdatedOrderMessage });

    /// <summary>Delete an item, along with the roles' authorizations for it. Rejected for the Menu Editor item.</summary>
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(int id)
    {
        var item = await repository.GetByIdAsync(id);
        if (item is null)
        {
            return NotFound();
        }

        if (item.IsProtected)
        {
            return Conflict(new { message = MenuEditorProtection.RefusedMessage });
        }

        // The repository checks again while deleting: the item may have been given the Menu Editor's route since.
        return await repository.DeleteAsync(id) switch
        {
            MenuItemWriteResult.NotFound => NotFound(),
            MenuItemWriteResult.Protected => Conflict(new { message = MenuEditorProtection.RefusedMessage }),
            _ => NoContent(),
        };
    }

    /// <summary>The rules for saving an item; Done when it may be saved.</summary>
    private async Task<MenuItemWriteResult> CheckAsync(MenuItem? before, MenuItemRequest request)
    {
        var group = await groups.GetByIdAsync(request.MenuGroupPkid!.Value);
        if (group is null)
        {
            return MenuItemWriteResult.GroupNotFound;
        }

        // SQL Server compares routes without regard to case, so the unique constraint does too.
        var inUse = (await repository.GetAllAsync()).Any(i =>
            i.Pkid != before?.Pkid && i.Route.Equals(request.Route, StringComparison.OrdinalIgnoreCase));
        if (inUse)
        {
            return MenuItemWriteResult.RouteInUse;
        }

        return MenuEditorProtection.Allows(before, request, group.IsActive) ? MenuItemWriteResult.Done : MenuItemWriteResult.Protected;
    }

    private ActionResult Refusal(MenuItemWriteResult result, MenuItemRequest request)
    {
        switch (result)
        {
            case MenuItemWriteResult.NotFound:
                return NotFound();
            case MenuItemWriteResult.GroupNotFound:
                ModelState.AddModelError(nameof(MenuItemRequest.MenuGroupPkid), $"Unknown menu group: {request.MenuGroupPkid}");
                return ValidationProblem(ModelState);
            case MenuItemWriteResult.RouteInUse:
                return Conflict(new { message = RouteInUseMessage });
            case MenuItemWriteResult.Protected:
                return Conflict(new { message = MenuEditorProtection.RefusedMessage });
            default:
                throw new ArgumentOutOfRangeException(nameof(result), result, null);
        }
    }
}
