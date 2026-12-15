using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CMS.API.Repositories;

namespace CMS.API.Infrastructure;

public interface IDefaultPasswordProvider
{
    /// <summary>
    /// SHA-256 hash of the system default password, ready to store in dbo.AppUser.PasswordHash.
    /// Throws <see cref="DefaultPasswordConfigurationException"/> when the default password is not configured.
    /// </summary>
    Task<string> GetPasswordHashAsync();
}

/// <summary>dbo.SysConfig 'appConfig' is missing, is not a JSON object, or has no usable defaultPassword.</summary>
public class DefaultPasswordConfigurationException(string message, Exception? innerException = null)
    : Exception(message, innerException);

/// <summary>
/// Reads the default password from dbo.SysConfig (configKey 'appConfig', a JSON object with a
/// <c>defaultPassword</c> property) and hashes it with SHA-256 (64 upper-case hex characters, UTF-8 input).
/// </summary>
public class DefaultPasswordProvider(ISysConfigRepository sysConfig) : IDefaultPasswordProvider
{
    public const string ConfigKey = "appConfig";
    public const string PropertyName = "defaultPassword";

    public async Task<string> GetPasswordHashAsync()
    {
        var json = await sysConfig.GetValueAsync(ConfigKey)
            ?? throw new DefaultPasswordConfigurationException($"SysConfig '{ConfigKey}' was not found.");

        return Sha256Hex(ExtractDefaultPassword(json));
    }

    public static string ExtractDefaultPassword(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty(PropertyName, out var property)
                && property.ValueKind == JsonValueKind.String
                && property.GetString() is { Length: > 0 } password)
            {
                return password;
            }
        }
        catch (JsonException ex)
        {
            throw new DefaultPasswordConfigurationException($"SysConfig '{ConfigKey}' is not valid JSON.", ex);
        }

        throw new DefaultPasswordConfigurationException(
            $"SysConfig '{ConfigKey}' has no non-empty string property '{PropertyName}'.");
    }

    public static string Sha256Hex(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}
