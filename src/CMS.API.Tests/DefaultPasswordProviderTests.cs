using CMS.API.Infrastructure;
using CMS.API.Tests.Fakes;

namespace CMS.API.Tests;

public class DefaultPasswordProviderTests
{
    private readonly FakeSysConfigRepository _sysConfig = new();

    private DefaultPasswordProvider Provider => new(_sysConfig);

    [Fact]
    public void Sha256Hex_MatchesTheKnownVector_AndFitsThePasswordHashColumn()
    {
        var hash = DefaultPasswordProvider.Sha256Hex("abc");

        Assert.Equal("BA7816BF8F01CFEA414140DE5DAE2223B00361A396177A9CB410FF61F20015AD", hash);
        Assert.Equal(64, hash.Length); // dbo.AppUser.PasswordHash is nvarchar(800)
    }

    [Fact]
    public async Task GetPasswordHashAsync_HashesDefaultPasswordFromAppConfig()
    {
        _sysConfig.Values["appConfig"] = """{ "other": 1, "defaultPassword": "abc" }""";

        var hash = await Provider.GetPasswordHashAsync();

        Assert.Equal(DefaultPasswordProvider.Sha256Hex("abc"), hash);
    }

    [Fact]
    public async Task GetPasswordHashAsync_MissingRow_Throws()
    {
        _sysConfig.Values.Remove("appConfig");

        await Assert.ThrowsAsync<DefaultPasswordConfigurationException>(() => Provider.GetPasswordHashAsync());
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("\"abc\"")]
    [InlineData("{}")]
    [InlineData("""{"defaultPassword":""}""")]
    [InlineData("""{"defaultPassword":null}""")]
    [InlineData("""{"defaultPassword":12345678}""")]
    public async Task GetPasswordHashAsync_UnusableValue_Throws(string configValue)
    {
        _sysConfig.Values["appConfig"] = configValue;

        await Assert.ThrowsAsync<DefaultPasswordConfigurationException>(() => Provider.GetPasswordHashAsync());
    }
}
