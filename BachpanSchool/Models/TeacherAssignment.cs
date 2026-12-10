using System;
using System.Collections.Generic;

namespace BachpanSchool.Models;

public partial class TeacherAssignment
{
    public long AssignmentId { get; set; }

    public long TeacherId { get; set; }

    public int AcademicYearId { get; set; }

    public int ClassId { get; set; }

    public int? SectionId { get; set; }

    public int SubjectId { get; set; }

    public DateOnly StartDate { get; set; }

    public DateOnly? EndDate { get; set; }

    public virtual AcademicYear AcademicYear { get; set; } = null!;

    public virtual Class Class { get; set; } = null!;

    public virtual Section? Section { get; set; }

    public virtual Subject Subject { get; set; } = null!;

    public virtual Teacher Teacher { get; set; } = null!;
}
