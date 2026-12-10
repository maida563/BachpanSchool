using System;
using System.Collections.Generic;

namespace BachpanSchool.Models;

public partial class TeacherPayroll
{
    public long PayrollId { get; set; }

    public long TeacherId { get; set; }

    public int AcademicYearId { get; set; }

    public DateOnly SalaryMonth { get; set; }

    public decimal BaseSalary { get; set; }

    public int WorkingDays { get; set; }

    public int PresentDays { get; set; }

    public int LeaveDays { get; set; }

    public decimal AttendancePercentage { get; set; }

    public decimal BonusAmount { get; set; }

    public decimal PenaltyAmount { get; set; }

    public decimal NetSalary { get; set; }

    public DateOnly? PaidDate { get; set; }

    public string Status { get; set; } = null!;

    public virtual AcademicYear AcademicYear { get; set; } = null!;

    public virtual Teacher Teacher { get; set; } = null!;
}
