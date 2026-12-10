using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BachpanSchool.Areas.Examination.Models
{
    [Table("sections")]
    public class Section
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

        [ForeignKey("ClassId")]
        public virtual Class Class { get; set; } = null!;
    }
}