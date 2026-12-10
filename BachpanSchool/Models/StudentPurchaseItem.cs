using System;
using System.Collections.Generic;

namespace BachpanSchool.Models;

public partial class StudentPurchaseItem
{
    public long PurchaseItemId { get; set; }

    public long PurchaseId { get; set; }

    public long ProductId { get; set; }

    public int Quantity { get; set; }

    public decimal UnitPrice { get; set; }

    public virtual Product Product { get; set; } = null!;

    public virtual StudentPurchase Purchase { get; set; } = null!;
}
