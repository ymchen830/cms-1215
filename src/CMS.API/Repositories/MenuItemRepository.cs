using System.Data;
using CMS.API.Infrastructure;
using CMS.API.Models;
using Dapper;
using Microsoft.Data.SqlClient;

namespace CMS.API.Repositories;

/// <summary>
/// Writes lock the menu group before the item, as MenuGroupRepository does, so that a group cannot be deactivated or
/// deleted halfway, two items cannot get the same place, and concurrent saves wait for each other instead of deadlocking.
/// </summary>
public class MenuItemRepository(IDbConnectionFactory connectionFactory, IRowAuditWriter audit) : IMenuItemRepository
{
    private const string TableName = "MenuItem";

    private const string SelectSql = """
        SELECT i.pkid AS Pkid,
               i.MenuGroupPkid,
               i.LabelEn,
               i.LabelZh,
               i.Route,
               i.Icon,
               i.SortOrder,
               i.IsActive,
               (SELECT COUNT(*) FROM dbo.AppRoleMenuItem a WHERE a.MenuItemPkid = i.pkid AND a.RoleId <> @Admin) AS AuthorizedRoleCount,
               CAST(CASE WHEN i.Route = @MenuEditor THEN 1 ELSE 0 END AS bit) AS IsProtected
        FROM dbo.MenuItem i
        """;

    public async Task<IEnumerable<MenuItem>> GetAllAsync()
    {
        using var connection = connectionFactory.CreateConnection();
        return await connection.QueryAsync<MenuItem>(SelectSql, new { AuthRoles.Admin, MenuRoutes.MenuEditor });
    }

    public async Task<MenuItem?> GetByIdAsync(int pkid)
    {
        using var connection = connectionFactory.CreateConnection();
        return await GetByIdAsync(connection, null, pkid);
    }

    public async Task<(MenuItemWriteResult Result, MenuItem? Item)> CreateAsync(MenuItemRequest request)
    {
        const string sql = """
            INSERT INTO dbo.MenuItem (MenuGroupPkid, LabelEn, LabelZh, Route, Icon, SortOrder, IsActive)
            SELECT @MenuGroupPkid, @LabelEn, @LabelZh, @Route, @Icon, ISNULL(MAX(m.SortOrder), 0) + 1, @IsActive
            FROM dbo.MenuItem m
            WHERE m.MenuGroupPkid = @MenuGroupPkid;
            SELECT CAST(SCOPE_IDENTITY() AS int);
            """;

        using var connection = connectionFactory.CreateConnection();
        using var transaction = await connection.OpenTransactionAsync(); // disposing it uncommitted rolls it back
        var groupIsActive = await LockGroupAsync(connection, transaction, request);
        if (groupIsActive is null)
        {
            return (MenuItemWriteResult.GroupNotFound, null);
        }

        if (!MenuEditorProtection.Allows(null, request, groupIsActive.Value))
        {
            return (MenuItemWriteResult.Protected, null);
        }

        int pkid;
        try
        {
            pkid = await connection.ExecuteScalarAsync<int>(sql, Normalize(request), transaction);
        }
        catch (SqlException ex) when (SqlErrors.IsDuplicateKey(ex.Number))
        {
            return (MenuItemWriteResult.RouteInUse, null); // UQ_MenuItem_Route
        }

        var created = (await GetByIdAsync(connection, transaction, pkid))!;
        await audit.LogInsertAsync(transaction, TableName, AuditedColumns.Of(created));
        transaction.Commit();
        return (MenuItemWriteResult.Done, created);
    }

    public async Task<MenuItemWriteResult> UpdateAsync(MenuItemRequest request)
    {
        // The right-hand sides see the old values: SortOrder changes only when the group does.
        const string sql = """
            UPDATE dbo.MenuItem
            SET MenuGroupPkid = @MenuGroupPkid,
                LabelEn = @LabelEn,
                LabelZh = @LabelZh,
                Route = @Route,
                Icon = @Icon,
                SortOrder = CASE WHEN MenuGroupPkid = @MenuGroupPkid THEN SortOrder
                                 ELSE (SELECT ISNULL(MAX(m.SortOrder), 0) + 1
                                       FROM dbo.MenuItem m
                                       WHERE m.MenuGroupPkid = @MenuGroupPkid) END,
                IsActive = @IsActive
            WHERE pkid = @Pkid;
            """;

        using var connection = connectionFactory.CreateConnection();
        using var transaction = await connection.OpenTransactionAsync(); // disposing it uncommitted rolls it back
        var groupIsActive = await LockGroupAsync(connection, transaction, request);
        if (groupIsActive is null)
        {
            return MenuItemWriteResult.GroupNotFound;
        }

        var before = await GetByIdAsync(connection, transaction, request.Pkid);
        if (before is null)
        {
            return MenuItemWriteResult.NotFound;
        }

        if (!MenuEditorProtection.Allows(before, request, groupIsActive.Value))
        {
            return MenuItemWriteResult.Protected;
        }

        try
        {
            await connection.ExecuteAsync(sql, Normalize(request), transaction);
        }
        catch (SqlException ex) when (SqlErrors.IsDuplicateKey(ex.Number))
        {
            return MenuItemWriteResult.RouteInUse; // UQ_MenuItem_Route
        }

        var after = (await GetByIdAsync(connection, transaction, request.Pkid))!;
        await audit.LogUpdateAsync(transaction, TableName, AuditedColumns.Of(before), AuditedColumns.Of(after));
        transaction.Commit();
        return MenuItemWriteResult.Done;
    }

    public async Task<MenuItemWriteResult> DeleteAsync(int pkid)
    {
        using var connection = connectionFactory.CreateConnection();
        using var transaction = await connection.OpenTransactionAsync();
        var deleted = await GetByIdAsync(connection, transaction, pkid);
        if (deleted is null)
        {
            return MenuItemWriteResult.NotFound;
        }

        if (deleted.IsProtected)
        {
            return MenuItemWriteResult.Protected;
        }

        // FK_AppRoleMenuItem_MenuItem cascades to the authorizations.
        await connection.ExecuteAsync("DELETE FROM dbo.MenuItem WHERE pkid = @Pkid;", new { Pkid = pkid }, transaction);
        await audit.LogDeleteAsync(transaction, TableName, AuditedColumns.Of(deleted));
        transaction.Commit();
        return MenuItemWriteResult.Done;
    }

    /// <summary>Keeps the group as it is until the commit. Returns its IsActive, or null when there is no such group.</summary>
    private static Task<bool?> LockGroupAsync(IDbConnection connection, IDbTransaction transaction, MenuItemRequest request) =>
        connection.QuerySingleOrDefaultAsync<bool?>(
            "SELECT g.IsActive FROM dbo.MenuGroup g WITH (UPDLOCK) WHERE g.pkid = @MenuGroupPkid",
            new { request.MenuGroupPkid }, transaction);

    /// <summary>In a transaction the item is locked until the commit: what is checked is what gets changed.</summary>
    private static Task<MenuItem?> GetByIdAsync(IDbConnection connection, IDbTransaction? transaction, int pkid) =>
        connection.QuerySingleOrDefaultAsync<MenuItem>(
            SelectSql + (transaction is null ? "" : " WITH (UPDLOCK)") + " WHERE i.pkid = @Pkid",
            new { Pkid = pkid, AuthRoles.Admin, MenuRoutes.MenuEditor }, transaction);

    private static object Normalize(MenuItemRequest r) => new
    {
        r.Pkid,
        MenuGroupPkid = r.MenuGroupPkid!.Value, // [Required]: the API has already refused null
        LabelEn = r.LabelEn.Trim(),
        LabelZh = r.LabelZh.Trim(),
        r.Route,
        r.Icon,
        IsActive = r.IsActive!.Value,
    };

    /// <summary>What the audit compares: the table's own columns only, not the calculated AuthorizedRoleCount and IsProtected.</summary>
    private sealed record AuditedColumns(
        int Pkid, int MenuGroupPkid, string LabelEn, string LabelZh, string Route, string Icon, int SortOrder, bool IsActive)
    {
        public static AuditedColumns Of(MenuItem i) =>
            new(i.Pkid, i.MenuGroupPkid, i.LabelEn, i.LabelZh, i.Route, i.Icon, i.SortOrder, i.IsActive);
    }
}
