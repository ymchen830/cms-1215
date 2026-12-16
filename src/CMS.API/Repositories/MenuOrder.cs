using System.Data;
using CMS.API.Infrastructure;
using Dapper;

namespace CMS.API.Repositories;

/// <summary>Saves the order of menu rows: the same for all groups and for the items of one group.</summary>
internal static class MenuOrder
{
    /// <summary>
    /// The columns of a row that ordering needs. Also what the audit compares, so a changed row is recorded as "SortOrder".
    /// </summary>
    internal sealed record Row(int Pkid, int SortOrder);

    /// <summary>
    /// Numbers the rows 1..n in the order given, with an audit row for each whose SortOrder changes. False, with
    /// nothing changed: pkids is not exactly the current set. The caller must have locked that set in this
    /// transaction, and commits it. updateSql sets the @SortOrder of the row @Pkid in the caller's table.
    /// </summary>
    public static async Task<bool> SaveAsync(
        IDbTransaction transaction, IRowAuditWriter audit, string tableName, string updateSql,
        IEnumerable<Row> current, IReadOnlyList<int> pkids)
    {
        var rows = current.ToDictionary(r => r.Pkid);
        if (pkids.Count != rows.Count || !rows.Keys.ToHashSet().SetEquals(pkids))
        {
            return false;
        }

        for (var i = 0; i < pkids.Count; i++)
        {
            var before = rows[pkids[i]];
            var after = before with { SortOrder = i + 1 };
            if (after != before)
            {
                await transaction.Connection!.ExecuteAsync(updateSql, after, transaction);
                await audit.LogUpdateAsync(transaction, tableName, before, after);
            }
        }

        return true;
    }
}
