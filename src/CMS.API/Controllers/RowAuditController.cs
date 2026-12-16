using System.ComponentModel.DataAnnotations;
using CMS.API.Infrastructure;
using CMS.API.Models;
using CMS.API.Repositories;
using Microsoft.AspNetCore.Mvc;

namespace CMS.API.Controllers;

/// <summary>Read-only change history of a single record.</summary>
[ApiController]
[Route("api/rowaudit")]
[Produces("application/json")]
public class RowAuditController(IRowAuditRepository repository) : ControllerBase
{
    /// <summary>
    /// Tables whose pages are open to every signed-in user. The history of any other table (AppRole, AppUser,
    /// PublishStatus, ...) needs the Admin role, as its own controller does. Add a new non-Admin table here.
    /// </summary>
    private static readonly HashSet<string> OpenTables = new(StringComparer.OrdinalIgnoreCase)
    {
        "Partner", "CourseGroup", "Course", "FeaturedPromoItem",
    };

    /// <summary>Audit rows of one record, newest first, e.g. ?tableName=Course&amp;pkid=123. Empty when there is no history.</summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IEnumerable<RowAuditEntry>>> GetHistory(
        [FromQuery, Required, StringLength(50)] string? tableName, [FromQuery, Required] int? pkid)
    {
        if (!OpenTables.Contains(tableName!) && !User.IsInRole(AuthRoles.Admin))
        {
            return Forbid();
        }

        return Ok(await repository.GetHistoryAsync(tableName!, pkid!.Value));
    }
}
