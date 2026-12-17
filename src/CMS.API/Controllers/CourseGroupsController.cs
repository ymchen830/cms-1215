using CMS.API.Models;
using CMS.API.Repositories;
using Microsoft.AspNetCore.Mvc;

namespace CMS.API.Controllers;

[ApiController]
[Route("api/courseGroups")]
[Produces("application/json")]
public class CourseGroupsController(ICourseGroupRepository repository) : ControllerBase
{
    /// <summary>All course groups.</summary>
    [HttpGet]
    public async Task<ActionResult<IEnumerable<CourseGroup>>> GetAll() =>
        Ok(await repository.GetAllAsync());

    /// <summary>Filtered search.</summary>
    [HttpPost("query")]
    public async Task<ActionResult<IEnumerable<CourseGroup>>> Query([FromBody] CourseGroupQuery query) =>
        Ok(await repository.QueryAsync(query));

    /// <summary>Single course group by pkid.</summary>
    [HttpGet("{id}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CourseGroup>> GetById(short id)
    {
        var group = await repository.GetByIdAsync(id);
        return group is null ? NotFound() : Ok(group);
    }

    /// <summary>Create a course group. The pkid is IDENTITY; any value in the body is ignored.</summary>
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<CourseGroup>> Create([FromBody] CourseGroupRequest request)
    {
        var created = await repository.CreateAsync(request);
        return CreatedAtAction(nameof(GetById), new { id = created.Pkid }, created);
    }

    /// <summary>Update a course group (pkid taken from the body).</summary>
    [HttpPut]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CourseGroup>> Update([FromBody] CourseGroupRequest request)
    {
        if (!await repository.UpdateAsync(request))
        {
            return NotFound();
        }

        return Ok(await repository.GetByIdAsync(request.Pkid.GetValueOrDefault()));
    }

    /// <summary>Delete a course group. Rejected while courses or partner course groups still reference it.</summary>
    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(short id)
    {
        var group = await repository.GetByIdAsync(id);
        if (group is null)
        {
            return NotFound();
        }

        if (group.CourseCount > 0 || group.PartnerCourseGroupCount > 0)
        {
            return Conflict(new
            {
                message = $"CourseGroup '{id}' is used by {group.CourseCount} course(s) " +
                          $"and {group.PartnerCourseGroupCount} partner course group(s).",
            });
        }

        await repository.DeleteAsync(id);
        return NoContent();
    }
}
