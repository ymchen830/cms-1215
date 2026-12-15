using CMS.API.Repositories;

namespace CMS.API.Tests.Fakes;

/// <summary>In-memory dbo.SysConfig. Tests may change <see cref="Values"/> to simulate a broken configuration.</summary>
public class FakeSysConfigRepository : ISysConfigRepository
{
    public const string DefaultPassword = "Def@ult-Pa55";

    public Dictionary<string, string> Values { get; } = new(StringComparer.OrdinalIgnoreCase)
    {
        ["appConfig"] = $$"""{"siteName":"CMS","defaultPassword":"{{DefaultPassword}}"}""",
    };

    public Task<string?> GetValueAsync(string configKey) =>
        Task.FromResult(Values.GetValueOrDefault(configKey));
}
