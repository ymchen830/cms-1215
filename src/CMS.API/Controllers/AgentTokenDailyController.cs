using CMS.API.Infrastructure;
using CMS.API.Models;
using CMS.API.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CMS.API.Controllers;

/// <summary>Read-only reports of agent token usage: the daily list (dbo.vw_AgentTokenDaily) and the Token dashboard summary.</summary>
[ApiController]
[Route("api/agent-token-daily")]
[Produces("application/json")]
[Authorize(Roles = AuthRoles.Admin)] // Admin only: 403 for any other signed-in user.
public class AgentTokenDailyController(IAgentTokenDailyRepository repository) : ControllerBase
{
    /// <summary>Filtered search, newest UsageDate first.</summary>
    [HttpPost("query")]
    public async Task<ActionResult<IEnumerable<AgentTokenDaily>>> Query([FromBody] AgentTokenDailyQuery query) =>
        Ok(await repository.QueryAsync(query));

    /// <summary>
    /// The Token dashboard: every day of the range (zero-filled), subtotals, groups, and the totals of this and the previous
    /// period (the same number of days just before). Both dates are required; the range is at most 366 days.
    /// </summary>
    [HttpPost("summary")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AgentTokenSummary>> Summary([FromBody] AgentTokenSummaryQuery query)
    {
        if (query.UsageDateFrom is not { } from || query.UsageDateTo is not { } to)
        {
            ModelState.AddModelError(nameof(query.UsageDateFrom), "請選擇開始與結束日期");
            return ValidationProblem(ModelState);
        }

        if (from > to)
        {
            ModelState.AddModelError(nameof(query.UsageDateFrom), "開始日期不可晚於結束日期");
            return ValidationProblem(ModelState);
        }

        if (to.DayNumber - from.DayNumber + 1 > AgentTokenSummaryMath.MaxDays)
        {
            ModelState.AddModelError(nameof(query.UsageDateTo), $"期間最多 {AgentTokenSummaryMath.MaxDays} 天");
            return ValidationProblem(ModelState);
        }

        var (previousFrom, previousTo) = AgentTokenSummaryMath.PreviousRange(from, to);
        var data = await repository.SummaryAsync(query, previousFrom, previousTo);
        return Ok(AgentTokenSummaryMath.Build(from, to, data));
    }
}
