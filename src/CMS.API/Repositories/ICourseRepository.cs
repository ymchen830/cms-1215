using CMS.API.Models;

namespace CMS.API.Repositories;

public interface ICourseRepository
{
    Task<IEnumerable<Course>> GetAllAsync();
    Task<IEnumerable<Course>> QueryAsync(CourseQuery query);
    Task<Course?> GetByIdAsync(int pkid);
    Task<Course> CreateAsync(CourseRequest request);

    /// <summary>Returns false when no row with the given pkid exists.</summary>
    Task<bool> UpdateAsync(CourseRequest request);

    /// <summary>Returns false when no row with the given pkid exists.</summary>
    Task<bool> DeleteAsync(int pkid);
}
