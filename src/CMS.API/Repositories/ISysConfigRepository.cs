namespace CMS.API.Repositories;

public interface ISysConfigRepository
{
    /// <summary>Returns dbo.SysConfig.configValue for the key, or null when the row does not exist.</summary>
    Task<string?> GetValueAsync(string configKey);
}
