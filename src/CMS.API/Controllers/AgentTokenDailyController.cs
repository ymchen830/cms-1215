using CMS.API.Infrastructure;
using CMS.API.Models;
using CMS.API.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CMS.API.Controllers;

/// <summary>Read-only daily report of agent token usage (dbo.vw_AgentTokenDaily).</summary>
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
}
