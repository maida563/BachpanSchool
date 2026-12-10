using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BachpanSchool.Areas.Examination.Models
{
    [Table("student_enrollments")]
    public class StudentEnrollment
    {
        [Key]
        [Column("enrollment_id")]
        public long EnrollmentId { get; set; }

        [Required]
        [Column("student_id")]
        public long StudentId { get; set; }

        [Required]
        [Column("academic_year_id")]
        public int AcademicYearId { get; set; }

        [Required]
        [Column("class_id")]
        public int ClassId { get; set; }

        [Column("section_id")]
        public int? SectionId { get; set; }

        [Column("status")]
        public StudentStatus Status { get; set; } = StudentStatus.ACTIVE;

        [ForeignKey("StudentId")]
        public virtual Student Student { get; set; } = null!;

        [ForeignKey("AcademicYearId")]
        public virtual AcademicYear AcademicYear { get; set; } = null!;

        [ForeignKey("ClassId")]
        public virtual Class Class { get; set; } = null!;

        [ForeignKey("SectionId")]
        public virtual Section? Section { get; set; }
    }
}