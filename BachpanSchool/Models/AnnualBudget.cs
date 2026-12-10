namespace BachpanSchool.Models;

/// <summary>
/// Total school budget for one academic year (table annual_budgets).
/// Category budgets (table budgets) are allocated out of this total.
/// </summary>
public partial class AnnualBudget
{
    public int AcademicYearId { get; set; }

    public decimal TotalAmount { get; set; }

    public string? Notes { get; set; }

    public int SetBy { get; set; }

    public DateTime SetAt { get; set; }

    public virtual AcademicYear AcademicYear { get; set; } = null!;

    public virtual User SetByNavigation { get; set; } = null!;
}
