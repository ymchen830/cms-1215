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

    /// <summary>Items in the group, inactive ones included.</summary>
    public int ItemCount { get; set; }

    /// <summary>The group holds the Menu Editor item, so it must stay active.</summary>
    public bool IsProtected { get; set; }
}
