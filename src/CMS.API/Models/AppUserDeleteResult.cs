namespace CMS.API.Models;

/// <summary>Outcome of deleting a user, which the database may refuse.</summary>
public enum AppUserDeleteResult
{
    Done,
    NotFound,

    /// <summary>Refused by a foreign key: other rows (e.g. dbo.AgentTokenSession) still refer to the user.</summary>
    InUse,
}
