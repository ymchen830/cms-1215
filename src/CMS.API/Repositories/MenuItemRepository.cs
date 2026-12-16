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
               i.IsActive
        FROM dbo.MenuItem i
        """;

    public async Task<IEnumerable<MenuItem>> GetAllAsync()
    {
        using var connection = connectionFactory.CreateConnection();
        return await connection.QueryAsync<MenuItem>(SelectSql);
    }
}
