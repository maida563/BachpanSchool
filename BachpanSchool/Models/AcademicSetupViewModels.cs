using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace BachpanSchool.Models;

public class ClassSummaryItem
{
    public Class ClassEntity { get; set; } = new();
    public int SectionCount { get; set; }
    public int ActiveStudentCount { get; set; }
    public int FeeStructureCount { get; set; }
    public int SubjectCount { get; set; }
}

/// <summary>Classes > Subjects page: subjects taught in each class.</summary>
public class ClassSubjectsViewModel
{
    public int? ClassId { get; set; }
    public string? ClassName { get; set; }
    public List<Class> Classes { get; set; } = new();
    public Dictionary<int, int> SubjectCountByClass { get; set; } = new();
    public List<Subject> AllSubjects { get; set; } = new();
    public HashSet<int> AssignedSubjectIds { get; set; } = new();
    public Dictionary<int, int> ClassCountBySubject { get; set; } = new();
    /// <summary>Per subject: the classes it is taught in, and whether it is active in that class.</summary>
    public Dictionary<int, List<SubjectClassLink>> ClassesBySubject { get; set; } = new();
    /// <summary>Subjects of the selected class that are switched off for that class only.</summary>
    public HashSet<int> InactiveForClassIds { get; set; } = new();
}

public class SubjectClassLink
{
    public int ClassId { get; set; }
    public string ClassName { get; set; } = string.Empty;
    public bool IsActive { get; set; }
}

public class SectionIndexViewModel
{
    public int? ClassId { get; set; }
    public List<SelectListItem> Classes { get; set; } = new();
    public List<SectionSummaryItem> Sections { get; set; } = new();
}

public class SectionSummaryItem
{
    public Section SectionEntity { get; set; } = new();
    public string ClassName { get; set; } = string.Empty;
    public int EnrollmentCount { get; set; }
}

public class AcademicYearSummaryItem
{
    public AcademicYear YearEntity { get; set; } = new();
    public int EnrollmentCount { get; set; }
    public int FeeStructureCount { get; set; }
    public int ChargeCount { get; set; }
}

public class FeeStructureIndexViewModel
{
    public int? AcademicYearId { get; set; }
    public int? ClassId { get; set; }
    public List<SelectListItem> AcademicYears { get; set; } = new();
    public List<SelectListItem> Classes { get; set; } = new();
    public List<FeeStructure> FeeStructures { get; set; } = new();
    public List<Class> MissingClassesForSelectedYear { get; set; } = new();
}

public class FeeStructureFormViewModel
{
    public FeeStructure FeeStructure { get; set; } = new();
    public List<SelectListItem> AcademicYears { get; set; } = new();
    public List<SelectListItem> Classes { get; set; } = new();

    [Range(0, 10000000)]
    public decimal MonthlyFee { get; set; }

    [Range(0, 10000000)]
    public decimal AnnualFund { get; set; }
}

/// <summary>One step of the "Academic Setup" checklist on the Student dashboard.</summary>
public class SetupStep
{
    public int Number { get; set; }
    public string Title { get; set; } = "";
    public string Detail { get; set; } = "";
    public bool Done { get; set; }
    public string Controller { get; set; } = "";
    public string Action { get; set; } = "Index";
    public string ButtonText { get; set; } = "Open";
}
