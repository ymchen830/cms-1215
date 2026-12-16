using System.ComponentModel.DataAnnotations;

namespace CMS.API.Models;

/// <summary>The new order of all menu groups.</summary>
public class MenuGroupOrderRequest
{
    /// <summary>Every group exactly once, inactive ones included. Nullable so that leaving it out is a 400.</summary>
    [Required]
    public List<int>? Pkids { get; set; }
}
