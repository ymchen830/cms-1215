using System.Net;
using System.Net.Http.Json;
using CMS.API.Models;

namespace CMS.API.Tests;

/// <summary>
/// Endpoint tests for /api/featuredPromoItems and its lookups (/api/lookups/trainingCenters,
/// /api/lookups/promotion2s). A fresh factory (and fake repositories) per test.
/// Seed: items 1-3 are 台北 (pkid 2) in the week 2026-03-16 (Mon) to 2026-03-22 (Sun); 4 and 5 are 台北
/// just outside that week; 6 is 新竹 (pkid 3) on 2026-03-16.
/// </summary>
public sealed class FeaturedPromoItemsEndpointTests : IDisposable
{
    private const string BaseUrl = "/api/featuredPromoItems";
    private static readonly System.Text.Json.JsonSerializerOptions WebJson = new(System.Text.Json.JsonSerializerDefaults.Web);

    private readonly CmsApiFactory _factory = new();
    private readonly HttpClient _client;

    public FeaturedPromoItemsEndpointTests() => _client = _factory.CreateClient();

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    private static FeaturedPromoItemRequest ValidRequest(int pkid = 0) => new()
    {
        Pkid = pkid,
        ScheduleOn = new DateOnly(2026, 3, 18),
        TrainingCenterPkid = 2,
        Slot = 1,
        PromotionPkid = 3,
        Topic = " n8n 工作坊 ",
        Description = " 三天實作 ",
    };

    // ---------- List ----------

    [Fact]
    public async Task GetAll_ReturnsItemsOrderedByDateThenCenterThenSlot()
    {
        var items = await _client.GetFromJsonAsync<List<FeaturedPromoItem>>(BaseUrl);

        Assert.NotNull(items);
        Assert.Equal([5, 1, 2, 6, 3, 4], items.Select(i => i.Pkid));
    }

    [Fact]
    public async Task GetAll_UsesCamelCaseJsonIsoDatesAndNestedLookups()
    {
        var json = await _client.GetStringAsync(BaseUrl);

        Assert.Contains("\"pkid\":1", json);
        Assert.Contains("\"scheduleOn\":\"2026-03-16\"", json);
        Assert.Contains("\"slot\":1", json);
        Assert.Contains("\"trainingCenter\":{\"pkid\":2,\"name\":\"台北\"}", json);
        Assert.Contains("\"promotion\":{\"pkid\":1,\"promoCode\":\"20251204_SkillTrainAI\"", json);
    }

    // ---------- Filter: one-week ScheduleOn ----------

    [Fact]
    public async Task Query_EmptyFilter_ReturnsAllItems()
    {
        var items = await PostQueryAsync(new FeaturedPromoItemQuery());

        Assert.Equal(6, items.Count);
    }

    [Theory]
    [InlineData("2026-03-16")] // Monday: first day of the week
    [InlineData("2026-03-18")] // Wednesday
    [InlineData("2026-03-22")] // Sunday: last day of the same week
    public async Task Query_WeekOf_ReturnsMondayToSundayOfThatWeek(string weekOf)
    {
        var items = await PostQueryAsync(new FeaturedPromoItemQuery { WeekOf = DateOnly.Parse(weekOf) });

        Assert.Equal([1, 2, 6, 3], items.Select(i => i.Pkid));
        Assert.All(items, i => Assert.InRange(i.ScheduleOn, new DateOnly(2026, 3, 16), new DateOnly(2026, 3, 22)));
    }

    [Fact]
    public async Task Query_WeekOf_ExcludesTheSundayBeforeAndTheMondayAfter()
    {
        var items = await PostQueryAsync(new FeaturedPromoItemQuery { WeekOf = new DateOnly(2026, 3, 18) });

        Assert.DoesNotContain(items, i => i.Pkid == 5); // 2026-03-15, previous Sunday
        Assert.DoesNotContain(items, i => i.Pkid == 4); // 2026-03-23, next Monday
    }

    [Theory]
    [InlineData("2026-03-15", 5)] // the previous week ends on that Sunday
    [InlineData("2026-03-23", 4)] // the next week starts on that Monday
    public async Task Query_WeekOf_AdjacentWeeksHoldOnlyTheirOwnItems(string weekOf, int expectedPkid)
    {
        var items = await PostQueryAsync(new FeaturedPromoItemQuery { WeekOf = DateOnly.Parse(weekOf) });

        Assert.Equal([expectedPkid], items.Select(i => i.Pkid));
    }

    [Fact]
    public async Task Query_WeekOf_WeekWithoutItems_ReturnsEmptyList()
    {
        var items = await PostQueryAsync(new FeaturedPromoItemQuery { WeekOf = new DateOnly(2026, 6, 1) });

        Assert.Empty(items);
    }

    [Fact]
    public async Task Query_WeekOf_IsSentAsIsoDateInJson()
    {
        var response = await _client.PostAsJsonAsync($"{BaseUrl}/query", new { weekOf = "2026-03-20", trainingCenterPkid = 3 });

        response.EnsureSuccessStatusCode();
        var items = await response.Content.ReadFromJsonAsync<List<FeaturedPromoItem>>();
        Assert.Equal([6], items!.Select(i => i.Pkid));
    }

    // ---------- Filter: TrainingCenter ----------

    [Fact]
    public async Task Query_ByTrainingCenter_ReturnsOnlyThatCentersItems()
    {
        var items = await PostQueryAsync(new FeaturedPromoItemQuery { TrainingCenterPkid = 3 });

        Assert.Equal([6], items.Select(i => i.Pkid));
        Assert.All(items, i => Assert.Equal("新竹", i.TrainingCenter.Name));
    }

    [Fact]
    public async Task Query_ByTrainingCenterWithoutItems_ReturnsEmptyList()
    {
        var items = await PostQueryAsync(new FeaturedPromoItemQuery { TrainingCenterPkid = 1 });

        Assert.Empty(items);
    }

    [Fact]
    public async Task Query_TrainingCenterAndWeek_AreAnded()
    {
        var items = await PostQueryAsync(new FeaturedPromoItemQuery
        {
            TrainingCenterPkid = 2,
            WeekOf = new DateOnly(2026, 3, 19),
        });

        Assert.Equal([1, 2, 3], items.Select(i => i.Pkid));
    }

    // ---------- Lookups ----------

    [Fact]
    public async Task TrainingCentersLookup_ReturnsPkidAndNameOrderedByDisplayOrder()
    {
        var json = await _client.GetStringAsync("/api/lookups/trainingCenters");
        var lookup = await _client.GetFromJsonAsync<List<TrainingCenterLookup>>("/api/lookups/trainingCenters");

        Assert.Equal("[{\"pkid\":2,\"name\":\"台北\"},{\"pkid\":3,\"name\":\"新竹\"},{\"pkid\":1,\"name\":\"台中\"}]", json);
        Assert.Equal(3, lookup!.Count);
    }

    [Fact]
    public async Task PromoCodeLookup_MatchesPartOfThePromoCodeIgnoringCase()
    {
        var lookup = await GetPromotionsAsync("googleai");

        var promotion = Assert.Single(lookup);
        Assert.Equal(2, promotion.Pkid);
        Assert.Equal("251211_GoogleAI", promotion.PromoCode);
        Assert.Equal("Google AI工具一次掌握", promotion.Topic);
        Assert.Equal("不需技術基礎", promotion.Description);
    }

    [Fact]
    public async Task PromoCodeLookup_PutsTheExactPromoCodeFirst()
    {
        var lookup = await GetPromotionsAsync(" AI ");

        Assert.Equal([4, 2, 1], lookup.Select(p => p.Pkid)); // "AI" itself, then the other codes containing it
    }

    [Fact]
    public async Task PromoCodeLookup_UnknownPromoCode_ReturnsEmptyList()
    {
        Assert.Empty(await GetPromotionsAsync("no-such-code"));
    }

    [Fact]
    public async Task PromoCodeLookup_WithoutKeyword_ReturnsNewestFirst()
    {
        var lookup = await _client.GetFromJsonAsync<List<Promotion2Lookup>>("/api/lookups/promotion2s");

        Assert.Equal([4, 3, 2, 1], lookup!.Select(p => p.Pkid));
    }

    [Fact]
    public async Task PromoCodeLookup_UsesCamelCaseJson()
    {
        var json = await _client.GetStringAsync("/api/lookups/promotion2s?keyword=n8n");

        Assert.StartsWith("[{\"pkid\":3,\"promoCode\":\"20251215_n8n\",\"topic\":", json);
    }

    // ---------- View ----------

    [Fact]
    public async Task GetById_ExistingItem_ReturnsItemWithPromoCode()
    {
        var item = await _client.GetFromJsonAsync<FeaturedPromoItem>($"{BaseUrl}/2");

        Assert.NotNull(item);
        Assert.Equal(new DateOnly(2026, 3, 16), item.ScheduleOn);
        Assert.Equal(2, item.Slot);
        Assert.Equal("台北", item.TrainingCenter.Name);
        Assert.Equal(2, item.Promotion.Pkid);
        Assert.Equal("251211_GoogleAI", item.Promotion.PromoCode);
        Assert.Equal("Google AI工具一次掌握", item.Topic);
    }

    [Fact]
    public async Task GetById_UnknownItem_Returns404()
    {
        var response = await _client.GetAsync($"{BaseUrl}/99");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("99999999999")] // outside int
    public async Task GetById_InvalidId_Returns400(string id)
    {
        var response = await _client.GetAsync($"{BaseUrl}/{id}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---------- New ----------

    [Fact]
    public async Task Create_ValidRequest_Returns201WithNewPkid()
    {
        var response = await _client.PostAsJsonAsync(BaseUrl, ValidRequest(pkid: 77));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<FeaturedPromoItem>();
        Assert.Equal(7, created!.Pkid); // IDENTITY: body pkid is ignored
        Assert.EndsWith($"{BaseUrl}/7", response.Headers.Location?.AbsolutePath, StringComparison.OrdinalIgnoreCase);

        var fetched = await _client.GetFromJsonAsync<FeaturedPromoItem>($"{BaseUrl}/7");
        Assert.Equal(new DateOnly(2026, 3, 18), fetched!.ScheduleOn);
        Assert.Equal(1, fetched.Slot);
        Assert.Equal("台北", fetched.TrainingCenter.Name);
        Assert.Equal("20251215_n8n", fetched.Promotion.PromoCode);
        Assert.Equal("n8n 工作坊", fetched.Topic); // trimmed
        Assert.Equal("三天實作", fetched.Description);
    }

    [Theory]
    [InlineData("scheduleOn")]
    [InlineData("trainingCenterPkid")]
    [InlineData("slot")]
    [InlineData("promotionPkid")]
    [InlineData("topic")]
    [InlineData("description")]
    public async Task Create_MissingRequiredField_Returns400(string field)
    {
        var body = System.Text.Json.JsonSerializer.SerializeToNode(
            ValidRequest(), WebJson)!
            .AsObject();
        body.Remove(field);

        var response = await _client.PostAsJsonAsync(BaseUrl, body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    public async Task Create_SlotOutsideOneToThree_Returns400(byte slot)
    {
        var request = ValidRequest();
        request.Slot = slot;

        var response = await _client.PostAsJsonAsync(BaseUrl, request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Create_TopicTooLong_Returns400()
    {
        var request = ValidRequest();
        request.Topic = new string('x', 101);

        var response = await _client.PostAsJsonAsync(BaseUrl, request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Create_DescriptionTooLong_Returns400()
    {
        var request = ValidRequest();
        request.Description = new string('x', 301);

        var response = await _client.PostAsJsonAsync(BaseUrl, request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData(99, 3)] // unknown training center
    [InlineData(2, 99)] // unknown promotion
    public async Task Create_UnknownForeignKey_Returns400(short center, int promotion)
    {
        var request = ValidRequest();
        request.TrainingCenterPkid = center;
        request.PromotionPkid = promotion;

        var response = await _client.PostAsJsonAsync(BaseUrl, request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"{BaseUrl}/7")).StatusCode);
    }

    [Fact]
    public async Task Create_SlotAlreadyUsed_Returns409()
    {
        var request = ValidRequest();
        request.ScheduleOn = new DateOnly(2026, 3, 16); // item 1 is 台北 slot 1 that day

        var response = await _client.PostAsJsonAsync(BaseUrl, request);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"{BaseUrl}/7")).StatusCode);
    }

    [Fact]
    public async Task Create_SameDateAndSlotInAnotherTrainingCenter_Succeeds()
    {
        var request = ValidRequest();
        request.ScheduleOn = new DateOnly(2026, 3, 16);
        request.TrainingCenterPkid = 1;

        var response = await _client.PostAsJsonAsync(BaseUrl, request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    // ---------- Edit ----------

    [Fact]
    public async Task Update_ExistingItem_Returns200AndPersists()
    {
        var request = ValidRequest(pkid: 2);
        request.ScheduleOn = new DateOnly(2026, 3, 16);
        request.Slot = 2; // its own slot
        request.PromotionPkid = 1;

        var response = await _client.PutAsJsonAsync(BaseUrl, request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.Content.ReadFromJsonAsync<FeaturedPromoItem>();
        Assert.Equal("20251204_SkillTrainAI", updated!.Promotion.PromoCode);

        var fetched = await _client.GetFromJsonAsync<FeaturedPromoItem>($"{BaseUrl}/2");
        Assert.Equal(1, fetched!.Promotion.Pkid);
        Assert.Equal("n8n 工作坊", fetched.Topic);
        Assert.Equal("三天實作", fetched.Description);
        Assert.Equal(2, fetched.Slot);
    }

    [Fact]
    public async Task Update_UnknownItem_Returns404()
    {
        var response = await _client.PutAsJsonAsync(BaseUrl, ValidRequest(pkid: 99));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Update_MissingTopic_Returns400()
    {
        var request = ValidRequest(pkid: 1);
        request.Topic = "";

        var response = await _client.PutAsJsonAsync(BaseUrl, request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Update_UnknownPromotion_Returns400()
    {
        var request = ValidRequest(pkid: 1);
        request.PromotionPkid = 99;

        var response = await _client.PutAsJsonAsync(BaseUrl, request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Update_IntoSlotOfAnotherItem_Returns409AndLeavesBothUnchanged()
    {
        var request = ValidRequest(pkid: 2);
        request.ScheduleOn = new DateOnly(2026, 3, 16);
        request.Slot = 1; // item 1's slot

        var response = await _client.PutAsJsonAsync(BaseUrl, request);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(2, (await _client.GetFromJsonAsync<FeaturedPromoItem>($"{BaseUrl}/2"))!.Slot);
        Assert.Equal(1, (await _client.GetFromJsonAsync<FeaturedPromoItem>($"{BaseUrl}/1"))!.Slot);
    }

    // ---------- Move slot ----------

    [Fact]
    public async Task MoveDown_SwapsWithTheItemInTheNextSlot()
    {
        var response = await _client.PostAsync($"{BaseUrl}/1/moveDown", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(2, (await response.Content.ReadFromJsonAsync<FeaturedPromoItem>())!.Slot);
        Assert.Equal(1, (await _client.GetFromJsonAsync<FeaturedPromoItem>($"{BaseUrl}/2"))!.Slot);
    }

    [Fact]
    public async Task MoveUp_SwapsWithTheItemInThePreviousSlot()
    {
        var response = await _client.PostAsync($"{BaseUrl}/2/moveUp", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, (await response.Content.ReadFromJsonAsync<FeaturedPromoItem>())!.Slot);
        Assert.Equal(2, (await _client.GetFromJsonAsync<FeaturedPromoItem>($"{BaseUrl}/1"))!.Slot);
    }

    [Fact]
    public async Task MoveDown_IntoAnEmptySlot_OnlyMovesThatItem()
    {
        var response = await _client.PostAsync($"{BaseUrl}/2/moveDown", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(3, (await response.Content.ReadFromJsonAsync<FeaturedPromoItem>())!.Slot);
        Assert.Equal(1, (await _client.GetFromJsonAsync<FeaturedPromoItem>($"{BaseUrl}/1"))!.Slot);
    }

    [Fact]
    public async Task Move_DoesNotTouchOtherTrainingCentersOrDays()
    {
        await _client.PostAsync($"{BaseUrl}/1/moveDown", null);

        Assert.Equal(1, (await _client.GetFromJsonAsync<FeaturedPromoItem>($"{BaseUrl}/6"))!.Slot); // 新竹, same day
        Assert.Equal(1, (await _client.GetFromJsonAsync<FeaturedPromoItem>($"{BaseUrl}/3"))!.Slot); // 台北, other day
    }

    [Fact]
    public async Task MoveUp_FromTheFirstSlot_Returns400()
    {
        var response = await _client.PostAsync($"{BaseUrl}/1/moveUp", null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(1, (await _client.GetFromJsonAsync<FeaturedPromoItem>($"{BaseUrl}/1"))!.Slot);
    }

    [Fact]
    public async Task MoveDown_FromTheLastSlot_Returns400()
    {
        await _client.PostAsync($"{BaseUrl}/2/moveDown", null); // 2 -> 3

        var response = await _client.PostAsync($"{BaseUrl}/2/moveDown", null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(3, (await _client.GetFromJsonAsync<FeaturedPromoItem>($"{BaseUrl}/2"))!.Slot);
    }

    [Theory]
    [InlineData("moveUp")]
    [InlineData("moveDown")]
    public async Task Move_UnknownItem_Returns404(string action)
    {
        var response = await _client.PostAsync($"{BaseUrl}/99/{action}", null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // ---------- Delete ----------

    [Fact]
    public async Task Delete_ExistingItem_Returns204AndRemoves()
    {
        var response = await _client.DeleteAsync($"{BaseUrl}/2");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"{BaseUrl}/2")).StatusCode);
    }

    [Fact]
    public async Task Delete_UnknownItem_Returns404()
    {
        var response = await _client.DeleteAsync($"{BaseUrl}/99");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Delete_FreesTheSlotForANewItem()
    {
        await _client.DeleteAsync($"{BaseUrl}/1");
        var request = ValidRequest();
        request.ScheduleOn = new DateOnly(2026, 3, 16);

        var response = await _client.PostAsJsonAsync(BaseUrl, request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    private async Task<List<FeaturedPromoItem>> PostQueryAsync(FeaturedPromoItemQuery query)
    {
        var response = await _client.PostAsJsonAsync($"{BaseUrl}/query", query);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<List<FeaturedPromoItem>>())!;
    }

    private async Task<List<Promotion2Lookup>> GetPromotionsAsync(string keyword) =>
        (await _client.GetFromJsonAsync<List<Promotion2Lookup>>(
            $"/api/lookups/promotion2s?keyword={Uri.EscapeDataString(keyword)}"))!;
}
