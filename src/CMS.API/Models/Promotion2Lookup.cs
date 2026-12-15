namespace CMS.API.Models;

/// <summary>Slim Promotion2 used to look a promotion up by its PromoCode.</summary>
public class Promotion2Lookup
{
    public int Pkid { get; set; }
    public string PromoCode { get; set; } = string.Empty;
    public string Topic { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
}
