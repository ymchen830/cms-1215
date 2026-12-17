using CMS.API.Models;
using CMS.API.Repositories;

namespace CMS.API.Tests.Fakes;

/// <summary>In-memory stand-in for the Dapper repository so endpoint tests never touch SQL Server.</summary>
public class FakeCourseGroupRepository : ICourseGroupRepository
{
    private short _nextPkid = 4;

    private readonly List<CourseGroup> _groups =
    [
        new() { Pkid = 1, Description = "Programming", CourseCount = 5, PartnerCourseGroupCount = 1 },
        new() { Pkid = 2, Description = "Cloud 雲端", CourseCount = 0, PartnerCourseGroupCount = 2 },
        new() { Pkid = 3, Description = "Security", CourseCount = 0, PartnerCourseGroupCount = 0 },
    ];

    private static List<CourseGroup> Ordered(IEnumerable<CourseGroup> source) =>
        source.OrderBy(g => g.Pkid).ToList();

    public Task<IEnumerable<CourseGroup>> GetAllAsync() => Task.FromResult<IEnumerable<CourseGroup>>(Ordered(_groups));

    public Task<IEnumerable<CourseGroup>> QueryAsync(CourseGroupQuery query)
    {
        IEnumerable<CourseGroup> result = _groups;

        if (!string.IsNullOrWhiteSpace(query.Keyword))
        {
            var k = query.Keyword.Trim();
            result = result.Where(g => g.Description.Contains(k, StringComparison.OrdinalIgnoreCase));
        }

        return Task.FromResult<IEnumerable<CourseGroup>>(Ordered(result));
    }

    public Task<CourseGroup?> GetByIdAsync(short pkid) =>
        Task.FromResult(_groups.FirstOrDefault(g => g.Pkid == pkid));

    public Task<IEnumerable<CourseGroupLookup>> GetLookupAsync() =>
        Task.FromResult<IEnumerable<CourseGroupLookup>>(Ordered(_groups)
            .Select(g => new CourseGroupLookup { Pkid = g.Pkid, Description = g.Description })
            .ToList());

    public Task<CourseGroup> CreateAsync(CourseGroupRequest request)
    {
        var group = new CourseGroup { Pkid = _nextPkid++, Description = request.Description };
        _groups.Add(group);
        return Task.FromResult(group);
    }

    public Task<bool> UpdateAsync(CourseGroupRequest request)
    {
        var group = _groups.FirstOrDefault(g => g.Pkid == request.Pkid);
        if (group is null)
        {
            return Task.FromResult(false);
        }

        group.Description = request.Description;
        return Task.FromResult(true);
    }

    public Task<bool> DeleteAsync(short pkid) =>
        Task.FromResult(_groups.RemoveAll(g => g.Pkid == pkid) > 0);
}
