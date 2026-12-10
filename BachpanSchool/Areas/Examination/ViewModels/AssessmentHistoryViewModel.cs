using BachpanSchool.Areas.Examination.Models;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace BachpanSchool.Areas.Examination.ViewModels
{
    /// <summary>
    /// Assessment History: every assessment ever created (all academic years),
    /// with a results summary, plus an optional per-student result history.
    /// </summary>
    public class AssessmentHistoryViewModel
    {
        public int? AcademicYearId { get; set; }
        public int? ClassId { get; set; }
        public AssessmentTypeEnum? AssessmentType { get; set; }
        public long? StudentId { get; set; }
        public string? Search { get; set; }

        public SelectList? Years { get; set; }
        public SelectList? Classes { get; set; }
        public SelectList? Students { get; set; }

        public List<AssessmentHistoryRow> Assessments { get; set; } = new();

        public string? StudentName { get; set; }
        public string? StudentAdmissionNo { get; set; }
        public List<StudentHistoryRow> StudentResults { get; set; } = new();
    }

    /// <summary>Exams page (term exams) and Assessments page (monthly tests) filters + rows.</summary>
    public class ExamListViewModel
    {
        public bool IsExams { get; set; }
        public int? AcademicYearId { get; set; }
        public int? ClassId { get; set; }
        public int? SectionId { get; set; }
        public string? Month { get; set; }   // yyyy-MM (assessments only)
        public SelectList? Years { get; set; }
        public SelectList? Classes { get; set; }
        public SelectList? Sections { get; set; }
        public List<AssessmentHistoryRow> Rows { get; set; } = new();
    }

    public class SubjectTotalItem
    {
        public long AssessmentSubjectId { get; set; }
        public string SubjectName { get; set; } = "";
        public decimal TotalMarks { get; set; }
        public decimal HighestObtained { get; set; }
        public int? ClassId { get; set; }
    }

    public class AssessmentHistoryRow
    {
        public bool Exists { get; set; } = true;
        public string SectionName { get; set; } = "";
        public decimal SubjectTotalMarks { get; set; }
        public long AssessmentId { get; set; }
        public string AssessmentName { get; set; } = "";
        public AssessmentTypeEnum AssessmentType { get; set; }
        public DateTime AssessmentDate { get; set; }
        public string YearName { get; set; } = "";
        public string ClassName { get; set; } = "";
        public int SubjectCount { get; set; }
        public int StudentsMarked { get; set; }
        public decimal? AveragePercent { get; set; }
        public decimal? HighestPercent { get; set; }
        public int PassedCount { get; set; }
    }

    public class StudentHistoryRow
    {
        public long AssessmentId { get; set; }
        public string AssessmentName { get; set; } = "";
        public AssessmentTypeEnum AssessmentType { get; set; }
        public DateTime AssessmentDate { get; set; }
        public string YearName { get; set; } = "";
        public string ClassName { get; set; } = "";
        public decimal Obtained { get; set; }
        public decimal Total { get; set; }
        public decimal Percent => Total > 0 ? Math.Round(Obtained * 100m / Total, 1) : 0m;
        public string Grade { get; set; } = "";
        public int? Position { get; set; }
        public List<(string Subject, decimal Obtained, decimal Total, string? Grade)> Subjects { get; set; } = new();
    }
}
