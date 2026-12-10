using System;
using System.Collections.Generic;

namespace BachpanSchool.Models;

public partial class InventoryTransaction
{
    public long InventoryTransactionId { get; set; }

    public long ProductId { get; set; }

    public DateTime TransactionDate { get; set; }

    public string TransactionType { get; set; } = null!;

    public int Quantity { get; set; }

    public decimal? UnitCost { get; set; }

    public long? StudentId { get; set; }

    public string? Description { get; set; }

    public int RecordedBy { get; set; }

    public virtual Product Product { get; set; } = null!;

    public virtual User RecordedByNavigation { get; set; } = null!;

    public virtual Student? Student { get; set; }
}
