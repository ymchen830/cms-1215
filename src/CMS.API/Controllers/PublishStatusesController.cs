using CMS.API.Infrastructure;
using CMS.API.Models;
using CMS.API.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CMS.API.Controllers;

[ApiController]
[Route("api/publishStatuses")]
[Produces("application/json")]
[Authorize(Roles = AuthRoles.Admin)] // Admin only: 403 for any other signed-in user.
public class PublishStatusesController(IPublishStatusRepository repository) : ControllerBase
{
    /// <summary>All publish statuses.</summary>
    [HttpGet]
    public async Task<ActionResult<IEnumerable<PublishStatus>>> GetAll() =>
        Ok(await repository.GetAllAsync());

    /// <summary>Filtered search.</summary>
    [HttpPost("query")]
    public async Task<ActionResult<IEnumerable<PublishStatus>>> Query([FromBody] PublishStatusQuery query) =>
        Ok(await repository.QueryAsync(query));

    /// <summary>Single publish status by pkid.</summary>
    [HttpGet("{id}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PublishStatus>> GetById(byte id)
    {
        var status = await repository.GetByIdAsync(id);
        return status is null ? NotFound() : Ok(status);
    }

    /// <summary>Create a publish status. The pkid is supplied by the caller (not IDENTITY).</summary>
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PublishStatus>> Create([FromBody] PublishStatusRequest request)
    {
        if (await repository.GetByIdAsync(request.Pkid!.Value) is not null)
        {
            return Conflict(new { message = $"PublishStatus '{request.Pkid}' already exists." });
        }

        var created = await repository.CreateAsync(request);
        return CreatedAtAction(nameof(GetById), new { id = created.Pkid }, created);
    }

    /// <summary>Update a publish status (pkid taken from the body).</summary>
    [HttpPut]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PublishStatus>> Update([FromBody] PublishStatusRequest request)
    {
        if (!await repository.UpdateAsync(request))
        {
            return NotFound();
        }

        return Ok(await repository.GetByIdAsync(request.Pkid!.Value));
    }

    /// <summary>Delete a publish status. Rejected while courses or promotions still use it.</summary>
    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(byte id)
    {
        var status = await repository.GetByIdAsync(id);
        if (status is null)
        {
            return NotFound();
        }

        if (status.CourseCount > 0 || status.Promotion2Count > 0)
        {
            return Conflict(new
            {
                message = $"PublishStatus '{id}' is used by {status.CourseCount} course(s) and {status.Promotion2Count} promotion(s).",
            });
        }

        await repository.DeleteAsync(id);
        return NoContent();
    }
}
