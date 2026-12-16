using CMS.API.Infrastructure;
using CMS.API.Models;
using Dapper;

namespace CMS.API.Repositories;

public class MenuGroupRepository(IDbConnectionFactory connectionFactory) : IMenuGroupRepository
{
    private const string SelectSql = """
        SELECT g.pkid AS Pkid,
               g.LabelEn,
               g.LabelZh,
               g.Icon,
               g.SortOrder,
               g.IsActive,
               (SELECT COUNT(*) FROM dbo.MenuItem i WHERE i.MenuGroupPkid = g.pkid) AS ItemCount,
               CAST(CASE WHEN EXISTS (SELECT 1 FROM dbo.MenuItem i WHERE i.MenuGroupPkid = g.pkid AND i.Route = @MenuEditor)
                         THEN 1 ELSE 0 END AS bit) AS IsProtected
        FROM dbo.MenuGroup g
        """;

    public async Task<IEnumerable<MenuGroup>> GetAllAsync()
    {
        using var connection = connectionFactory.CreateConnection();
        return await connection.QueryAsync<MenuGroup>(SelectSql, new { MenuRoutes.MenuEditor });
    }

    public async Task<MenuGroup?> GetByIdAsync(int pkid)
    {
        using var connection = connectionFactory.CreateConnection();
        return await connection.QuerySingleOrDefaultAsync<MenuGroup>(
            SelectSql + " WHERE g.pkid = @Pkid", new { Pkid = pkid, MenuRoutes.MenuEditor });
    }
}
