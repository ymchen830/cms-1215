using System.Data;
using System.Security.Claims;
using CMS.API.Infrastructure;
using CMS.API.Models;
using CMS.API.Repositories;
using CMS.API.Tests.Fakes;
using Microsoft.AspNetCore.Http;

namespace CMS.API.Tests;

/// <summary>
/// Runs the REAL PartnerRepository + RowAuditWriter against an in-memory, transactional stand-in for
/// dbo.Partner and dbo.RowAudit, proving each write path commits exactly the right audit row together with
/// the change, and that a failed change leaves no audit row.
/// </summary>
public class PartnerRepositoryAuditTests
{
    private readonly InMemoryPartnerDatabase _db = new();
    private readonly PartnerRepository _repository;

    public PartnerRepositoryAuditTests()
    {
        var user = new ClaimsPrincipal(new ClaimsIdentity([new Claim("name", "王小明")], "Bearer", "name", "role"));
        var accessor = new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = user } };
        _repository = new PartnerRepository(_db, new RowAuditWriter(accessor));

        _db.Seed(new Partner
        {
            Pkid = 1, Name = "Microsoft", AppKey = "MS", NameOnPartnerMenu = "微軟",
            NameOnCourseDetailPage = "Microsoft", DisplayOrder = 1, ImageFilename = "ms.png",
        });
    }

    private static PartnerRequest RequestFor(Partner p) => new()
    {
        Pkid = p.Pkid, Name = p.Name, AppKey = p.AppKey, NameOnPartnerMenu = p.NameOnPartnerMenu,
        NameOnCourseDetailPage = p.NameOnCourseDetailPage, DisplayOrder = p.DisplayOrder, ImageFilename = p.ImageFilename,
    };

    [Fact]
    public async Task Create_WritesInsertRowWithFirstStringColumn()
    {
        var created = await _repository.CreateAsync(new PartnerRequest
        {
            Name = "Google", AppKey = "GG", NameOnPartnerMenu = "谷歌", NameOnCourseDetailPage = "Google", DisplayOrder = 2,
        });

        var row = Assert.Single(_db.Audit);
        Assert.Equal("Partner", row.TableName);
        Assert.Equal("Insert", row.ActionType);
        Assert.Equal("Google", row.ActionDesc);                       // Name: the first string property
        Assert.Equal(created.Pkid.ToString(), row.PrimaryKeyValues);  // the new IDENTITY value
        Assert.Equal("王小明", row.UserName);
        Assert.Contains(_db.Partners, p => p.Name == "Google");
    }

    [Fact]
    public async Task Update_WritesUpdateRowListingExactlyTheChangedColumns()
    {
        var request = RequestFor(_db.Partners.Single());
        request.Name = "Microsoft Taiwan";
        request.DisplayOrder = 9;

        Assert.True(await _repository.UpdateAsync(request));

        var row = Assert.Single(_db.Audit);
        Assert.Equal("Partner", row.TableName);
        Assert.Equal("Update", row.ActionType);
        Assert.Equal("Name,DisplayOrder", row.ActionDesc);
        Assert.Equal("1", row.PrimaryKeyValues);
    }

    [Fact]
    public async Task Update_WithNoChange_WritesNoAuditRow()
    {
        Assert.True(await _repository.UpdateAsync(RequestFor(_db.Partners.Single())));

        Assert.Empty(_db.Audit);
    }

    [Fact]
    public async Task Delete_WritesDeleteRowWithFirstStringColumn()
    {
        Assert.True(await _repository.DeleteAsync(1));

        var row = Assert.Single(_db.Audit);
        Assert.Equal("Partner", row.TableName);
        Assert.Equal("Delete", row.ActionType);
        Assert.Equal("Microsoft", row.ActionDesc);
        Assert.Equal("1", row.PrimaryKeyValues);
        Assert.Empty(_db.Partners);
    }

    [Fact]
    public async Task UpdateOrDelete_OfMissingRow_ReturnsFalse_AndWritesNoAuditRow()
    {
        var request = RequestFor(_db.Partners.Single());
        request.Pkid = 99;

        Assert.False(await _repository.UpdateAsync(request));
        Assert.False(await _repository.DeleteAsync(99));

        Assert.Empty(_db.Audit);
    }

    [Fact]
    public async Task FailedDelete_LeavesNoAuditRow()
    {
        _db.FailWhen = sql => sql.Contains("DELETE FROM dbo.Partner"); // e.g. an FK violation: the partner has courses

        await Assert.ThrowsAnyAsync<Exception>(() => _repository.DeleteAsync(1));

        Assert.Empty(_db.Audit);
        Assert.Single(_db.Partners);
    }

    [Fact]
    public async Task FailedAuditInsert_RollsBackTheChange_BecauseBothShareOneTransaction()
    {
        _db.FailWhen = sql => sql.Contains("INSERT INTO dbo.RowAudit");
        var request = RequestFor(_db.Partners.Single());
        request.Name = "Changed";

        await Assert.ThrowsAnyAsync<Exception>(() => _repository.UpdateAsync(request));
        await Assert.ThrowsAnyAsync<Exception>(() => _repository.CreateAsync(RequestFor(_db.Partners.Single())));

        Assert.Equal("Microsoft", Assert.Single(_db.Partners).Name);
        Assert.Empty(_db.Audit);
    }

    /// <summary>dbo.Partner + dbo.RowAudit in memory; work done in a transaction is kept only when it commits.</summary>
    private sealed class InMemoryPartnerDatabase : IDbConnectionFactory
    {
        private List<Partner> _committedPartners = [];
        private List<RowAudit> _committedAudit = [];
        private List<Partner> _partners = [];
        private List<RowAudit> _audit = [];
        private short _nextPkid = 100;

        /// <summary>Committed rows only.</summary>
        public IReadOnlyList<Partner> Partners => _committedPartners;
        public IReadOnlyList<RowAudit> Audit => _committedAudit;

        /// <summary>Makes matching commands throw, like a constraint violation or lost connection.</summary>
        public Func<string, bool>? FailWhen { get; set; }

        public void Seed(Partner partner)
        {
            _committedPartners.Add(partner);
            _partners = _committedPartners.Select(Clone).ToList();
        }

        public IDbConnection CreateConnection()
        {
            var connection = new ScriptedDbConnection(Handle);
            connection.Committed += () =>
            {
                _committedPartners = _partners.Select(Clone).ToList();
                _committedAudit = [.. _audit];
            };
            connection.RolledBack += () =>
            {
                _partners = _committedPartners.Select(Clone).ToList();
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

            if (sql.Contains("INSERT INTO dbo.Partner"))
            {
                var partner = Apply(new Partner { Pkid = _nextPkid++ }, cmd);
                _partners.Add(partner);
                return partner.Pkid; // SELECT CAST(SCOPE_IDENTITY() AS smallint)
            }

            if (sql.Contains("UPDATE dbo.Partner"))
            {
                var partner = Find(cmd);
                if (partner is null) return 0;
                Apply(partner, cmd);
                return 1;
            }

            if (sql.Contains("DELETE FROM dbo.Partner"))
            {
                return _partners.RemoveAll(p => p.Pkid == Convert.ToInt16(cmd.Param("Pkid")));
            }

            if (sql.Contains("FROM dbo.Partner p"))
            {
                var rows = cmd.HasParam("Pkid") ? _partners.Where(p => p.Pkid == Convert.ToInt16(cmd.Param("Pkid"))) : _partners;
                return ToTable(rows);
            }

            throw new NotSupportedException(sql);
        }

        private Partner? Find(ScriptedDbCommand cmd) =>
            _partners.FirstOrDefault(p => p.Pkid == Convert.ToInt16(cmd.Param("Pkid")));

        private static Partner Apply(Partner p, ScriptedDbCommand cmd)
        {
            p.Name = (string)cmd.Param("Name")!;
            p.AppKey = (string)cmd.Param("AppKey")!;
            p.NameOnPartnerMenu = (string)cmd.Param("NameOnPartnerMenu")!;
            p.NameOnCourseDetailPage = (string)cmd.Param("NameOnCourseDetailPage")!;
            p.DisplayOrder = Convert.ToInt32(cmd.Param("DisplayOrder"));
            p.ImageFilename = (string?)cmd.Param("ImageFilename");
            return p;
        }

        private static Partner Clone(Partner p) => new()
        {
            Pkid = p.Pkid, Name = p.Name, AppKey = p.AppKey, NameOnPartnerMenu = p.NameOnPartnerMenu,
            NameOnCourseDetailPage = p.NameOnCourseDetailPage, DisplayOrder = p.DisplayOrder, ImageFilename = p.ImageFilename,
        };

        private static DataTable ToTable(IEnumerable<Partner> partners)
        {
            var table = new DataTable();
            table.Columns.Add("Pkid", typeof(short));
            table.Columns.Add("Name", typeof(string));
            table.Columns.Add("AppKey", typeof(string));
            table.Columns.Add("NameOnPartnerMenu", typeof(string));
            table.Columns.Add("NameOnCourseDetailPage", typeof(string));
            table.Columns.Add("DisplayOrder", typeof(int));
            table.Columns.Add("ImageFilename", typeof(string));
            table.Columns.Add("CourseCount", typeof(int));
            table.Columns.Add("CertificationCount", typeof(int));
            table.Columns.Add("PartnerCourseGroupCount", typeof(int));
            foreach (var p in partners)
            {
                table.Rows.Add(p.Pkid, p.Name, p.AppKey, p.NameOnPartnerMenu, p.NameOnCourseDetailPage,
                    p.DisplayOrder, (object?)p.ImageFilename ?? DBNull.Value, 0, 0, 0);
            }

            return table;
        }
    }
}
