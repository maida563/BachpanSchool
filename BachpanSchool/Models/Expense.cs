using System;
using System.Collections.Generic;

namespace BachpanSchool.Models;

public partial class Expense
{
    public long ExpenseId { get; set; }

    public int AcademicYearId { get; set; }

    public int? BudgetCategoryId { get; set; }

    public DateOnly ExpenseDate { get; set; }

    public string Description { get; set; } = null!;

    public decimal Amount { get; set; }

    public long? BudgetId { get; set; }

    public int RecordedBy { get; set; }

    public virtual AcademicYear AcademicYear { get; set; } = null!;

    public virtual Budget? Budget { get; set; }

    public virtual BudgetCategory? BudgetCategory { get; set; }

    public virtual User RecordedByNavigation { get; set; } = null!;
}
