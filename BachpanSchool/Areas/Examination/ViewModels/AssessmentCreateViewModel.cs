using System;
using System.ComponentModel.DataAnnotations;
using BachpanSchool.Areas.Examination.Models;

namespace BachpanSchool.Areas.Examination.ViewModels
{
    public class AssessmentCreateViewModel
    {
        [Required(ErrorMessage = "Academic Year is required.")]
        public int AcademicYearId { get; set; }

        [Required(ErrorMessage = "Class is required.")]
        public int ClassId { get; set; }

        public int? SectionId { get; set; }

        [Required(ErrorMessage = "Assessment Type is required.")]
        public AssessmentTypeEnum AssessmentType { get; set; }

        [Required(ErrorMessage = "Assessment Name is required.")]
        [StringLength(100)]
        public string AssessmentName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Assessment Date is required.")]
        [DataType(DataType.Date)]
        public DateTime AssessmentDate { get; set; } = DateTime.Today;
    }
}