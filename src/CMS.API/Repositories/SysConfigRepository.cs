using CMS.API.Infrastructure;
using Dapper;

namespace CMS.API.Repositories;

public class SysConfigRepository(IDbConnectionFactory connectionFactory) : ISysConfigRepository
{
    public async Task<string?> GetValueAsync(string configKey)
    {
        using var connection = connectionFactory.CreateConnection();
        return await connection.QuerySingleOrDefaultAsync<string?>(
            "SELECT configValue FROM dbo.SysConfig WHERE configKey = @ConfigKey;", new { ConfigKey = configKey });
    }
}
