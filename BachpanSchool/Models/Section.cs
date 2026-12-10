using System;
using System.Collections.Generic;

namespace BachpanSchool.Models;

public partial class Section
{
    public int SectionId { get; set; }

    public int ClassId { get; set; }

    public string SectionName { get; set; } = null!;

    public bool IsActive { get; set; }

    public virtual ICollection<Assessment> Assessments { get; set; } = new List<Assessment>();

    public virtual Class Class { get; set; } = null!;

    public virtual ICollection<DiaryEntry> DiaryEntries { get; set; } = new List<DiaryEntry>();

    public virtual ICollection<StudentEnrollment> StudentEnrollments { get; set; } = new List<StudentEnrollment>();

    public virtual ICollection<TeacherAssignment> TeacherAssignments { get; set; } = new List<TeacherAssignment>();
}
