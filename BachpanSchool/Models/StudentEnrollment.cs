using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BachpanSchool.Models;

[Table("student_enrollments")]
public partial class StudentEnrollment
{
    [Key]
    [Column("enrollment_id")]
    public long EnrollmentId { get; set; }

    [MaxLength(30)]
    [Column("roll_no")]
    public string RollNo { get; set; } = string.Empty;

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

    [Column("enrollment_date")]
    public DateOnly EnrollmentDate { get; set; }

    [Column("leaving_date")]
    public DateOnly? LeavingDate { get; set; }

    [MaxLength(11)]
    [Column("status")]
    public string Status { get; set; } = "ACTIVE";

    [ForeignKey("AcademicYearId")]
    public virtual AcademicYear AcademicYear { get; set; } = null!;

    [ForeignKey("ClassId")]
    public virtual Class Class { get; set; } = null!;

    [ForeignKey("SectionId")]
    public virtual Section? Section { get; set; }

    [ForeignKey("StudentId")]
    public virtual Student Student { get; set; } = null!;

    public virtual ICollection<StudentAttendance> StudentAttendances { get; set; } = new List<StudentAttendance>();

    public virtual ICollection<StudentCharge> StudentCharges { get; set; } = new List<StudentCharge>();
}
