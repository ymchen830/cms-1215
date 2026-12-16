namespace CMS.API.Models;

/// <summary>Response model for dbo.MenuGroup: a first-level sidebar entry that holds menu items.</summary>
public class MenuGroup
{
    public int Pkid { get; set; }
    public string LabelEn { get; set; } = string.Empty;
    public string LabelZh { get; set; } = string.Empty;
    public string Icon { get; set; } = string.Empty;
    public int SortOrder { get; set; }
    public bool IsActive { get; set; }
}
