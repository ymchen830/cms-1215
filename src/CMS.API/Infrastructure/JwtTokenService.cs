using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using CMS.API.Repositories;
using Microsoft.IdentityModel.Tokens;

namespace CMS.API.Infrastructure;

public interface IJwtTokenService
{
    /// <summary>
    /// Builds an HS256-signed access token for the user, valid for <see cref="JwtTokenService.Lifetime"/>.
    /// Throws <see cref="JwtConfigurationException"/> when the signing key is not configured.
    /// </summary>
    Task<string> CreateAccessTokenAsync(string userId, string userName, IEnumerable<string> roleIds);
}

/// <summary>dbo.SysConfig 'appConfig' is missing, is not a JSON object, or has no usable symmetricSecurityKey.</summary>
public class JwtConfigurationException(string message, Exception? innerException = null)
    : Exception(message, innerException);

/// <summary>
/// Issues JWT access tokens. The signing secret is read on every call from dbo.SysConfig
/// (configKey 'appConfig', JSON property <c>symmetricSecurityKey</c>, UTF-8 bytes), so it is never hard-coded.
/// Claims: <c>sub</c> = UserId, <c>name</c> = UserName, one <c>role</c> per RoleId, plus <c>jti</c> / <c>iat</c> / <c>exp</c>.
/// </summary>
public class JwtTokenService(ISysConfigRepository sysConfig) : IJwtTokenService
{
    public const string ConfigKey = "appConfig";
    public const string PropertyName = "symmetricSecurityKey";
    public static readonly TimeSpan Lifetime = TimeSpan.FromHours(24);

    /// <summary>HS256 needs a key of at least 256 bits.</summary>
    private const int MinKeyBytes = 32;

    public async Task<string> CreateAccessTokenAsync(string userId, string userName, IEnumerable<string> roleIds)
    {
        var signingKey = await LoadSigningKeyAsync(sysConfig);

        var now = DateTime.UtcNow;
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, userId),
            new(JwtRegisteredClaimNames.Name, userName),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")),
            new(JwtRegisteredClaimNames.Iat, EpochTime.GetIntDate(now).ToString(), ClaimValueTypes.Integer64),
        };
        claims.AddRange(roleIds.Distinct(StringComparer.Ordinal).Select(roleId => new Claim("role", roleId)));

        var token = new JwtSecurityToken(
            claims: claims,
            notBefore: now,
            expires: now.Add(Lifetime),
            signingCredentials: new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256));

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    /// <summary>
    /// Reads the HS256 signing key from SysConfig 'appConfig'. Used both to issue tokens (here) and to
    /// validate them (JwtAuthenticationSetup), so the two always agree.
    /// Throws <see cref="JwtConfigurationException"/> when the key is missing or shorter than 256 bits.
    /// </summary>
    public static async Task<SymmetricSecurityKey> LoadSigningKeyAsync(ISysConfigRepository sysConfig)
    {
        var json = await sysConfig.GetValueAsync(ConfigKey)
            ?? throw new JwtConfigurationException($"SysConfig '{ConfigKey}' was not found.");
        var keyBytes = Encoding.UTF8.GetBytes(ExtractSigningKey(json));
        if (keyBytes.Length < MinKeyBytes)
        {
            throw new JwtConfigurationException(
                $"SysConfig '{ConfigKey}'.{PropertyName} must be at least {MinKeyBytes} bytes for HS256.");
        }

        return new SymmetricSecurityKey(keyBytes);
    }

    public static string ExtractSigningKey(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty(PropertyName, out var property)
                && property.ValueKind == JsonValueKind.String
                && property.GetString() is { Length: > 0 } key)
            {
                return key;
            }
        }
        catch (JsonException ex)
        {
            throw new JwtConfigurationException($"SysConfig '{ConfigKey}' is not valid JSON.", ex);
        }

        throw new JwtConfigurationException(
            $"SysConfig '{ConfigKey}' has no non-empty string property '{PropertyName}'.");
    }
}
