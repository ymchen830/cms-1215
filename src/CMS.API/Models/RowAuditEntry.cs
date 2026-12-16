namespace CMS.API.Models;

/// <summary>One line of a record's change history (response model for GET /api/rowaudit).</summary>
public class RowAuditEntry
{
    public DateTime DateTime { get; set; }
    public string UserName { get; set; } = string.Empty;

    /// <summary>"Insert" | "Update" | "Delete".</summary>
    public string ActionType { get; set; } = string.Empty;
    public string? ActionDesc { get; set; }
}
