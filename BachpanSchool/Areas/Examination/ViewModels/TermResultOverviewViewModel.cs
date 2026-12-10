using BachpanSchool.Areas.Examination.Models;
using System.Collections.Generic;

namespace BachpanSchool.Areas.Examination.ViewModels
{
    public class TermResultOverviewViewModel
    {
        public long AssessmentId { get; set; }
        public int? SelectedClassId { get; set; }
        public int? SelectedSectionId { get; set; }
        public string TermName { get; set; } = string.Empty;
        public int AcademicYearId { get; set; }
        public List<Microsoft.AspNetCore.Mvc.Rendering.SelectListItem> AvailableYears { get; set; } = new();
        public AssessmentTypeEnum AssessmentType { get; set; }
        public List<ClassTermResultGroup> ClassGroups { get; set; } = new();
    }

    public class SectionOptionItem
    {
        public int SectionId { get; set; }
        public string SectionName { get; set; } = string.Empty;
        public int StudentCount { get; set; }
    }

    public class ClassTermResultGroup
    {
        public int ClassId { get; set; }
        public string ClassName { get; set; } = string.Empty;
        public List<SectionOptionItem> AvailableSections { get; set; } = new();
        public List<string> Subjects { get; set; } = new();
        public List<StudentTermResultItem> Students { get; set; } = new();
        public List<StudentPositionItem> TopPositions { get; set; } = new();
    }

    public class StudentTermResultItem
    {
        public long StudentId { get; set; }
        public string AdmissionNo { get; set; } = string.Empty;
        public string StudentName { get; set; } = string.Empty;
        public string? SectionName { get; set; }
        public Dictionary<string, (decimal Obtained, decimal Total)> SubjectMarks { get; set; } = new();
        public decimal TotalObtainedMarks { get; set; }
        public decimal TotalMaxMarks { get; set; }
        public decimal Percentage { get; set; }
        public string Grade { get; set; } = string.Empty;
        public int? Position { get; set; }
        public decimal FirstTermPercentage { get; set; }
        public decimal SecondTermPercentage { get; set; }
        public decimal ThirdTermPercentage { get; set; }
        public decimal OverallThreeTermPercentage { get; set; }
        public string ResultStatus { get; set; } = string.Empty; // "Pass" or "Fail"
    }

    public class StudentPositionItem
    {
        public int Rank { get; set; } // 1, 2, 3
        public string RankLabel { get; set; } = string.Empty; // "1st Position", "2nd Position", "3rd Position"
        public string StudentName { get; set; } = string.Empty;
        public string AdmissionNo { get; set; } = string.Empty;
        public decimal TotalObtainedMarks { get; set; }
        public decimal Percentage { get; set; }
    }

}