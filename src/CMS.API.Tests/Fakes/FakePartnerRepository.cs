using CMS.API.Models;
using CMS.API.Repositories;

namespace CMS.API.Tests.Fakes;

/// <summary>In-memory stand-in for the Dapper repository so endpoint tests never touch SQL Server.</summary>
public class FakePartnerRepository : IPartnerRepository
{
    private short _nextPkid = 4;

    private readonly List<Partner> _partners =
    [
        new() { Pkid = 1, Name = "Microsoft", AppKey = "MS", NameOnPartnerMenu = "微軟 Microsoft", NameOnCourseDetailPage = "微軟", DisplayOrder = 2, ImageFilename = "ms.png", CourseCount = 4, CertificationCount = 2, PartnerCourseGroupCount = 1 },
        new() { Pkid = 2, Name = "Cisco", AppKey = "CISCO", NameOnPartnerMenu = "思科 Cisco", NameOnCourseDetailPage = "思科", DisplayOrder = 1, ImageFilename = null, CourseCount = 0, CertificationCount = 0, PartnerCourseGroupCount = 0 },
        new() { Pkid = 3, Name = "Oracle", AppKey = "ORA", NameOnPartnerMenu = "甲骨文 Oracle", NameOnCourseDetailPage = "甲骨文", DisplayOrder = 3, ImageFilename = "oracle.png", CourseCount = 0, CertificationCount = 1, PartnerCourseGroupCount = 0 },
    ];

    private static List<Partner> Ordered(IEnumerable<Partner> source) =>
        source.OrderBy(p => p.DisplayOrder).ThenBy(p => p.Pkid).ToList();

    public Task<IEnumerable<Partner>> GetAllAsync() => Task.FromResult<IEnumerable<Partner>>(Ordered(_partners));

    public Task<IEnumerable<Partner>> QueryAsync(PartnerQuery query)
    {
        IEnumerable<Partner> result = _partners;

        if (!string.IsNullOrWhiteSpace(query.Keyword))
        {
            var k = query.Keyword.Trim();
            bool Has(string? s) => s is not null && s.Contains(k, StringComparison.OrdinalIgnoreCase);
            result = result.Where(p => Has(p.Name) || Has(p.AppKey) || Has(p.NameOnPartnerMenu)
                                       || Has(p.NameOnCourseDetailPage) || Has(p.ImageFilename));
        }

        return Task.FromResult<IEnumerable<Partner>>(Ordered(result));
    }

    public Task<Partner?> GetByIdAsync(short pkid) =>
        Task.FromResult(_partners.FirstOrDefault(p => p.Pkid == pkid));

    public Task<IEnumerable<PartnerLookup>> GetLookupAsync() =>
        Task.FromResult<IEnumerable<PartnerLookup>>(Ordered(_partners)
            .Select(p => new PartnerLookup { Pkid = p.Pkid, Name = p.Name })
            .ToList());

    public Task<Partner> CreateAsync(PartnerRequest request)
    {
        var partner = new Partner { Pkid = _nextPkid++ };
        Apply(partner, request);
        _partners.Add(partner);
        return Task.FromResult(partner);
    }

    public Task<bool> UpdateAsync(PartnerRequest request)
    {
        var partner = _partners.FirstOrDefault(p => p.Pkid == request.Pkid);
        if (partner is null)
        {
            return Task.FromResult(false);
        }

        Apply(partner, request);
        return Task.FromResult(true);
    }

    public Task<bool> DeleteAsync(short pkid) =>
        Task.FromResult(_partners.RemoveAll(p => p.Pkid == pkid) > 0);

    private static void Apply(Partner partner, PartnerRequest request)
    {
        partner.Name = request.Name;
        partner.AppKey = request.AppKey;
        partner.NameOnPartnerMenu = request.NameOnPartnerMenu;
        partner.NameOnCourseDetailPage = request.NameOnCourseDetailPage;
        partner.DisplayOrder = request.DisplayOrder.GetValueOrDefault();
        partner.ImageFilename = string.IsNullOrWhiteSpace(request.ImageFilename) ? null : request.ImageFilename.Trim();
    }
}
