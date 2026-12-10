namespace BachpanSchool.Models;

/// <summary>Money the school receives apart from student fees (donations, grants, other funds). Added to the Total Budget.</summary>
public partial class BudgetFund
{
    public long FundId { get; set; }

    public int AcademicYearId { get; set; }

    public DateOnly FundDate { get; set; }

    public string Source { get; set; } = null!;

    public decimal Amount { get; set; }

    public string? Description { get; set; }

    public int RecordedBy { get; set; }

    public DateTime CreatedAt { get; set; }

    public virtual AcademicYear AcademicYear { get; set; } = null!;
}
