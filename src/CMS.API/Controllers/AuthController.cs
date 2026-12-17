using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using CMS.API.Infrastructure;
using CMS.API.Models;
using CMS.API.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CMS.API.Controllers;

[ApiController]
[Route("api/auth")]
[Produces("application/json")]
public class AuthController(
    IAuthRepository repository,
    IJwtTokenService tokenService,
    IDefaultPasswordProvider defaultPasswordProvider) : ControllerBase
{
    private const string InvalidCredentials = "Invalid credentials.";
    private const int UserNameMaxLength = 200;

    /// <summary>
    /// Checks UserId (exact match), IsActive and SHA-256(password) against dbo.AppUser and, on success,
    /// returns the user profile with a 24-hour JWT access token. Any failed check gives the same 401.
    /// If the stored hash is the current system default password, no token is issued: the response is
    /// <c>{ userId, userName, mustChangePassword: true }</c> and the user must set a new password first.
    /// </summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<LoginResponse>> Login([FromBody] LoginRequest request)
    {
        var credential = await VerifyCredentialAsync(request.UserId, request.Password);
        if (credential is null)
        {
            return Unauthorized(new { message = InvalidCredentials });
        }

        if (HashMatches(credential.PasswordHash, await DefaultPasswordHashAsync()))
        {
            return Ok(new LoginResponse
            {
                UserId = credential.UserId,
                UserName = credential.UserName,
                MustChangePassword = true,
            });
        }

        var roleIds = await repository.GetRoleIdsAsync(credential.UserId);

        var accessToken = await tokenService.CreateAccessTokenAsync(credential.UserId, credential.UserName, roleIds);

        return Ok(new LoginResponse
        {
            UserId = credential.UserId,
            UserName = credential.UserName,
            AccessToken = accessToken,
            MustChangePassword = false,
        });
    }

    /// <summary>The signed-in user's profile (UserId from the JWT "sub" claim; UserName and roles from the database).</summary>
    [HttpGet("profile")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UserProfile>> GetProfile()
    {
        if (CurrentUserId() is not { } userId)
        {
            return Unauthorized();
        }

        var profile = await LoadProfileAsync(userId);
        return profile is null ? NotFound() : Ok(profile);
    }

    /// <summary>
    /// Changes the signed-in user's own UserName. The UserId is taken from the JWT, never from the body,
    /// so a user can only rename themselves; UserId and roles cannot be changed here.
    /// </summary>
    [HttpPut("profile")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UserProfile>> UpdateProfile([FromBody] UpdateProfileRequest request)
    {
        if (CurrentUserId() is not { } userId)
        {
            return Unauthorized();
        }

        var userName = request.UserName?.Trim() ?? string.Empty;
        if (userName.Length == 0)
        {
            ModelState.AddModelError(nameof(UpdateProfileRequest.UserName), "UserName is required.");
            return ValidationProblem(ModelState);
        }
        if (userName.Length > UserNameMaxLength)
        {
            ModelState.AddModelError(nameof(UpdateProfileRequest.UserName),
                $"UserName must be at most {UserNameMaxLength} characters.");
            return ValidationProblem(ModelState);
        }

        if (!await repository.UpdateUserNameAsync(userId, userName))
        {
            return NotFound();
        }

        return Ok(await LoadProfileAsync(userId));
    }

    /// <summary>
    /// Changes the signed-in user's own password (UserId from the JWT). Checks, in order: the current password
    /// matches the stored hash, the new password meets <see cref="PasswordPolicy"/>, and new == confirm.
    /// Any failure returns 400 <c>{ code, message }</c> and changes nothing. On success stores
    /// SHA-256(new password) and PasswordUpdatedTime = now, and returns 204 (no hash ever leaves the API).
    /// A wrong current password is 400, not 401, so the client is not signed out.
    /// </summary>
    [HttpPost("change-password")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request)
    {
        if (CurrentUserId() is not { } userId)
        {
            return Unauthorized();
        }

        var credential = await repository.GetCredentialAsync(userId);
        if (credential is null || !string.Equals(credential.UserId, userId, StringComparison.Ordinal))
        {
            return NotFound();
        }

        var currentPassword = request.CurrentPassword ?? string.Empty;
        var currentHash = SHA256.HashData(Encoding.UTF8.GetBytes(currentPassword));
        if (currentPassword.Length == 0 || !HashMatches(credential.PasswordHash, currentHash))
        {
            return PasswordError("invalidCurrentPassword", "目前密碼不正確 (The current password is incorrect.)");
        }

        var newPassword = request.NewPassword ?? string.Empty;
        if (NewPasswordError(newPassword, request.ConfirmNewPassword) is { } error)
        {
            return error;
        }

        if (!await repository.UpdatePasswordAsync(userId, DefaultPasswordProvider.Sha256Hex(newPassword)))
        {
            return NotFound();
        }

        return NoContent();
    }

    /// <summary>
    /// First password change for a user who still has the system default password (anonymous: such a user
    /// gets no token from login). On success stores SHA-256(new password) and PasswordUpdatedTime = now,
    /// records the user themselves as the row-audit operator, and returns the login result with a token.
    /// </summary>
    [HttpPost("change-default-password")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<LoginResponse>> ChangeDefaultPassword([FromBody] ChangeDefaultPasswordRequest request)
    {
        // Same checks as login, and only for a user still on the default password: this endpoint must not
        // become a way to change any password without signing in.
        var credential = await VerifyCredentialAsync(request.UserId, request.CurrentPassword);
        var defaultHash = credential is null ? null : await DefaultPasswordHashAsync();
        if (credential is null || !HashMatches(credential.PasswordHash, defaultHash!))
        {
            return Unauthorized(new { message = InvalidCredentials });
        }

        var newPassword = request.NewPassword ?? string.Empty;
        var isDefault = CryptographicOperations.FixedTimeEquals(
            SHA256.HashData(Encoding.UTF8.GetBytes(newPassword)), defaultHash);
        if (NewPasswordError(newPassword, request.ConfirmNewPassword, isDefault) is { } error)
        {
            return error;
        }

        if (!await repository.UpdatePasswordAsync(credential.UserId, DefaultPasswordProvider.Sha256Hex(newPassword), credential.UserName))
        {
            return Unauthorized(new { message = InvalidCredentials });
        }

        var roleIds = await repository.GetRoleIdsAsync(credential.UserId);
        return Ok(new LoginResponse
        {
            UserId = credential.UserId,
            UserName = credential.UserName,
            AccessToken = await tokenService.CreateAccessTokenAsync(credential.UserId, credential.UserName, roleIds),
            MustChangePassword = false,
        });
    }

    /// <summary>
    /// The credential when UserId (exact match), IsActive and SHA-256(password) all check out; otherwise null.
    /// </summary>
    private async Task<LoginCredential?> VerifyCredentialAsync(string? userId, string? password)
    {
        userId ??= string.Empty;
        password ??= string.Empty;

        // Hash before looking anything up, so every path does the same work.
        var suppliedHash = SHA256.HashData(Encoding.UTF8.GetBytes(password));

        var credential = userId.Length == 0 ? null : await repository.GetCredentialAsync(userId);
        var ok = credential is not null
            // SQL Server compares case-insensitively and ignores trailing spaces; require an exact match.
            && string.Equals(credential.UserId, userId, StringComparison.Ordinal)
            && credential.IsActive
            && password.Length > 0
            && HashMatches(credential.PasswordHash, suppliedHash);

        return ok ? credential : null;
    }

    /// <summary>
    /// SHA-256 of the current system default password. Read at runtime: a misconfigured default is a 500,
    /// as for the signing key.
    /// </summary>
    private async Task<byte[]> DefaultPasswordHashAsync() =>
        Convert.FromHexString(await defaultPasswordProvider.GetPasswordHashAsync());

    /// <summary>
    /// Checks a new password, in order: <see cref="PasswordPolicy"/>, not the system default (when
    /// <paramref name="isDefaultPassword"/>), and new == confirm. The 400 to return, or null when it is acceptable.
    /// </summary>
    private BadRequestObjectResult? NewPasswordError(string newPassword, string? confirmNewPassword, bool isDefaultPassword = false)
    {
        if (!PasswordPolicy.IsComplexEnough(newPassword))
        {
            return PasswordError("passwordComplexity", PasswordPolicy.ComplexityMessage);
        }

        if (isDefaultPassword)
        {
            return PasswordError("sameAsDefaultPassword", "新密碼不可與預設密碼相同 (The new password must not be the default password.)");
        }

        if (!string.Equals(newPassword, confirmNewPassword, StringComparison.Ordinal))
        {
            return PasswordError("passwordMismatch", "新密碼與確認新密碼不一致 (The new password and its confirmation do not match.)");
        }

        return null;
    }

    private BadRequestObjectResult PasswordError(string code, string message) => BadRequest(new { code, message });

    /// <summary>UserId of the authenticated user (JWT "sub" claim), or null.</summary>
    private string? CurrentUserId() =>
        User.FindFirstValue("sub") is { Length: > 0 } userId ? userId : null;

    private async Task<UserProfile?> LoadProfileAsync(string userId)
    {
        var credential = await repository.GetCredentialAsync(userId);
        if (credential is null || !string.Equals(credential.UserId, userId, StringComparison.Ordinal))
        {
            return null;
        }

        return new UserProfile
        {
            UserId = credential.UserId,
            UserName = credential.UserName,
            RoleIds = await repository.GetRoleIdsAsync(credential.UserId),
        };
    }

    /// <summary>Compares the stored hex hash (either case) with the supplied hash in constant time.</summary>
    private static bool HashMatches(string storedHex, byte[] suppliedHash)
    {
        byte[] stored;
        try
        {
            stored = Convert.FromHexString(storedHex.Trim());
        }
        catch (FormatException)
        {
            return false;
        }

        return CryptographicOperations.FixedTimeEquals(stored, suppliedHash);
    }
}
