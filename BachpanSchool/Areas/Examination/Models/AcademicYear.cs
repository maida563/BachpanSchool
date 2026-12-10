using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BachpanSchool.Areas.Examination.Models
{
    [Table("academic_years")]
    public class AcademicYear
    {
        [Key]
        [Column("academic_year_id")]
        public int AcademicYearId { get; set; }

        [Required]
        [MaxLength(20)]
        [Column("year_name")]
        public string YearName { get; set; } = string.Empty;

        [Required]
        [Column("start_date")]
        public DateTime StartDate { get; set; }

        [Required]
        [Column("end_date")]
        public DateTime EndDate { get; set; }

        [Column("is_current")]
        public bool IsCurrent { get; set; }

        public virtual ICollection<Assessment> Assessments { get; set; } = new List<Assessment>();
    }
}