using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BachpanSchool.Areas.Examination.Models
{
    [Table("assessment_subjects")]
    public class AssessmentSubject
    {
        [Key]
        [Column("assessment_subject_id")]
        public long AssessmentSubjectId { get; set; }

        [Required]
        [Column("assessment_id")]
        public long AssessmentId { get; set; }

        [Column("class_id")]
        public int? ClassId { get; set; }

        [Required]
        [Column("subject_id")]
        public int SubjectId { get; set; }

        [Required]
        [Column("total_marks", TypeName = "numeric(5,2)")]
        public decimal TotalMarks { get; set; } = 100.00m;

        // Navigation Properties
        [ForeignKey("AssessmentId")]
        public virtual Assessment Assessment { get; set; } = null!;

        [ForeignKey("ClassId")]
        public virtual Class? Class { get; set; }

        [ForeignKey("SubjectId")]
        public virtual Subject Subject { get; set; } = null!;

        public virtual ICollection<AssessmentResult> AssessmentResults { get; set; } = new List<AssessmentResult>();
    }
}