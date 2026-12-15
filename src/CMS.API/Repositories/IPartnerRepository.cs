using CMS.API.Models;

namespace CMS.API.Repositories;

public interface IPartnerRepository
{
    Task<IEnumerable<Partner>> GetAllAsync();
    Task<IEnumerable<Partner>> QueryAsync(PartnerQuery query);
    Task<Partner?> GetByIdAsync(short pkid);

    /// <summary>Slim list for dropdowns, ordered by DisplayOrder then pkid.</summary>
    Task<IEnumerable<PartnerLookup>> GetLookupAsync();
    Task<Partner> CreateAsync(PartnerRequest request);

    /// <summary>Returns false when no row with the given pkid exists.</summary>
    Task<bool> UpdateAsync(PartnerRequest request);

    /// <summary>Returns false when no row with the given pkid exists.</summary>
    Task<bool> DeleteAsync(short pkid);
}
