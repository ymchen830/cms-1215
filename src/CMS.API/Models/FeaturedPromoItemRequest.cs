using System.ComponentModel.DataAnnotations;

namespace CMS.API.Models;

/// <summary>
/// Write DTO for dbo.FeaturedPromoItem. Pkid is IDENTITY: ignored on create, identifies the row on update.
/// </summary>
public class FeaturedPromoItemRequest
{
    public const byte MinSlot = 1;
    public const byte MaxSlot = 3;

    /// <summary>Optional: ignored on create; on update a missing pkid is 0, which matches no row.</summary>
    public int? Pkid { get; set; }

    [Required]
    public DateOnly? ScheduleOn { get; set; }

    [Required]
    public short? TrainingCenterPkid { get; set; }

    [Required]
    [Range(MinSlot, MaxSlot)]
    public byte? Slot { get; set; }

    [Required]
    public int? PromotionPkid { get; set; }

    [Required]
    [StringLength(100)]
    public string Topic { get; set; } = string.Empty;

    [Required]
    [StringLength(300)]
    public string Description { get; set; } = string.Empty;
}
