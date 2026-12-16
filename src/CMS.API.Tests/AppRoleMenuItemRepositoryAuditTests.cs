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
/// Runs the REAL AppRoleMenuItemRepository + RowAuditWriter against an in-memory, transactional stand-in for
/// dbo.AppRole, dbo.AppRoleMenuItem and dbo.RowAudit: a changed authorization is recorded once, in the history of the
/// role, and is committed or rolled back together with that record.
/// </summary>
public class AppRoleMenuItemRepositoryAuditTests
{
    private readonly InMemoryAuthorizationDatabase _db = new();
    private readonly AppRoleMenuItemRepository _repository;

    public AppRoleMenuItemRepositoryAuditTests()
    {
        var user = new ClaimsPrincipal(new ClaimsIdentity([new Claim("name", "王小明")], "Bearer", "name", "role"));
        var accessor = new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = user } };
        _repository = new AppRoleMenuItemRepository(_db, new RowAuditWriter(accessor));
    }

    [Fact]
    public async Task Get_ReturnsTheStoredRoleAndItsItems()
    {
        var authorization = (await _repository.GetByRoleIdAsync("user"))!;

        Assert.Equal(2, authorization.Pkid);
        Assert.Equal("User", authorization.RoleId);
        Assert.Equal([1, 5], authorization.MenuItemPkids);
        Assert.Null(await _repository.GetByRoleIdAsync("Nobody"));
    }

    [Fact]
    public async Task Replace_WritesOneUpdateRowForTheRole()
    {
        Assert.Equal(MenuWriteResult.Done, await _repository.ReplaceAsync("User", [7, 5, 8]));

        Assert.Equal(["Editor:5", "User:5", "User:7", "User:8"], _db.Grants);
        var row = Assert.Single(_db.Audit);
        Assert.Equal("AppRole", row.TableName);
        Assert.Equal("Update", row.ActionType);
        Assert.Equal("2", row.PrimaryKeyValues); // the role's pkid
        Assert.Equal("MenuItemPkids", row.ActionDesc);
        Assert.Equal("王小明", row.UserName);
    }

    [Fact]
    public async Task Replace_ByNothing_ClearsTheRole_AndWritesOneRow()
    {
        Assert.Equal(MenuWriteResult.Done, await _repository.ReplaceAsync("User", []));

        Assert.Equal(["Editor:5"], _db.Grants);
        Assert.Single(_db.Audit);
    }

    [Theory]
    [InlineData(1, 5)]
    [InlineData(5, 1)]
    [InlineData(5, 1, 5, 1)]
    public async Task Replace_BySameItems_WritesNoAuditRow(params int[] sameItems)
    {
        Assert.Equal(MenuWriteResult.Done, await _repository.ReplaceAsync("User", sameItems));

        Assert.Equal(["Editor:5", "User:1", "User:5"], _db.Grants);
        Assert.Empty(_db.Audit);
    }

    [Fact]
    public async Task Replace_RoleIdInAnotherCase_StoresTheRolesOwnId()
    {
        Assert.Equal(MenuWriteResult.Done, await _repository.ReplaceAsync("uSER", [7, 7]));

        Assert.Equal(["Editor:5", "User:7"], _db.Grants);
        Assert.Equal("2", Assert.Single(_db.Audit).PrimaryKeyValues);
    }

    [Fact]
    public async Task Replace_UnknownRole_ReturnsNotFound_AndWritesNothing()
    {
        Assert.Equal(MenuWriteResult.NotFound, await _repository.ReplaceAsync("Nobody", [1]));

        Assert.Equal(["Editor:5", "User:1", "User:5"], _db.Grants);
        Assert.Empty(_db.Audit);
    }

    [Theory]
    [InlineData("INSERT INTO dbo.AppRoleMenuItem")] // half-way through the change
    [InlineData("INSERT INTO dbo.RowAudit")]
    public async Task FailedReplace_RollsBackTheItemsAndTheAuditRow(string failingSql)
    {
        _db.Before(failingSql, () => throw new InvalidOperationException("Simulated failure"));

        await Assert.ThrowsAnyAsync<Exception>(() => _repository.ReplaceAsync("User", [7]));

        Assert.Equal(["Editor:5", "User:1", "User:5"], _db.Grants);
        Assert.Empty(_db.Audit);
    }

    // ---------- Items locked before the grants ----------

    [Fact]
    public async Task Replace_LocksTheOldAndTheNewItems_ByPkid_BeforeItChangesAnyGrant()
    {
        IReadOnlyList<int> lockedBeforeTheChange = [];
        _db.Before("DELETE FROM dbo.AppRoleMenuItem", () => lockedBeforeTheChange = [.. _db.LockedItems]);

        Assert.Equal(MenuWriteResult.Done, await _repository.ReplaceAsync("User", [8, 5, 7]));

        Assert.Equal([1, 5, 7, 8], lockedBeforeTheChange);
    }

    [Fact]
    public async Task Replace_NewItemDeletedBeforeItIsLocked_ReturnsConflict_AndLeavesNoTrace()
    {
        _db.Before("FROM dbo.MenuItem", () => _db.DeleteItemElsewhere(7));

        Assert.Equal(MenuWriteResult.Conflict, await _repository.ReplaceAsync("User", [5, 7]));

        Assert.Equal(["Editor:5", "User:1", "User:5"], _db.Grants);
        Assert.Empty(_db.Audit);
    }

    [Fact]
    public async Task Replace_OldItemDeletedBeforeItIsLocked_IsNotRecordedAsAChangeOfTheRole()
    {
        _db.Before("FROM dbo.MenuItem", () => _db.DeleteItemElsewhere(1));

        Assert.Equal(MenuWriteResult.Done, await _repository.ReplaceAsync("User", [5]));

        Assert.Equal(["Editor:5", "User:5"], _db.Grants);
        Assert.Empty(_db.Audit);
    }

    // ---------- Refused by the database ----------

    [Fact]
    public async Task Replace_ItemDeletedMeanwhile_ReturnsConflict_AndLeavesNoTrace()
    {
        _db.Before("INSERT INTO dbo.AppRoleMenuItem", () => _db.DeleteItemElsewhere(7));

        Assert.Equal(MenuWriteResult.Conflict, await _repository.ReplaceAsync("User", [5, 7]));

        Assert.Equal(["Editor:5", "User:1", "User:5"], _db.Grants);
        Assert.Empty(_db.Audit);
    }

    [Fact]
    public async Task Replace_OtherDatabaseError_IsNotReportedAsAConflict()
    {
        const int deadlockVictim = 1205;
        _db.Before("INSERT INTO dbo.AppRoleMenuItem", () => throw SqlExceptions.Create(deadlockVictim));

        await Assert.ThrowsAsync<SqlException>(() => _repository.ReplaceAsync("User", [7]));
    }

    /// <summary>dbo.AppRoleMenuItem, with the roles of dbo.AppRole and the pkids of dbo.MenuItem, in memory.</summary>
    private sealed class InMemoryAuthorizationDatabase() : InMemoryAuditedDatabase<(string RoleId, int Item)>(
        [("User", 5), ("Editor", 5), ("User", 1)], grant => grant)
    {
        private static readonly (int Pkid, string RoleId)[] Roles = [(1, "Admin"), (2, "User"), (3, "Editor")];
        private readonly HashSet<int> _items = [1, 5, 7, 8];

        /// <summary>Items in the order they were locked.</summary>
        public List<int> LockedItems { get; } = [];

        /// <summary>Committed rows only, as "RoleId:MenuItemPkid", sorted.</summary>
        public List<string> Grants =>
            CommittedRows.OrderBy(g => g.RoleId, StringComparer.Ordinal).ThenBy(g => g.Item).Select(g => $"{g.RoleId}:{g.Item}").ToList();

        /// <summary>Deleting an item also deletes its grants (ON DELETE CASCADE).</summary>
        public void DeleteItemElsewhere(int pkid)
        {
            _items.Remove(pkid);
            DeleteElsewhere(g => g.Item == pkid);
        }

        protected override object? Execute(ScriptedDbCommand cmd)
        {
            var sql = cmd.CommandText;
            if (sql.Contains("INSERT INTO dbo.AppRoleMenuItem"))
            {
                var row = ((string)cmd.Param("RoleId")!, (int)cmd.Param("MenuItemPkid")!);
                if (Rows.Any(g => SameKey(g.RoleId, row.Item1) && g.Item == row.Item2))
                {
                    throw new InvalidOperationException("Violation of PRIMARY KEY constraint 'PK_AppRoleMenuItem'.");
                }

                if (!_items.Contains(row.Item2))
                {
                    throw SqlExceptions.Create(SqlExceptions.ConstraintViolation); // FK_AppRoleMenuItem_MenuItem
                }

                Rows.Add(row);
                return 1;
            }

            if (sql.Contains("DELETE FROM dbo.AppRoleMenuItem"))
            {
                return Rows.RemoveAll(g => SameKey(g.RoleId, (string)cmd.Param("RoleId")!));
            }

            if (sql.Contains("FROM dbo.MenuItem"))
            {
                Assert.Contains("WITH (UPDLOCK, INDEX(PK_MenuItem))", sql);
                Assert.NotNull(cmd.Transaction);
                var pkid = (int)cmd.Param("Pkid")!;
                var table = new DataTable();
                table.Columns.Add("Pkid", typeof(int));
                if (_items.Contains(pkid))
                {
                    LockedItems.Add(pkid);
                    table.Rows.Add(pkid);
                }

                return table;
            }

            if (sql.Contains("FROM dbo.AppRoleMenuItem"))
            {
                // Newest first unless the query asks for an order, so a query that forgets to is noticed.
                var rows = Rows.Where(g => SameKey(g.RoleId, (string)cmd.Param("RoleId")!));
                rows = sql.Contains("ORDER BY a.MenuItemPkid") ? rows.OrderBy(g => g.Item) : rows.Reverse();
                var table = new DataTable();
                table.Columns.Add("RoleId", typeof(string));
                table.Columns.Add("MenuItemPkid", typeof(int));
                foreach (var row in rows) table.Rows.Add(row.RoleId, row.Item);
                return table;
            }

            if (sql.Contains("FROM dbo.AppRole r"))
            {
                var table = new DataTable();
                table.Columns.Add("Pkid", typeof(int));
                table.Columns.Add("RoleId", typeof(string));
                foreach (var role in Roles.Where(r => SameKey(r.RoleId, (string)cmd.Param("RoleId")!))) table.Rows.Add(role.Pkid, role.RoleId);
                return table;
            }

            throw new NotSupportedException(sql);
        }

        /// <summary>RoleId comparison under SQL Server's default collation.</summary>
        private static bool SameKey(string a, string b) => a.Equals(b, StringComparison.OrdinalIgnoreCase);
    }
}
