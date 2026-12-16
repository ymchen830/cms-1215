using System.Data;
using CMS.API.Infrastructure;
using CMS.API.Models;
using Dapper;

namespace CMS.API.Repositories;

public class CourseGroupRepository(IDbConnectionFactory connectionFactory, IRowAuditWriter audit) : ICourseGroupRepository
{
    private const string TableName = "CourseGroup";

    private const string SelectSql = """
        SELECT g.pkid AS Pkid,
               g.Description,
               (SELECT COUNT(*) FROM dbo.Course c WHERE c.CourseGroup_pkid = g.pkid) AS CourseCount,
               (SELECT COUNT(*) FROM dbo.PartnerCourseGroup pg WHERE pg.CourseGroup_pkid = g.pkid) AS PartnerCourseGroupCount
        FROM dbo.CourseGroup g
        """;

    private const string OrderBySql = " ORDER BY g.pkid ASC";

    public async Task<IEnumerable<CourseGroup>> GetAllAsync()
    {
        using var connection = connectionFactory.CreateConnection();
        return await connection.QueryAsync<CourseGroup>(SelectSql + OrderBySql);
    }

    public async Task<IEnumerable<CourseGroup>> QueryAsync(CourseGroupQuery query)
    {
        var conditions = new List<string>();
        var parameters = new DynamicParameters();

        if (!string.IsNullOrWhiteSpace(query.Keyword))
        {
            conditions.Add("g.Description LIKE @Keyword");
            parameters.Add("Keyword", $"%{EscapeLike(query.Keyword.Trim())}%");
        }

        var where = conditions.Count > 0 ? " WHERE " + string.Join(" AND ", conditions) : string.Empty;

        using var connection = connectionFactory.CreateConnection();
        return await connection.QueryAsync<CourseGroup>(SelectSql + where + OrderBySql, parameters);
    }

    public async Task<CourseGroup?> GetByIdAsync(short pkid)
    {
        using var connection = connectionFactory.CreateConnection();
        return await GetByIdAsync(connection, null, pkid);
    }

    public async Task<IEnumerable<CourseGroupLookup>> GetLookupAsync()
    {
        using var connection = connectionFactory.CreateConnection();
        return await connection.QueryAsync<CourseGroupLookup>(
            "SELECT g.pkid AS Pkid, g.Description FROM dbo.CourseGroup g ORDER BY g.pkid ASC");
    }

    public async Task<CourseGroup> CreateAsync(CourseGroupRequest request)
    {
        const string sql = """
            INSERT INTO dbo.CourseGroup (Description) VALUES (@Description);
            SELECT CAST(SCOPE_IDENTITY() AS smallint);
            """;

        using var connection = connectionFactory.CreateConnection();
        using var transaction = await connection.OpenTransactionAsync();
        var pkid = await connection.ExecuteScalarAsync<short>(sql, new { request.Description }, transaction);
        var created = (await GetByIdAsync(connection, transaction, pkid))!;
        await audit.LogInsertAsync(transaction, TableName, created);
        transaction.Commit();
        return created;
    }

    public async Task<bool> UpdateAsync(CourseGroupRequest request)
    {
        const string sql = "UPDATE dbo.CourseGroup SET Description = @Description WHERE pkid = @Pkid;";

        using var connection = connectionFactory.CreateConnection();
        using var transaction = await connection.OpenTransactionAsync();
        var before = await GetByIdAsync(connection, transaction, request.Pkid);
        if (before is null
            || await connection.ExecuteAsync(sql, new { request.Pkid, request.Description }, transaction) == 0)
        {
            return false; // disposing the uncommitted transaction rolls it back
        }

        var after = (await GetByIdAsync(connection, transaction, request.Pkid))!;
        await audit.LogUpdateAsync(transaction, TableName, before, after);
        transaction.Commit();
        return true;
    }

    public async Task<bool> DeleteAsync(short pkid)
    {
        using var connection = connectionFactory.CreateConnection();
        using var transaction = await connection.OpenTransactionAsync();
        var deleted = await GetByIdAsync(connection, transaction, pkid);
        if (deleted is null || await connection.ExecuteAsync(
                "DELETE FROM dbo.CourseGroup WHERE pkid = @Pkid;", new { Pkid = pkid }, transaction) == 0)
        {
            return false;
        }

        await audit.LogDeleteAsync(transaction, TableName, deleted);
        transaction.Commit();
        return true;
    }

    private static Task<CourseGroup?> GetByIdAsync(IDbConnection connection, IDbTransaction? transaction, short pkid) =>
        connection.QuerySingleOrDefaultAsync<CourseGroup>(SelectSql + " WHERE g.pkid = @Pkid", new { Pkid = pkid }, transaction);

    private static string EscapeLike(string value) =>
        value.Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]");
}
