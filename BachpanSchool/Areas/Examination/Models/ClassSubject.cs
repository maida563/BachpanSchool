using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BachpanSchool.Areas.Examination.Models
{
    [Table("class_subjects")]
    public class ClassSubject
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
        // a subject can be switched off for one class only
        public bool IsActive { get; set; } = true;

        [ForeignKey(nameof(ClassId))]
        public virtual Class? Class { get; set; }

        [ForeignKey(nameof(SubjectId))]
        public virtual Subject? Subject { get; set; }
    }
}