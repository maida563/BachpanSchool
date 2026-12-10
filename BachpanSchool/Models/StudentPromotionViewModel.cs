using Microsoft.AspNetCore.Mvc.Rendering;

namespace BachpanSchool.Models;

public class StudentPromotionViewModel
{
    public int SourceAcademicYearId { get; set; }
    public int TargetAcademicYearId { get; set; }
    public int ClassId { get; set; }
    public DateOnly AnnualFeeDueDate { get; set; } = DateOnly.FromDateTime(DateTime.Today.AddDays(15));

    public List<SelectListItem> AcademicYears { get; set; } = new();
    public List<SelectListItem> SourceAcademicYears { get; set; } = new();
    public List<SelectListItem> TargetAcademicYears { get; set; } = new();
    public List<SelectListItem> Classes { get; set; } = new();
    public List<SelectListItem> Sections { get; set; } = new();
    public List<StudentPromotionRowViewModel> Students { get; set; } = new();

    public string? SourceYearName { get; set; }
    public string? TargetYearName { get; set; }
    public string? ClassName { get; set; }
}

public class StudentPromotionRowViewModel
{
    public long EnrollmentId { get; set; }
    public long StudentId { get; set; }
    public string AdmissionNo { get; set; } = "";
    public string StudentName { get; set; } = "";
    public string FatherName { get; set; } = "";
    public string CurrentRollNo { get; set; } = "";
    public string CurrentSectionName { get; set; } = "-";

    public decimal ObtainedMarks { get; set; }
    public decimal TotalMarks { get; set; }
    public decimal Percentage { get; set; }
    public string ResultStatus { get; set; } = "INCOMPLETE";

    // PROMOTE = next class; REPEAT = same class; PENDING = admin has not decided.
    public string Decision { get; set; } = "PENDING";
    public int? TargetSectionId { get; set; }
    public string NewRollNo { get; set; } = "";
    public string TargetClassName { get; set; } = "-";
    public decimal AnnualFund { get; set; }
}

