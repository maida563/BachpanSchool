using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BachpanSchool.Models;

[Table("students")]
public partial class Student
{
    [Key]
    [Column("student_id")]
    public long StudentId { get; set; }

    [Required]
    [MaxLength(30)]
    [Column("admission_no")]
    public string AdmissionNo { get; set; } = string.Empty;

    [Required]
    [MaxLength(150)]
    [Column("student_name")]
    public string StudentName { get; set; } = string.Empty;

    [Required]
    [MaxLength(150)]
    [Column("father_name")]
    public string FatherName { get; set; } = string.Empty;

    [Column("date_of_birth")]
    public DateOnly DateOfBirth { get; set; }

    [MaxLength(30)]
    [Column("cnic_bform")]
    [RegularExpression(@"^\d{5}-\d{7}-\d{1}$",
        ErrorMessage = "CNIC must be in format XXXXX-XXXXXXX-X")]
    public string? CnicBform { get; set; }

    [Required]
    [MaxLength(30)]
    [Column("roll_no")]
    public string RollNo { get; set; } = string.Empty;

    [Required]
    [MaxLength(15)]
    [Column("gender")]
    public string Gender { get; set; } = string.Empty;

    [MaxLength(500)]
    [Column("address")]
    public string? Address { get; set; }

    [Required]
    [MaxLength(30)]
    [Column("phone")]
    [RegularExpression(@"^03\d{9}$",
        ErrorMessage = "Enter a valid Pakistani phone number (e.g. 03XXXXXXXXX)")]
    public string Phone { get; set; } = string.Empty;

    [MaxLength(30)]
    [Column("whatsapp_number")]
    [RegularExpression(@"^03\d{9}$",
        ErrorMessage = "Enter a valid Pakistani phone number (e.g. 03XXXXXXXXX)")]
    public string? WhatsappNumber { get; set; }

    [MaxLength(11)]
    [Column("current_status")]
    public string CurrentStatus { get; set; } = "ACTIVE";

    [Column("created_at")]
    public DateTime CreatedAt { get; set; }

    public virtual ICollection<AssessmentResult> AssessmentResults { get; set; } = new List<AssessmentResult>();

    public virtual ICollection<DiaryStudentRemark> DiaryStudentRemarks { get; set; } = new List<DiaryStudentRemark>();

    public virtual ICollection<FeePayment> FeePayments { get; set; } = new List<FeePayment>();

    public virtual ICollection<InventoryTransaction> InventoryTransactions { get; set; } = new List<InventoryTransaction>();

    public virtual ICollection<NotificationLog> NotificationLogs { get; set; } = new List<NotificationLog>();

    public virtual ICollection<StudentCharge> StudentCharges { get; set; } = new List<StudentCharge>();

    public virtual ICollection<StudentEnrollment> StudentEnrollments { get; set; } = new List<StudentEnrollment>();

    public virtual ICollection<StudentGuardian> StudentGuardians { get; set; } = new List<StudentGuardian>();

    public virtual ICollection<StudentPurchase> StudentPurchases { get; set; } = new List<StudentPurchase>();

    public virtual ICollection<StudentStatusHistory> StudentStatusHistories { get; set; } = new List<StudentStatusHistory>();
}
