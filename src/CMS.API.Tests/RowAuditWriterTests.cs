using System.Data;
using System.Security.Claims;
using CMS.API.Infrastructure;
using CMS.API.Models;
using Microsoft.AspNetCore.Http;

namespace CMS.API.Tests;

public class RowAuditWriterTests
{
    private class Sample
    {
        public int Pkid { get; set; }
        public int DisplayOrder { get; set; }
        public string? Title { get; set; }
        public string Code { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public DateOnly ScheduleOn { get; set; }
        public PartnerLookup Partner { get; set; } = new();
    }

    private class NoStrings
    {
        public short Pkid { get; set; }
        public int Count { get; set; }
    }

    /// <summary>Captures rows instead of inserting them into the database.</summary>
    private class CapturingWriter(IHttpContextAccessor accessor) : RowAuditWriter(accessor)
    {
        public List<RowAudit> Rows { get; } = [];

        protected override Task InsertAsync(IDbTransaction transaction, RowAudit row)
        {
            Rows.Add(row);
            return Task.CompletedTask;
        }
    }

    /// <summary>CapturingWriter never touches the transaction.</summary>
    private static readonly IDbTransaction NoTx = null!;

    private static IHttpContextAccessor Accessor(ClaimsPrincipal? user = null) =>
        new HttpContextAccessor { HttpContext = user is null ? null : new DefaultHttpContext { User = user } };

    private static ClaimsPrincipal SignedIn(string userName) =>
        new(new ClaimsIdentity([new Claim("sub", "u1"), new Claim("name", userName)], "Bearer", "name", "role"));

    private static Sample NewSample() => new()
    {
        Pkid = 42,
        DisplayOrder = 1,
        Title = "Angular 入門",
        Code = "NG101",
        Price = 100m,
        ScheduleOn = new DateOnly(2026, 1, 1),
        Partner = new PartnerLookup { Pkid = 1, Name = "Microsoft" },
    };

    [Fact]
    public async Task LogInsert_WritesFirstStringPropertyAndPkid()
    {
        var writer = new CapturingWriter(Accessor(SignedIn("王小明")));
        var before = DateTime.Now;

        await writer.LogInsertAsync(NoTx, "Course", NewSample());

        var row = Assert.Single(writer.Rows);
        Assert.Equal("Course", row.TableName);
        Assert.Equal("Insert", row.ActionType);
        Assert.Equal("Angular 入門", row.ActionDesc); // Title comes before Code; int props are skipped
        Assert.Equal("42", row.PrimaryKeyValues);
        Assert.Equal("王小明", row.UserName);
        Assert.InRange(row.DateTime, before, DateTime.Now);
    }

    [Fact]
    public async Task LogDelete_WritesFirstStringPropertyAndPkid()
    {
        var writer = new CapturingWriter(Accessor());

        await writer.LogDeleteAsync(NoTx, "Course", NewSample());

        var row = Assert.Single(writer.Rows);
        Assert.Equal("Delete", row.ActionType);
        Assert.Equal("Angular 入門", row.ActionDesc);
        Assert.Equal("42", row.PrimaryKeyValues);
    }

    [Fact]
    public void FirstStringProperty_NullValue_GivesNullActionDesc_AndNoStringPropertyGivesNull()
    {
        var writer = new CapturingWriter(Accessor());
        var sample = NewSample();
        sample.Title = null;

        Assert.Null(writer.BuildInsert("Course", sample).ActionDesc); // still the FIRST string property (Title), not Code
        Assert.Null(writer.BuildInsert("X", new NoStrings { Pkid = 7 }).ActionDesc);
    }

    [Fact]
    public async Task LogUpdate_ListsExactlyTheChangedPropertyNames()
    {
        var writer = new CapturingWriter(Accessor());
        var before = NewSample();
        var after = NewSample();
        after.Title = "Angular 進階";
        after.Price = 200m;
        after.Partner = new PartnerLookup { Pkid = 2, Name = "Google" };

        await writer.LogUpdateAsync(NoTx, "Course", before, after);

        var row = Assert.Single(writer.Rows);
        Assert.Equal("Update", row.ActionType);
        Assert.Equal("Title,Price,Partner", row.ActionDesc);
        Assert.Equal("42", row.PrimaryKeyValues);
    }

    [Fact]
    public async Task LogUpdate_NothingChanged_EmptyDescAndNoRowWritten()
    {
        var writer = new CapturingWriter(Accessor());

        // Distinct but equal instances: nested objects compare by value, not by reference.
        Assert.Equal(string.Empty, writer.BuildUpdate("Course", NewSample(), NewSample()).ActionDesc);

        await writer.LogUpdateAsync(NoTx, "Course", NewSample(), NewSample());
        Assert.Empty(writer.Rows);
    }

    [Fact]
    public void GetChangedPropertyNames_NullToValue_CountsAsChange()
    {
        var before = NewSample();
        before.Title = null;

        Assert.Equal(["Title"], RowAuditWriter.GetChangedPropertyNames(before, NewSample()));
    }

    [Fact]
    public void PrimaryKeyValues_ReadsPkidOfAnyNumericType()
    {
        var writer = new CapturingWriter(Accessor());

        Assert.Equal("42", writer.BuildInsert("Course", NewSample()).PrimaryKeyValues);
        Assert.Equal("7", writer.BuildInsert("X", new NoStrings { Pkid = 7 }).PrimaryKeyValues);
    }

    [Fact]
    public void UserName_FallsBackToSystem_WhenNotAuthenticated()
    {
        Assert.Equal("system", new CapturingWriter(Accessor()).GetCurrentUserName()); // no HttpContext at all
        Assert.Equal("system", new CapturingWriter(Accessor(new ClaimsPrincipal(new ClaimsIdentity()))).GetCurrentUserName());
        Assert.Equal("system", new CapturingWriter(Accessor()).BuildInsert("Course", NewSample()).UserName);
    }

    [Fact]
    public void UserName_ComesFromTheJwtNameClaim()
    {
        Assert.Equal("Tester", new CapturingWriter(Accessor(SignedIn("Tester"))).GetCurrentUserName());
    }

    [Fact]
    public void ActionDesc_IsTruncatedAt1000Characters()
    {
        var writer = new CapturingWriter(Accessor());
        var sample = NewSample();
        sample.Title = new string('a', 1500);

        Assert.Equal(new string('a', 1000), writer.BuildInsert("Course", sample).ActionDesc);

        sample.Title = new string('b', 1000);
        Assert.Equal(1000, writer.BuildInsert("Course", sample).ActionDesc!.Length);
    }
}
