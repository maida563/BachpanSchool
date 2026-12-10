using System;
using System.Collections.Generic;

namespace BachpanSchool.Models;

public partial class StudentAttendance
{
    public long AttendanceId { get; set; }

    public long EnrollmentId { get; set; }

    public DateOnly AttendanceDate { get; set; }

    public string Status { get; set; } = null!;

    public string? Remarks { get; set; }

    public int? RecordedBy { get; set; }

    public DateTime RecordedAt { get; set; }

    public virtual StudentEnrollment Enrollment { get; set; } = null!;

    public virtual User? RecordedByNavigation { get; set; }
}
