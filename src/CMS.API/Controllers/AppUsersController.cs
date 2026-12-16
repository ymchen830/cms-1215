using CMS.API.Infrastructure;
using CMS.API.Models;
using CMS.API.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CMS.API.Controllers;

[ApiController]
[Route("api/appUsers")]
[Produces("application/json")]
[Authorize(Roles = AuthRoles.Admin)] // Admin only: 403 for any other signed-in user.
public class AppUsersController(
    IAppUserRepository repository,
    IAppRoleRepository roleRepository,
    IDefaultPasswordProvider defaultPassword) : ControllerBase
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

    /// <summary>Create a user with the system default password (SysConfig appConfig.defaultPassword).</summary>
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<AppUser>> Create([FromBody] AppUserRequest request)
    {
        await NormalizeRoleIdsAsync(request);
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        if (await repository.GetByIdAsync(request.UserId) is not null)
        {
            return Conflict(new { message = $"AppUser '{request.UserId}' already exists." });
        }

        string passwordHash;
        try
        {
            passwordHash = await defaultPassword.GetPasswordHashAsync();
        }
        catch (DefaultPasswordConfigurationException ex)
        {
            return DefaultPasswordProblem(ex);
        }

        var created = await repository.CreateAsync(request, passwordHash);
        return CreatedAtAction(nameof(GetById), new { id = created.UserId }, created);
    }

    /// <summary>Update a user (UserId taken from the body). The password is never changed here.</summary>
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

        if (!await repository.UpdateAsync(request))
        {
            return NotFound();
        }

        return Ok(await repository.GetByIdAsync(request.UserId));
    }

    /// <summary>Reset the user's password to the system default. Takes no body and returns no password data.</summary>
    [HttpPost("{id}/reset-password")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<AppUser>> ResetPassword(string id)
    {
        if (await repository.GetByIdAsync(id) is null)
        {
            return NotFound();
        }

        string passwordHash;
        try
        {
            passwordHash = await defaultPassword.GetPasswordHashAsync();
        }
        catch (DefaultPasswordConfigurationException ex)
        {
            return DefaultPasswordProblem(ex);
        }

        if (!await repository.ResetPasswordAsync(id, passwordHash))
        {
            return NotFound();
        }

        return Ok(await repository.GetByIdAsync(id));
    }

    /// <summary>Delete a user together with its role assignment.</summary>
    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(string id) =>
        await repository.DeleteAsync(id) ? NoContent() : NotFound();

    private ObjectResult DefaultPasswordProblem(DefaultPasswordConfigurationException ex) =>
        Problem(
            title: "Default password is not configured.",
            detail: ex.Message,
            statusCode: StatusCodes.Status500InternalServerError);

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
