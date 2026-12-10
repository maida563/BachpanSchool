using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BachpanSchool.Areas.Examination.Models
{
    [Table("assessment_results")]
    public class AssessmentResult
    {
        [Key]
        [Column("result_id")]
        public long ResultId { get; set; }

        [Required]
        [Column("assessment_subject_id")]
        public long AssessmentSubjectId { get; set; }

        [Required]
        [Column("student_id")]
        public long StudentId { get; set; }

        [Required]
        [Column("obtained_marks", TypeName = "numeric(8,2)")]
        [Range(0.00, 999999.99, ErrorMessage = "Obtained marks cannot be negative.")]
        public decimal ObtainedMarks { get; set; }

        [MaxLength(5)]
        [Column("grade")]
        public string? Grade { get; set; }

        [Column("position_in_class")]
        public int? PositionInClass { get; set; }

        [Column("entered_by")]
        public int? EnteredBy { get; set; }

        [Column("entered_at")]
        public DateTime EnteredAt { get; set; } = DateTime.UtcNow;

        [Column("updated_at")]
        public DateTime? UpdatedAt { get; set; }

        // Navigation Properties
        [ForeignKey("AssessmentSubjectId")]
        public virtual AssessmentSubject AssessmentSubject { get; set; } = null!;

        [ForeignKey("StudentId")]
        public virtual Student Student { get; set; } = null!;

        [ForeignKey("EnteredBy")]
        public virtual User? User { get; set; }
    }
}