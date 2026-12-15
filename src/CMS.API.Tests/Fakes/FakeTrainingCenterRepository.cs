using CMS.API.Models;
using CMS.API.Repositories;

namespace CMS.API.Tests.Fakes;

/// <summary>In-memory stand-in for the Dapper repository so endpoint tests never touch SQL Server.</summary>
public class FakeTrainingCenterRepository : ITrainingCenterRepository
{
    // (pkid, name, displayOrder): 台中 has the lowest pkid but is displayed last.
    private static readonly (short Pkid, string Name, int DisplayOrder)[] Centers =
    [
        (1, "台中", 3),
        (2, "台北", 1),
        (3, "新竹", 2),
    ];

    public Task<IEnumerable<TrainingCenterLookup>> GetLookupAsync() =>
        Task.FromResult<IEnumerable<TrainingCenterLookup>>(Centers
            .OrderBy(c => c.DisplayOrder).ThenBy(c => c.Pkid)
            .Select(c => new TrainingCenterLookup { Pkid = c.Pkid, Name = c.Name })
            .ToList());
}
