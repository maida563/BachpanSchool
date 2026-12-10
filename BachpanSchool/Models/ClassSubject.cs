using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BachpanSchool.Models;

/// <summary>
/// Which subjects are taught in which class (table class_subjects).
/// Added during integration; also used by the Examination module.
/// </summary>
[Table("class_subjects")]
public partial class ClassSubject
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    [Column("class_subject_id")]
    public long ClassSubjectId { get; set; }

    [Column("class_id")]
    public int ClassId { get; set; }

    [Column("subject_id")]
    public int SubjectId { get; set; }

    [Column("is_compulsory")]
    public bool IsCompulsory { get; set; } = true;

    /// <summary>A subject can be switched off for one class without affecting other classes.</summary>
    [Column("is_active")]
    public bool IsActive { get; set; } = true;

    [ForeignKey(nameof(ClassId))]
    public virtual Class Class { get; set; } = null!;

    [ForeignKey(nameof(SubjectId))]
    public virtual Subject Subject { get; set; } = null!;
}
