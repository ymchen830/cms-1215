using CMS.API.Infrastructure;
using CMS.API.Models;
using Dapper;

namespace CMS.API.Repositories;

public class PublishStatusRepository(IDbConnectionFactory connectionFactory) : IPublishStatusRepository
{
    private const string SelectSql = """
        SELECT s.pkid AS Pkid,
               s.Description,
               s.IsDraft,
               s.IsPublished,
               s.IsDiscontinued,
               (SELECT COUNT(*) FROM dbo.Course c WHERE c.PublishStatus_pkid = s.pkid) AS CourseCount,
               (SELECT COUNT(*) FROM dbo.Promotion2 p WHERE p.PublishStatus_pkid = s.pkid) AS Promotion2Count
        FROM dbo.PublishStatus s
        """;

    private const string OrderBySql = " ORDER BY s.pkid ASC";

    public async Task<IEnumerable<PublishStatus>> GetAllAsync()
    {
        using var connection = connectionFactory.CreateConnection();
        return await connection.QueryAsync<PublishStatus>(SelectSql + OrderBySql);
    }

    public async Task<IEnumerable<PublishStatus>> QueryAsync(PublishStatusQuery query)
    {
        var conditions = new List<string>();
        var parameters = new DynamicParameters();

        if (!string.IsNullOrWhiteSpace(query.Keyword))
        {
            conditions.Add("s.Description LIKE @Keyword");
            parameters.Add("Keyword", $"%{EscapeLike(query.Keyword.Trim())}%");
        }

        if (query.IsDraft.HasValue)
        {
            conditions.Add("s.IsDraft = @IsDraft");
            parameters.Add("IsDraft", query.IsDraft.Value);
        }

        if (query.IsPublished.HasValue)
        {
            conditions.Add("s.IsPublished = @IsPublished");
            parameters.Add("IsPublished", query.IsPublished.Value);
        }

        if (query.IsDiscontinued.HasValue)
        {
            conditions.Add("s.IsDiscontinued = @IsDiscontinued");
            parameters.Add("IsDiscontinued", query.IsDiscontinued.Value);
        }

        var where = conditions.Count > 0 ? " WHERE " + string.Join(" AND ", conditions) : string.Empty;

        using var connection = connectionFactory.CreateConnection();
        return await connection.QueryAsync<PublishStatus>(SelectSql + where + OrderBySql, parameters);
    }

    public async Task<PublishStatus?> GetByIdAsync(byte pkid)
    {
        using var connection = connectionFactory.CreateConnection();
        return await connection.QuerySingleOrDefaultAsync<PublishStatus>(
            SelectSql + " WHERE s.pkid = @Pkid", new { Pkid = pkid });
    }

    public async Task<IEnumerable<PublishStatusLookup>> GetLookupAsync()
    {
        using var connection = connectionFactory.CreateConnection();
        return await connection.QueryAsync<PublishStatusLookup>(
            "SELECT s.pkid AS Pkid, s.Description FROM dbo.PublishStatus s ORDER BY s.pkid ASC");
    }

    public async Task<PublishStatus> CreateAsync(PublishStatusRequest request)
    {
        const string sql = """
            INSERT INTO dbo.PublishStatus (pkid, Description, IsDraft, IsPublished, IsDiscontinued)
            VALUES (@Pkid, @Description, @IsDraft, @IsPublished, @IsDiscontinued);
            """;

        using var connection = connectionFactory.CreateConnection();
        await connection.ExecuteAsync(sql, request);
        return await connection.QuerySingleAsync<PublishStatus>(
            SelectSql + " WHERE s.pkid = @Pkid", new { request.Pkid });
    }

    public async Task<bool> UpdateAsync(PublishStatusRequest request)
    {
        const string sql = """
            UPDATE dbo.PublishStatus
            SET Description = @Description,
                IsDraft = @IsDraft,
                IsPublished = @IsPublished,
                IsDiscontinued = @IsDiscontinued
            WHERE pkid = @Pkid;
            """;

        using var connection = connectionFactory.CreateConnection();
        return await connection.ExecuteAsync(sql, request) > 0;
    }

    public async Task<bool> DeleteAsync(byte pkid)
    {
        using var connection = connectionFactory.CreateConnection();
        return await connection.ExecuteAsync(
            "DELETE FROM dbo.PublishStatus WHERE pkid = @Pkid;", new { Pkid = pkid }) > 0;
    }

    private static string EscapeLike(string value) =>
        value.Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]");
}
