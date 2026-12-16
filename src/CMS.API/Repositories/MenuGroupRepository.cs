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
               g.IsActive
        FROM dbo.MenuGroup g
        """;

    public async Task<IEnumerable<MenuGroup>> GetAllAsync()
    {
        using var connection = connectionFactory.CreateConnection();
        return await connection.QueryAsync<MenuGroup>(SelectSql);
    }
}
