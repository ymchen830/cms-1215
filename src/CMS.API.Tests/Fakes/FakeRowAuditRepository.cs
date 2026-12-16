using System.Globalization;
using CMS.API.Models;
using CMS.API.Repositories;

namespace CMS.API.Tests.Fakes;

/// <summary>In-memory dbo.RowAudit. The rows are deliberately stored out of date order.</summary>
public class FakeRowAuditRepository : IRowAuditRepository
{
    private static RowAudit Row(int pkid, string table, string key, string action, string? desc, string user, string time) => new()
    {
        Pkid = pkid, TableName = table, PrimaryKeyValues = key, ActionType = action, ActionDesc = desc, UserName = user,
        DateTime = DateTime.Parse(time, CultureInfo.InvariantCulture),
    };

    private readonly List<RowAudit> _rows =
    [
        Row(2, "Course", "1", "Update", "Title,ListPrice", "bob", "2026-06-02T10:00:00"),
        Row(1, "Course", "1", "Insert", "Azure 入門", "alice", "2026-06-01T09:00:00"),
        Row(5, "Course", "1", "Update", "Hour", "alice", "2026-06-04T14:30:00"),
        Row(6, "Course", "1", "Update", "Note", "carol", "2026-06-04T14:30:00"), // same instant, written later
        Row(3, "Course", "12", "Insert", "Other course", "bob", "2026-06-03T08:00:00"),
        Row(4, "Partner", "1", "Insert", "Microsoft", "bob", "2026-06-05T08:00:00"),
        Row(7, "AppUser", "1", "Insert", "alice@example.com", "system", "2026-06-01T08:00:00"),
    ];

    public Task<IEnumerable<RowAuditEntry>> GetHistoryAsync(string tableName, int pkid) =>
        Task.FromResult<IEnumerable<RowAuditEntry>>(_rows
            .Where(r => string.Equals(r.TableName, tableName, StringComparison.OrdinalIgnoreCase)
                        && r.PrimaryKeyValues == pkid.ToString(CultureInfo.InvariantCulture))
            .OrderByDescending(r => r.DateTime).ThenByDescending(r => r.Pkid)
            .Select(r => new RowAuditEntry
            {
                DateTime = r.DateTime, UserName = r.UserName, ActionType = r.ActionType, ActionDesc = r.ActionDesc,
            })
            .ToList());
}
