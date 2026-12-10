using System;
using System.Collections.Generic;

namespace BachpanSchool.Models;

public partial class Assessment
{
    public long AssessmentId { get; set; }

    public int AcademicYearId { get; set; }

    // null for term exams (1st/2nd/3rd term), which cover the whole school
    public int? ClassId { get; set; }

    public int? SectionId { get; set; }

    public string AssessmentType { get; set; } = null!;

    public string AssessmentName { get; set; } = null!;

    public DateOnly AssessmentDate { get; set; }

    public virtual AcademicYear AcademicYear { get; set; } = null!;

    public virtual ICollection<AssessmentSubject> AssessmentSubjects { get; set; } = new List<AssessmentSubject>();

    public virtual Class? Class { get; set; }

    public virtual Section? Section { get; set; }
}
