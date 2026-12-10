using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BachpanSchool.Models;

[Table("assessments")]
public partial class Assessment
{
    [Key]
    [Column("assessment_id")]
    public long AssessmentId { get; set; }

    [Required]
    [Column("academic_year_id")]
    public int AcademicYearId { get; set; }

    // null for term exams (1st/2nd/3rd term), which cover the whole school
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

    public virtual ICollection<AssessmentSubject> AssessmentSubjects { get; set; } = new List<AssessmentSubject>();

    [ForeignKey("ClassId")]
    public virtual Class? Class { get; set; }

    [ForeignKey("SectionId")]
    public virtual Section? Section { get; set; }
}
