using System;
using System.Collections.Generic;

namespace BachpanSchool.Models;

public partial class BudgetCategory
{
    public int BudgetCategoryId { get; set; }

    public string CategoryName { get; set; } = null!;

    public virtual ICollection<Budget> Budgets { get; set; } = new List<Budget>();

    public virtual ICollection<Expense> Expenses { get; set; } = new List<Expense>();
}
