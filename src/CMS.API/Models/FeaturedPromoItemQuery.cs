namespace CMS.API.Models;

/// <summary>Search DTO for dbo.FeaturedPromoItem.</summary>
public class FeaturedPromoItemQuery
{
    public short? TrainingCenterPkid { get; set; }

    /// <summary>Any day of the wanted week: ScheduleOn is filtered to that week, Monday to Sunday inclusive.</summary>
    public DateOnly? WeekOf { get; set; }

    /// <summary>Monday and Sunday of the week containing <see cref="WeekOf"/>; null when no week is asked for.</summary>
    public (DateOnly Monday, DateOnly Sunday)? GetWeekRange()
    {
        if (WeekOf is not { } day)
        {
            return null;
        }

        // DayOfWeek: Sunday = 0 ... Saturday = 6; days since Monday = (dow + 6) % 7.
        var monday = day.AddDays(-(((int)day.DayOfWeek + 6) % 7));
        return (monday, monday.AddDays(6));
    }
}
