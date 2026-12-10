using System;
using System.Collections.Generic;

namespace BachpanSchool.Models;

public partial class Budget
{
    public long BudgetId { get; set; }

    public int AcademicYearId { get; set; }

    public int? BudgetCategoryId { get; set; }

    public string BudgetName { get; set; } = null!;

    public decimal AllocatedAmount { get; set; }

    public int CreatedBy { get; set; }

    public DateTime CreatedAt { get; set; }

    public virtual AcademicYear AcademicYear { get; set; } = null!;

    public virtual BudgetCategory? BudgetCategory { get; set; }

    public virtual User CreatedByNavigation { get; set; } = null!;

    public virtual ICollection<Expense> Expenses { get; set; } = new List<Expense>();
}
