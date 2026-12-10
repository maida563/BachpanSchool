using System;
using System.Collections.Generic;

namespace BachpanSchool.Models;

public partial class Product
{
    public long ProductId { get; set; }

    public int CategoryId { get; set; }

    public string ProductName { get; set; } = null!;

    public int? SubjectId { get; set; }

    public int? ClassId { get; set; }

    public string? Gender { get; set; }

    public string? Size { get; set; }

    public decimal SalePrice { get; set; }

    public int ReorderLevel { get; set; }

    public bool IsActive { get; set; }

    public virtual InventoryCategory Category { get; set; } = null!;

    public virtual Class? Class { get; set; }

    public virtual ICollection<InventoryTransaction> InventoryTransactions { get; set; } = new List<InventoryTransaction>();

    public virtual ICollection<StudentPurchaseItem> StudentPurchaseItems { get; set; } = new List<StudentPurchaseItem>();

    public virtual Subject? Subject { get; set; }
}
