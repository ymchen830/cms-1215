namespace CMS.API.Models;

/// <summary>Outcome of writing a menu item. Anything but Done means nothing was changed.</summary>
public enum MenuItemWriteResult
{
    Done,
    NotFound,
    GroupNotFound,

    /// <summary>Another item links to the same page.</summary>
    RouteInUse,

    /// <summary>The Menu Editor item would no longer be reachable.</summary>
    Protected,
}
