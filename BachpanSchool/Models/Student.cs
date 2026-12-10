using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace BachpanSchool.Models;

public partial class Student
{
    public long StudentId { get; set; }

    public string AdmissionNo { get; set; } = null!;

    public string StudentName { get; set; } = null!;

    public string FatherName { get; set; } = null!;

    public DateOnly DateOfBirth { get; set; }

    [RegularExpression(@"^\d{5}-\d{7}-\d{1}$",
   ErrorMessage = "CNIC must be in format XXXXX-XXXXXXX-X")]
    public string? CnicBform { get; set; }

    public string RollNo { get; set; } = null!;

    public string Gender { get; set; } = null!;

    public string? Address { get; set; }

    [RegularExpression(@"^03\d{9}$",
   ErrorMessage = "Enter a valid Pakistani phone number (e.g. 03XXXXXXXXX)")]
    public string Phone { get; set; } = null!;

    [RegularExpression(@"^03\d{9}$",
   ErrorMessage = "Enter a valid Pakistani phone number (e.g. 03XXXXXXXXX)")]
    public string? WhatsappNumber { get; set; }

    public string CurrentStatus { get; set; } = null!;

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
