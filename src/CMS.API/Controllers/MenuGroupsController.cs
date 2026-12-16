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
}
