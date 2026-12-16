using System.ComponentModel.DataAnnotations;

namespace CMS.API.Models;

/// <summary>The new order of the menu items in one group.</summary>
public class MenuItemOrderRequest
{
    /// <summary>Nullable so that leaving it out is a 400.</summary>
    [Required]
    public int? MenuGroupPkid { get; set; }

    /// <summary>Every item of the group exactly once, inactive ones included. Nullable so that leaving it out is a 400.</summary>
    [Required]
    public List<int>? Pkids { get; set; }
}
