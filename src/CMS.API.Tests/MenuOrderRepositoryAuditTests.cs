using System.Data;
using System.Security.Claims;
using CMS.API.Infrastructure;
using CMS.API.Repositories;
using CMS.API.Tests.Fakes;
using Microsoft.AspNetCore.Http;

namespace CMS.API.Tests;

/// <summary>
/// Runs the REAL ReorderAsync of both menu repositories + RowAuditWriter against an in-memory, transactional
/// stand-in: every row whose SortOrder really changes gets one audit row, in the transaction that changes it.
/// </summary>
public class MenuOrderRepositoryAuditTests
{
    private readonly InMemoryOrderDatabase _db = new();
    private readonly MenuGroupRepository _groups;
    private readonly MenuItemRepository _items;

    public MenuOrderRepositoryAuditTests()
    {
        var user = new ClaimsPrincipal(new ClaimsIdentity([new Claim("name", "王小明")], "Bearer", "name", "role"));
        var audit = new RowAuditWriter(new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = user } });
        _groups = new MenuGroupRepository(_db, audit);
        _items = new MenuItemRepository(_db, audit);
    }

    private IEnumerable<(string Table, string Action, string? Desc, string Pkid, string User)> Audit =>
        _db.Audit.Select(a => (a.TableName, a.ActionType, a.ActionDesc, a.PrimaryKeyValues, a.UserName));

    [Fact]
    public async Task Groups_WritesOneRowPerChangedSortOrder_AndNoneForTheOthers()
    {
        Assert.True(await _groups.ReorderAsync([1, 3, 2])); // was 1, 2, 3

        Assert.Equal([(1, 1), (2, 3), (3, 2)], _db.SortOrders("MenuGroup"));
        Assert.Equal(
            [("MenuGroup", "Update", "SortOrder", "3", "王小明"), ("MenuGroup", "Update", "SortOrder", "2", "王小明")],
            Audit);
    }

    [Fact]
    public async Task Items_WithTiesAndGaps_AreNumberedFromOne_AndOnlyRealChangesAreRecorded()
    {
        // Group 1 holds 11 (2), 12 (2), 13 (7): 12 keeps its 2 although it is shown in the same place.
        Assert.True(await _items.ReorderAsync(1, [11, 12, 13]));

        Assert.Equal([(11, 1), (12, 2), (13, 3), (21, 9)], _db.SortOrders("MenuItem"));
        Assert.Equal(
            [("MenuItem", "Update", "SortOrder", "11", "王小明"), ("MenuItem", "Update", "SortOrder", "13", "王小明")],
            Audit);
    }

    [Fact]
    public async Task SameOrder_WritesNoAuditRow()
    {
        Assert.True(await _groups.ReorderAsync([1, 2, 3]));

        Assert.Empty(_db.Audit);
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(1, 2, 3, 3)]
    [InlineData(1, 2, 2)]
    [InlineData(1, 2, 3, 4)]
    public async Task Groups_NotExactlyTheCurrentSet_ChangesNothing(params int[] pkids)
    {
        Assert.False(await _groups.ReorderAsync(pkids));

        Assert.Equal([(1, 1), (2, 2), (3, 3)], _db.SortOrders("MenuGroup"));
        Assert.Empty(_db.Audit);
    }

    [Theory]
    [InlineData(13, 12)]
    [InlineData(13, 12, 11, 11)]
    [InlineData(13, 12, 12)]
    [InlineData(13, 12, 11, 21)]
    public async Task Items_NotExactlyTheCurrentSet_ChangesNothing(params int[] pkids)
    {
        Assert.False(await _items.ReorderAsync(1, pkids));

        Assert.Equal([(11, 2), (12, 2), (13, 7), (21, 9)], _db.SortOrders("MenuItem"));
        Assert.Empty(_db.Audit);
    }

    [Fact]
    public async Task FailedAuditInsert_RollsBackTheWholeOrder()
    {
        _db.Before("INSERT INTO dbo.RowAudit", () => throw new InvalidOperationException("Simulated failure"));
        await Assert.ThrowsAnyAsync<Exception>(() => _groups.ReorderAsync([3, 2, 1]));

        _db.Before("INSERT INTO dbo.RowAudit", () => throw new InvalidOperationException("Simulated failure"));
        await Assert.ThrowsAnyAsync<Exception>(() => _items.ReorderAsync(1, [13, 12, 11]));

        Assert.Equal([(1, 1), (2, 2), (3, 3)], _db.SortOrders("MenuGroup"));
        Assert.Equal([(11, 2), (12, 2), (13, 7), (21, 9)], _db.SortOrders("MenuItem"));
        Assert.Empty(_db.Audit);
    }

    private sealed record Row(string Table, int Pkid, int MenuGroupPkid, int SortOrder);

    /// <summary>What ordering reads and writes of dbo.MenuGroup and dbo.MenuItem, in memory.</summary>
    private sealed class InMemoryOrderDatabase() : InMemoryAuditedDatabase<Row>(
        [
            new("MenuGroup", 1, 0, 1),
            new("MenuGroup", 2, 0, 2),
            new("MenuGroup", 3, 0, 3),
            new("MenuItem", 11, 1, 2),
            new("MenuItem", 12, 1, 2),
            new("MenuItem", 13, 1, 7),
            new("MenuItem", 21, 2, 9),
        ],
        row => row)
    {
        /// <summary>Committed (pkid, SortOrder) pairs, by pkid.</summary>
        public IEnumerable<(int Pkid, int SortOrder)> SortOrders(string table) =>
            CommittedRows.Where(r => r.Table == table).OrderBy(r => r.Pkid).Select(r => (r.Pkid, r.SortOrder));

        protected override object? Execute(ScriptedDbCommand cmd)
        {
            var sql = cmd.CommandText;
            var table = sql.Contains("dbo.MenuGroup") ? "MenuGroup" : "MenuItem";

            if (sql.Contains($"UPDATE dbo.{table}"))
            {
                var index = Rows.FindIndex(r => r.Table == table && r.Pkid == (int)cmd.Param("Pkid")!);
                Rows[index] = Rows[index] with { SortOrder = (int)cmd.Param("SortOrder")! };
                return 1;
            }

            // The set must stay as read until the commit: no insert, delete or move in between.
            Assert.Contains($"FROM dbo.{table} WITH (UPDLOCK, HOLDLOCK)", sql);
            Assert.NotNull(cmd.Transaction);
            var result = new DataTable();
            result.Columns.Add("Pkid", typeof(int));
            result.Columns.Add("SortOrder", typeof(int));
            foreach (var row in Rows.Where(r => r.Table == table))
            {
                if (table == "MenuGroup" || row.MenuGroupPkid == (int)cmd.Param("MenuGroupPkid")!)
                {
                    result.Rows.Add(row.Pkid, row.SortOrder);
                }
            }

            return result;
        }
    }
}
