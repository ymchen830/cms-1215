namespace CMS.API.Models;

/// <summary>Response model for dbo.FeaturedPromoItem, with its FK targets as nested objects.</summary>
public class FeaturedPromoItem
{
    public int Pkid { get; set; }
    public DateOnly ScheduleOn { get; set; }

    /// <summary>Position within the day (1-3); unique per ScheduleOn + TrainingCenter.</summary>
    public byte Slot { get; set; }

    public string Topic { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;

    public TrainingCenterLookup TrainingCenter { get; set; } = new();

    /// <summary>The dbo.Promotion2 row behind Promotion_pkid (carries the PromoCode).</summary>
    public Promotion2Lookup Promotion { get; set; } = new();
}
