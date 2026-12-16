using CMS.API.Infrastructure;
using CMS.API.Models;
using CMS.API.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CMS.API.Controllers;

[ApiController]
[Route("api/appRoles")]
[Produces("application/json")]
[Authorize(Roles = AuthRoles.Admin)] // Admin only: 403 for any other signed-in user.
public class AppRolesController(IAppRoleRepository repository) : ControllerBase
{
    /// <summary>All roles.</summary>
    [HttpGet]
    public async Task<ActionResult<IEnumerable<AppRole>>> GetAll() =>
        Ok(await repository.GetAllAsync());

    /// <summary>Filtered search.</summary>
    [HttpPost("query")]
    public async Task<ActionResult<IEnumerable<AppRole>>> Query([FromBody] AppRoleQuery query) =>
        Ok(await repository.QueryAsync(query));

    /// <summary>Single role by RoleId.</summary>
    [HttpGet("{id}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AppRole>> GetById(string id)
    {
        var role = await repository.GetByIdAsync(id);
        return role is null ? NotFound() : Ok(role);
    }

    /// <summary>Create a role.</summary>
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AppRole>> Create([FromBody] AppRoleRequest request)
    {
        if (await repository.GetByIdAsync(request.RoleId) is not null)
        {
            return Conflict(new { message = $"AppRole '{request.RoleId}' already exists." });
        }

        var created = await repository.CreateAsync(request);
        return CreatedAtAction(nameof(GetById), new { id = created.RoleId }, created);
    }

    /// <summary>Update a role (RoleId taken from the body).</summary>
    [HttpPut]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AppRole>> Update([FromBody] AppRoleRequest request)
    {
        if (!await repository.UpdateAsync(request))
        {
            return NotFound();
        }

        return Ok(await repository.GetByIdAsync(request.RoleId));
    }

    /// <summary>Delete a role. Rejected while users are still assigned to it.</summary>
    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(string id)
    {
        var role = await repository.GetByIdAsync(id);
        if (role is null)
        {
            return NotFound();
        }

        if (role.UserCount > 0)
        {
            return Conflict(new { message = $"AppRole '{id}' is assigned to {role.UserCount} user(s)." });
        }

        await repository.DeleteAsync(id);
        return NoContent();
    }
}
