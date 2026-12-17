using System.Data;
using CMS.API.Infrastructure;
using CMS.API.Models;
using Dapper;
using Microsoft.Data.SqlClient;

namespace CMS.API.Repositories;

public class MenuGroupRepository(IDbConnectionFactory connectionFactory, IRowAuditWriter audit) : IMenuGroupRepository
{
    private const string TableName = "MenuGroup";

    // Every lookup of the Menu Editor item by Route here is told to use PK_MenuItem. Through UQ_MenuItem_Route it would
    // lock the index key first and then the row, while saving an item locks the row first: the two could deadlock.
    private const string SelectSql = """
        SELECT g.pkid AS Pkid,
               g.LabelEn,
               g.LabelZh,
               g.Icon,
               g.SortOrder,
               g.IsActive,
               (SELECT COUNT(*) FROM dbo.MenuItem i WHERE i.MenuGroupPkid = g.pkid) AS ItemCount,
               CAST(CASE WHEN EXISTS (SELECT 1 FROM dbo.MenuItem i WITH (INDEX(PK_MenuItem))
                                      WHERE i.MenuGroupPkid = g.pkid AND i.Route = @MenuEditor)
                         THEN 1 ELSE 0 END AS bit) AS IsProtected
        FROM dbo.MenuGroup g
        """;

    private const string SelectByIdSql = SelectSql + " WHERE g.pkid = @Pkid";

    /// <summary>The same row, locked until the commit (UPDLOCK).</summary>
    private const string SelectByIdLockedSql = SelectSql + " WITH (UPDLOCK) WHERE g.pkid = @Pkid";

    private const string SaveSortOrderSql = "UPDATE dbo.MenuGroup SET SortOrder = @SortOrder WHERE pkid = @Pkid;";

    public async Task<IEnumerable<MenuGroup>> GetAllAsync()
    {
        using var connection = connectionFactory.CreateConnection();
        return await connection.QueryAsync<MenuGroup>(SelectSql, new { MenuRoutes.MenuEditor });
    }

    public async Task<MenuGroup?> GetByIdAsync(int pkid)
    {
        using var connection = connectionFactory.CreateConnection();
        return await GetByIdAsync(connection, null, pkid);
    }

    public async Task<MenuGroup> CreateAsync(MenuGroupRequest request)
    {
        // Locked, so that a reorder cannot renumber the groups between finding the last place and taking it.
        const string sql = """
            INSERT INTO dbo.MenuGroup (LabelEn, LabelZh, Icon, SortOrder, IsActive)
            SELECT @LabelEn, @LabelZh, @Icon, ISNULL(MAX(g.SortOrder), 0) + 1, @IsActive
            FROM dbo.MenuGroup g WITH (UPDLOCK, HOLDLOCK);
            SELECT CAST(SCOPE_IDENTITY() AS int);
            """;

        using var connection = connectionFactory.CreateConnection();
        using var transaction = await connection.OpenTransactionAsync();
        var pkid = await connection.ExecuteScalarAsync<int>(sql, Normalize(request), transaction);
        var created = (await GetByIdAsync(connection, transaction, pkid))!;
        await audit.LogInsertAsync(transaction, TableName, AuditedColumns.Of(created));
        transaction.Commit();
        return created;
    }

    public async Task<MenuWriteResult> UpdateAsync(MenuGroupRequest request)
    {
        // Deactivating checks in the same statement that the Menu Editor item is not in the group. The items read for
        // that, possibly all of them, stay locked until the commit, so it cannot be moved into the group meanwhile.
        const string sql = """
            UPDATE dbo.MenuGroup
            SET LabelEn = @LabelEn,
                LabelZh = @LabelZh,
                Icon = @Icon,
                IsActive = @IsActive
            WHERE pkid = @Pkid
              AND (@IsActive = 1 OR NOT EXISTS (SELECT 1
                                                FROM dbo.MenuItem i WITH (UPDLOCK, HOLDLOCK, INDEX(PK_MenuItem))
                                                WHERE i.Route = @MenuEditor AND i.MenuGroupPkid = @Pkid));
            """;

        using var connection = connectionFactory.CreateConnection();
        using var transaction = await connection.OpenTransactionAsync();
        var before = await GetByIdAsync(connection, transaction, request.Pkid.GetValueOrDefault());
        if (before is null)
        {
            return MenuWriteResult.NotFound;
        }

        var updated = await connection.ExecuteAsync(sql, Normalize(request), transaction);
        var after = await GetByIdAsync(connection, transaction, request.Pkid.GetValueOrDefault());
        if (updated == 0 || after is null)
        {
            // Disposing the uncommitted transaction rolls it back.
            return after is null ? MenuWriteResult.NotFound : MenuWriteResult.Conflict;
        }

        await audit.LogUpdateAsync(transaction, TableName, AuditedColumns.Of(before), AuditedColumns.Of(after));
        transaction.Commit();
        return MenuWriteResult.Done;
    }

    public async Task<bool> ReorderAsync(IReadOnlyList<int> pkids)
    {
        // Locks every group and the gaps between them until the commit: none can be added or deleted meanwhile.
        const string sql = "SELECT pkid AS Pkid, SortOrder FROM dbo.MenuGroup WITH (UPDLOCK, HOLDLOCK);";

        using var connection = connectionFactory.CreateConnection();
        using var transaction = await connection.OpenTransactionAsync();
        var current = await connection.QueryAsync<MenuOrder.Row>(sql, transaction: transaction);
        if (!await MenuOrder.SaveAsync(transaction, audit, TableName, SaveSortOrderSql, current, pkids))
        {
            return false; // disposing the uncommitted transaction rolls it back
        }

        transaction.Commit();
        return true;
    }

    public async Task<MenuWriteResult> DeleteAsync(int pkid)
    {
        using var connection = connectionFactory.CreateConnection();
        using var transaction = await connection.OpenTransactionAsync();
        var deleted = await GetByIdAsync(connection, transaction, pkid);
        try
        {
            if (deleted is null || await connection.ExecuteAsync(
                    "DELETE FROM dbo.MenuGroup WHERE pkid = @Pkid;", new { Pkid = pkid }, transaction) == 0)
            {
                return MenuWriteResult.NotFound;
            }
        }
        catch (SqlException ex) when (ex.Number == SqlErrors.ForeignKeyViolation)
        {
            return MenuWriteResult.Conflict; // FK_MenuItem_MenuGroup: the group has items
        }

        await audit.LogDeleteAsync(transaction, TableName, AuditedColumns.Of(deleted));
        transaction.Commit();
        return MenuWriteResult.Done;
    }

    /// <summary>
    /// In a transaction the group is locked until the commit. UpdateAsync does this before it locks any item, and
    /// MenuItemRepository also locks a group before items, so saving a group and moving an item into it wait for each
    /// other instead of deadlocking.
    /// </summary>
    private static Task<MenuGroup?> GetByIdAsync(IDbConnection connection, IDbTransaction? transaction, int pkid) =>
        connection.QuerySingleOrDefaultAsync<MenuGroup>(
            transaction is null ? SelectByIdSql : SelectByIdLockedSql, new { Pkid = pkid, MenuRoutes.MenuEditor }, transaction);

    private static object Normalize(MenuGroupRequest r) => new
    {
        Pkid = r.Pkid.GetValueOrDefault(),
        LabelEn = r.LabelEn.Trim(),
        LabelZh = r.LabelZh.Trim(),
        r.Icon,
        IsActive = r.IsActive!.Value, // [Required]: the API has already refused null
        MenuRoutes.MenuEditor,
    };

    /// <summary>
    /// What the audit compares: the table's own columns only. ItemCount and IsProtected are calculated from
    /// dbo.MenuItem, so another user's change there must not show up as a change of the group.
    /// </summary>
    private sealed record AuditedColumns(int Pkid, string LabelEn, string LabelZh, string Icon, int SortOrder, bool IsActive)
    {
        public static AuditedColumns Of(MenuGroup g) => new(g.Pkid, g.LabelEn, g.LabelZh, g.Icon, g.SortOrder, g.IsActive);
    }
}
