using CMS.API.Infrastructure;
using CMS.API.Models;
using Dapper;

namespace CMS.API.Repositories;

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
        return await connection.QuerySingleOrDefaultAsync<MenuItem>(
            SelectSql + " WHERE i.pkid = @Pkid", new { Pkid = pkid, AuthRoles.Admin, MenuRoutes.MenuEditor });
    }

    public async Task<bool> ReorderAsync(int menuGroupPkid, IReadOnlyList<int> pkids)
    {
        // Locks the items until the commit, and the gaps between them: none can be added to the group, deleted or
        // moved meanwhile. The group itself is not locked, so this cannot deadlock with a change of the group.
        const string sql = """
            SELECT pkid AS Pkid, SortOrder
            FROM dbo.MenuItem WITH (UPDLOCK, HOLDLOCK)
            WHERE MenuGroupPkid = @MenuGroupPkid;
            """;

        using var connection = connectionFactory.CreateConnection();
        using var transaction = await connection.OpenTransactionAsync();
        var current = await connection.QueryAsync<MenuOrder.Row>(sql, new { MenuGroupPkid = menuGroupPkid }, transaction);
        if (!await MenuOrder.SaveAsync(transaction, audit, TableName, current, pkids))
        {
            return false; // disposing the uncommitted transaction rolls it back
        }

        transaction.Commit();
        return true;
    }
}
