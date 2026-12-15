using CMS.API.Models;

namespace CMS.API.Repositories;

public interface IPromotion2Repository
{
    /// <summary>
    /// Promotions whose PromoCode contains the keyword (all when blank), an exact match first, then newest first;
    /// at most <paramref name="max"/> rows.
    /// </summary>
    Task<IEnumerable<Promotion2Lookup>> SearchLookupAsync(string? keyword, int max);

    Task<Promotion2Lookup?> GetLookupByIdAsync(int pkid);
}
