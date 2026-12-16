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
/// Runs the REAL MenuItemRepository + RowAuditWriter against an in-memory, transactional stand-in for
/// dbo.MenuItem, dbo.MenuGroup and dbo.RowAudit: each change commits together with exactly the right audit row,
/// and a change that is refused, also because of another user's concurrent change, leaves nothing behind.
/// </summary>
public class MenuItemRepositoryAuditTests
{
    private readonly InMemoryMenuDatabase _db = new();
    private readonly MenuItemRepository _repository;

    public MenuItemRepositoryAuditTests()
    {
        var user = new ClaimsPrincipal(new ClaimsIdentity([new Claim("name", "王小明")], "Bearer", "name", "role"));
        var accessor = new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = user } };
        _repository = new MenuItemRepository(_db, new RowAuditWriter(accessor));
    }

    private static MenuItemRequest CourseRequest(
        string labelEn = "Course", int menuGroupPkid = 1, string route = "/courses", bool isActive = true) =>
        new() { Pkid = 1, MenuGroupPkid = menuGroupPkid, LabelEn = labelEn, LabelZh = "課程", Route = route, Icon = "pi pi-book", IsActive = isActive };

    private static MenuItemRequest MenuEditorRequest(int menuGroupPkid) =>
        new() { Pkid = 3, MenuGroupPkid = menuGroupPkid, LabelEn = "Menu Editor", LabelZh = "選單編輯", Route = "/menu-editor", Icon = "pi pi-list", IsActive = true };

    private MenuItem Item(int pkid) => _db.Items.Single(i => i.Pkid == pkid);

    // ---------- Audit rows ----------

    [Fact]
    public async Task Create_WritesOneInsertRow_AndPlacesTheItemLastInItsGroup()
    {
        var (result, created) = await _repository.CreateAsync(CourseRequest(" Report ", route: "/reports"));

        Assert.Equal(MenuItemWriteResult.Done, result);
        var row = Assert.Single(_db.Audit);
        Assert.Equal(
            ("MenuItem", "Insert", "Report", created!.Pkid.ToString(), "王小明"),
            (row.TableName, row.ActionType, row.ActionDesc, row.PrimaryKeyValues, row.UserName));
        Assert.Equal(6, created.SortOrder); // the last item of the group had 5
    }

    [Fact]
    public async Task Update_WritesOneUpdateRow_ListingExactlyTheChangedColumns()
    {
        Assert.Equal(MenuItemWriteResult.Done, await _repository.UpdateAsync(CourseRequest("Training", route: "/training", isActive: false)));

        var row = Assert.Single(_db.Audit);
        Assert.Equal(
            ("MenuItem", "Update", "LabelEn,Route,IsActive", "1"),
            (row.TableName, row.ActionType, row.ActionDesc, row.PrimaryKeyValues));
        Assert.Equal(1, Item(1).SortOrder);
    }

    [Fact]
    public async Task Update_MovingToAnotherGroup_RecordsTheNewPlaceToo()
    {
        Assert.Equal(MenuItemWriteResult.Done, await _repository.UpdateAsync(CourseRequest(menuGroupPkid: 2)));

        Assert.Equal("MenuGroupPkid,SortOrder", Assert.Single(_db.Audit).ActionDesc);
        Assert.Equal((2, 4), (Item(1).MenuGroupPkid, Item(1).SortOrder)); // the last item of group 2 had 3
    }

    [Fact]
    public async Task Update_WithNoChange_WritesNoAuditRow_AlsoWhenAnAuthorizationChangesMeanwhile()
    {
        _db.Before("UPDATE dbo.MenuItem", () => _db.AuthorizedRoleCount = 2);

        Assert.Equal(MenuItemWriteResult.Done, await _repository.UpdateAsync(CourseRequest()));

        Assert.Empty(_db.Audit);
    }

    [Fact]
    public async Task Delete_WritesOneDeleteRow()
    {
        Assert.Equal(MenuItemWriteResult.Done, await _repository.DeleteAsync(1));

        var row = Assert.Single(_db.Audit);
        Assert.Equal(
            ("MenuItem", "Delete", "Course", "1"), (row.TableName, row.ActionType, row.ActionDesc, row.PrimaryKeyValues));
        Assert.DoesNotContain(_db.Items, i => i.Pkid == 1);
    }

    [Fact]
    public async Task UpdateOrDelete_OfMissingItem_ReturnsNotFound_AndWritesNoAuditRow()
    {
        var request = CourseRequest();
        request.Pkid = 99;

        Assert.Equal(MenuItemWriteResult.NotFound, await _repository.UpdateAsync(request));
        Assert.Equal(MenuItemWriteResult.NotFound, await _repository.DeleteAsync(99));

        Assert.Empty(_db.Audit);
    }

    [Fact]
    public async Task FailedAuditInsert_RollsBackTheChange()
    {
        foreach (var write in new Func<Task>[]
                 {
                     () => _repository.CreateAsync(CourseRequest(route: "/reports")),
                     () => _repository.UpdateAsync(CourseRequest("Changed")),
                     () => _repository.DeleteAsync(1),
                 })
        {
            _db.Before("INSERT INTO dbo.RowAudit", () => throw new InvalidOperationException("Simulated failure"));
            await Assert.ThrowsAnyAsync<Exception>(write);
        }

        Assert.Equal(3, _db.Items.Count);
        Assert.Equal("Course", Item(1).LabelEn);
        Assert.Empty(_db.Audit);
    }

    // ---------- Refused while writing ----------

    [Theory]
    [InlineData(2601)] // unique index
    [InlineData(2627)] // unique constraint
    public async Task Save_RouteTakenMeanwhile_ReturnsRouteInUse_AndLeavesNoTrace(int sqlError)
    {
        _db.Before("INSERT INTO dbo.MenuItem", () => throw SqlExceptions.Create(sqlError));
        Assert.Equal((MenuItemWriteResult.RouteInUse, null), await _repository.CreateAsync(CourseRequest(route: "/reports")));

        _db.Before("UPDATE dbo.MenuItem", () => throw SqlExceptions.Create(sqlError));
        Assert.Equal(MenuItemWriteResult.RouteInUse, await _repository.UpdateAsync(CourseRequest("Changed", route: "/reports")));

        Assert.Equal(3, _db.Items.Count);
        Assert.Equal("Course", Item(1).LabelEn);
        Assert.Empty(_db.Audit);
    }

    [Fact]
    public async Task Save_OtherDatabaseError_IsNotReportedAsARouteInUse()
    {
        const int deadlockVictim = 1205;
        _db.Before("INSERT INTO dbo.MenuItem", () => throw SqlExceptions.Create(deadlockVictim));
        await Assert.ThrowsAsync<SqlException>(() => _repository.CreateAsync(CourseRequest(route: "/reports")));

        _db.Before("UPDATE dbo.MenuItem", () => throw SqlExceptions.Create(deadlockVictim));
        await Assert.ThrowsAsync<SqlException>(() => _repository.UpdateAsync(CourseRequest("Changed")));
    }

    [Fact]
    public async Task Save_UnknownGroup_ReturnsGroupNotFound_AndWritesNothing()
    {
        Assert.Equal((MenuItemWriteResult.GroupNotFound, null), await _repository.CreateAsync(CourseRequest(menuGroupPkid: 99, route: "/reports")));
        Assert.Equal(MenuItemWriteResult.GroupNotFound, await _repository.UpdateAsync(CourseRequest(menuGroupPkid: 99)));

        Assert.Equal(3, _db.Items.Count);
        Assert.Empty(_db.Audit);
    }

    [Fact]
    public async Task Update_MenuEditorMovingToAGroupDeactivatedMeanwhile_ReturnsProtected_AndLeavesNoTrace()
    {
        _db.ActiveGroups.Remove(1);

        Assert.Equal(MenuItemWriteResult.Protected, await _repository.UpdateAsync(MenuEditorRequest(menuGroupPkid: 1)));

        Assert.Equal(2, Item(3).MenuGroupPkid);
        Assert.Empty(_db.Audit);
    }

    [Fact]
    public async Task Create_TheMenuEditorInAnInactiveGroup_ReturnsProtected()
    {
        _db.RemoveElsewhere(3);
        _db.ActiveGroups.Remove(1);

        Assert.Equal((MenuItemWriteResult.Protected, null), await _repository.CreateAsync(MenuEditorRequest(menuGroupPkid: 1)));

        Assert.Equal(2, _db.Items.Count);
    }

    [Fact]
    public async Task Delete_TheMenuEditor_ReturnsProtected_AndLeavesNoTrace()
    {
        Assert.Equal(MenuItemWriteResult.Protected, await _repository.DeleteAsync(3));

        Assert.Equal(3, _db.Items.Count);
        Assert.Empty(_db.Audit);
    }

    /// <summary>dbo.MenuItem, with the groups of dbo.MenuGroup (1 and 2), in memory.</summary>
    private sealed class InMemoryMenuDatabase() : InMemoryAuditedDatabase<MenuItem>(
        [
            new() { Pkid = 1, MenuGroupPkid = 1, LabelEn = "Course", LabelZh = "課程", Route = "/courses", Icon = "pi pi-book", SortOrder = 1, IsActive = true },
            new() { Pkid = 2, MenuGroupPkid = 1, LabelEn = "Partner", LabelZh = "合作廠商", Route = "/partners", Icon = "pi pi-building", SortOrder = 5, IsActive = true },
            new() { Pkid = 3, MenuGroupPkid = 2, LabelEn = "Menu Editor", LabelZh = "選單編輯", Route = "/menu-editor", Icon = "pi pi-list", SortOrder = 3, IsActive = true },
        ],
        Clone)
    {
        private static readonly int[] Groups = [1, 2];

        /// <summary>Committed rows only.</summary>
        public IReadOnlyList<MenuItem> Items => CommittedRows;

        public HashSet<int> ActiveGroups { get; } = [.. Groups];

        /// <summary>Of every item (calculated from dbo.AppRoleMenuItem).</summary>
        public int AuthorizedRoleCount { get; set; } = 1;

        public void RemoveElsewhere(int pkid) => DeleteElsewhere(i => i.Pkid == pkid);

        protected override object? Execute(ScriptedDbCommand cmd)
        {
            var sql = cmd.CommandText;
            if (sql.Contains("FROM dbo.MenuGroup g"))
            {
                var pkid = (int)cmd.Param("MenuGroupPkid")!;
                var table = new DataTable();
                table.Columns.Add("IsActive", typeof(bool));
                if (Groups.Contains(pkid)) table.Rows.Add(ActiveGroups.Contains(pkid));
                return table;
            }

            if (sql.Contains("ISNULL(MAX(m.SortOrder), 0) + 1"))
            {
                Assert.Contains("FROM dbo.MenuItem m WITH (UPDLOCK, HOLDLOCK, INDEX(PK_MenuItem))", sql); // still the last place if a reorder runs
                var group = (int)cmd.Param("MenuGroupPkid")!;
                return Rows.Where(i => i.MenuGroupPkid == group).Select(i => i.SortOrder).DefaultIfEmpty().Max() + 1;
            }

            if (sql.Contains("INSERT INTO dbo.MenuItem"))
            {
                var item = new MenuItem { Pkid = 100 };
                Apply(item, cmd);
                Rows.Add(item);
                return item.Pkid;
            }

            var row = Rows.FirstOrDefault(i => i.Pkid == (int)cmd.Param("Pkid")!);
            if (sql.Contains("UPDATE dbo.MenuItem"))
            {
                if (row is null) return 0;
                Apply(row, cmd);
                return 1;
            }

            if (sql.Contains("DELETE FROM dbo.MenuItem"))
            {
                return Rows.RemoveAll(i => i == row);
            }

            if (sql.Contains("FROM dbo.MenuItem i"))
            {
                return ToTable(row, cmd);
            }

            throw new NotSupportedException(sql);
        }

        private static void Apply(MenuItem i, ScriptedDbCommand cmd)
        {
            i.MenuGroupPkid = (int)cmd.Param("MenuGroupPkid")!;
            i.SortOrder = (int)cmd.Param("SortOrder")!;
            i.LabelEn = (string)cmd.Param("LabelEn")!;
            i.LabelZh = (string)cmd.Param("LabelZh")!;
            i.Route = (string)cmd.Param("Route")!;
            i.Icon = (string)cmd.Param("Icon")!;
            i.IsActive = (bool)cmd.Param("IsActive")!;
        }

        private static MenuItem Clone(MenuItem i) => new()
        {
            Pkid = i.Pkid, MenuGroupPkid = i.MenuGroupPkid, LabelEn = i.LabelEn, LabelZh = i.LabelZh,
            Route = i.Route, Icon = i.Icon, SortOrder = i.SortOrder, IsActive = i.IsActive,
        };

        private DataTable ToTable(MenuItem? i, ScriptedDbCommand cmd)
        {
            var table = new DataTable();
            table.Columns.Add("Pkid", typeof(int));
            table.Columns.Add("MenuGroupPkid", typeof(int));
            table.Columns.Add("LabelEn", typeof(string));
            table.Columns.Add("LabelZh", typeof(string));
            table.Columns.Add("Route", typeof(string));
            table.Columns.Add("Icon", typeof(string));
            table.Columns.Add("SortOrder", typeof(int));
            table.Columns.Add("IsActive", typeof(bool));
            table.Columns.Add("AuthorizedRoleCount", typeof(int));
            table.Columns.Add("IsProtected", typeof(bool));
            if (i is not null)
            {
                table.Rows.Add(i.Pkid, i.MenuGroupPkid, i.LabelEn, i.LabelZh, i.Route, i.Icon, i.SortOrder, i.IsActive,
                    AuthorizedRoleCount, i.Route.Equals((string)cmd.Param("MenuEditor")!, StringComparison.OrdinalIgnoreCase));
            }

            return table;
        }
    }
}
