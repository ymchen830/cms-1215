using CMS.API.Infrastructure;
using CMS.API.Models;
using CMS.API.Repositories;
using Microsoft.AspNetCore.Mvc;

namespace CMS.API.Controllers;

[ApiController]
[Route("api/appUsers")]
[Produces("application/json")]
public class AppUsersController(
    IAppUserRepository repository,
    IAppRoleRepository roleRepository,
    IPasswordHasher passwordHasher) : ControllerBase
{
    /// <summary>All users.</summary>
    [HttpGet]
    public async Task<ActionResult<IEnumerable<AppUser>>> GetAll() =>
        Ok(await repository.GetAllAsync());

    /// <summary>Filtered search.</summary>
    [HttpPost("query")]
    public async Task<ActionResult<IEnumerable<AppUser>>> Query([FromBody] AppUserQuery query) =>
        Ok(await repository.QueryAsync(query));

    /// <summary>Single user by UserId.</summary>
    [HttpGet("{id}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AppUser>> GetById(string id)
    {
        var user = await repository.GetByIdAsync(id);
        return user is null ? NotFound() : Ok(user);
    }

    /// <summary>Create a user. Password is required.</summary>
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AppUser>> Create([FromBody] AppUserRequest request)
    {
        if (string.IsNullOrEmpty(request.Password))
        {
            ModelState.AddModelError(nameof(request.Password), "Password is required.");
        }

        await NormalizeRoleIdsAsync(request);
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        if (await repository.GetByIdAsync(request.UserId) is not null)
        {
            return Conflict(new { message = $"AppUser '{request.UserId}' already exists." });
        }

        var created = await repository.CreateAsync(request, passwordHasher.Hash(request.Password!));
        return CreatedAtAction(nameof(GetById), new { id = created.UserId }, created);
    }

    /// <summary>Update a user (UserId taken from the body). An empty password keeps the current one.</summary>
    [HttpPut]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AppUser>> Update([FromBody] AppUserRequest request)
    {
        await NormalizeRoleIdsAsync(request);
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        var passwordHash = string.IsNullOrEmpty(request.Password) ? null : passwordHasher.Hash(request.Password);
        if (!await repository.UpdateAsync(request, passwordHash))
        {
            return NotFound();
        }

        return Ok(await repository.GetByIdAsync(request.UserId));
    }

    /// <summary>Delete a user together with its role assignment.</summary>
    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(string id) =>
        await repository.DeleteAsync(id) ? NoContent() : NotFound();

    /// <summary>
    /// Rejects unknown role ids (model error) and rewrites the rest to their stored casing, without duplicates.
    /// </summary>
    private async Task NormalizeRoleIdsAsync(AppUserRequest request)
    {
        if (request.RoleIds.Count == 0)
        {
            return;
        }

        var known = (await roleRepository.GetLookupAsync())
            .ToDictionary(r => r.RoleId, r => r.RoleId, StringComparer.OrdinalIgnoreCase);

        var unknown = request.RoleIds.Where(id => !known.ContainsKey(id)).Distinct().ToList();
        if (unknown.Count > 0)
        {
            ModelState.AddModelError(nameof(request.RoleIds), $"Unknown role(s): {string.Join(", ", unknown)}");
            return;
        }

        request.RoleIds = request.RoleIds.Select(id => known[id]).Distinct().ToList();
    }
}
