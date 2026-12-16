using System.Globalization;
using CMS.API.Infrastructure;
using CMS.API.Models;
using Dapper;

namespace CMS.API.Repositories;

public class RowAuditRepository(IDbConnectionFactory connectionFactory) : IRowAuditRepository
{
    public async Task<IEnumerable<RowAuditEntry>> GetHistoryAsync(string tableName, int pkid)
    {
        // pkid breaks ties: rows written in the same instant still come back newest first.
        const string sql = """
            SELECT a.[DateTime],
                   a.UserName,
                   a.ActionType,
                   a.ActionDesc
            FROM dbo.RowAudit a
            WHERE a.TableName = @TableName
              AND a.PrimaryKeyValues = @PrimaryKeyValues
            ORDER BY a.[DateTime] DESC, a.pkid DESC;
            """;

        using var connection = connectionFactory.CreateConnection();
        return await connection.QueryAsync<RowAuditEntry>(sql, new
        {
            TableName = new DbString { Value = tableName, IsAnsi = true, Length = 50 },
            PrimaryKeyValues = new DbString { Value = pkid.ToString(CultureInfo.InvariantCulture), Length = 100 },
        });
    }
}
