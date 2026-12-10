using System;
using System.Collections.Generic;

namespace BachpanSchool.Models;

public partial class FeeDiscount
{
    public long DiscountId { get; set; }

    public long ChargeId { get; set; }

    public decimal DiscountAmount { get; set; }

    public string? Reason { get; set; }

    public int ApprovedBy { get; set; }

    public DateTime ApprovedAt { get; set; }

    public virtual User ApprovedByNavigation { get; set; } = null!;

    public virtual StudentCharge Charge { get; set; } = null!;
}
