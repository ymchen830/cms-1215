using CMS.API.Models;
using CMS.API.Repositories;
using Microsoft.AspNetCore.Mvc;

namespace CMS.API.Controllers;

[ApiController]
[Route("api/partners")]
[Produces("application/json")]
public class PartnersController(IPartnerRepository repository) : ControllerBase
{
    /// <summary>All partners.</summary>
    [HttpGet]
    public async Task<ActionResult<IEnumerable<Partner>>> GetAll() =>
        Ok(await repository.GetAllAsync());

    /// <summary>Filtered search.</summary>
    [HttpPost("query")]
    public async Task<ActionResult<IEnumerable<Partner>>> Query([FromBody] PartnerQuery query) =>
        Ok(await repository.QueryAsync(query));

    /// <summary>Single partner by pkid.</summary>
    [HttpGet("{id}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<Partner>> GetById(short id)
    {
        var partner = await repository.GetByIdAsync(id);
        return partner is null ? NotFound() : Ok(partner);
    }

    /// <summary>Create a partner. The pkid is IDENTITY; any value in the body is ignored.</summary>
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<Partner>> Create([FromBody] PartnerRequest request)
    {
        var created = await repository.CreateAsync(request);
        return CreatedAtAction(nameof(GetById), new { id = created.Pkid }, created);
    }

    /// <summary>Update a partner (pkid taken from the body).</summary>
    [HttpPut]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<Partner>> Update([FromBody] PartnerRequest request)
    {
        if (!await repository.UpdateAsync(request))
        {
            return NotFound();
        }

        return Ok(await repository.GetByIdAsync(request.Pkid.GetValueOrDefault()));
    }

    /// <summary>Delete a partner. Rejected while courses, certifications or course groups still reference it.</summary>
    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(short id)
    {
        var partner = await repository.GetByIdAsync(id);
        if (partner is null)
        {
            return NotFound();
        }

        if (partner.CourseCount > 0 || partner.CertificationCount > 0 || partner.PartnerCourseGroupCount > 0)
        {
            return Conflict(new
            {
                message = $"Partner '{id}' is used by {partner.CourseCount} course(s), " +
                          $"{partner.CertificationCount} certification(s) and {partner.PartnerCourseGroupCount} course group(s).",
            });
        }

        await repository.DeleteAsync(id);
        return NoContent();
    }
}
