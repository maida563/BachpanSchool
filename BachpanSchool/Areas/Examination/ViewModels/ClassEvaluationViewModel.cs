using Microsoft.AspNetCore.Mvc.Rendering;
using BachpanSchool.Areas.Examination.Models;

namespace BachpanSchool.Areas.Examination.ViewModels
{
    public class ClassEvaluationViewModel
    {
        public int AcademicYearId { get; set; }
        public string SelectedYearName { get; set; } = string.Empty;
        public string SelectedScope { get; set; } = "ALL"; // ALL, FIRST_TERM, SECOND_TERM, THIRD_TERM, MONTHLY_TEST

        public List<SelectListItem> AvailableYears { get; set; } = new();
        public List<SelectListItem> AvailableScopes { get; set; } = new()
        {
            new SelectListItem { Value = "ALL", Text = "All Exams & Assessments (Overall)" },
            new SelectListItem { Value = "FIRST_TERM", Text = "1st Term Exam" },
            new SelectListItem { Value = "SECOND_TERM", Text = "2nd Term Exam" },
            new SelectListItem { Value = "THIRD_TERM", Text = "3rd Term (Finals)" },
            new SelectListItem { Value = "MONTHLY_TEST", Text = "Monthly Assessments Only" }
        };

        public ClassPerformanceMetric? BestPerformingClass { get; set; }
        public ClassPerformanceMetric? LowestPerformingClass { get; set; }
        public List<ClassPerformanceMetric> RankedClasses { get; set; } = new();

        public string AiExecutiveSummary { get; set; } = string.Empty;
        public List<string> AiRecommendations { get; set; } = new();
        public bool IsAiGenerated { get; set; }
    }

    public class ClassPerformanceMetric
    {
        public int Rank { get; set; }
        public int ClassId { get; set; }
        public string ClassName { get; set; } = string.Empty;
        public int DisplayOrder { get; set; }
        public int EnrolledStudentsCount { get; set; }
        public int EvaluatedStudentsCount { get; set; }
        public decimal AveragePercentage { get; set; }
        public decimal PassRatePercentage { get; set; }
        public int PassedStudentsCount { get; set; }
        public int FailedStudentsCount { get; set; }
        public string TopSubjectName { get; set; } = "-";
        public decimal TopSubjectAverage { get; set; }
        public string WeakestSubjectName { get; set; } = "-";
        public decimal WeakestSubjectAverage { get; set; }
        public string PerformanceStatus { get; set; } = "Satisfactory";
        public string StatusBadgeClass { get; set; } = "bg-primary";

        // Tracks the most recent exam or assessment used for this class's evaluation
        public long? LatestAssessmentId { get; set; }
        public AssessmentTypeEnum? LatestAssessmentType { get; set; }
        public string LatestAssessmentName { get; set; } = "-";
    }
}