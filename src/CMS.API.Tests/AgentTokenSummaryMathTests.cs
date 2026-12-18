using CMS.API.Infrastructure;
using CMS.API.Models;

namespace CMS.API.Tests;

/// <summary>The dashboard rules that need no database: cost, previous period, zero-fill.</summary>
public class AgentTokenSummaryMathTests
{
    [Theory]
    [InlineData(0, 0, null, 0.0, false)]      // no rows: 0
    [InlineData(3, 3, 2.5, 2.5, false)]       // all priced
    [InlineData(3, 1, 0.75, 0.75, true)]      // partly unknown: the known sum
    public void Cost_KnownCases(int rows, int priced, double? known, double expected, bool partly)
    {
        var (cost, isPartly) = AgentTokenSummaryMath.Cost(rows, priced, (decimal?)known);

        Assert.Equal(((decimal?)expected, partly), (cost, isPartly));
    }

    [Fact]
    public void Cost_AllUnknown_IsNull_NotPartly()
    {
        Assert.Equal(((decimal?)null, false), AgentTokenSummaryMath.Cost(2, 0, null));
    }

    [Theory]
    [InlineData("2026-12-11", "2026-12-17", "2026-12-04", "2026-12-10")]
    [InlineData("2026-12-01", "2026-12-17", "2026-11-14", "2026-11-30")]
    [InlineData("2026-03-01", "2026-03-01", "2026-02-28", "2026-02-28")]
    public void PreviousRange_IsTheSameLengthJustBefore(string from, string to, string prevFrom, string prevTo)
    {
        var range = AgentTokenSummaryMath.PreviousRange(DateOnly.Parse(from), DateOnly.Parse(to));

        Assert.Equal((DateOnly.Parse(prevFrom), DateOnly.Parse(prevTo)), range);
    }

    [Fact]
    public void FillDays_AddsZeroDays_AndKeepsRowValues()
    {
        var rows = new[]
        {
            new AgentTokenSummaryRow { UsageDate = new DateOnly(2026, 12, 3), TokensIn = 7, Rows = 2, PricedRows = 1, KnownCost = 1m, SessionCount = 2 },
        };

        var days = AgentTokenSummaryMath.FillDays(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 4), rows);

        Assert.Equal(4, days.Count);
        Assert.All(days.Where(d => d.UsageDate != new DateOnly(2026, 12, 3)), d => Assert.Equal(((decimal?)0m, 0L, 0), (d.Cost, d.TokensIn, d.SessionCount)));
        Assert.Equal((7L, (decimal?)1m, true, 2), (days[2].TokensIn, days[2].Cost, days[2].CostPartlyUnknown, days[2].SessionCount));
    }
}
