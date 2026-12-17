using CMS.API.Models;
using CMS.API.Repositories;
using Microsoft.AspNetCore.Mvc;

namespace CMS.API.Controllers;

[ApiController]
[Route("api/courses")]
[Produces("application/json")]
public class CoursesController(
    ICourseRepository repository,
    IPartnerRepository partnerRepository,
    ICourseGroupRepository courseGroupRepository,
    IPublishStatusRepository publishStatusRepository) : ControllerBase
{
    /// <summary>All courses.</summary>
    [HttpGet]
    public async Task<ActionResult<IEnumerable<Course>>> GetAll() =>
        Ok(await repository.GetAllAsync());

    /// <summary>Filtered search.</summary>
    [HttpPost("query")]
    public async Task<ActionResult<IEnumerable<Course>>> Query([FromBody] CourseQuery query) =>
        Ok(await repository.QueryAsync(query));

    /// <summary>Single course by pkid.</summary>
    [HttpGet("{id}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<Course>> GetById(int id)
    {
        var course = await repository.GetByIdAsync(id);
        return course is null ? NotFound() : Ok(course);
    }

    /// <summary>Create a course. The pkid is IDENTITY; any value in the body is ignored.</summary>
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<Course>> Create([FromBody] CourseRequest request)
    {
        await ValidateForeignKeysAsync(request);
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        var created = await repository.CreateAsync(request);
        return CreatedAtAction(nameof(GetById), new { id = created.Pkid }, created);
    }

    /// <summary>Update a course (pkid taken from the body).</summary>
    [HttpPut]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<Course>> Update([FromBody] CourseRequest request)
    {
        await ValidateForeignKeysAsync(request);
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        if (!await repository.UpdateAsync(request))
        {
            return NotFound();
        }

        return Ok(await repository.GetByIdAsync(request.Pkid.GetValueOrDefault()));
    }

    /// <summary>Delete a course. Rejected while FAQs, links, hot courses, certifications or job categories reference it.</summary>
    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(int id)
    {
        var course = await repository.GetByIdAsync(id);
        if (course is null)
        {
            return NotFound();
        }

        if (course.FaqCount > 0 || course.RelatedLinkCount > 0 || course.HotCourseCount > 0
            || course.CertificationCount > 0 || course.JobCategoryCount > 0)
        {
            return Conflict(new
            {
                message = $"Course '{id}' is used by {course.FaqCount} FAQ(s), {course.RelatedLinkCount} related link(s), " +
                          $"{course.HotCourseCount} hot course(s), {course.CertificationCount} certification(s) and " +
                          $"{course.JobCategoryCount} job categor(ies).",
            });
        }

        await repository.DeleteAsync(id);
        return NoContent();
    }

    /// <summary>Adds a model error for each FK pkid that does not exist (instead of failing on the FK constraint).</summary>
    private async Task ValidateForeignKeysAsync(CourseRequest request)
    {
        if (request.PartnerPkid is { } partnerPkid
            && !(await partnerRepository.GetLookupAsync()).Any(p => p.Pkid == partnerPkid))
        {
            ModelState.AddModelError(nameof(request.PartnerPkid), $"Unknown partner: {partnerPkid}");
        }

        if (request.CourseGroupPkid is { } groupPkid
            && !(await courseGroupRepository.GetLookupAsync()).Any(g => g.Pkid == groupPkid))
        {
            ModelState.AddModelError(nameof(request.CourseGroupPkid), $"Unknown course group: {groupPkid}");
        }

        if (request.PublishStatusPkid is { } statusPkid
            && !(await publishStatusRepository.GetLookupAsync()).Any(s => s.Pkid == statusPkid))
        {
            ModelState.AddModelError(nameof(request.PublishStatusPkid), $"Unknown publish status: {statusPkid}");
        }
    }
}
