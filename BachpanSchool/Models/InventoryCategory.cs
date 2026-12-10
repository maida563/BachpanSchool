using System;
using System.Collections.Generic;

namespace BachpanSchool.Models;

public partial class InventoryCategory
{
    public int CategoryId { get; set; }

    public string CategoryName { get; set; } = null!;

    public virtual ICollection<Product> Products { get; set; } = new List<Product>();
}
