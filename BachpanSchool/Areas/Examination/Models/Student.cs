using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BachpanSchool.Areas.Examination.Models
{
    [Table("students")]
    public class Student
    {
        [Key]
        [Column("student_id")]
        public long StudentId { get; set; }

        [Required]
        [MaxLength(30)]
        [Column("admission_no")]
        public string AdmissionNo { get; set; } = string.Empty;

        [Required]
        [MaxLength(150)]
        [Column("student_name")]
        public string StudentName { get; set; } = string.Empty;

        [Required]
        [MaxLength(150)]
        [Column("father_name")]
        public string FatherName { get; set; } = string.Empty;

        [Column("date_of_birth")]
        public DateTime DateOfBirth { get; set; }

        [Column("current_status")]
        public StudentStatus CurrentStatus { get; set; } = StudentStatus.ACTIVE;

        public virtual ICollection<StudentEnrollment> StudentEnrollments { get; set; } = new List<StudentEnrollment>();
    }
}