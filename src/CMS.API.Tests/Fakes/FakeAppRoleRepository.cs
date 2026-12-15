using CMS.API.Models;
using CMS.API.Repositories;

namespace CMS.API.Tests.Fakes;

/// <summary>In-memory stand-in for the Dapper repository so endpoint tests never touch SQL Server.</summary>
public class FakeAppRoleRepository : IAppRoleRepository
{
    private readonly List<AppRole> _roles =
    [
        new() { Pkid = 1, RoleId = "Admin", RoleName = "Administrator", PermissionLevel = 1, Description = "系統管理員", UserCount = 3 },
        new() { Pkid = 2, RoleId = "User", RoleName = "User", PermissionLevel = 100, Description = "一般使用者", UserCount = 0 },
        new() { Pkid = 3, RoleId = "Editor", RoleName = "Content Editor", PermissionLevel = 50, Description = null, UserCount = 0 },
    ];

    private int _nextPkid = 4;

    public Task<IEnumerable<AppRole>> GetAllAsync() =>
        Task.FromResult<IEnumerable<AppRole>>(_roles.OrderBy(r => r.RoleId).ToList());

    public Task<IEnumerable<AppRole>> QueryAsync(AppRoleQuery query)
    {
        IEnumerable<AppRole> result = _roles;

        if (!string.IsNullOrWhiteSpace(query.Keyword))
        {
            var keyword = query.Keyword.Trim();
            result = result.Where(r =>
                r.RoleId.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                r.RoleName.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                (r.Description?.Contains(keyword, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        if (query.PermissionLevelMin.HasValue)
        {
            result = result.Where(r => r.PermissionLevel >= query.PermissionLevelMin.Value);
        }

        if (query.PermissionLevelMax.HasValue)
        {
            result = result.Where(r => r.PermissionLevel <= query.PermissionLevelMax.Value);
        }

        return Task.FromResult<IEnumerable<AppRole>>(result.OrderBy(r => r.RoleId).ToList());
    }

    public Task<AppRole?> GetByIdAsync(string roleId) =>
        Task.FromResult(_roles.FirstOrDefault(r => string.Equals(r.RoleId, roleId, StringComparison.OrdinalIgnoreCase)));

    public Task<IEnumerable<AppRoleLookup>> GetLookupAsync() =>
        Task.FromResult<IEnumerable<AppRoleLookup>>(_roles
            .OrderBy(r => r.RoleId)
            .Select(r => new AppRoleLookup { RoleId = r.RoleId, RoleName = r.RoleName })
            .ToList());

    public Task<AppRole> CreateAsync(AppRoleRequest request)
    {
        var role = new AppRole
        {
            Pkid = _nextPkid++,
            RoleId = request.RoleId,
            RoleName = request.RoleName,
            PermissionLevel = request.PermissionLevel,
            Description = request.Description,
        };
        _roles.Add(role);
        return Task.FromResult(role);
    }

    public Task<bool> UpdateAsync(AppRoleRequest request)
    {
        var role = _roles.FirstOrDefault(r => string.Equals(r.RoleId, request.RoleId, StringComparison.OrdinalIgnoreCase));
        if (role is null)
        {
            return Task.FromResult(false);
        }

        role.RoleName = request.RoleName;
        role.PermissionLevel = request.PermissionLevel;
        role.Description = request.Description;
        return Task.FromResult(true);
    }

    public Task<bool> DeleteAsync(string roleId) =>
        Task.FromResult(_roles.RemoveAll(r => string.Equals(r.RoleId, roleId, StringComparison.OrdinalIgnoreCase)) > 0);
}
