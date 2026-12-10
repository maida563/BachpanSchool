using System;
using System.Collections.Generic;

namespace BachpanSchool.Models;

public partial class Subject
{
    public int SubjectId { get; set; }

    public string SubjectName { get; set; } = null!;

    public bool IsActive { get; set; }

    public virtual ICollection<AssessmentSubject> AssessmentSubjects { get; set; } = new List<AssessmentSubject>();

    public virtual ICollection<DiaryEntry> DiaryEntries { get; set; } = new List<DiaryEntry>();

    public virtual ICollection<Product> Products { get; set; } = new List<Product>();

    public virtual ICollection<TeacherAssignment> TeacherAssignments { get; set; } = new List<TeacherAssignment>();
}
