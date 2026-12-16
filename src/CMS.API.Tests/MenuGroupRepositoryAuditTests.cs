using System.Data;
using System.Security.Claims;
using CMS.API.Infrastructure;
using CMS.API.Models;
using CMS.API.Repositories;
using CMS.API.Tests.Fakes;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.SqlClient;

namespace CMS.API.Tests;

/// <summary>
/// Runs the REAL MenuGroupRepository + RowAuditWriter against an in-memory, transactional stand-in for
/// dbo.MenuGroup, dbo.MenuItem and dbo.RowAudit: each change commits together with exactly the right audit row,
/// and a change that SQL Server refuses, also because of another user's concurrent change, leaves nothing behind.
/// </summary>
public class MenuGroupRepositoryAuditTests
{
    private readonly InMemoryMenuDatabase _db = new();
    private readonly MenuGroupRepository _repository;

    public MenuGroupRepositoryAuditTests()
    {
        var user = new ClaimsPrincipal(new ClaimsIdentity([new Claim("name", "王小明")], "Bearer", "name", "role"));
        var accessor = new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = user } };
        _repository = new MenuGroupRepository(_db, new RowAuditWriter(accessor));
    }

    private static MenuGroupRequest HomeRequest(string labelEn = "Home", string labelZh = "首頁", bool isActive = true) =>
        new() { Pkid = 1, LabelEn = labelEn, LabelZh = labelZh, Icon = "pi pi-home", IsActive = isActive };

    private MenuGroup Home => _db.Groups.Single(g => g.Pkid == 1);

    // ---------- Audit rows ----------

    [Fact]
    public async Task Create_WritesOneInsertRow_AndPlacesTheGroupLast()
    {
        var created = await _repository.CreateAsync(
            new MenuGroupRequest { LabelEn = " Report ", LabelZh = "報表", Icon = "pi pi-chart-bar", IsActive = true });

        var row = Assert.Single(_db.Audit);
        Assert.Equal(
            ("MenuGroup", "Insert", "Report", created.Pkid.ToString(), "王小明"),
            (row.TableName, row.ActionType, row.ActionDesc, row.PrimaryKeyValues, row.UserName));
        Assert.Equal(6, created.SortOrder); // the last group had 5
    }

    [Fact]
    public async Task Update_WritesOneUpdateRow_ListingExactlyTheChangedColumns()
    {
        Assert.Equal(MenuWriteResult.Done, await _repository.UpdateAsync(HomeRequest(labelZh: "主頁", isActive: false)));

        var row = Assert.Single(_db.Audit);
        Assert.Equal(
            ("MenuGroup", "Update", "LabelZh,IsActive", "1"),
            (row.TableName, row.ActionType, row.ActionDesc, row.PrimaryKeyValues));
    }

    [Fact]
    public async Task Update_WithNoChange_WritesNoAuditRow()
    {
        Assert.Equal(MenuWriteResult.Done, await _repository.UpdateAsync(HomeRequest()));

        Assert.Empty(_db.Audit);
    }

    [Fact]
    public async Task Update_WhileCalculatedColumnsChange_WritesNoAuditRowForThem()
    {
        // Another Admin moves the Menu Editor item into the group: ItemCount and IsProtected now differ.
        _db.Before("UPDATE dbo.MenuGroup", () => _db.ItemRoutes[1] = ["/menu-editor"]);

        Assert.Equal(MenuWriteResult.Done, await _repository.UpdateAsync(HomeRequest()));

        Assert.Empty(_db.Audit);
    }

    [Fact]
    public async Task Delete_WritesOneDeleteRow()
    {
        Assert.Equal(MenuWriteResult.Done, await _repository.DeleteAsync(1));

        var row = Assert.Single(_db.Audit);
        Assert.Equal(
            ("MenuGroup", "Delete", "Home", "1"), (row.TableName, row.ActionType, row.ActionDesc, row.PrimaryKeyValues));
        Assert.DoesNotContain(_db.Groups, g => g.Pkid == 1);
    }

    [Fact]
    public async Task UpdateOrDelete_OfMissingGroup_ReturnsNotFound_AndWritesNoAuditRow()
    {
        var request = HomeRequest();
        request.Pkid = 99;

        Assert.Equal(MenuWriteResult.NotFound, await _repository.UpdateAsync(request));
        Assert.Equal(MenuWriteResult.NotFound, await _repository.DeleteAsync(99));

        Assert.Empty(_db.Audit);
    }

    [Fact]
    public async Task FailedAuditInsert_RollsBackTheChange()
    {
        _db.Before("INSERT INTO dbo.RowAudit", () => throw new InvalidOperationException("Simulated failure"));
        await Assert.ThrowsAnyAsync<Exception>(() => _repository.UpdateAsync(HomeRequest("Changed")));

        _db.Before("INSERT INTO dbo.RowAudit", () => throw new InvalidOperationException("Simulated failure"));
        await Assert.ThrowsAnyAsync<Exception>(() => _repository.DeleteAsync(1));

        Assert.Equal("Home", Home.LabelEn);
        Assert.Empty(_db.Audit);
    }

    // ---------- Refused by the database ----------

    [Fact]
    public async Task Delete_ItemAddedMeanwhile_ReturnsConflict_AndLeavesNoTrace()
    {
        _db.Before("DELETE FROM dbo.MenuGroup", () => _db.ItemRoutes[1] = ["/new-page"]);

        Assert.Equal(MenuWriteResult.Conflict, await _repository.DeleteAsync(1));

        Assert.Equal("Home", Home.LabelEn);
        Assert.Empty(_db.Audit);
    }

    [Fact]
    public async Task Delete_OtherDatabaseError_IsNotReportedAsAConflict()
    {
        const int deadlockVictim = 1205;
        _db.Before("DELETE FROM dbo.MenuGroup", () => throw SqlExceptions.Create(deadlockVictim));

        await Assert.ThrowsAsync<SqlException>(() => _repository.DeleteAsync(1));
    }

    [Fact]
    public async Task Update_DeactivatingAGroupThatBecameProtectedMeanwhile_ReturnsConflict_AndLeavesNoTrace()
    {
        _db.Before("UPDATE dbo.MenuGroup", () => _db.ItemRoutes[1] = ["/menu-editor"]);

        Assert.Equal(MenuWriteResult.Conflict, await _repository.UpdateAsync(HomeRequest("Changed", isActive: false)));

        Assert.Equal(("Home", true), (Home.LabelEn, Home.IsActive));
        Assert.Empty(_db.Audit);
    }

    [Fact]
    public async Task Update_GroupDeletedMeanwhile_ReturnsNotFound()
    {
        _db.Before("UPDATE dbo.MenuGroup", () => _db.DeleteGroupElsewhere(1));

        Assert.Equal(MenuWriteResult.NotFound, await _repository.UpdateAsync(HomeRequest(isActive: false)));
    }

    /// <summary>dbo.MenuGroup, with the routes of dbo.MenuItem, in memory.</summary>
    private sealed class InMemoryMenuDatabase() : InMemoryAuditedDatabase<MenuGroup>(
        [
            new() { Pkid = 1, LabelEn = "Home", LabelZh = "首頁", Icon = "pi pi-home", SortOrder = 1, IsActive = true },
            new() { Pkid = 2, LabelEn = "Course", LabelZh = "課程管理", Icon = "pi pi-book", SortOrder = 5, IsActive = true },
        ],
        Clone)
    {
        /// <summary>Committed rows only.</summary>
        public IReadOnlyList<MenuGroup> Groups => CommittedRows;

        /// <summary>Routes of each group's items (dbo.MenuItem), by group pkid.</summary>
        public Dictionary<int, string[]> ItemRoutes { get; } = new() { [1] = [], [2] = ["/courses"] };

        public void DeleteGroupElsewhere(int pkid) => DeleteElsewhere(g => g.Pkid == pkid);

        protected override object? Execute(ScriptedDbCommand cmd)
        {
            var sql = cmd.CommandText;
            AssertReadsRoutesInTheClusteredIndex(sql);
            if (sql.Contains("INSERT INTO dbo.MenuGroup"))
            {
                Assert.Contains("ISNULL(MAX(g.SortOrder), 0) + 1", sql);
                Assert.Contains("FROM dbo.MenuGroup g WITH (UPDLOCK, HOLDLOCK)", sql); // still the last place if a reorder runs
                var group = Apply(new MenuGroup { Pkid = 100, SortOrder = Rows.Max(g => g.SortOrder) + 1 }, cmd);
                Rows.Add(group);
                return group.Pkid;
            }

            var pkid = Convert.ToInt32(cmd.Param("Pkid"));
            var row = Rows.FirstOrDefault(g => g.Pkid == pkid);

            if (sql.Contains("UPDATE dbo.MenuGroup"))
            {
                var refused = sql.Contains("@IsActive = 1 OR NOT EXISTS") && !(bool)cmd.Param("IsActive")!
                    && ItemRoutes[pkid].Contains((string)cmd.Param("MenuEditor")!);
                if (row is null || refused) return 0;
                Apply(row, cmd);
                return 1;
            }

            if (sql.Contains("DELETE FROM dbo.MenuGroup"))
            {
                if (ItemRoutes[pkid].Length > 0) throw SqlExceptions.Create(SqlExceptions.ConstraintViolation); // FK_MenuItem_MenuGroup
                return Rows.RemoveAll(g => g.Pkid == pkid);
            }

            if (sql.Contains("FROM dbo.MenuGroup g"))
            {
                return ToTable(row, cmd);
            }

            throw new NotSupportedException(sql);
        }

        /// <summary>
        /// Looking up a route in UQ_MenuItem_Route would lock its key before the row; saving an item locks the row first.
        /// </summary>
        private static void AssertReadsRoutesInTheClusteredIndex(string sql)
        {
            if (sql.Contains("i.Route = @MenuEditor"))
            {
                Assert.Matches(@"FROM dbo\.MenuItem i WITH \([^;]*INDEX\(PK_MenuItem\)\)\s+WHERE [^;]*i\.Route = @MenuEditor", sql);
            }
        }

        private static MenuGroup Apply(MenuGroup g, ScriptedDbCommand cmd)
        {
            g.LabelEn = (string)cmd.Param("LabelEn")!;
            g.LabelZh = (string)cmd.Param("LabelZh")!;
            g.Icon = (string)cmd.Param("Icon")!;
            g.IsActive = (bool)cmd.Param("IsActive")!;
            return g;
        }

        private static MenuGroup Clone(MenuGroup g) => new()
        {
            Pkid = g.Pkid, LabelEn = g.LabelEn, LabelZh = g.LabelZh, Icon = g.Icon, SortOrder = g.SortOrder, IsActive = g.IsActive,
        };

        private DataTable ToTable(MenuGroup? g, ScriptedDbCommand cmd)
        {
            var table = new DataTable();
            table.Columns.Add("Pkid", typeof(int));
            table.Columns.Add("LabelEn", typeof(string));
            table.Columns.Add("LabelZh", typeof(string));
            table.Columns.Add("Icon", typeof(string));
            table.Columns.Add("SortOrder", typeof(int));
            table.Columns.Add("IsActive", typeof(bool));
            table.Columns.Add("ItemCount", typeof(int));
            table.Columns.Add("IsProtected", typeof(bool));
            if (g is not null)
            {
                var routes = ItemRoutes.GetValueOrDefault(g.Pkid, []);
                table.Rows.Add(g.Pkid, g.LabelEn, g.LabelZh, g.Icon, g.SortOrder, g.IsActive,
                    routes.Length, routes.Contains((string)cmd.Param("MenuEditor")!));
            }

            return table;
        }
    }
}
