using System.Data;
using CMS.API.Infrastructure;
using CMS.API.Models;
using Dapper;

namespace CMS.API.Repositories;

public class PartnerRepository(IDbConnectionFactory connectionFactory, IRowAuditWriter audit) : IPartnerRepository
{
    private const string TableName = "Partner";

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
        return await GetByIdAsync(connection, null, pkid);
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
        using var transaction = await connection.OpenTransactionAsync();
        var pkid = await connection.ExecuteScalarAsync<short>(sql, Normalize(request), transaction);
        var created = (await GetByIdAsync(connection, transaction, pkid))!;
        await audit.LogInsertAsync(transaction, TableName, created);
        transaction.Commit();
        return created;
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
        using var transaction = await connection.OpenTransactionAsync();
        var before = await GetByIdAsync(connection, transaction, request.Pkid);
        if (before is null || await connection.ExecuteAsync(sql, Normalize(request), transaction) == 0)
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
                "DELETE FROM dbo.Partner WHERE pkid = @Pkid;", new { Pkid = pkid }, transaction) == 0)
        {
            return false;
        }

        await audit.LogDeleteAsync(transaction, TableName, deleted);
        transaction.Commit();
        return true;
    }

    private static Task<Partner?> GetByIdAsync(IDbConnection connection, IDbTransaction? transaction, short pkid) =>
        connection.QuerySingleOrDefaultAsync<Partner>(SelectSql + " WHERE p.pkid = @Pkid", new { Pkid = pkid }, transaction);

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
