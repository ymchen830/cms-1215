using System.ComponentModel.DataAnnotations;

namespace CMS.API.Models;

/// <summary>
/// A token usage report for one Claude Code session, sent by the SessionEnd hook on a developer's machine.
/// The hook splits the session by Taipei date (UTC+8) and model; a resubmitted session replaces what was stored for it.
/// </summary>
public class AgentTokenSessionRequest
{
    [Required]
    [StringLength(100)]
    public string SessionId { get; set; } = string.Empty;

    /// <summary>An active dbo.AppUser.</summary>
    [Required]
    [StringLength(200)]
    public string UserId { get; set; } = string.Empty;

    [Required]
    [StringLength(200)]
    public string Project { get; set; } = string.Empty;

    /// <summary>One per Taipei date and model.</summary>
    [Required]
    [MinLength(1)]
    public List<AgentTokenSessionItem>? Items { get; set; }
}

/// <summary>The tokens of one session on one Taipei date with one model. Nullable numbers: leaving one out is a 400, not a 0.</summary>
public class AgentTokenSessionItem
{
    [Required]
    public DateOnly? UsageDate { get; set; }

    /// <summary>Full model id, e.g. "claude-opus-5-5".</summary>
    [Required]
    [StringLength(100)]
    public string Model { get; set; } = string.Empty;

    [Required]
    [Range(0, long.MaxValue)]
    public long? InputTokens { get; set; }

    [Required]
    [Range(0, long.MaxValue)]
    public long? OutputTokens { get; set; }

    [Required]
    [Range(0, long.MaxValue)]
    public long? CacheWriteTokens { get; set; }

    /// <summary>Optional, 0 when left out: the part of CacheWriteTokens written to the 1-hour cache, 0..CacheWriteTokens.</summary>
    [Range(0, long.MaxValue)]
    public long? CacheWrite1hTokens { get; set; }

    [Required]
    [Range(0, long.MaxValue)]
    public long? CacheReadTokens { get; set; }
}
