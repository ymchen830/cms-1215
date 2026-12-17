using System.Data;
using CMS.API.Infrastructure;
using CMS.API.Models;
using Dapper;

namespace CMS.API.Repositories;

public class FeaturedPromoItemRepository(IDbConnectionFactory connectionFactory, IRowAuditWriter audit)
    : IFeaturedPromoItemRepository
{
    private const string TableName = "FeaturedPromoItem";

    // The two "Pkid" columns after the item columns are the multi-map split points (TrainingCenter, Promotion2).
    private const string SelectSql = """
        SELECT f.pkid AS Pkid,
               f.ScheduleOn,
               f.Slot,
               f.Topic,
               f.Description,
               t.pkid AS Pkid,
               t.Name,
               p.pkid AS Pkid,
               p.PromoCode,
               p.Topic,
               p.Description
        FROM dbo.FeaturedPromoItem f
        INNER JOIN dbo.TrainingCenter t ON t.pkid = f.TrainingCenter_pkid
        INNER JOIN dbo.Promotion2 p ON p.pkid = f.Promotion_pkid
        """;

    private const string OrderBySql = " ORDER BY f.ScheduleOn ASC, f.TrainingCenter_pkid ASC, f.Slot ASC";

    /// <summary>
    /// The search: fixed SQL in which each filter is a parameter, and a filter left empty (NULL) matches every row.
    /// OPTION (RECOMPILE) lets SQL Server plan for the filters actually given.
    /// </summary>
    private const string QuerySql = SelectSql
        + " WHERE (@TrainingCenterPkid IS NULL OR f.TrainingCenter_pkid = @TrainingCenterPkid)"
        + " AND (@Monday IS NULL OR f.ScheduleOn BETWEEN @Monday AND @Sunday)"
        + OrderBySql + " OPTION (RECOMPILE)";

    private const string SplitOn = "Pkid,Pkid";

    public async Task<IEnumerable<FeaturedPromoItem>> GetAllAsync()
    {
        using var connection = connectionFactory.CreateConnection();
        return await QueryItemsAsync(connection, SelectSql + OrderBySql, null);
    }

    public async Task<IEnumerable<FeaturedPromoItem>> QueryAsync(FeaturedPromoItemQuery query)
    {
        var week = query.GetWeekRange();
        var parameters = new DynamicParameters(new { query.TrainingCenterPkid });
        parameters.Add("Monday", week?.Monday.ToDateTime(TimeOnly.MinValue), DbType.Date);
        parameters.Add("Sunday", week?.Sunday.ToDateTime(TimeOnly.MinValue), DbType.Date);

        using var connection = connectionFactory.CreateConnection();
        return await QueryItemsAsync(connection, QuerySql, parameters);
    }

    public async Task<FeaturedPromoItem?> GetByIdAsync(int pkid)
    {
        using var connection = connectionFactory.CreateConnection();
        return await GetByIdAsync(connection, pkid);
    }

    public async Task<FeaturedPromoItem?> GetBySlotAsync(DateOnly scheduleOn, short trainingCenterPkid, byte slot)
    {
        using var connection = connectionFactory.CreateConnection();
        return await GetBySlotAsync(connection, null, scheduleOn, trainingCenterPkid, slot);
    }

    private static async Task<FeaturedPromoItem?> GetBySlotAsync(
        IDbConnection connection, IDbTransaction? transaction, DateOnly scheduleOn, short trainingCenterPkid, byte slot)
    {
        const string where = """
             WHERE f.ScheduleOn = @ScheduleOn
               AND f.TrainingCenter_pkid = @TrainingCenterPkid
               AND f.Slot = @Slot
            """;

        var parameters = new DynamicParameters();
        parameters.Add("ScheduleOn", scheduleOn.ToDateTime(TimeOnly.MinValue), DbType.Date);
        parameters.Add("TrainingCenterPkid", trainingCenterPkid);
        parameters.Add("Slot", slot);

        return (await QueryItemsAsync(connection, SelectSql + where, parameters, transaction)).FirstOrDefault();
    }

    public async Task<FeaturedPromoItem> CreateAsync(FeaturedPromoItemRequest request)
    {
        const string sql = """
            INSERT INTO dbo.FeaturedPromoItem (ScheduleOn, TrainingCenter_pkid, Slot, Promotion_pkid, Topic, Description)
            VALUES (@ScheduleOn, @TrainingCenterPkid, @Slot, @PromotionPkid, @Topic, @Description);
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

    public async Task<bool> UpdateAsync(FeaturedPromoItemRequest request)
    {
        const string sql = """
            UPDATE dbo.FeaturedPromoItem
            SET ScheduleOn = @ScheduleOn,
                TrainingCenter_pkid = @TrainingCenterPkid,
                Slot = @Slot,
                Promotion_pkid = @PromotionPkid,
                Topic = @Topic,
                Description = @Description
            WHERE pkid = @Pkid;
            """;

        using var connection = connectionFactory.CreateConnection();
        using var transaction = await connection.OpenTransactionAsync();
        var before = await GetByIdAsync(connection, request.Pkid.GetValueOrDefault(), transaction);
        if (before is null || await connection.ExecuteAsync(sql, Normalize(request), transaction) == 0)
        {
            return false; // disposing the uncommitted transaction rolls it back
        }

        var after = (await GetByIdAsync(connection, request.Pkid.GetValueOrDefault(), transaction))!;
        await audit.LogUpdateAsync(transaction, TableName, before, after);
        transaction.Commit();
        return true;
    }

    public async Task<bool> MoveAsync(int pkid, byte newSlot)
    {
        // One statement updates both rows, so the unique (ScheduleOn, TrainingCenter_pkid, Slot) index,
        // which is checked when the statement ends, never sees the two items in the same slot.
        const string sql = """
            UPDATE f
            SET Slot = CASE WHEN f.pkid = @Pkid THEN @NewSlot ELSE m.Slot END
            FROM dbo.FeaturedPromoItem f
            INNER JOIN dbo.FeaturedPromoItem m ON m.pkid = @Pkid
            WHERE f.pkid = @Pkid
               OR (f.ScheduleOn = m.ScheduleOn
                   AND f.TrainingCenter_pkid = m.TrainingCenter_pkid
                   AND f.Slot = @NewSlot);
            """;

        using var connection = connectionFactory.CreateConnection();
        using var transaction = await connection.OpenTransactionAsync();

        // Before: the moved item and the item (if any) in the target slot, which takes the vacated slot.
        var moved = await GetByIdAsync(connection, pkid, transaction);
        if (moved is null)
        {
            return false;
        }

        var displaced = await GetBySlotAsync(
            connection, transaction, moved.ScheduleOn, moved.TrainingCenter.Pkid, newSlot);
        if (await connection.ExecuteAsync(sql, new { Pkid = pkid, NewSlot = newSlot }, transaction) == 0)
        {
            return false;
        }

        // One Update row per row whose Slot changed (LogUpdate skips a row that did not change).
        foreach (var before in new[] { moved, displaced })
        {
            if (before is null || (before != moved && before.Pkid == moved.Pkid))
            {
                continue;
            }

            var after = (await GetByIdAsync(connection, before.Pkid, transaction))!;
            await audit.LogUpdateAsync(transaction, TableName, before, after);
        }

        transaction.Commit();
        return true;
    }

    public async Task<bool> DeleteAsync(int pkid)
    {
        using var connection = connectionFactory.CreateConnection();
        using var transaction = await connection.OpenTransactionAsync();
        var deleted = await GetByIdAsync(connection, pkid, transaction);
        if (deleted is null || await connection.ExecuteAsync(
                "DELETE FROM dbo.FeaturedPromoItem WHERE pkid = @Pkid;", new { Pkid = pkid }, transaction) == 0)
        {
            return false;
        }

        await audit.LogDeleteAsync(transaction, TableName, deleted);
        transaction.Commit();
        return true;
    }

    private static async Task<IEnumerable<FeaturedPromoItem>> QueryItemsAsync(
        IDbConnection connection, string sql, object? parameters, IDbTransaction? transaction = null) =>
        await connection.QueryAsync<FeaturedPromoItem, TrainingCenterLookup, Promotion2Lookup, FeaturedPromoItem>(
            sql,
            (item, trainingCenter, promotion) =>
            {
                item.TrainingCenter = trainingCenter;
                item.Promotion = promotion;
                return item;
            },
            parameters,
            transaction,
            splitOn: SplitOn);

    private static async Task<FeaturedPromoItem?> GetByIdAsync(
        IDbConnection connection, int pkid, IDbTransaction? transaction = null) =>
        (await QueryItemsAsync(connection, SelectSql + " WHERE f.pkid = @Pkid", new { Pkid = pkid }, transaction))
        .FirstOrDefault();

    private static object Normalize(FeaturedPromoItemRequest r) => new
    {
        Pkid = r.Pkid.GetValueOrDefault(),
        r.ScheduleOn,
        r.TrainingCenterPkid,
        r.Slot,
        r.PromotionPkid,
        Topic = r.Topic.Trim(),
        Description = r.Description.Trim(),
    };
}
