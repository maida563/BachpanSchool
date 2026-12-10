using System;
using System.Collections.Generic;

namespace BachpanSchool.Models;

public partial class VInventoryStock
{
    public long? ProductId { get; set; }

    public string? ProductName { get; set; }

    public int? ReorderLevel { get; set; }

    public long? AvailableStock { get; set; }
}
