using System;
using System.Collections.Generic;

namespace BachpanSchool.Models;

public partial class StudentCharge
{
    public long ChargeId { get; set; }

    public long StudentId { get; set; }

    public long? EnrollmentId { get; set; }

    public int AcademicYearId { get; set; }

    public string ChargeType { get; set; } = null!;

    public DateOnly? ChargeMonth { get; set; }

    public string? Description { get; set; }

    public decimal Amount { get; set; }

    public DateOnly? DueDate { get; set; }

    public DateTime CreatedAt { get; set; }

    public virtual AcademicYear AcademicYear { get; set; } = null!;

    public virtual StudentEnrollment? Enrollment { get; set; }

    public virtual ICollection<FeeDiscount> FeeDiscounts { get; set; } = new List<FeeDiscount>();

    public virtual ICollection<PaymentAllocation> PaymentAllocations { get; set; } = new List<PaymentAllocation>();

    public virtual Student Student { get; set; } = null!;
}
