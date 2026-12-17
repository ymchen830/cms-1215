using CMS.API.Models;
using CMS.API.Repositories;

namespace CMS.API.Tests.Fakes;

/// <summary>In-memory stand-in for the Dapper repository so endpoint tests never touch SQL Server.</summary>
public class FakeCourseRepository : ICourseRepository
{
    // Same keys/names as the Partner / CourseGroup / PublishStatus fakes.
    private static readonly Dictionary<short, string> Partners = new() { [1] = "Microsoft", [2] = "Cisco", [3] = "Oracle" };
    private static readonly Dictionary<short, string> Groups = new() { [1] = "Programming", [2] = "Cloud 雲端", [3] = "Security" };
    private static readonly Dictionary<byte, string> Statuses = new() { [1] = "草稿", [2] = "已發布", [3] = "已停用" };

    private int _nextPkid = 4;

    private readonly List<Course> _courses =
    [
        Build(1, "Azure 基礎", "AZ-900", "AZ900", "azure-fundamentals", 1, 1, 2, 2,
            new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31), 24, 18000m, 3.0m, true, faq: 2),
        Build(2, "C# Programming", "CS-101", "CS101", "csharp-programming", 1, 1, 1, 1,
            new DateOnly(2026, 3, 1), new DateOnly(2026, 6, 30), 16, 12000m, 2.5m, false),
        Build(3, "CCNA 認證", "CCNA-1", "CCNA200", "ccna", 2, 2, null, 3,
            new DateOnly(2025, 1, 1), new DateOnly(2025, 12, 31), 40, 25000m, 5.0m, false, hot: 1),
    ];

    private static Course Build(
        int pkid, string title, string courseId, string prodCourseId, string friendlyUrl, int displayOrder,
        short partner, short? group, byte status, DateOnly on, DateOnly off, short hour, decimal price,
        decimal credit, bool canRepeat, int faq = 0, int hot = 0) => new()
    {
        Pkid = pkid,
        Title = title,
        CourseId = courseId,
        ProdCourseId = prodCourseId,
        FriendlyUrl = friendlyUrl,
        DisplayOrder = displayOrder,
        Partner = new PartnerLookup { Pkid = partner, Name = Partners[partner] },
        CourseGroup = group is { } g ? new CourseGroupLookup { Pkid = g, Description = Groups[g] } : null,
        PublishStatus = new PublishStatusLookup { Pkid = status, Description = Statuses[status] },
        ScheduleOn = on,
        ScheduleOff = off,
        Hour = hour,
        ListPrice = price,
        LearningCredit = credit,
        CanRepeat = canRepeat,
        FaqCount = faq,
        HotCourseCount = hot,
    };

    private static List<Course> Ordered(IEnumerable<Course> source) =>
        source.OrderBy(c => c.DisplayOrder).ThenByDescending(c => c.Pkid).ToList();

    public Task<IEnumerable<Course>> GetAllAsync() => Task.FromResult<IEnumerable<Course>>(Ordered(_courses));

    public Task<IEnumerable<Course>> QueryAsync(CourseQuery query)
    {
        IEnumerable<Course> result = _courses;

        if (!string.IsNullOrWhiteSpace(query.Keyword))
        {
            var k = query.Keyword.Trim();
            bool Has(string? s) => s is not null && s.Contains(k, StringComparison.OrdinalIgnoreCase);
            result = result.Where(c => Has(c.Title) || Has(c.OfficialTitle) || Has(c.CourseId)
                                       || Has(c.ProdCourseId) || Has(c.FriendlyUrl));
        }

        if (query.PartnerPkid is { } partner)
        {
            result = result.Where(c => c.Partner.Pkid == partner);
        }

        if (query.CourseGroupPkid is { } group)
        {
            result = result.Where(c => c.CourseGroup?.Pkid == group);
        }

        if (query.PublishStatusPkid is { } status)
        {
            result = result.Where(c => c.PublishStatus.Pkid == status);
        }

        if (query.CanRepeat is { } canRepeat)
        {
            result = result.Where(c => c.CanRepeat == canRepeat);
        }

        if (query.ScheduleOnFrom is { } onFrom) result = result.Where(c => c.ScheduleOn >= onFrom);
        if (query.ScheduleOnTo is { } onTo) result = result.Where(c => c.ScheduleOn <= onTo);
        if (query.ScheduleOffFrom is { } offFrom) result = result.Where(c => c.ScheduleOff >= offFrom);
        if (query.ScheduleOffTo is { } offTo) result = result.Where(c => c.ScheduleOff <= offTo);

        return Task.FromResult<IEnumerable<Course>>(Ordered(result));
    }

    public Task<Course?> GetByIdAsync(int pkid) =>
        Task.FromResult(_courses.FirstOrDefault(c => c.Pkid == pkid));

    public Task<Course> CreateAsync(CourseRequest request)
    {
        var course = new Course { Pkid = _nextPkid++ };
        Apply(course, request);
        _courses.Add(course);
        return Task.FromResult(course);
    }

    public Task<bool> UpdateAsync(CourseRequest request)
    {
        var course = _courses.FirstOrDefault(c => c.Pkid == request.Pkid);
        if (course is null)
        {
            return Task.FromResult(false);
        }

        Apply(course, request);
        return Task.FromResult(true);
    }

    public Task<bool> DeleteAsync(int pkid) =>
        Task.FromResult(_courses.RemoveAll(c => c.Pkid == pkid) > 0);

    private static void Apply(Course course, CourseRequest r)
    {
        static string? Blank(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();

        course.Title = r.Title.Trim();
        course.OfficialTitle = Blank(r.OfficialTitle);
        course.CourseId = r.CourseId.Trim();
        course.ProdCourseId = r.ProdCourseId.Trim();
        course.FriendlyUrl = r.FriendlyUrl.Trim();
        course.DisplayOrder = r.DisplayOrder.GetValueOrDefault();
        course.Partner = new PartnerLookup { Pkid = r.PartnerPkid!.Value, Name = Partners[r.PartnerPkid.Value] };
        course.CourseGroup = r.CourseGroupPkid is { } g
            ? new CourseGroupLookup { Pkid = g, Description = Groups[g] }
            : null;
        course.PublishStatus = new PublishStatusLookup
        {
            Pkid = r.PublishStatusPkid!.Value,
            Description = Statuses[r.PublishStatusPkid.Value],
        };
        course.ScheduleOn = r.ScheduleOn!.Value;
        course.ScheduleOff = r.ScheduleOff!.Value;
        course.Hour = r.Hour;
        course.ListPrice = r.ListPrice;
        course.LearningCredit = r.LearningCredit;
        course.Material = Blank(r.Material);
        course.Objective = Blank(r.Objective);
        course.Target = Blank(r.Target);
        course.Prerequisites = Blank(r.Prerequisites);
        course.Outline = Blank(r.Outline);
        course.TowardCertOrExam = Blank(r.TowardCertOrExam);
        course.Note = Blank(r.Note);
        course.OtherInfo = Blank(r.OtherInfo);
        course.CanRepeat = r.CanRepeat.GetValueOrDefault();
    }
}
