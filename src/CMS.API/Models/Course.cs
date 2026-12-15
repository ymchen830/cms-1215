namespace CMS.API.Models;

/// <summary>Response model for dbo.Course, with its FK targets as nested objects.</summary>
public class Course
{
    public int Pkid { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? OfficialTitle { get; set; }
    public string CourseId { get; set; } = string.Empty;
    public string ProdCourseId { get; set; } = string.Empty;
    public string FriendlyUrl { get; set; } = string.Empty;
    public int DisplayOrder { get; set; }

    public PartnerLookup Partner { get; set; } = new();

    /// <summary>Null when the course has no course group.</summary>
    public CourseGroupLookup? CourseGroup { get; set; }

    public PublishStatusLookup PublishStatus { get; set; } = new();

    public DateOnly ScheduleOn { get; set; }
    public DateOnly ScheduleOff { get; set; }
    public short Hour { get; set; }
    public decimal ListPrice { get; set; }
    public decimal LearningCredit { get; set; }
    public string? Material { get; set; }
    public string? Objective { get; set; }
    public string? Target { get; set; }
    public string? Prerequisites { get; set; }
    public string? Outline { get; set; }
    public string? TowardCertOrExam { get; set; }
    public string? Note { get; set; }
    public string? OtherInfo { get; set; }
    public bool CanRepeat { get; set; }

    /// <summary>dbo.CourseFAQ rows of this course.</summary>
    public int FaqCount { get; set; }

    /// <summary>dbo.CourseRelatedLink rows of this course.</summary>
    public int RelatedLinkCount { get; set; }

    /// <summary>dbo.HotCourse rows of this course.</summary>
    public int HotCourseCount { get; set; }

    /// <summary>dbo.CourseInCertification rows of this course.</summary>
    public int CertificationCount { get; set; }

    /// <summary>dbo.CourseJobCategories rows of this course.</summary>
    public int JobCategoryCount { get; set; }
}
