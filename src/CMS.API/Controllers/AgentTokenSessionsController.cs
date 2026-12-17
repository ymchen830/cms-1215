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

        // Each item's totals, worked out once.
        var items = request.Items!.Select(item => new PricedItem(item, TotalInput(item), CostOf(item))).ToList();

        if (items.Any(p => p.TokensIn is null))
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
        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i].Item;
            if (item.UsageDate > today)
            {
                ModelState.AddModelError($"{nameof(request.Items)}[{i}].{nameof(AgentTokenSessionItem.UsageDate)}", $"Later than today in Taipei ({today:yyyy-MM-dd}).");
            }

            // The 1-hour cache writes are part of CacheWriteTokens, so they never add tokens of their own.
            if (item.CacheWrite1hTokens > item.CacheWriteTokens)
            {
                ModelState.AddModelError($"{nameof(request.Items)}[{i}].{nameof(AgentTokenSessionItem.CacheWrite1hTokens)}", "More than the cache write tokens.");
            }
            else if (items[i].Cost > ModelPricing.MaxCost)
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

        var rows = items
            .Where(p => p.Item.InputTokens > 0 || p.Item.OutputTokens > 0 || p.Item.CacheWriteTokens > 0 || p.Item.CacheReadTokens > 0)
            .Select(p => new AgentTokenSession
        {
            SessionId = sessionId,
            UserId = user!.UserId, // as dbo.AppUser has it
            UsageDate = p.Item.UsageDate!.Value,
            Project = request.Project.Trim(),
            Model = p.Item.Model.Trim(),
            TokensIn = p.TokensIn!.Value, // checked above
            TokensOut = p.Item.OutputTokens!.Value,
            CacheWriteTokens = p.Item.CacheWriteTokens!.Value,
            CacheWrite1hTokens = p.Item.CacheWrite1hTokens ?? 0,
            CacheReadTokens = p.Item.CacheReadTokens!.Value,
            Cost = p.Cost,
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

    /// <summary>Every input token: plain input + cache write + cache read; null when that is more than a bigint holds.</summary>
    private static long? TotalInput(AgentTokenSessionItem item)
    {
        try
        {
            return checked(item.InputTokens!.Value + item.CacheWriteTokens!.Value + item.CacheReadTokens!.Value);
        }
        catch (OverflowException)
        {
            return null;
        }
    }

    /// <summary>An item with its total input tokens (null: too many) and its cost (null: no price).</summary>
    private sealed record PricedItem(AgentTokenSessionItem Item, long? TokensIn, decimal? Cost);
}
