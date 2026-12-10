using Microsoft.AspNetCore.Mvc.Rendering;

namespace BachpanSchool.Models;

public class StudentAttendanceRecordItem
{
    public StudentAttendance Attendance { get; set; } = new();
    public StudentEnrollment Enrollment { get; set; } = new();
    public Student Student { get; set; } = new();
    public string ClassName { get; set; } = string.Empty;
    public string SectionName { get; set; } = string.Empty;
    public string YearName { get; set; } = string.Empty;
    public string RecordedByUsername { get; set; } = string.Empty;
}

public class StudentAttendanceIndexViewModel
{
    public int? AcademicYearId { get; set; }
    public int? ClassId { get; set; }
    public int? SectionId { get; set; }
    public DateOnly? AttendanceDate { get; set; }
    public DateTime? AttendanceMonth { get; set; }
    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public string? Status { get; set; }
    public string? RollNo { get; set; }
    public string? Search { get; set; }

    public List<SelectListItem> AcademicYears { get; set; } = new();
    public List<SelectListItem> Classes { get; set; } = new();
    public List<SelectListItem> Sections { get; set; } = new();
    public List<SelectListItem> Statuses { get; set; } = new();

    public List<StudentAttendanceRecordItem> Records { get; set; } = new();

    public int TotalCount => Records.Count;
    public int PresentCount => Records.Count(r => r.Attendance.Status == "PRESENT");
    public int AbsentCount => Records.Count(r => r.Attendance.Status == "ABSENT");
    public int LeaveCount => Records.Count(r => r.Attendance.Status == "LEAVE");
    public decimal AttendancePercent => TotalCount > 0 ? Math.Round(PresentCount * 100m / TotalCount, 1) : 0m;
    public int LateCount => Records.Count(r => r.Attendance.Status == "LATE");
}

public class MarkAttendanceEntryViewModel
{
    public long EnrollmentId { get; set; }
    public long StudentId { get; set; }
    public string AdmissionNo { get; set; } = string.Empty;
    public string RollNo { get; set; } = string.Empty;
    public string StudentName { get; set; } = string.Empty;
    public string FatherName { get; set; } = string.Empty;
    public string ClassName { get; set; } = string.Empty;
    public string SectionName { get; set; } = string.Empty;
    public string YearName { get; set; } = string.Empty;
    public long? ExistingAttendanceId { get; set; }
    public bool AlreadyMarked { get; set; }
    public string Status { get; set; } = "PRESENT";
    public string? Remarks { get; set; }
}

public class MarkAttendanceViewModel
{
    public int? AcademicYearId { get; set; }
    public int? ClassId { get; set; }
    public int? SectionId { get; set; }
    public DateOnly AttendanceDate { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public int? RecordedBy { get; set; }

    public List<SelectListItem> AcademicYears { get; set; } = new();
    public List<SelectListItem> Classes { get; set; } = new();
    public List<SelectListItem> Sections { get; set; } = new();
    public List<SelectListItem> Users { get; set; } = new();

    public List<MarkAttendanceEntryViewModel> Entries { get; set; } = new();
}

public class StudentAttendanceFormViewModel
{
    public StudentAttendance Attendance { get; set; } = new();
    public StudentEnrollment Enrollment { get; set; } = new();
    public Student Student { get; set; } = new();
    public Class Class { get; set; } = new();
    public Section? Section { get; set; }
    public AcademicYear AcademicYear { get; set; } = new();
    public string? RecordedByUsername { get; set; }

    public List<SelectListItem> Enrollments { get; set; } = new();
    public List<SelectListItem> Users { get; set; } = new();
    public List<SelectListItem> Statuses { get; set; } = new();
}
