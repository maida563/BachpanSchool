using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BachpanSchool.Models;

[Table("sections")]
public partial class Section
{
    [Key]
    [Column("section_id")]
    public int SectionId { get; set; }

    [Required]
    [Column("class_id")]
    public int ClassId { get; set; }

    [Required]
    [MaxLength(30)]
    [Column("section_name")]
    public string SectionName { get; set; } = string.Empty;

    [Column("is_active")]
    public bool IsActive { get; set; } = true;

    public virtual ICollection<Assessment> Assessments { get; set; } = new List<Assessment>();

    [ForeignKey("ClassId")]
    public virtual Class Class { get; set; } = null!;

    public virtual ICollection<DiaryEntry> DiaryEntries { get; set; } = new List<DiaryEntry>();

    public virtual ICollection<StudentEnrollment> StudentEnrollments { get; set; } = new List<StudentEnrollment>();

    public virtual ICollection<TeacherAssignment> TeacherAssignments { get; set; } = new List<TeacherAssignment>();
}
