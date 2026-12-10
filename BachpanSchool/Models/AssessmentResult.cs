using System;
using System.Collections.Generic;

namespace BachpanSchool.Models;

public partial class AssessmentResult
{
    public long ResultId { get; set; }

    public long AssessmentSubjectId { get; set; }

    public long StudentId { get; set; }

    public decimal ObtainedMarks { get; set; }

    public string? Grade { get; set; }

    public int? PositionInClass { get; set; }

    public int? EnteredBy { get; set; }

    public DateTime EnteredAt { get; set; }

    public DateTime? UpdatedAt { get; set; }

    public virtual AssessmentSubject AssessmentSubject { get; set; } = null!;

    public virtual User? EnteredByNavigation { get; set; }

    public virtual Student Student { get; set; } = null!;
}
