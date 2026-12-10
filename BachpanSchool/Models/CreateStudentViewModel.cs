using Microsoft.AspNetCore.Mvc.Rendering;

namespace BachpanSchool.Models
{
    public class CreateStudentViewModel
    {
        public Student student { get; set; } = new();
        public Guardian guardian { get; set; } = new();
        public StudentGuardian studentGuardian { get; set; } = new();
        public StudentEnrollment studentEnrollment { get; set; } = new();
        public FeeStructure feeStructure { get; set; } = new();
        public Class Class { get; set; } = new();
        public Section? section { get; set; } = new();
        public AcademicYear academicYear { get; set; } = new(); 
        public List<SelectListItem> Classes { get; set; } = new();
        public List<SelectListItem> Section { get; set; } = new();
        public List<SelectListItem> AcademicYears { get; set; } = new();
    }
}
