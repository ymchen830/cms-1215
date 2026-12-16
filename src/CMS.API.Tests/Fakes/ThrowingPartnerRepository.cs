using CMS.API.Models;
using CMS.API.Repositories;

namespace CMS.API.Tests.Fakes;

/// <summary>Every call fails with an exception whose text holds details that must never reach the client.</summary>
public class ThrowingPartnerRepository : IPartnerRepository
{
    public const string SecretMessage =
        "Invalid column in SELECT pkid FROM dbo.Partner; Server=db01;User Id=sa;Password=TopSecret1";

    private static InvalidOperationException Failure() => new(SecretMessage);

    public Task<IEnumerable<Partner>> GetAllAsync() => throw Failure();
    public Task<IEnumerable<Partner>> QueryAsync(PartnerQuery query) => throw Failure();
    public Task<Partner?> GetByIdAsync(short pkid) => throw Failure();
    public Task<IEnumerable<PartnerLookup>> GetLookupAsync() => throw Failure();
    public Task<Partner> CreateAsync(PartnerRequest request) => throw Failure();
    public Task<bool> UpdateAsync(PartnerRequest request) => throw Failure();
    public Task<bool> DeleteAsync(short pkid) => throw Failure();
}
