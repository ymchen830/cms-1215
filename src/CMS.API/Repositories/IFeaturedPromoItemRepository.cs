using CMS.API.Models;

namespace CMS.API.Repositories;

public interface IFeaturedPromoItemRepository
{
    Task<IEnumerable<FeaturedPromoItem>> GetAllAsync();
    Task<IEnumerable<FeaturedPromoItem>> QueryAsync(FeaturedPromoItemQuery query);
    Task<FeaturedPromoItem?> GetByIdAsync(int pkid);

    /// <summary>The item occupying a slot (ScheduleOn + TrainingCenter + Slot is unique), or null when it is free.</summary>
    Task<FeaturedPromoItem?> GetBySlotAsync(DateOnly scheduleOn, short trainingCenterPkid, byte slot);

    Task<FeaturedPromoItem> CreateAsync(FeaturedPromoItemRequest request);

    /// <summary>Returns false when no row with the given pkid exists.</summary>
    Task<bool> UpdateAsync(FeaturedPromoItemRequest request);

    /// <summary>
    /// Moves the item to another slot of the same day and training center; an item already in that slot
    /// takes the vacated one. Returns false when no row with the given pkid exists.
    /// </summary>
    Task<bool> MoveAsync(int pkid, byte newSlot);

    /// <summary>Returns false when no row with the given pkid exists.</summary>
    Task<bool> DeleteAsync(int pkid);
}
