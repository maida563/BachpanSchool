using System;
using System.Collections.Generic;

namespace BachpanSchool.Models;

public partial class AssessmentSubject
{
    public long AssessmentSubjectId { get; set; }

    public long AssessmentId { get; set; }

    public int SubjectId { get; set; }

    public decimal TotalMarks { get; set; }

    public virtual Assessment Assessment { get; set; } = null!;

    public virtual ICollection<AssessmentResult> AssessmentResults { get; set; } = new List<AssessmentResult>();

    public virtual Subject Subject { get; set; } = null!;
}
