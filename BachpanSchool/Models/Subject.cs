using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BachpanSchool.Models;

[Table("subjects")]
public partial class Subject
{
    [Key]
    [Column("subject_id")]
    public int SubjectId { get; set; }

    [Required]
    [MaxLength(100)]
    [Column("subject_name")]
    public string SubjectName { get; set; } = string.Empty;

    [Column("is_active")]
    public bool IsActive { get; set; } = true;

    public virtual ICollection<AssessmentSubject> AssessmentSubjects { get; set; } = new List<AssessmentSubject>();

    public virtual ICollection<DiaryEntry> DiaryEntries { get; set; } = new List<DiaryEntry>();

    public virtual ICollection<Product> Products { get; set; } = new List<Product>();

    public virtual ICollection<TeacherAssignment> TeacherAssignments { get; set; } = new List<TeacherAssignment>();
}
