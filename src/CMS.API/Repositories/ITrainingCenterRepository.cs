using CMS.API.Models;

namespace CMS.API.Repositories;

public interface ITrainingCenterRepository
{
    /// <summary>Slim list for tabs and dropdowns, ordered by DisplayOrder then pkid.</summary>
    Task<IEnumerable<TrainingCenterLookup>> GetLookupAsync();
}
