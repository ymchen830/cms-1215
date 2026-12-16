namespace CMS.API.Infrastructure;

/// <summary>Client routes (dbo.MenuItem.Route) the API treats specially.</summary>
public static class MenuRoutes
{
    /// <summary>The Menu Editor page. Admin's only way to the menu, so its item and group are protected.</summary>
    public const string MenuEditor = "/menu-editor";

    /// <summary>Ignores case, as SQL Server does when it works out IsProtected.</summary>
    public static bool IsMenuEditor(string route) => route.Equals(MenuEditor, StringComparison.OrdinalIgnoreCase);
}
