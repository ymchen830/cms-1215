using CMS.API.Infrastructure;
using CMS.API.Models;
using Dapper;

namespace CMS.API.Repositories;

public class CourseGroupRepository(IDbConnectionFactory connectionFactory) : ICourseGroupRepository
{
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
        return await connection.QuerySingleOrDefaultAsync<CourseGroup>(
            SelectSql + " WHERE g.pkid = @Pkid", new { Pkid = pkid });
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
        var pkid = await connection.ExecuteScalarAsync<short>(sql, new { request.Description });
        return await connection.QuerySingleAsync<CourseGroup>(SelectSql + " WHERE g.pkid = @Pkid", new { Pkid = pkid });
    }

    public async Task<bool> UpdateAsync(CourseGroupRequest request)
    {
        const string sql = "UPDATE dbo.CourseGroup SET Description = @Description WHERE pkid = @Pkid;";

        using var connection = connectionFactory.CreateConnection();
        return await connection.ExecuteAsync(sql, new { request.Pkid, request.Description }) > 0;
    }

    public async Task<bool> DeleteAsync(short pkid)
    {
        using var connection = connectionFactory.CreateConnection();
        return await connection.ExecuteAsync(
            "DELETE FROM dbo.CourseGroup WHERE pkid = @Pkid;", new { Pkid = pkid }) > 0;
    }

    private static string EscapeLike(string value) =>
        value.Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]");
}
