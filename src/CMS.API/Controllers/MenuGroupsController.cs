using CMS.API.Infrastructure;
using CMS.API.Models;
using CMS.API.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CMS.API.Controllers;

[ApiController]
[Route("api/menuGroups")]
[Produces("application/json")]
[Authorize(Roles = AuthRoles.Admin)] // Admin only: 403 for any other signed-in user.
public class MenuGroupsController(IMenuGroupRepository repository) : ControllerBase
{
    private const string HasItemsMessage = "此群組底下還有項目，請先移走或刪除";
    private const string OutdatedOrderMessage = "選單群組已有變動，請重新整理後再調整順序";

    /// <summary>All menu groups in display order, inactive ones included.</summary>
    [HttpGet]
    public async Task<ActionResult<IEnumerable<MenuGroup>>> GetAll() =>
        Ok((await repository.GetAllAsync()).OrderBy(g => g.SortOrder).ThenBy(g => g.Pkid));

    /// <summary>Single menu group by pkid.</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<MenuGroup>> GetById(int id)
    {
        var group = await repository.GetByIdAsync(id);
        return group is null ? NotFound() : Ok(group);
    }

    /// <summary>Create a group, placed after all others. The pkid is IDENTITY; any value in the body is ignored.</summary>
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<MenuGroup>> Create([FromBody] MenuGroupRequest request)
    {
        var created = await repository.CreateAsync(request);
        return CreatedAtAction(nameof(GetById), new { id = created.Pkid }, created);
    }

    /// <summary>Update a group (pkid taken from the body). The group holding the Menu Editor item must stay active.</summary>
    [HttpPut]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<MenuGroup>> Update([FromBody] MenuGroupRequest request)
    {
        var group = await repository.GetByIdAsync(request.Pkid.GetValueOrDefault());
        if (group is null)
        {
            return NotFound();
        }

        if (group.IsProtected && request.IsActive == false)
        {
            return Conflict(new { message = MenuEditorProtection.RefusedMessage });
        }

        // The repository checks again while writing: the Menu Editor item may have been moved here since.
        return await repository.UpdateAsync(request) switch
        {
            MenuWriteResult.NotFound => NotFound(),
            MenuWriteResult.Conflict => Conflict(new { message = MenuEditorProtection.RefusedMessage }),
            _ => Ok(await repository.GetByIdAsync(request.Pkid.GetValueOrDefault())),
        };
    }

    /// <summary>Save the order of the groups. The list must hold every current group exactly once.</summary>
    [HttpPut("order")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Reorder([FromBody] MenuGroupOrderRequest request) =>
        await repository.ReorderAsync(request.Pkids!) ? NoContent() : BadRequest(new { message = OutdatedOrderMessage });

    /// <summary>Delete a group. Rejected while it still has items, inactive ones included.</summary>
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(int id)
    {
        var group = await repository.GetByIdAsync(id);
        if (group is null)
        {
            return NotFound();
        }

        if (group.ItemCount > 0)
        {
            return Conflict(new { message = HasItemsMessage });
        }

        // An item may have been added since; then the foreign key refuses the delete.
        return await repository.DeleteAsync(id) switch
        {
            MenuWriteResult.NotFound => NotFound(),
            MenuWriteResult.Conflict => Conflict(new { message = HasItemsMessage }),
            _ => NoContent(),
        };
    }
}
