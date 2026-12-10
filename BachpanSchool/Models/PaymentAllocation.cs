using System;
using System.Collections.Generic;

namespace BachpanSchool.Models;

public partial class PaymentAllocation
{
    public long AllocationId { get; set; }

    public long PaymentId { get; set; }

    public long ChargeId { get; set; }

    public decimal AllocatedAmount { get; set; }

    public virtual StudentCharge Charge { get; set; } = null!;

    public virtual FeePayment Payment { get; set; } = null!;
}
