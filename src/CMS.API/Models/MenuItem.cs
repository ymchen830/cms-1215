namespace CMS.API.Models;

/// <summary>Response model for dbo.MenuItem: a sidebar link to one client page, inside a <see cref="MenuGroup"/>.</summary>
public class MenuItem
{
    public int Pkid { get; set; }
    public int MenuGroupPkid { get; set; }
    public string LabelEn { get; set; } = string.Empty;
    public string LabelZh { get; set; } = string.Empty;
    public string Route { get; set; } = string.Empty;
    public string Icon { get; set; } = string.Empty;
    public int SortOrder { get; set; }
    public bool IsActive { get; set; }
}
