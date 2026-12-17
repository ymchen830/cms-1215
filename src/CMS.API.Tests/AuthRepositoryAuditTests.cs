using System.Data;
using System.Security.Claims;
using CMS.API.Infrastructure;
using CMS.API.Repositories;
using CMS.API.Tests.Fakes;
using Microsoft.AspNetCore.Http;

namespace CMS.API.Tests;

/// <summary>
/// Runs the REAL AuthRepository.UpdatePasswordAsync + RowAuditWriter against an in-memory dbo.AppUser / dbo.RowAudit:
/// the AppUser audit row names the given operator, or else whoever the request's JWT says (or "system").
/// </summary>
public class AuthRepositoryAuditTests
{
    private const string Alice = "alice@example.com";
    private const string NewHash = "ABCDEF";

    private readonly InMemoryAppUserDatabase _db = new();

    private AuthRepository RepositoryFor(ClaimsPrincipal? user) =>
        new(_db, new RowAuditWriter(new HttpContextAccessor
        {
            HttpContext = user is null ? null : new DefaultHttpContext { User = user },
        }));

    private static ClaimsPrincipal SignedIn(string userName) =>
        new(new ClaimsIdentity([new Claim("name", userName)], "Bearer", "name", "role"));

    [Fact]
    public async Task UpdatePassword_WithAuditUserName_RecordsThatNameAsTheOperator()
    {
        // Anonymous request (no JWT), as on the forced-change endpoint: the caller names the operator itself.
        Assert.True(await RepositoryFor(null).UpdatePasswordAsync(Alice, NewHash, auditUserName: "Alice Chen"));

        var row = Assert.Single(_db.Audit);
        Assert.Equal("AppUser", row.TableName);
        Assert.Equal("Update", row.ActionType);
        Assert.Equal("Alice Chen", row.UserName);
        Assert.Equal("7", row.PrimaryKeyValues);
    }

    [Fact]
    public async Task UpdatePassword_WithAuditUserName_WinsOverTheJwtName()
    {
        Assert.True(await RepositoryFor(SignedIn("王小明")).UpdatePasswordAsync(Alice, NewHash, auditUserName: "Alice Chen"));

        Assert.Equal("Alice Chen", Assert.Single(_db.Audit).UserName);
    }

    [Fact]
    public async Task UpdatePassword_WithoutAuditUserName_RecordsTheJwtName()
    {
        Assert.True(await RepositoryFor(SignedIn("王小明")).UpdatePasswordAsync(Alice, NewHash));

        Assert.Equal("王小明", Assert.Single(_db.Audit).UserName);
    }

    [Fact]
    public async Task UpdatePassword_WithoutAuditUserNameOrJwt_RecordsSystem()
    {
        Assert.True(await RepositoryFor(null).UpdatePasswordAsync(Alice, NewHash));

        Assert.Equal("system", Assert.Single(_db.Audit).UserName);
    }

    private sealed record UserRow(int Pkid, string UserId, string UserName, string PasswordHash, DateTime? PasswordUpdatedTime);

    /// <summary>What UpdatePasswordAsync reads and writes of dbo.AppUser, in memory (no roles).</summary>
    private sealed class InMemoryAppUserDatabase() : InMemoryAuditedDatabase<UserRow>(
        [new(7, Alice, "Alice Chen", "OLD", null)],
        row => row)
    {
        protected override object? Execute(ScriptedDbCommand cmd)
        {
            var sql = cmd.CommandText;
            var userId = (string)cmd.Param("UserId")!;

            if (sql.Contains("UPDATE dbo.AppUser"))
            {
                var index = Rows.FindIndex(r => r.UserId == userId);
                if (index < 0) return 0;
                Rows[index] = Rows[index] with { PasswordHash = (string)cmd.Param("PasswordHash")!, PasswordUpdatedTime = DateTime.Now };
                return 1;
            }

            var result = new DataTable();
            if (sql.Contains("INNER JOIN dbo.AppRole"))
            {
                result.Columns.Add("UserId", typeof(string));
                result.Columns.Add("RoleId", typeof(string));
                result.Columns.Add("RoleName", typeof(string));
                return result;
            }

            Assert.Contains("FROM dbo.AppUser u", sql);
            result.Columns.Add("Pkid", typeof(int));
            result.Columns.Add("UserId", typeof(string));
            result.Columns.Add("UserName", typeof(string));
            result.Columns.Add("IsActive", typeof(bool));
            result.Columns.Add("PasswordUpdatedTime", typeof(DateTime));
            result.Columns.Add("RoleCount", typeof(int));
            foreach (var r in Rows.Where(r => r.UserId == userId))
            {
                result.Rows.Add(r.Pkid, r.UserId, r.UserName, true, (object?)r.PasswordUpdatedTime ?? DBNull.Value, 0);
            }

            return result;
        }
    }
}
