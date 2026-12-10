
using System;
using System.Collections.Generic;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace BachpanSchool.Models;

public partial class TeacherAttendance
{
    public long AttendanceId { get; set; }

    public long TeacherId { get; set; }

    public DateOnly AttendanceDate { get; set; }

    public string Status { get; set; } = null!;

    public string? Remarks { get; set; }

    public int? RecordedBy { get; set; }

    [ValidateNever]
    public virtual User? RecordedByNavigation { get; set; }

    [ValidateNever]
    public virtual Teacher Teacher { get; set; } = null!;
}
