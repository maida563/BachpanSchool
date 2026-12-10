using System.Collections.Generic;

namespace BachpanSchool.Areas.Examination.ViewModels
{
    public class StudentReportCardViewModel
    {
        public long StudentId { get; set; }
        public string AdmissionNo { get; set; } = string.Empty;
        public string StudentName { get; set; } = string.Empty;
        public string FatherName { get; set; } = string.Empty;
        public string ClassName { get; set; } = string.Empty;
        public string AcademicYear { get; set; } = string.Empty;
        public string AssessmentName { get; set; } = string.Empty;
        public List<SubjectResultDetail> SubjectResults { get; set; } = new();
        public decimal TotalMarks { get; set; }
        public decimal ObtainedMarks { get; set; }
        public decimal Percentage { get; set; }
        public string OverallGrade { get; set; } = string.Empty;
    }

    public class SubjectResultDetail
    {
        public string SubjectName { get; set; } = string.Empty;
        public decimal TotalMarks { get; set; }
        public decimal ObtainedMarks { get; set; }
        public string Grade { get; set; } = string.Empty;
    }
}