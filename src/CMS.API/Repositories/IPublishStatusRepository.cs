using CMS.API.Models;

namespace CMS.API.Repositories;

public interface IPublishStatusRepository
{
    Task<IEnumerable<PublishStatus>> GetAllAsync();
    Task<IEnumerable<PublishStatus>> QueryAsync(PublishStatusQuery query);
    Task<PublishStatus?> GetByIdAsync(byte pkid);

    /// <summary>Slim list for dropdowns, ordered by pkid.</summary>
    Task<IEnumerable<PublishStatusLookup>> GetLookupAsync();
    Task<PublishStatus> CreateAsync(PublishStatusRequest request);

    /// <summary>Returns false when no row with the given pkid exists.</summary>
    Task<bool> UpdateAsync(PublishStatusRequest request);

    /// <summary>Returns false when no row with the given pkid exists.</summary>
    Task<bool> DeleteAsync(byte pkid);
}
