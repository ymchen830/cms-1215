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

    /// <summary>The menu tables and dbo.RowAudit in memory; work done in a transaction is kept only when it commits.</summary>
    private sealed class InMemoryMenuDatabase : IDbConnectionFactory
    {
        private List<MenuGroup> _committedGroups =
        [
            new() { Pkid = 1, LabelEn = "Home", LabelZh = "首頁", Icon = "pi pi-home", SortOrder = 1, IsActive = true },
            new() { Pkid = 2, LabelEn = "Course", LabelZh = "課程管理", Icon = "pi pi-book", SortOrder = 5, IsActive = true },
        ];
        private List<RowAudit> _committedAudit = [];
        private List<MenuGroup> _groups;
        private List<RowAudit> _audit = [];
        private (string Sql, Action Action)? _before;

        public InMemoryMenuDatabase() => _groups = _committedGroups.Select(Clone).ToList();

        /// <summary>Committed rows only.</summary>
        public IReadOnlyList<MenuGroup> Groups => _committedGroups;
        public IReadOnlyList<RowAudit> Audit => _committedAudit;

        /// <summary>Routes of each group's items (dbo.MenuItem), by group pkid.</summary>
        public Dictionary<int, string[]> ItemRoutes { get; } = new() { [1] = [], [2] = ["/courses"] };

        /// <summary>Runs an action once, just before the first command containing this SQL: a concurrent change or a failure.</summary>
        public void Before(string sql, Action action) => _before = (sql, action);

        public void DeleteGroupElsewhere(int pkid)
        {
            _groups.RemoveAll(g => g.Pkid == pkid);
            _committedGroups.RemoveAll(g => g.Pkid == pkid);
        }

        public IDbConnection CreateConnection()
        {
            var connection = new ScriptedDbConnection(Handle);
            connection.Committed += () =>
            {
                _committedGroups = _groups.Select(Clone).ToList();
                _committedAudit = [.. _audit];
            };
            connection.RolledBack += () =>
            {
                _groups = _committedGroups.Select(Clone).ToList();
                _audit = [.. _committedAudit];
            };
            return connection;
        }

        private object? Handle(ScriptedDbCommand cmd)
        {
            var sql = cmd.CommandText;
            if (_before is { } before && sql.Contains(before.Sql))
            {
                _before = null;
                before.Action();
            }

            if (sql.Contains("INSERT INTO dbo.RowAudit"))
            {
                _audit.Add(new RowAudit
                {
                    TableName = (string)cmd.Param("TableName")!,
                    UserName = (string)cmd.Param("UserName")!,
                    PrimaryKeyValues = (string)cmd.Param("PrimaryKeyValues")!,
                    ActionType = (string)cmd.Param("ActionType")!,
                    ActionDesc = (string?)cmd.Param("ActionDesc"),
                    DateTime = (DateTime)cmd.Param("DateTime")!,
                });
                return 1;
            }

            if (sql.Contains("INSERT INTO dbo.MenuGroup"))
            {
                Assert.Contains("ISNULL(MAX(g.SortOrder), 0) + 1", sql);
                var group = Apply(new MenuGroup { Pkid = 100, SortOrder = _groups.Max(g => g.SortOrder) + 1 }, cmd);
                _groups.Add(group);
                return group.Pkid;
            }

            var pkid = Convert.ToInt32(cmd.Param("Pkid"));
            var row = _groups.FirstOrDefault(g => g.Pkid == pkid);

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
                return _groups.RemoveAll(g => g.Pkid == pkid);
            }

            if (sql.Contains("FROM dbo.MenuGroup g"))
            {
                return ToTable(row, cmd);
            }

            throw new NotSupportedException(sql);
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
