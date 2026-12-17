using System.Data;
using CMS.API.Infrastructure;
using CMS.API.Models;
using Dapper;
using Microsoft.Data.SqlClient;

namespace CMS.API.Repositories;

/// <summary>
/// Locks are taken in this order, by whichever method needs them: the menu group an item is saved in, menu items, an
/// item's grants (dbo.AppRoleMenuItem). Thus the group cannot be deactivated or deleted halfway, and no other save or
/// reorder can take or renumber the last place meanwhile. MenuGroupRepository (group, then items) and
/// AppRoleMenuItemRepository (items, then grants) keep to the same order, to wait for each other instead of deadlocking.
/// The items of a group are found through PK_MenuItem, so that they are locked as rows and by pkid.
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

    private const string SelectByIdSql = SelectSql + " WHERE i.pkid = @Pkid";

    /// <summary>The same row, locked until the commit (UPDLOCK).</summary>
    private const string SelectByIdLockedSql = SelectSql + " WITH (UPDLOCK) WHERE i.pkid = @Pkid";

    private const string SaveSortOrderSql = "UPDATE dbo.MenuItem SET SortOrder = @SortOrder WHERE pkid = @Pkid;";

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
            VALUES (@MenuGroupPkid, @LabelEn, @LabelZh, @Route, @Icon, @SortOrder, @IsActive);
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

        var lastPlace = await LockLastPlaceAsync(connection, transaction, request);
        int pkid;
        try
        {
            pkid = await connection.ExecuteScalarAsync<int>(sql, Normalize(request, lastPlace), transaction);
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
        const string sql = """
            UPDATE dbo.MenuItem
            SET MenuGroupPkid = @MenuGroupPkid,
                LabelEn = @LabelEn,
                LabelZh = @LabelZh,
                Route = @Route,
                Icon = @Icon,
                SortOrder = @SortOrder,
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

        // Before the item, also when it turns out not to move: a reorder locks the group's items by pkid, so holding
        // this one while asking for the others could deadlock with it.
        var lastPlace = await LockLastPlaceAsync(connection, transaction, request);
        var before = await GetByIdAsync(connection, transaction, request.Pkid.GetValueOrDefault());
        if (before is null)
        {
            return MenuItemWriteResult.NotFound;
        }

        if (!MenuEditorProtection.Allows(before, request, groupIsActive.Value))
        {
            return MenuItemWriteResult.Protected;
        }

        var place = before.MenuGroupPkid == request.MenuGroupPkid ? before.SortOrder : lastPlace;
        try
        {
            await connection.ExecuteAsync(sql, Normalize(request, place), transaction);
        }
        catch (SqlException ex) when (SqlErrors.IsDuplicateKey(ex.Number))
        {
            return MenuItemWriteResult.RouteInUse; // UQ_MenuItem_Route
        }

        var after = (await GetByIdAsync(connection, transaction, request.Pkid.GetValueOrDefault()))!;
        await audit.LogUpdateAsync(transaction, TableName, AuditedColumns.Of(before), AuditedColumns.Of(after));
        transaction.Commit();
        return MenuItemWriteResult.Done;
    }

    public async Task<bool> ReorderAsync(int menuGroupPkid, IReadOnlyList<int> pkids)
    {
        // Locks the items until the commit, and the gaps between them: none can be added to the group, deleted or
        // moved meanwhile. The group itself is not locked, so this never waits for a group while holding items.
        const string sql = """
            SELECT pkid AS Pkid, SortOrder
            FROM dbo.MenuItem WITH (UPDLOCK, HOLDLOCK, INDEX(PK_MenuItem))
            WHERE MenuGroupPkid = @MenuGroupPkid;
            """;

        using var connection = connectionFactory.CreateConnection();
        using var transaction = await connection.OpenTransactionAsync();
        var current = await connection.QueryAsync<MenuOrder.Row>(sql, new { MenuGroupPkid = menuGroupPkid }, transaction);
        if (!await MenuOrder.SaveAsync(transaction, audit, TableName, SaveSortOrderSql, current, pkids))
        {
            return false; // disposing the uncommitted transaction rolls it back
        }

        transaction.Commit();
        return true;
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

    /// <summary>
    /// The place after the group's items. Locks them and the gaps between them until the commit, like ReorderAsync,
    /// so that the place is still the last one when it is taken.
    /// </summary>
    private static Task<int> LockLastPlaceAsync(IDbConnection connection, IDbTransaction transaction, MenuItemRequest request) =>
        connection.ExecuteScalarAsync<int>(
            """
            SELECT ISNULL(MAX(m.SortOrder), 0) + 1
            FROM dbo.MenuItem m WITH (UPDLOCK, HOLDLOCK, INDEX(PK_MenuItem))
            WHERE m.MenuGroupPkid = @MenuGroupPkid;
            """,
            new { request.MenuGroupPkid }, transaction);

    /// <summary>In a transaction the item is locked until the commit: what is checked is what gets changed.</summary>
    private static Task<MenuItem?> GetByIdAsync(IDbConnection connection, IDbTransaction? transaction, int pkid) =>
        connection.QuerySingleOrDefaultAsync<MenuItem>(
            transaction is null ? SelectByIdSql : SelectByIdLockedSql,
            new { Pkid = pkid, AuthRoles.Admin, MenuRoutes.MenuEditor }, transaction);

    private static object Normalize(MenuItemRequest r, int sortOrder) => new
    {
        Pkid = r.Pkid.GetValueOrDefault(),
        MenuGroupPkid = r.MenuGroupPkid!.Value, // [Required]: the API has already refused null
        LabelEn = r.LabelEn.Trim(),
        LabelZh = r.LabelZh.Trim(),
        r.Route,
        r.Icon,
        SortOrder = sortOrder,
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
