using System.ComponentModel.DataAnnotations;
using System;
using System.Collections.Generic;

namespace BachpanSchool.Models;

public partial class Teacher
{
    public long TeacherId { get; set; }

    public string TeacherCode { get; set; } = null!;

    public string TeacherName { get; set; } = null!;

    [Required(ErrorMessage = "Father / Husband name is required.")]
    [StringLength(150)]
    [Display(Name = "Father / Husband Name")]
    public string FatherName { get; set; } = null!;

    public string? Address { get; set; }

    [Required(ErrorMessage = "Phone number is required.")]
    [RegularExpression(@"^03\d{9}$",
       ErrorMessage = "Enter a valid Pakistani phone number (e.g. 03XXXXXXXXX)")]
    [Display(Name = "Phone No.")]
    public string Phone { get; set; } = null!;

    [RegularExpression(@"^\d{5}-\d{7}-\d{1}$",
       ErrorMessage = "CNIC must be in format XXXXX-XXXXXXX-X")]
    [Display(Name = "CNIC")]
    public string? Cnic { get; set; }

    public decimal MonthlySalary { get; set; }

    public decimal AttendanceBonus { get; set; }

    public decimal ResignationPenalty { get; set; }

    public DateOnly JoiningDate { get; set; }

    public string CurrentStatus { get; set; } = "ACTIVE";

    public DateTime CreatedAt { get; set; }

    public virtual ICollection<DiaryEntry> DiaryEntries { get; set; } = new List<DiaryEntry>();

    public virtual ICollection<TeacherAssignment> TeacherAssignments { get; set; } = new List<TeacherAssignment>();

    public virtual ICollection<TeacherAttendance> TeacherAttendances { get; set; } = new List<TeacherAttendance>();

    public virtual ICollection<TeacherPayroll> TeacherPayrolls { get; set; } = new List<TeacherPayroll>();

    public virtual ICollection<TeacherStatusHistory> TeacherStatusHistories { get; set; } = new List<TeacherStatusHistory>();

    public virtual ICollection<User> Users { get; set; } = new List<User>();
}
