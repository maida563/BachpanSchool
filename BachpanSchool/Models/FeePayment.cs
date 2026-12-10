using System;
using System.Collections.Generic;

namespace BachpanSchool.Models;

public partial class FeePayment
{
    public long PaymentId { get; set; }

    public long StudentId { get; set; }

    public DateOnly PaymentDate { get; set; }

    public decimal Amount { get; set; }

    public string PaymentMethod { get; set; } = null!;

    public string? ReferenceNo { get; set; }

    public int ReceivedBy { get; set; }

    public string? Remarks { get; set; }

    public virtual ICollection<PaymentAllocation> PaymentAllocations { get; set; } = new List<PaymentAllocation>();

    public virtual User ReceivedByNavigation { get; set; } = null!;

    public virtual Student Student { get; set; } = null!;
}
