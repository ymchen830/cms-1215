using CMS.API.Infrastructure;

namespace CMS.API.Models;

/// <summary>Which menu items one role sees (dbo.AppRoleMenuItem), for maintaining them.</summary>
public class MenuAuthorization
{
    /// <summary>The role's pkid: changes are recorded in the history of the AppRole row.</summary>
    public int Pkid { get; set; }

    /// <summary>As stored in dbo.AppRole, which may differ in case from what the caller sent.</summary>
    public string RoleId { get; set; } = string.Empty;

    /// <summary>Admin sees every active item without any grants, so its authorization cannot be changed.</summary>
    public bool SeesAllItems => RoleId.Equals(AuthRoles.Admin, StringComparison.OrdinalIgnoreCase);

    /// <summary>Granted items in pkid order, inactive ones included. Empty for Admin.</summary>
    public List<int> MenuItemPkids { get; set; } = [];
}
