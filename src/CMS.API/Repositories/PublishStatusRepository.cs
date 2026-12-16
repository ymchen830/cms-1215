using System.Data;
using CMS.API.Infrastructure;
using CMS.API.Models;
using Dapper;

namespace CMS.API.Repositories;

public class PublishStatusRepository(IDbConnectionFactory connectionFactory, IRowAuditWriter audit) : IPublishStatusRepository
{
    private const string TableName = "PublishStatus";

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
        return await GetByIdAsync(connection, null, pkid);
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
        using var transaction = await connection.OpenTransactionAsync();
        await connection.ExecuteAsync(sql, request, transaction);
        var created = (await GetByIdAsync(connection, transaction, request.Pkid!.Value))!;
        await audit.LogInsertAsync(transaction, TableName, created);
        transaction.Commit();
        return created;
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

        if (request.Pkid is not { } pkid)
        {
            return false;
        }

        using var connection = connectionFactory.CreateConnection();
        using var transaction = await connection.OpenTransactionAsync();
        var before = await GetByIdAsync(connection, transaction, pkid);
        if (before is null || await connection.ExecuteAsync(sql, request, transaction) == 0)
        {
            return false; // disposing the uncommitted transaction rolls it back
        }

        var after = (await GetByIdAsync(connection, transaction, pkid))!;
        await audit.LogUpdateAsync(transaction, TableName, before, after);
        transaction.Commit();
        return true;
    }

    public async Task<bool> DeleteAsync(byte pkid)
    {
        using var connection = connectionFactory.CreateConnection();
        using var transaction = await connection.OpenTransactionAsync();
        var deleted = await GetByIdAsync(connection, transaction, pkid);
        if (deleted is null || await connection.ExecuteAsync(
                "DELETE FROM dbo.PublishStatus WHERE pkid = @Pkid;", new { Pkid = pkid }, transaction) == 0)
        {
            return false;
        }

        await audit.LogDeleteAsync(transaction, TableName, deleted);
        transaction.Commit();
        return true;
    }

    private static Task<PublishStatus?> GetByIdAsync(IDbConnection connection, IDbTransaction? transaction, byte pkid) =>
        connection.QuerySingleOrDefaultAsync<PublishStatus>(SelectSql + " WHERE s.pkid = @Pkid", new { Pkid = pkid }, transaction);

    private static string EscapeLike(string value) =>
        value.Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]");
}
