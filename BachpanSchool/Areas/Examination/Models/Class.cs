using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BachpanSchool.Areas.Examination.Models
{
    [Table("classes")]
    public class Class
    {
        [Key]
        [Column("class_id")]
        public int ClassId { get; set; }

        [Required]
        [MaxLength(30)]
        [Column("class_name")]
        public string ClassName { get; set; } = string.Empty;

        [Column("display_order")]
        public int DisplayOrder { get; set; }

        public virtual ICollection<Section> Sections { get; set; } = new List<Section>();
        public virtual ICollection<Assessment> Assessments { get; set; } = new List<Assessment>();
    }
}