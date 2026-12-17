namespace CMS.API.Infrastructure;

/// <summary>The prices of one model, in USD per million tokens (settings section ModelPricing:{model id}).</summary>
public class ModelPrice
{
    public decimal? Input { get; set; }
    public decimal? Output { get; set; }

    /// <summary>A write to the 5-minute cache.</summary>
    public decimal? CacheWrite5m { get; set; }

    /// <summary>A write to the 1-hour cache.</summary>
    public decimal? CacheWrite1h { get; set; }
    public decimal? CacheRead { get; set; }

    public bool IsComplete => Input is not null && Output is not null && CacheWrite5m is not null && CacheWrite1h is not null && CacheRead is not null;
}

/// <summary>
/// Works out what tokens cost from the ModelPricing settings. Model ids are matched without regard to case,
/// as SQL Server compares them. A model with no price, or with one of its five prices missing, has no cost.
/// </summary>
public class ModelPricing
{
    public const string SectionName = "ModelPricing";

    /// <summary>The largest cost the decimal(18,6) Cost column holds.</summary>
    public const decimal MaxCost = 999_999_999_999.999999m;

    private const decimal TokensPerPrice = 1_000_000m;

    private readonly Dictionary<string, ModelPrice> _prices;

    public ModelPricing(IConfiguration configuration)
    {
        var prices = configuration.GetSection(SectionName).Get<Dictionary<string, ModelPrice>>() ?? [];
        _prices = new Dictionary<string, ModelPrice>(StringComparer.OrdinalIgnoreCase);
        foreach (var (model, price) in prices)
        {
            if (price.IsComplete) _prices[model.Trim()] = price;
        }
    }

    /// <summary>
    /// The cost in USD, rounded to 6 decimals as the decimal(18,6) Cost column keeps it; null for a model with no price.
    /// inputTokens is the plain input only; cacheWrite1hTokens is the part of cacheWriteTokens written to the 1-hour cache.
    /// </summary>
    public decimal? Cost(string model, long inputTokens, long outputTokens, long cacheWriteTokens, long cacheWrite1hTokens, long cacheReadTokens)
    {
        if (!_prices.TryGetValue(model.Trim(), out var price))
        {
            return null;
        }

        // Prices are per million tokens, so this is the cost x 1,000,000.
        var costTimesMillion = inputTokens * price.Input!.Value
            + outputTokens * price.Output!.Value
            + (cacheWriteTokens - cacheWrite1hTokens) * price.CacheWrite5m!.Value
            + cacheWrite1hTokens * price.CacheWrite1h!.Value
            + cacheReadTokens * price.CacheRead!.Value;
        return Math.Round(costTimesMillion / TokensPerPrice, 6, MidpointRounding.AwayFromZero);
    }
}
