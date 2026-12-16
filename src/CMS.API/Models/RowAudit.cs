namespace CMS.API.Models;

/// <summary>One row of dbo.RowAudit: who changed which row of which table, and how.</summary>
public class RowAudit
{
    /// <summary>IDENTITY: never inserted.</summary>
    public int Pkid { get; set; }
    public string TableName { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public string PrimaryKeyValues { get; set; } = string.Empty;

    /// <summary>"Insert" | "Update" | "Delete" (see <see cref="RowAuditActions"/>).</summary>
    public string ActionType { get; set; } = string.Empty;
    public string? ActionDesc { get; set; }
    public DateTime DateTime { get; set; }
}

public static class RowAuditActions
{
    public const string Insert = "Insert";
    public const string Update = "Update";
    public const string Delete = "Delete";
}
