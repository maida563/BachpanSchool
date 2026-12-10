using System;
using System.Collections.Generic;

namespace BachpanSchool.Models;

public partial class StudentEnrollment
{
    public long EnrollmentId { get; set; }
    public string RollNo { get; set; } = null!;
    public long StudentId { get; set; }
    public int AcademicYearId { get; set; }
    public int ClassId { get; set; }
    public int? SectionId { get; set; }

    public DateOnly EnrollmentDate { get; set; }

    public DateOnly? LeavingDate { get; set; }

    public string Status { get; set; } = null!;

    public virtual AcademicYear AcademicYear { get; set; } = null!;

    public virtual Class Class { get; set; } = null!;

    public virtual Section? Section { get; set; }

    public virtual Student Student { get; set; } = null!;

    public virtual ICollection<StudentAttendance> StudentAttendances { get; set; } = new List<StudentAttendance>();

    public virtual ICollection<StudentCharge> StudentCharges { get; set; } = new List<StudentCharge>();
}
