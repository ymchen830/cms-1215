using CMS.API.Models;
using CMS.API.Repositories;

namespace CMS.API.Tests.Fakes;

/// <summary>In-memory stand-in for the Dapper repository so endpoint tests never touch SQL Server.</summary>
public class FakeFeaturedPromoItemRepository : IFeaturedPromoItemRepository
{
    // Same keys/names as the TrainingCenter / Promotion2 fakes.
    private static readonly Dictionary<short, string> Centers = new() { [1] = "台中", [2] = "台北", [3] = "新竹" };

    private static readonly Dictionary<int, Promotion2Lookup> Promotions = new()
    {
        [1] = new() { Pkid = 1, PromoCode = "20251204_SkillTrainAI", Topic = "成為能AI協作的程式設計師", Description = "轉職就業養成班" },
        [2] = new() { Pkid = 2, PromoCode = "251211_GoogleAI", Topic = "Google AI工具一次掌握", Description = "不需技術基礎" },
        [3] = new() { Pkid = 3, PromoCode = "20251215_n8n", Topic = "n8n自動化三部曲", Description = "從自動化新手到企業級AI架構師學習路徑" },
        [4] = new() { Pkid = 4, PromoCode = "AI", Topic = "AI 總覽", Description = "AI 課程總覽" },
    };

    private int _nextPkid = 7;

    // 2026-03-16 is a Monday, 2026-03-22 the Sunday of the same week.
    private readonly List<FeaturedPromoItem> _items =
    [
        Build(1, new DateOnly(2026, 3, 16), 2, 1, 1),
        Build(2, new DateOnly(2026, 3, 16), 2, 2, 2),
        Build(3, new DateOnly(2026, 3, 22), 2, 1, 3), // Sunday: last day of the week
        Build(4, new DateOnly(2026, 3, 23), 2, 1, 1), // Monday of the next week
        Build(5, new DateOnly(2026, 3, 15), 2, 1, 2), // Sunday of the previous week
        Build(6, new DateOnly(2026, 3, 16), 3, 1, 3), // same day, another training center
    ];

    private static FeaturedPromoItem Build(int pkid, DateOnly scheduleOn, short center, byte slot, int promotion) => new()
    {
        Pkid = pkid,
        ScheduleOn = scheduleOn,
        Slot = slot,
        Topic = Promotions[promotion].Topic,
        Description = Promotions[promotion].Description,
        TrainingCenter = new TrainingCenterLookup { Pkid = center, Name = Centers[center] },
        Promotion = Promotions[promotion],
    };

    private static List<FeaturedPromoItem> Ordered(IEnumerable<FeaturedPromoItem> source) =>
        source.OrderBy(i => i.ScheduleOn).ThenBy(i => i.TrainingCenter.Pkid).ThenBy(i => i.Slot).ToList();

    public Task<IEnumerable<FeaturedPromoItem>> GetAllAsync() => Task.FromResult<IEnumerable<FeaturedPromoItem>>(Ordered(_items));

    public Task<IEnumerable<FeaturedPromoItem>> QueryAsync(FeaturedPromoItemQuery query)
    {
        IEnumerable<FeaturedPromoItem> result = _items;

        if (query.TrainingCenterPkid is { } center)
        {
            result = result.Where(i => i.TrainingCenter.Pkid == center);
        }

        if (query.GetWeekRange() is { } week)
        {
            result = result.Where(i => i.ScheduleOn >= week.Monday && i.ScheduleOn <= week.Sunday);
        }

        return Task.FromResult<IEnumerable<FeaturedPromoItem>>(Ordered(result));
    }

    public Task<FeaturedPromoItem?> GetByIdAsync(int pkid) =>
        Task.FromResult(_items.FirstOrDefault(i => i.Pkid == pkid));

    public Task<FeaturedPromoItem?> GetBySlotAsync(DateOnly scheduleOn, short trainingCenterPkid, byte slot) =>
        Task.FromResult(_items.FirstOrDefault(i =>
            i.ScheduleOn == scheduleOn && i.TrainingCenter.Pkid == trainingCenterPkid && i.Slot == slot));

    public Task<FeaturedPromoItem> CreateAsync(FeaturedPromoItemRequest request)
    {
        var item = new FeaturedPromoItem { Pkid = _nextPkid++ };
        Apply(item, request);
        _items.Add(item);
        return Task.FromResult(item);
    }

    public Task<bool> UpdateAsync(FeaturedPromoItemRequest request)
    {
        var item = _items.FirstOrDefault(i => i.Pkid == request.Pkid);
        if (item is null)
        {
            return Task.FromResult(false);
        }

        Apply(item, request);
        return Task.FromResult(true);
    }

    public Task<bool> MoveAsync(int pkid, byte newSlot)
    {
        var item = _items.FirstOrDefault(i => i.Pkid == pkid);
        if (item is null)
        {
            return Task.FromResult(false);
        }

        var occupant = _items.FirstOrDefault(i =>
            i.ScheduleOn == item.ScheduleOn && i.TrainingCenter.Pkid == item.TrainingCenter.Pkid && i.Slot == newSlot);
        if (occupant is not null)
        {
            occupant.Slot = item.Slot;
        }

        item.Slot = newSlot;
        return Task.FromResult(true);
    }

    public Task<bool> DeleteAsync(int pkid) =>
        Task.FromResult(_items.RemoveAll(i => i.Pkid == pkid) > 0);

    private static void Apply(FeaturedPromoItem item, FeaturedPromoItemRequest r)
    {
        item.ScheduleOn = r.ScheduleOn!.Value;
        item.Slot = r.Slot!.Value;
        item.Topic = r.Topic.Trim();
        item.Description = r.Description.Trim();
        item.TrainingCenter = new TrainingCenterLookup
        {
            Pkid = r.TrainingCenterPkid!.Value,
            Name = Centers[r.TrainingCenterPkid.Value],
        };
        item.Promotion = Promotions[r.PromotionPkid!.Value];
    }
}
