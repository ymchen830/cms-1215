using CMS.API.Infrastructure;
using CMS.API.Models;
using Dapper;

namespace CMS.API.Repositories;

public class MenuItemRepository(IDbConnectionFactory connectionFactory) : IMenuItemRepository
{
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
}
