namespace CMS.API.Models;

/// <summary>Outcome of an update or delete that the database itself may refuse.</summary>
public enum MenuWriteResult
{
    Done,
    NotFound,

    /// <summary>Refused: a menu rule no longer held when the change was written.</summary>
    Conflict,
}
