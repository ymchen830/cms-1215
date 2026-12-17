namespace CMS.API.Infrastructure;

/// <summary>Taipei local time: a fixed UTC+8, since Taiwan has no daylight saving time.</summary>
public static class TaipeiTime
{
    public static readonly TimeSpan Offset = TimeSpan.FromHours(8);

    public static DateOnly Today(TimeProvider time) => DateOnly.FromDateTime(time.GetUtcNow().ToOffset(Offset).DateTime);
}
