using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BachpanSchool.Areas.Examination.Models
{
    [Table("assessments")]
    public class Assessment
    {
        [Key]
        [Column("assessment_id")]
        public long AssessmentId { get; set; }

        [Required]
        [Column("academic_year_id")]
        public int AcademicYearId { get; set; }

        [Column("class_id")]
        public int? ClassId { get; set; }

        [Column("section_id")]
        public int? SectionId { get; set; }

        [Column("assessment_type")]
        public AssessmentTypeEnum AssessmentType { get; set; }

        [Required]
        [MaxLength(100)]
        [Column("assessment_name")]
        public string AssessmentName { get; set; } = string.Empty;

        [Required]
        [Column("assessment_date")]
        [DataType(DataType.Date)]
        public DateTime AssessmentDate { get; set; } = DateTime.Now;

        // Navigation Properties
        [ForeignKey("AcademicYearId")]
        public virtual AcademicYear AcademicYear { get; set; } = null!;

        [ForeignKey("ClassId")]
        public virtual Class Class { get; set; } = null!;

        [ForeignKey("SectionId")]
        public virtual Section? Section { get; set; }

        public virtual ICollection<AssessmentSubject> AssessmentSubjects { get; set; } = new List<AssessmentSubject>();
    }
}