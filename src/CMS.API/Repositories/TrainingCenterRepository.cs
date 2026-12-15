using CMS.API.Infrastructure;
using CMS.API.Models;
using Dapper;

namespace CMS.API.Repositories;

public class TrainingCenterRepository(IDbConnectionFactory connectionFactory) : ITrainingCenterRepository
{
    public async Task<IEnumerable<TrainingCenterLookup>> GetLookupAsync()
    {
        const string sql = """
            SELECT pkid AS Pkid, Name
            FROM dbo.TrainingCenter
            ORDER BY DisplayOrder ASC, pkid ASC
            """;

        using var connection = connectionFactory.CreateConnection();
        return await connection.QueryAsync<TrainingCenterLookup>(sql);
    }
}
