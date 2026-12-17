using CMS.API.Models;
using CMS.API.Repositories;

namespace CMS.API.Tests.Fakes;

/// <summary>In-memory stand-in for the Dapper repository so endpoint tests never touch SQL Server.</summary>
public class FakePublishStatusRepository : IPublishStatusRepository
{
    private readonly List<PublishStatus> _statuses =
    [
        new() { Pkid = 1, Description = "草稿", IsDraft = true, IsPublished = false, IsDiscontinued = false, CourseCount = 2, Promotion2Count = 0 },
        new() { Pkid = 2, Description = "已發布", IsDraft = false, IsPublished = true, IsDiscontinued = false, CourseCount = 5, Promotion2Count = 3 },
        new() { Pkid = 3, Description = "已停用", IsDraft = false, IsPublished = false, IsDiscontinued = true, CourseCount = 0, Promotion2Count = 0 },
    ];

    public Task<IEnumerable<PublishStatus>> GetAllAsync() =>
        Task.FromResult<IEnumerable<PublishStatus>>(_statuses.OrderBy(s => s.Pkid).ToList());

    public Task<IEnumerable<PublishStatus>> QueryAsync(PublishStatusQuery query)
    {
        IEnumerable<PublishStatus> result = _statuses;

        if (!string.IsNullOrWhiteSpace(query.Keyword))
        {
            var keyword = query.Keyword.Trim();
            result = result.Where(s => s.Description.Contains(keyword, StringComparison.OrdinalIgnoreCase));
        }

        if (query.IsDraft.HasValue)
        {
            result = result.Where(s => s.IsDraft == query.IsDraft.Value);
        }

        if (query.IsPublished.HasValue)
        {
            result = result.Where(s => s.IsPublished == query.IsPublished.Value);
        }

        if (query.IsDiscontinued.HasValue)
        {
            result = result.Where(s => s.IsDiscontinued == query.IsDiscontinued.Value);
        }

        return Task.FromResult<IEnumerable<PublishStatus>>(result.OrderBy(s => s.Pkid).ToList());
    }

    public Task<PublishStatus?> GetByIdAsync(byte pkid) =>
        Task.FromResult(_statuses.FirstOrDefault(s => s.Pkid == pkid));

    public Task<IEnumerable<PublishStatusLookup>> GetLookupAsync() =>
        Task.FromResult<IEnumerable<PublishStatusLookup>>(_statuses
            .OrderBy(s => s.Pkid)
            .Select(s => new PublishStatusLookup { Pkid = s.Pkid, Description = s.Description })
            .ToList());

    public Task<PublishStatus> CreateAsync(PublishStatusRequest request)
    {
        var status = new PublishStatus
        {
            Pkid = request.Pkid!.Value,
            Description = request.Description,
            IsDraft = request.IsDraft.GetValueOrDefault(),
            IsPublished = request.IsPublished.GetValueOrDefault(),
            IsDiscontinued = request.IsDiscontinued.GetValueOrDefault(),
        };
        _statuses.Add(status);
        return Task.FromResult(status);
    }

    public Task<bool> UpdateAsync(PublishStatusRequest request)
    {
        var status = _statuses.FirstOrDefault(s => s.Pkid == request.Pkid);
        if (status is null)
        {
            return Task.FromResult(false);
        }

        status.Description = request.Description;
        status.IsDraft = request.IsDraft.GetValueOrDefault();
        status.IsPublished = request.IsPublished.GetValueOrDefault();
        status.IsDiscontinued = request.IsDiscontinued.GetValueOrDefault();
        return Task.FromResult(true);
    }

    public Task<bool> DeleteAsync(byte pkid) =>
        Task.FromResult(_statuses.RemoveAll(s => s.Pkid == pkid) > 0);
}
