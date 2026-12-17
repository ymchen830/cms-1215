using System.Diagnostics;
using CMS.API.Infrastructure;
using CMS.API.Models;
using CMS.API.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CMS.API.Controllers;

/// <summary>Token usage reports from the Claude Code SessionEnd hook. Signed by the shared API key instead of a JWT.</summary>
[ApiController]
[Route("api/agent-token-sessions")]
[Produces("application/json")]
[AllowAnonymous] // no JWT: the hook cannot sign in
[AgentReportApiKey]
public class AgentTokenSessionsController(
    IAgentTokenSessionRepository repository, IAppUserRepository users, TimeProvider time, ModelPricing pricing,
    ILogger<AgentTokenSessionsController> logger) : ControllerBase
{
    private const string SessionOfAnotherUserMessage = "此 session 已由其他使用者回報";

    /// <summary>Store a session's usage, replacing whatever was stored for the same session before.</summary>
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Submit([FromBody] AgentTokenSessionRequest request)
    {
        // Model validation skips null entries of a list.
        if (request.Items!.Any(item => item is null))
        {
            ModelState.AddModelError(nameof(request.Items), "An item cannot be null.");
            return ValidationProblem(ModelState);
        }

        if (request.Items!.Any(item => !TryTotalInput(item, out _)))
        {
            ModelState.AddModelError(nameof(request.Items), "Too many input tokens.");
            return ValidationProblem(ModelState);
        }

        var user = await users.GetByIdAsync(request.UserId);
        if (user is null || !user.IsActive)
        {
            ModelState.AddModelError(nameof(request.UserId), $"Unknown or inactive user: {request.UserId}");
        }

        // A later date means a wrong clock on the developer's machine. No earliest date: a resumed session can be old.
        var today = TaipeiTime.Today(time);
        for (var i = 0; i < request.Items!.Count; i++)
        {
            if (request.Items[i].UsageDate > today)
            {
                ModelState.AddModelError($"{nameof(request.Items)}[{i}].{nameof(AgentTokenSessionItem.UsageDate)}", $"Later than today in Taipei ({today:yyyy-MM-dd}).");
            }

            // The 1-hour cache writes are part of CacheWriteTokens, so they never add tokens of their own.
            if (request.Items[i].CacheWrite1hTokens > request.Items[i].CacheWriteTokens)
            {
                ModelState.AddModelError($"{nameof(request.Items)}[{i}].{nameof(AgentTokenSessionItem.CacheWrite1hTokens)}", "More than the cache write tokens.");
            }
            else if (CostOf(request.Items[i]) > ModelPricing.MaxCost)
            {
                ModelState.AddModelError($"{nameof(request.Items)}[{i}]", "Too many tokens: the cost is more than the Cost column holds.");
            }
        }

        // SQL Server compares model ids without regard to case, so the unique key does too.
        var repeated = request.Items!.GroupBy(i => (i.UsageDate, i.Model.Trim().ToUpperInvariant())).Any(g => g.Count() > 1);
        if (repeated)
        {
            ModelState.AddModelError(nameof(request.Items), "Each date and model may appear only once.");
        }

        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        var sessionId = request.SessionId.Trim();

        var rows = request.Items!
            .Where(item => item.InputTokens > 0 || item.OutputTokens > 0 || item.CacheWriteTokens > 0 || item.CacheReadTokens > 0)
            .Select(item => new AgentTokenSession
        {
            SessionId = sessionId,
            UserId = user!.UserId, // as dbo.AppUser has it
            UsageDate = item.UsageDate!.Value,
            Project = request.Project.Trim(),
            Model = item.Model.Trim(),
            TokensIn = TryTotalInput(item, out var tokensIn) ? tokensIn : throw new UnreachableException(),
            TokensOut = item.OutputTokens!.Value,
            CacheWriteTokens = item.CacheWriteTokens!.Value,
            CacheWrite1hTokens = item.CacheWrite1hTokens ?? 0,
            CacheReadTokens = item.CacheReadTokens!.Value,
            Cost = CostOf(item),
        }).ToList();

        if (rows.Count == 0)
        {
            return NoContent(); // nothing used: keep what was stored
        }

        // Stored without a cost: add the model to the ModelPricing settings.
        foreach (var model in rows.Where(r => r.Cost is null).Select(r => r.Model).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            logger.LogWarning("No price for model {Model} in the ModelPricing settings; session {SessionId} is stored without a cost.", model, sessionId);
        }

        return await repository.ReplaceSessionAsync(sessionId, user!.UserId, rows)
            ? NoContent()
            : Conflict(new { message = SessionOfAnotherUserMessage });
    }

    /// <summary>USD, from the plain input tokens (TokensIn also counts the cache tokens); null for a model with no price.</summary>
    private decimal? CostOf(AgentTokenSessionItem item) =>
        pricing.Cost(item.Model, item.InputTokens!.Value, item.OutputTokens!.Value,
            item.CacheWriteTokens!.Value, item.CacheWrite1hTokens ?? 0, item.CacheReadTokens!.Value);

    /// <summary>Every input token: plain input + cache write + cache read. False: more than a bigint holds.</summary>
    private static bool TryTotalInput(AgentTokenSessionItem item, out long total)
    {
        try
        {
            total = checked(item.InputTokens!.Value + item.CacheWriteTokens!.Value + item.CacheReadTokens!.Value);
            return true;
        }
        catch (OverflowException)
        {
            total = 0;
            return false;
        }
    }
}
