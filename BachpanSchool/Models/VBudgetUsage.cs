using System;
using System.Collections.Generic;

namespace BachpanSchool.Models;

public partial class VBudgetUsage
{
    public long? BudgetId { get; set; }

    public string? BudgetName { get; set; }

    public decimal? AllocatedAmount { get; set; }

    public decimal? UsedAmount { get; set; }

    public decimal? RemainingAmount { get; set; }
}
