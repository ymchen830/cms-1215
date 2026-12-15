namespace CMS.API.Models;

/// <summary>Search DTO for dbo.Course.</summary>
public class CourseQuery
{
    /// <summary>Matches Title, OfficialTitle, CourseId, ProdCourseId or FriendlyUrl (contains).</summary>
    public string? Keyword { get; set; }

    public short? PartnerPkid { get; set; }
    public short? CourseGroupPkid { get; set; }
    public byte? PublishStatusPkid { get; set; }
    public bool? CanRepeat { get; set; }

    /// <summary>Inclusive ScheduleOn range.</summary>
    public DateOnly? ScheduleOnFrom { get; set; }
    public DateOnly? ScheduleOnTo { get; set; }

    /// <summary>Inclusive ScheduleOff range.</summary>
    public DateOnly? ScheduleOffFrom { get; set; }
    public DateOnly? ScheduleOffTo { get; set; }
}
