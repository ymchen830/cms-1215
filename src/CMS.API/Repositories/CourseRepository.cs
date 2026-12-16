using System.Data;
using CMS.API.Infrastructure;
using CMS.API.Models;
using Dapper;

namespace CMS.API.Repositories;

public class CourseRepository(IDbConnectionFactory connectionFactory, IRowAuditWriter audit) : ICourseRepository
{
    private const string TableName = "Course";

    // The three "Pkid" columns after the course columns are the multi-map split points
    // (Partner, CourseGroup, PublishStatus).
    private const string SelectSql = """
        SELECT c.pkid AS Pkid,
               c.Title,
               c.OfficialTitle,
               c.CourseId,
               c.ProdCourseId,
               c.FriendlyUrl,
               c.DisplayOrder,
               c.ScheduleOn,
               c.ScheduleOff,
               c.Hour,
               c.ListPrice,
               c.LearningCredit,
               c.Material,
               c.Objective,
               c.Target,
               c.Prerequisites,
               c.Outline,
               c.TowardCertOrExam,
               c.Note,
               c.OtherInfo,
               c.CanRepeat,
               (SELECT COUNT(*) FROM dbo.CourseFAQ x WHERE x.Course_pkid = c.pkid) AS FaqCount,
               (SELECT COUNT(*) FROM dbo.CourseRelatedLink x WHERE x.Course_pkid = c.pkid) AS RelatedLinkCount,
               (SELECT COUNT(*) FROM dbo.HotCourse x WHERE x.Course_pkid = c.pkid) AS HotCourseCount,
               (SELECT COUNT(*) FROM dbo.CourseInCertification x WHERE x.Course_pkid = c.pkid) AS CertificationCount,
               (SELECT COUNT(*) FROM dbo.CourseJobCategories x WHERE x.Course_pkid = c.pkid) AS JobCategoryCount,
               p.pkid AS Pkid,
               p.Name,
               g.pkid AS Pkid,
               g.Description,
               s.pkid AS Pkid,
               s.Description
        FROM dbo.Course c
        INNER JOIN dbo.Partner p ON p.pkid = c.Partner_pkid
        LEFT JOIN dbo.CourseGroup g ON g.pkid = c.CourseGroup_pkid
        INNER JOIN dbo.PublishStatus s ON s.pkid = c.PublishStatus_pkid
        """;

    private const string OrderBySql = " ORDER BY c.DisplayOrder ASC, c.pkid DESC";

    private const string SplitOn = "Pkid,Pkid,Pkid";

    public async Task<IEnumerable<Course>> GetAllAsync()
    {
        using var connection = connectionFactory.CreateConnection();
        return await QueryCoursesAsync(connection, SelectSql + OrderBySql, null);
    }

    public async Task<IEnumerable<Course>> QueryAsync(CourseQuery query)
    {
        var conditions = new List<string>();
        var parameters = new DynamicParameters();

        if (!string.IsNullOrWhiteSpace(query.Keyword))
        {
            conditions.Add("""
                (c.Title LIKE @Keyword
                 OR c.OfficialTitle LIKE @Keyword
                 OR c.CourseId LIKE @Keyword
                 OR c.ProdCourseId LIKE @Keyword
                 OR c.FriendlyUrl LIKE @Keyword)
                """);
            parameters.Add("Keyword", $"%{EscapeLike(query.Keyword.Trim())}%");
        }

        if (query.PartnerPkid.HasValue)
        {
            conditions.Add("c.Partner_pkid = @PartnerPkid");
            parameters.Add("PartnerPkid", query.PartnerPkid.Value);
        }

        if (query.CourseGroupPkid.HasValue)
        {
            conditions.Add("c.CourseGroup_pkid = @CourseGroupPkid");
            parameters.Add("CourseGroupPkid", query.CourseGroupPkid.Value);
        }

        if (query.PublishStatusPkid.HasValue)
        {
            conditions.Add("c.PublishStatus_pkid = @PublishStatusPkid");
            parameters.Add("PublishStatusPkid", query.PublishStatusPkid.Value);
        }

        if (query.CanRepeat.HasValue)
        {
            conditions.Add("c.CanRepeat = @CanRepeat");
            parameters.Add("CanRepeat", query.CanRepeat.Value);
        }

        AddDateRange(conditions, parameters, "c.ScheduleOn", "ScheduleOn", query.ScheduleOnFrom, query.ScheduleOnTo);
        AddDateRange(conditions, parameters, "c.ScheduleOff", "ScheduleOff", query.ScheduleOffFrom, query.ScheduleOffTo);

        var where = conditions.Count > 0 ? " WHERE " + string.Join(" AND ", conditions) : string.Empty;

        using var connection = connectionFactory.CreateConnection();
        return await QueryCoursesAsync(connection, SelectSql + where + OrderBySql, parameters);
    }

    public async Task<Course?> GetByIdAsync(int pkid)
    {
        using var connection = connectionFactory.CreateConnection();
        return await GetByIdAsync(connection, pkid);
    }

    public async Task<Course> CreateAsync(CourseRequest request)
    {
        const string sql = """
            INSERT INTO dbo.Course (Title, OfficialTitle, CourseId, ProdCourseId, FriendlyUrl, DisplayOrder,
                                    Partner_pkid, CourseGroup_pkid, PublishStatus_pkid, ScheduleOn, ScheduleOff,
                                    Hour, ListPrice, LearningCredit, Material, Objective, Target, Prerequisites,
                                    Outline, TowardCertOrExam, Note, OtherInfo, CanRepeat)
            VALUES (@Title, @OfficialTitle, @CourseId, @ProdCourseId, @FriendlyUrl, @DisplayOrder,
                    @PartnerPkid, @CourseGroupPkid, @PublishStatusPkid, @ScheduleOn, @ScheduleOff,
                    @Hour, @ListPrice, @LearningCredit, @Material, @Objective, @Target, @Prerequisites,
                    @Outline, @TowardCertOrExam, @Note, @OtherInfo, @CanRepeat);
            SELECT CAST(SCOPE_IDENTITY() AS int);
            """;

        using var connection = connectionFactory.CreateConnection();
        using var transaction = await connection.OpenTransactionAsync();
        var pkid = await connection.ExecuteScalarAsync<int>(sql, Normalize(request), transaction);
        var created = (await GetByIdAsync(connection, pkid, transaction))!;
        await audit.LogInsertAsync(transaction, TableName, created);
        transaction.Commit();
        return created;
    }

    public async Task<bool> UpdateAsync(CourseRequest request)
    {
        const string sql = """
            UPDATE dbo.Course
            SET Title = @Title,
                OfficialTitle = @OfficialTitle,
                CourseId = @CourseId,
                ProdCourseId = @ProdCourseId,
                FriendlyUrl = @FriendlyUrl,
                DisplayOrder = @DisplayOrder,
                Partner_pkid = @PartnerPkid,
                CourseGroup_pkid = @CourseGroupPkid,
                PublishStatus_pkid = @PublishStatusPkid,
                ScheduleOn = @ScheduleOn,
                ScheduleOff = @ScheduleOff,
                Hour = @Hour,
                ListPrice = @ListPrice,
                LearningCredit = @LearningCredit,
                Material = @Material,
                Objective = @Objective,
                Target = @Target,
                Prerequisites = @Prerequisites,
                Outline = @Outline,
                TowardCertOrExam = @TowardCertOrExam,
                Note = @Note,
                OtherInfo = @OtherInfo,
                CanRepeat = @CanRepeat
            WHERE pkid = @Pkid;
            """;

        using var connection = connectionFactory.CreateConnection();
        using var transaction = await connection.OpenTransactionAsync();
        var before = await GetByIdAsync(connection, request.Pkid, transaction);
        if (before is null || await connection.ExecuteAsync(sql, Normalize(request), transaction) == 0)
        {
            return false; // disposing the uncommitted transaction rolls it back
        }

        var after = (await GetByIdAsync(connection, request.Pkid, transaction))!;
        await audit.LogUpdateAsync(transaction, TableName, before, after);
        transaction.Commit();
        return true;
    }

    public async Task<bool> DeleteAsync(int pkid)
    {
        using var connection = connectionFactory.CreateConnection();
        using var transaction = await connection.OpenTransactionAsync();
        var deleted = await GetByIdAsync(connection, pkid, transaction);
        if (deleted is null || await connection.ExecuteAsync(
                "DELETE FROM dbo.Course WHERE pkid = @Pkid;", new { Pkid = pkid }, transaction) == 0)
        {
            return false;
        }

        await audit.LogDeleteAsync(transaction, TableName, deleted);
        transaction.Commit();
        return true;
    }

    private static async Task<IEnumerable<Course>> QueryCoursesAsync(
        IDbConnection connection, string sql, object? parameters, IDbTransaction? transaction = null) =>
        await connection.QueryAsync<Course, PartnerLookup, CourseGroupLookup?, PublishStatusLookup, Course>(
            sql,
            (course, partner, courseGroup, publishStatus) =>
            {
                course.Partner = partner;
                course.CourseGroup = courseGroup;
                course.PublishStatus = publishStatus;
                return course;
            },
            parameters,
            transaction,
            splitOn: SplitOn);

    private static async Task<Course?> GetByIdAsync(IDbConnection connection, int pkid, IDbTransaction? transaction = null) =>
        (await QueryCoursesAsync(connection, SelectSql + " WHERE c.pkid = @Pkid", new { Pkid = pkid }, transaction))
        .FirstOrDefault();

    private static void AddDateRange(
        List<string> conditions, DynamicParameters parameters, string column, string name, DateOnly? from, DateOnly? to)
    {
        if (from.HasValue)
        {
            conditions.Add($"{column} >= @{name}From");
            parameters.Add($"{name}From", from.Value.ToDateTime(TimeOnly.MinValue), System.Data.DbType.Date);
        }

        if (to.HasValue)
        {
            conditions.Add($"{column} <= @{name}To");
            parameters.Add($"{name}To", to.Value.ToDateTime(TimeOnly.MinValue), System.Data.DbType.Date);
        }
    }

    /// <summary>Saves blank optional text as NULL and trims the required text.</summary>
    private static object Normalize(CourseRequest r) => new
    {
        r.Pkid,
        Title = r.Title.Trim(),
        OfficialTitle = Blank(r.OfficialTitle),
        CourseId = r.CourseId.Trim(),
        ProdCourseId = r.ProdCourseId.Trim(),
        FriendlyUrl = r.FriendlyUrl.Trim(),
        r.DisplayOrder,
        r.PartnerPkid,
        r.CourseGroupPkid,
        r.PublishStatusPkid,
        r.ScheduleOn,
        r.ScheduleOff,
        r.Hour,
        r.ListPrice,
        r.LearningCredit,
        Material = Blank(r.Material),
        Objective = Blank(r.Objective),
        Target = Blank(r.Target),
        Prerequisites = Blank(r.Prerequisites),
        Outline = Blank(r.Outline),
        TowardCertOrExam = Blank(r.TowardCertOrExam),
        Note = Blank(r.Note),
        OtherInfo = Blank(r.OtherInfo),
        r.CanRepeat,
    };

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string EscapeLike(string value) =>
        value.Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]");
}
