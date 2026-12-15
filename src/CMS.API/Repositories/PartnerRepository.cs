using CMS.API.Infrastructure;
using CMS.API.Models;
using Dapper;

namespace CMS.API.Repositories;

public class PartnerRepository(IDbConnectionFactory connectionFactory) : IPartnerRepository
{
    private const string SelectSql = """
        SELECT p.pkid AS Pkid,
               p.Name,
               p.AppKey,
               p.NameOnPartnerMenu,
               p.NameOnCourseDetailPage,
               p.DisplayOrder,
               p.ImageFilename,
               (SELECT COUNT(*) FROM dbo.Course c WHERE c.Partner_pkid = p.pkid) AS CourseCount,
               (SELECT COUNT(*) FROM dbo.Certification ce WHERE ce.Partner_pkid = p.pkid) AS CertificationCount,
               (SELECT COUNT(*) FROM dbo.PartnerCourseGroup g WHERE g.Partner_pkid = p.pkid) AS PartnerCourseGroupCount
        FROM dbo.Partner p
        """;

    private const string OrderBySql = " ORDER BY p.DisplayOrder ASC, p.pkid ASC";

    public async Task<IEnumerable<Partner>> GetAllAsync()
    {
        using var connection = connectionFactory.CreateConnection();
        return await connection.QueryAsync<Partner>(SelectSql + OrderBySql);
    }

    public async Task<IEnumerable<Partner>> QueryAsync(PartnerQuery query)
    {
        var conditions = new List<string>();
        var parameters = new DynamicParameters();

        if (!string.IsNullOrWhiteSpace(query.Keyword))
        {
            conditions.Add("""
                (p.Name LIKE @Keyword
                 OR p.AppKey LIKE @Keyword
                 OR p.NameOnPartnerMenu LIKE @Keyword
                 OR p.NameOnCourseDetailPage LIKE @Keyword
                 OR p.ImageFilename LIKE @Keyword)
                """);
            parameters.Add("Keyword", $"%{EscapeLike(query.Keyword.Trim())}%");
        }

        var where = conditions.Count > 0 ? " WHERE " + string.Join(" AND ", conditions) : string.Empty;

        using var connection = connectionFactory.CreateConnection();
        return await connection.QueryAsync<Partner>(SelectSql + where + OrderBySql, parameters);
    }

    public async Task<Partner?> GetByIdAsync(short pkid)
    {
        using var connection = connectionFactory.CreateConnection();
        return await connection.QuerySingleOrDefaultAsync<Partner>(
            SelectSql + " WHERE p.pkid = @Pkid", new { Pkid = pkid });
    }

    public async Task<IEnumerable<PartnerLookup>> GetLookupAsync()
    {
        using var connection = connectionFactory.CreateConnection();
        return await connection.QueryAsync<PartnerLookup>(
            "SELECT p.pkid AS Pkid, p.Name FROM dbo.Partner p ORDER BY p.DisplayOrder ASC, p.pkid ASC");
    }

    public async Task<Partner> CreateAsync(PartnerRequest request)
    {
        const string sql = """
            INSERT INTO dbo.Partner (Name, AppKey, NameOnPartnerMenu, NameOnCourseDetailPage, DisplayOrder, ImageFilename)
            VALUES (@Name, @AppKey, @NameOnPartnerMenu, @NameOnCourseDetailPage, @DisplayOrder, @ImageFilename);
            SELECT CAST(SCOPE_IDENTITY() AS smallint);
            """;

        using var connection = connectionFactory.CreateConnection();
        var pkid = await connection.ExecuteScalarAsync<short>(sql, Normalize(request));
        return await connection.QuerySingleAsync<Partner>(SelectSql + " WHERE p.pkid = @Pkid", new { Pkid = pkid });
    }

    public async Task<bool> UpdateAsync(PartnerRequest request)
    {
        const string sql = """
            UPDATE dbo.Partner
            SET Name = @Name,
                AppKey = @AppKey,
                NameOnPartnerMenu = @NameOnPartnerMenu,
                NameOnCourseDetailPage = @NameOnCourseDetailPage,
                DisplayOrder = @DisplayOrder,
                ImageFilename = @ImageFilename
            WHERE pkid = @Pkid;
            """;

        using var connection = connectionFactory.CreateConnection();
        return await connection.ExecuteAsync(sql, Normalize(request)) > 0;
    }

    public async Task<bool> DeleteAsync(short pkid)
    {
        using var connection = connectionFactory.CreateConnection();
        return await connection.ExecuteAsync(
            "DELETE FROM dbo.Partner WHERE pkid = @Pkid;", new { Pkid = pkid }) > 0;
    }

    /// <summary>Saves a blank ImageFilename as NULL.</summary>
    private static object Normalize(PartnerRequest r) => new
    {
        r.Pkid,
        r.Name,
        r.AppKey,
        r.NameOnPartnerMenu,
        r.NameOnCourseDetailPage,
        r.DisplayOrder,
        ImageFilename = string.IsNullOrWhiteSpace(r.ImageFilename) ? null : r.ImageFilename.Trim(),
    };

    private static string EscapeLike(string value) =>
        value.Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]");
}
