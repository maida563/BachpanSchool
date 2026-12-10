using System.Collections.Generic;

namespace BachpanSchool.Areas.Examination.ViewModels
{
    public class MarkEntryBatchViewModel
    {
        public long AssessmentSubjectId { get; set; }
        public string AssessmentName { get; set; } = string.Empty;
        public string ClassName { get; set; } = string.Empty;
        public string SubjectName { get; set; } = string.Empty;
        public decimal TotalMarks { get; set; }
        public List<StudentMarkItem> Students { get; set; } = new();
    }

    public class StudentMarkItem
    {
        public long StudentId { get; set; }
        public string AdmissionNo { get; set; } = string.Empty;
        public string StudentName { get; set; } = string.Empty;
        public decimal ObtainedMarks { get; set; }
        public string? Grade { get; set; }
    }
}