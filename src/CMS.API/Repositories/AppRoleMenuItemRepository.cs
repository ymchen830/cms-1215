using CMS.API.Infrastructure;
using CMS.API.Models;
using Dapper;

namespace CMS.API.Repositories;

public class AppRoleMenuItemRepository(IDbConnectionFactory connectionFactory) : IAppRoleMenuItemRepository
{
    private const string SelectSql = """
        SELECT a.RoleId,
               a.MenuItemPkid
        FROM dbo.AppRoleMenuItem a
        """;

    public async Task<IEnumerable<AppRoleMenuItem>> GetAllAsync()
    {
        using var connection = connectionFactory.CreateConnection();
        return await connection.QueryAsync<AppRoleMenuItem>(SelectSql);
    }
}
