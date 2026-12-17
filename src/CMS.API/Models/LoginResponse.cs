using System.Text.Json.Serialization;

namespace CMS.API.Models;

/// <summary>
/// Result of a login that passed every credential check. Never carries password data.
/// When the user still has the system default password, <see cref="MustChangePassword"/> is true and no
/// <see cref="AccessToken"/> is issued (the property is left out of the JSON): the user is not signed in.
/// </summary>
public class LoginResponse
{
    public string UserId { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? AccessToken { get; set; }

    public bool MustChangePassword { get; set; }
}
