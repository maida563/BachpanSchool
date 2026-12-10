using System;
using System.Collections.Generic;

namespace BachpanSchool.Models;

public partial class DiaryEntry
{
    public long DiaryEntryId { get; set; }

    public int AcademicYearId { get; set; }

    public int ClassId { get; set; }

    public int? SectionId { get; set; }

    public int? SubjectId { get; set; }

    public long? TeacherId { get; set; }

    public DateOnly DiaryDate { get; set; }

    public string? Homework { get; set; }

    public string? Classwork { get; set; }

    public string? Announcement { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? UpdatedAt { get; set; }

    public virtual AcademicYear AcademicYear { get; set; } = null!;

    public virtual Class Class { get; set; } = null!;

    public virtual ICollection<DiaryStudentRemark> DiaryStudentRemarks { get; set; } = new List<DiaryStudentRemark>();

    public virtual Section? Section { get; set; }

    public virtual Subject? Subject { get; set; }

    public virtual Teacher? Teacher { get; set; }
}
