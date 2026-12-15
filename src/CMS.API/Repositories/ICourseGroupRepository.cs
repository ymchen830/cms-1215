using CMS.API.Models;

namespace CMS.API.Repositories;

public interface ICourseGroupRepository
{
    Task<IEnumerable<CourseGroup>> GetAllAsync();
    Task<IEnumerable<CourseGroup>> QueryAsync(CourseGroupQuery query);
    Task<CourseGroup?> GetByIdAsync(short pkid);

    /// <summary>Slim list for dropdowns, ordered by pkid.</summary>
    Task<IEnumerable<CourseGroupLookup>> GetLookupAsync();
    Task<CourseGroup> CreateAsync(CourseGroupRequest request);

    /// <summary>Returns false when no row with the given pkid exists.</summary>
    Task<bool> UpdateAsync(CourseGroupRequest request);

    /// <summary>Returns false when no row with the given pkid exists.</summary>
    Task<bool> DeleteAsync(short pkid);
}
