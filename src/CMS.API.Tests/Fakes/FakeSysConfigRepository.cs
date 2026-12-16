using CMS.API.Repositories;

namespace CMS.API.Tests.Fakes;

/// <summary>In-memory dbo.SysConfig. Tests may change <see cref="Values"/> to simulate a broken configuration.</summary>
public class FakeSysConfigRepository : ISysConfigRepository
{
    public const string DefaultPassword = "Def@ult-Pa55";
    public const string SymmetricSecurityKey = "test-only-jwt-signing-key-0123456789-abcdef";

    public Dictionary<string, string> Values { get; } = new(StringComparer.OrdinalIgnoreCase)
    {
        ["appConfig"] = $$"""{"siteName":"CMS","defaultPassword":"{{DefaultPassword}}","symmetricSecurityKey":"{{SymmetricSecurityKey}}"}""",
    };

    public Task<string?> GetValueAsync(string configKey) =>
        Task.FromResult(Values.GetValueOrDefault(configKey));
}
