using CMS.API.Models;
using CMS.API.Repositories;

namespace CMS.API.Tests.Fakes;

/// <summary>In-memory stand-in for the Dapper repository so endpoint tests never touch SQL Server.</summary>
/// <param name="tokenSessions">Its rows refer to users, like FK_AgentTokenSession_AppUser.</param>
public class FakeAppUserRepository(FakeAgentTokenSessionRepository tokenSessions) : IAppUserRepository
{
    private static readonly Dictionary<string, string> RoleNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Admin"] = "Administrator",
        ["User"] = "User",
        ["Editor"] = "Content Editor",
    };

    private readonly List<AppUser> _users =
    [
        NewUser(1, "alice@example.com", "Alice Chen", true, new DateTime(2026, 1, 2, 3, 4, 5), "Admin", "User"),
        NewUser(2, "bob@example.com", "Bob Lin", true, null, "User"),
        NewUser(3, "carol@example.com", "Carol Wang", false, null),
    ];

    private int _nextPkid = 4;

    /// <summary>Password hash stored per UserId, so tests can check what the API persisted.</summary>
    public Dictionary<string, string> PasswordHashes { get; } = new(StringComparer.OrdinalIgnoreCase)
    {
        ["alice@example.com"] = "seed-hash-alice",
        ["bob@example.com"] = "seed-hash-bob",
        ["carol@example.com"] = "seed-hash-carol",
    };

    public Task<IEnumerable<AppUser>> GetAllAsync() =>
        Task.FromResult<IEnumerable<AppUser>>(_users.OrderBy(u => u.UserId).ToList());

    public Task<IEnumerable<AppUser>> QueryAsync(AppUserQuery query)
    {
        IEnumerable<AppUser> result = _users;

        if (!string.IsNullOrWhiteSpace(query.Keyword))
        {
            var keyword = query.Keyword.Trim();
            result = result.Where(u =>
                u.UserId.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                u.UserName.Contains(keyword, StringComparison.OrdinalIgnoreCase));
        }

        if (query.IsActive.HasValue)
        {
            result = result.Where(u => u.IsActive == query.IsActive.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.RoleId))
        {
            result = result.Where(u => u.Roles.Any(r => string.Equals(r.RoleId, query.RoleId, StringComparison.OrdinalIgnoreCase)));
        }

        return Task.FromResult<IEnumerable<AppUser>>(result.OrderBy(u => u.UserId).ToList());
    }

    public Task<AppUser?> GetByIdAsync(string userId) => Task.FromResult(Find(userId));

    public Task<IEnumerable<AppUserLookup>> GetLookupAsync() =>
        Task.FromResult<IEnumerable<AppUserLookup>>(_users
            .OrderBy(u => u.UserId)
            .Select(u => new AppUserLookup { UserId = u.UserId, UserName = u.UserName })
            .ToList());

    public Task<AppUser> CreateAsync(AppUserRequest request, string passwordHash)
    {
        var user = NewUser(_nextPkid++, request.UserId, request.UserName, request.IsActive, null, [.. request.RoleIds]);
        _users.Add(user);
        PasswordHashes[user.UserId] = passwordHash;
        return Task.FromResult(user);
    }

    public Task<bool> UpdateAsync(AppUserRequest request)
    {
        var user = Find(request.UserId);
        if (user is null)
        {
            return Task.FromResult(false);
        }

        user.UserName = request.UserName;
        user.IsActive = request.IsActive;
        user.Roles = ToRoles(request.RoleIds);
        user.RoleCount = user.Roles.Count;
        return Task.FromResult(true);
    }

    public Task<bool> ResetPasswordAsync(string userId, string passwordHash)
    {
        var user = Find(userId);
        if (user is null)
        {
            return Task.FromResult(false);
        }

        PasswordHashes[user.UserId] = passwordHash;
        user.PasswordUpdatedTime = DateTime.Now;
        return Task.FromResult(true);
    }

    public Task<AppUserDeleteResult> DeleteAsync(string userId)
    {
        if (Find(userId) is null)
        {
            return Task.FromResult(AppUserDeleteResult.NotFound);
        }

        if (tokenSessions.Rows.Any(r => string.Equals(r.UserId, userId, StringComparison.OrdinalIgnoreCase)))
        {
            return Task.FromResult(AppUserDeleteResult.InUse);
        }

        PasswordHashes.Remove(userId);
        _users.RemoveAll(u => string.Equals(u.UserId, userId, StringComparison.OrdinalIgnoreCase));
        return Task.FromResult(AppUserDeleteResult.Done);
    }

    private AppUser? Find(string userId) =>
        _users.FirstOrDefault(u => string.Equals(u.UserId, userId, StringComparison.OrdinalIgnoreCase));

    private static List<AppRoleLookup> ToRoles(IEnumerable<string> roleIds) =>
        roleIds.OrderBy(id => id)
            .Select(id => new AppRoleLookup { RoleId = id, RoleName = RoleNames.GetValueOrDefault(id, id) })
            .ToList();

    private static AppUser NewUser(int pkid, string userId, string userName, bool isActive, DateTime? passwordUpdated, params string[] roleIds)
    {
        var roles = ToRoles(roleIds);
        return new AppUser
        {
            Pkid = pkid,
            UserId = userId,
            UserName = userName,
            IsActive = isActive,
            PasswordUpdatedTime = passwordUpdated,
            Roles = roles,
            RoleCount = roles.Count,
        };
    }
}
