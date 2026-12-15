using CMS.API.Infrastructure;
using CMS.API.Models;
using Dapper;

namespace CMS.API.Repositories;

public class Promotion2Repository(IDbConnectionFactory connectionFactory) : IPromotion2Repository
{
    private const string Columns = "pkid AS Pkid, PromoCode, Topic, Description";

    public async Task<IEnumerable<Promotion2Lookup>> SearchLookupAsync(string? keyword, int max)
    {
        var code = keyword?.Trim() ?? string.Empty;
        var sql = $"""
            SELECT TOP (@Max) {Columns}
            FROM dbo.Promotion2
            WHERE @Code = N'' OR PromoCode LIKE @Pattern
            ORDER BY CASE WHEN PromoCode = @Code THEN 0 ELSE 1 END, pkid DESC
            """;

        using var connection = connectionFactory.CreateConnection();
        return await connection.QueryAsync<Promotion2Lookup>(
            sql, new { Max = max, Code = code, Pattern = $"%{EscapeLike(code)}%" });
    }

    public async Task<Promotion2Lookup?> GetLookupByIdAsync(int pkid)
    {
        using var connection = connectionFactory.CreateConnection();
        return await connection.QuerySingleOrDefaultAsync<Promotion2Lookup>(
            $"SELECT {Columns} FROM dbo.Promotion2 WHERE pkid = @Pkid", new { Pkid = pkid });
    }

    private static string EscapeLike(string value) =>
        value.Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]");
}
