using CMS.API.Models;
using CMS.API.Repositories;

namespace CMS.API.Tests.Fakes;

/// <summary>In-memory stand-in for the Dapper repository so endpoint tests never touch SQL Server.</summary>
public class FakePromotion2Repository : IPromotion2Repository
{
    private readonly List<Promotion2Lookup> _promotions =
    [
        new() { Pkid = 1, PromoCode = "20251204_SkillTrainAI", Topic = "成為能AI協作的程式設計師", Description = "轉職就業養成班" },
        new() { Pkid = 2, PromoCode = "251211_GoogleAI", Topic = "Google AI工具一次掌握", Description = "不需技術基礎" },
        new() { Pkid = 3, PromoCode = "20251215_n8n", Topic = "n8n自動化三部曲", Description = "從自動化新手到企業級AI架構師學習路徑" },
        new() { Pkid = 4, PromoCode = "AI", Topic = "AI 總覽", Description = "AI 課程總覽" },
    ];

    public Task<IEnumerable<Promotion2Lookup>> SearchLookupAsync(string? keyword, int max)
    {
        var code = keyword?.Trim() ?? string.Empty;
        return Task.FromResult<IEnumerable<Promotion2Lookup>>(_promotions
            .Where(p => code.Length == 0 || p.PromoCode.Contains(code, StringComparison.OrdinalIgnoreCase))
            .OrderBy(p => string.Equals(p.PromoCode, code, StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .ThenByDescending(p => p.Pkid)
            .Take(max)
            .ToList());
    }

    public Task<Promotion2Lookup?> GetLookupByIdAsync(int pkid) =>
        Task.FromResult(_promotions.FirstOrDefault(p => p.Pkid == pkid));
}
