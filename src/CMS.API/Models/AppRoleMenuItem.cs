namespace CMS.API.Models;

/// <summary>One row of dbo.AppRoleMenuItem: users with this role see this menu item.</summary>
public class AppRoleMenuItem
{
    public string RoleId { get; set; } = string.Empty;
    public int MenuItemPkid { get; set; }
}
