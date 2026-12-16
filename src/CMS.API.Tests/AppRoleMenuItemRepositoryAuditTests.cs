using System.Data;
using System.Security.Claims;
using CMS.API.Infrastructure;
using CMS.API.Models;
using CMS.API.Repositories;
using CMS.API.Tests.Fakes;
using Microsoft.AspNetCore.Http;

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
        Assert.True(await _repository.ReplaceAsync("User", [7, 5, 8]));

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
        Assert.True(await _repository.ReplaceAsync("User", []));

        Assert.Equal(["Editor:5"], _db.Grants);
        Assert.Single(_db.Audit);
    }

    [Theory]
    [InlineData(1, 5)]
    [InlineData(5, 1)]
    [InlineData(5, 1, 5, 1)]
    public async Task Replace_BySameItems_WritesNoAuditRow(params int[] sameItems)
    {
        Assert.True(await _repository.ReplaceAsync("User", sameItems));

        Assert.Equal(["Editor:5", "User:1", "User:5"], _db.Grants);
        Assert.Empty(_db.Audit);
    }

    [Fact]
    public async Task Replace_RoleIdInAnotherCase_StoresTheRolesOwnId()
    {
        Assert.True(await _repository.ReplaceAsync("uSER", [7, 7]));

        Assert.Equal(["Editor:5", "User:7"], _db.Grants);
        Assert.Equal("2", Assert.Single(_db.Audit).PrimaryKeyValues);
    }

    [Fact]
    public async Task Replace_UnknownRole_ReturnsFalse_AndWritesNothing()
    {
        Assert.False(await _repository.ReplaceAsync("Nobody", [1]));

        Assert.Equal(["Editor:5", "User:1", "User:5"], _db.Grants);
        Assert.Empty(_db.Audit);
    }

    [Theory]
    [InlineData("INSERT INTO dbo.AppRoleMenuItem")] // half-way through the change
    [InlineData("INSERT INTO dbo.RowAudit")]
    public async Task FailedReplace_RollsBackTheItemsAndTheAuditRow(string failingSql)
    {
        _db.FailWhen = sql => sql.Contains(failingSql);

        await Assert.ThrowsAnyAsync<Exception>(() => _repository.ReplaceAsync("User", [7]));

        Assert.Equal(["Editor:5", "User:1", "User:5"], _db.Grants);
        Assert.Empty(_db.Audit);
    }

    /// <summary>The three tables in memory; work done in a transaction is kept only when it commits.</summary>
    private sealed class InMemoryAuthorizationDatabase : IDbConnectionFactory
    {
        private static readonly (int Pkid, string RoleId)[] Roles = [(1, "Admin"), (2, "User"), (3, "Editor")];

        private List<(string RoleId, int Item)> _committedGrants = [("User", 5), ("Editor", 5), ("User", 1)];
        private List<RowAudit> _committedAudit = [];
        private List<(string RoleId, int Item)> _grants;
        private List<RowAudit> _audit = [];

        public InMemoryAuthorizationDatabase() => _grants = [.. _committedGrants];

        /// <summary>Committed rows only, as "RoleId:MenuItemPkid", sorted.</summary>
        public List<string> Grants =>
            _committedGrants.OrderBy(g => g.RoleId, StringComparer.Ordinal).ThenBy(g => g.Item).Select(g => $"{g.RoleId}:{g.Item}").ToList();

        public IReadOnlyList<RowAudit> Audit => _committedAudit;

        /// <summary>Makes matching commands throw, like a constraint violation or lost connection.</summary>
        public Func<string, bool>? FailWhen { get; set; }

        public IDbConnection CreateConnection()
        {
            var connection = new ScriptedDbConnection(Handle);
            connection.Committed += () =>
            {
                _committedGrants = [.. _grants];
                _committedAudit = [.. _audit];
            };
            connection.RolledBack += () =>
            {
                _grants = [.. _committedGrants];
                _audit = [.. _committedAudit];
            };
            return connection;
        }

        private object? Handle(ScriptedDbCommand cmd)
        {
            var sql = cmd.CommandText;
            if (FailWhen?.Invoke(sql) == true)
            {
                throw new InvalidOperationException("Simulated database failure: " + sql);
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

            if (sql.Contains("INSERT INTO dbo.AppRoleMenuItem"))
            {
                var row = ((string)cmd.Param("RoleId")!, (int)cmd.Param("MenuItemPkid")!);
                if (_grants.Any(g => SameKey(g.RoleId, row.Item1) && g.Item == row.Item2))
                {
                    throw new InvalidOperationException("Violation of PRIMARY KEY constraint 'PK_AppRoleMenuItem'.");
                }

                _grants.Add(row);
                return 1;
            }

            if (sql.Contains("DELETE FROM dbo.AppRoleMenuItem"))
            {
                return _grants.RemoveAll(g => SameKey(g.RoleId, (string)cmd.Param("RoleId")!));
            }

            if (sql.Contains("FROM dbo.AppRoleMenuItem"))
            {
                // Newest first unless the query asks for an order, so a query that forgets to is noticed.
                var rows = _grants.Where(g => SameKey(g.RoleId, (string)cmd.Param("RoleId")!));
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
