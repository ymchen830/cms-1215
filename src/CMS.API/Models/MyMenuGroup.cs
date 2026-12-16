namespace CMS.API.Models;

/// <summary>A menu group as shown in the signed-in user's own sidebar, with the items they may see.</summary>
public class MyMenuGroup
{
    public int Pkid { get; set; }
    public string LabelEn { get; set; } = string.Empty;
    public string LabelZh { get; set; } = string.Empty;
    public string Icon { get; set; } = string.Empty;
    public List<MyMenuItem> Items { get; set; } = [];
}

/// <summary>A link in the signed-in user's own sidebar.</summary>
public class MyMenuItem
{
    public int Pkid { get; set; }
    public string LabelEn { get; set; } = string.Empty;
    public string LabelZh { get; set; } = string.Empty;
    public string Icon { get; set; } = string.Empty;
    public string Route { get; set; } = string.Empty;
}
