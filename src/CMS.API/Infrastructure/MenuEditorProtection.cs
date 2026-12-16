using CMS.API.Models;

namespace CMS.API.Infrastructure;

/// <summary>The rule that keeps the Menu Editor item, Admin's only way to the menu, reachable.</summary>
public static class MenuEditorProtection
{
    /// <summary>
    /// False when saving would leave the Menu Editor item inactive, with another route, or newly in an inactive group.
    /// This also covers adding the item, or turning another one into it, after it was lost.
    /// </summary>
    public static bool Allows(MenuItem? before, MenuItemRequest request, bool groupIsActive)
    {
        var wasMenuEditor = before?.IsProtected == true;
        if (!wasMenuEditor && !MenuRoutes.IsMenuEditor(request.Route))
        {
            return true;
        }

        var staysInGroup = wasMenuEditor && before!.MenuGroupPkid == request.MenuGroupPkid;
        return request.Route == MenuRoutes.MenuEditor // exactly: the client's routes are case-sensitive
            && request.IsActive == true
            && (groupIsActive || staysInGroup);
    }
}
