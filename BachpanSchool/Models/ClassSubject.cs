namespace BachpanSchool.Models;

/// <summary>
/// Which subjects are taught in which class (table class_subjects).
/// Added during integration; also used by the Examination module.
/// </summary>
public partial class ClassSubject
{
    public long ClassSubjectId { get; set; }

    public int ClassId { get; set; }

    public int SubjectId { get; set; }

    public bool IsCompulsory { get; set; } = true;

    /// <summary>A subject can be switched off for one class without affecting other classes.</summary>
    public bool IsActive { get; set; } = true;

    public virtual Class Class { get; set; } = null!;

    public virtual Subject Subject { get; set; } = null!;
}
