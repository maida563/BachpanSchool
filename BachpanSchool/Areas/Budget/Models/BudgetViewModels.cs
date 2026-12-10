using System.ComponentModel.DataAnnotations;
using BachpanSchool.Models;
using Microsoft.AspNetCore.Mvc.Rendering;

// NOTE: the namespace is "BudgetModule" (not "Budget") because a namespace
// called Budget would clash with the Budget entity class in BachpanSchool.Models.
// The area itself is still called "Budget" (folder Areas/Budget, URL /Budget).
namespace BachpanSchool.Areas.BudgetModule.Models;

// ------------------------------------------------------------------ Dashboard
public class BudgetDashboardViewModel
{
    public AcademicYear? Year { get; set; }
    public SelectList Years { get; set; } = new SelectList(Array.Empty<object>());

    /// <summary>Total Budget = opening balance + fees received + store sales + other funds received.</summary>
    public decimal? TotalBudget { get; set; }
    public string? TotalBudgetNotes { get; set; }
    /// <summary>Money the school already had (entered on the Total School Budget page).</summary>
    public decimal OpeningBalance { get; set; }
    public bool OpeningBalanceSet { get; set; }
    /// <summary>Donations, grants and other money received.</summary>
    public decimal OtherFunds { get; set; }
    public List<BudgetFund> RecentFunds { get; set; } = new();
    public decimal TotalAllocated { get; set; }
    public decimal Unallocated => (TotalBudget ?? 0m) - TotalAllocated;
    public decimal TotalSpent { get; set; }
    /// <summary>Remaining = Total Budget - Spent. Never negative.</summary>
    public decimal Remaining => Math.Max(0m, (TotalBudget ?? 0m) - TotalSpent);
    public decimal UsedPercent => (TotalBudget ?? 0m) > 0 ? Math.Min(100m, Math.Round(TotalSpent * 100m / TotalBudget!.Value, 1)) : 0m;

    // Student fees connected to the budget
    public decimal ExpectedFeeIncome { get; set; }
    public decimal FeeOutstanding { get; set; }
    public int EnrolledStudents { get; set; }

    // Teacher salaries connected to the budget
    public decimal SalarySpent { get; set; }
    public int SalaryPayments { get; set; }
    public int SalariesSynced { get; set; }

    public decimal FeeIncome { get; set; }
    public decimal StoreIncome { get; set; }
    public decimal TotalIncome => FeeIncome + StoreIncome;
    public decimal NetBalance => TotalIncome - TotalSpent;

    public decimal StockValue { get; set; }
    public int UnpostedPayrollCount { get; set; }
    public decimal UnpostedPayrollAmount { get; set; }
    public decimal UnbudgetedSpent { get; set; }

    public List<CategoryUsageRow> Categories { get; set; } = new();
    public List<MonthAmount> MonthlySpend { get; set; } = new();
    public List<StockRow> LowStock { get; set; } = new();
    public List<Expense> RecentExpenses { get; set; } = new();
}

public class SetTotalBudgetViewModel
{
    [Required]
    public int AcademicYearId { get; set; }
    public string YearName { get; set; } = "";

    [Range(0, 999999999999.99, ErrorMessage = "The amount cannot be negative.")]
    [Display(Name = "Money the school already has (Rs.)")]
    public decimal TotalAmount { get; set; }

    // Total Budget = opening balance + fees + store + other funds
    public decimal FeeIncome { get; set; }
    public decimal StoreIncome { get; set; }
    public decimal OtherFunds { get; set; }
    public decimal TotalBudget => TotalAmount + FeeIncome + StoreIncome + OtherFunds;
    public List<BudgetFund> Funds { get; set; } = new();

    // "Add funds" form
    [Display(Name = "Received from")]
    public string? FundSource { get; set; }
    [Display(Name = "Amount (Rs.)")]
    public decimal? FundAmount { get; set; }
    [Display(Name = "Date")]
    public DateOnly? FundDate { get; set; }
    [Display(Name = "Description (optional)")]
    public string? FundDescription { get; set; }

    [StringLength(300)]
    [Display(Name = "Notes (optional)")]
    public string? Notes { get; set; }

    public bool IsUpdate { get; set; }
    public decimal AlreadyAllocated { get; set; }
    public decimal AlreadySpent { get; set; }
    public decimal ExpectedFeeIncome { get; set; }
    public decimal FeeCollected { get; set; }
    public int EnrolledStudents { get; set; }
    public decimal YearlySalaryBill { get; set; }
    public int ActiveTeachers { get; set; }
    public SelectList? Years { get; set; }
}

public class CategoryUsageRow
{
    public int? BudgetCategoryId { get; set; }
    public string CategoryName { get; set; } = "";
    public decimal Allocated { get; set; }
    public decimal Spent { get; set; }
    public decimal Remaining => Allocated - Spent;
    public decimal Percent => Allocated > 0 ? Math.Round(Spent * 100m / Allocated, 1) : (Spent > 0 ? 100m : 0m);
}

public class MonthAmount
{
    public string Label { get; set; } = "";
    public string FullLabel { get; set; } = "";
    public decimal Amount { get; set; }
}

// ------------------------------------------------------------------ Budgets
public class BudgetRow
{
    public BachpanSchool.Models.Budget Budget { get; set; } = null!;
    public decimal Used { get; set; }
    public decimal Remaining => Budget.AllocatedAmount - Used;
    public decimal Percent => Budget.AllocatedAmount > 0 ? Math.Round(Used * 100m / Budget.AllocatedAmount, 1) : (Used > 0 ? 100m : 0m);
}

public class BudgetFormViewModel
{
    public long BudgetId { get; set; }

    [Required(ErrorMessage = "Select an academic year.")]
    [Display(Name = "Academic Year")]
    public int AcademicYearId { get; set; }

    [Display(Name = "Category")]
    public int? BudgetCategoryId { get; set; }

    [Required(ErrorMessage = "Budget name is required.")]
    [StringLength(150)]
    [Display(Name = "Budget Name")]
    public string BudgetName { get; set; } = "";

    [Range(0, 999999999999.99, ErrorMessage = "Amount cannot be negative.")]
    [Display(Name = "Allocated Amount (Rs.)")]
    public decimal AllocatedAmount { get; set; }

    public SelectList? Years { get; set; }
    public SelectList? Categories { get; set; }

    /// <summary>Total school budget of the selected year and what other budgets already use.</summary>
    public decimal? TotalBudget { get; set; }
    public decimal AllocatedToOthers { get; set; }
    public decimal Available => (TotalBudget ?? 0m) - AllocatedToOthers;
}

// ------------------------------------------------------------------ Expenses
public class ExpenseListViewModel
{
    public List<Expense> Expenses { get; set; } = new();
    public decimal Total => Expenses.Sum(e => e.Amount);

    public int? AcademicYearId { get; set; }
    public int? BudgetCategoryId { get; set; }
    public long? BudgetId { get; set; }
    public string? Month { get; set; }   // yyyy-MM
    public string? Search { get; set; }

    public bool ActivitiesMode { get; set; }

    public SelectList? Years { get; set; }
    public SelectList? Categories { get; set; }
    public SelectList? Budgets { get; set; }
}

public class ExpenseFormViewModel
{
    public long ExpenseId { get; set; }

    /// <summary>Money left in the school's Total Budget for the selected year.</summary>
    public decimal FundsRemaining { get; set; }

    [Required(ErrorMessage = "Select an academic year.")]
    [Display(Name = "Academic Year")]
    public int AcademicYearId { get; set; }

    [Display(Name = "Category")]
    public int? BudgetCategoryId { get; set; }

    [Display(Name = "Charge to Budget")]
    public long? BudgetId { get; set; }

    [Required]
    [DataType(DataType.Date)]
    [Display(Name = "Expense Date")]
    public DateOnly ExpenseDate { get; set; } = DateOnly.FromDateTime(DateTime.Today);

    [Required(ErrorMessage = "Description is required.")]
    [StringLength(500)]
    public string Description { get; set; } = "";

    [Range(0.01, 999999999999.99, ErrorMessage = "Amount must be greater than zero.")]
    [Display(Name = "Amount (Rs.)")]
    public decimal Amount { get; set; }

    public bool ActivitiesMode { get; set; }

    public SelectList? Years { get; set; }
    public SelectList? Categories { get; set; }
    public SelectList? Budgets { get; set; }
}

public class PayrollImportViewModel
{
    public int? AcademicYearId { get; set; }
    public SelectList? Years { get; set; }
    public long? BudgetId { get; set; }
    public SelectList? Budgets { get; set; }
    public List<PayrollImportRow> Rows { get; set; } = new();
}

public class PayrollImportRow
{
    public long PayrollId { get; set; }
    public string TeacherName { get; set; } = "";
    public DateOnly SalaryMonth { get; set; }
    public decimal NetSalary { get; set; }
    public DateOnly? PaidDate { get; set; }
    public bool Selected { get; set; } = true;
}

// ------------------------------------------------------------------ Stock
public class StockRow
{
    public Product Product { get; set; } = null!;
    public string CategoryName => Product.Category?.CategoryName ?? "";
    public long Available { get; set; }
    public decimal LastUnitCost { get; set; }
    public decimal StockValue => Available > 0 ? Available * LastUnitCost : 0m;
    public long Received { get; set; }
    public long Sold { get; set; }

    public string Status => Available <= 0 ? "OUT" : (Available <= Product.ReorderLevel ? "LOW" : "OK");
}

public class StockListViewModel
{
    public List<StockRow> Rows { get; set; } = new();
    public string? Category { get; set; }   // BOOK / STATIONERY / UNIFORM
    public int? ClassId { get; set; }
    public string? Gender { get; set; }
    public string? Search { get; set; }
    public bool ShowInactive { get; set; }

    public SelectList? Classes { get; set; }
    public string Title { get; set; } = "Stock Items";
    public string Subtitle { get; set; } = "";

    public long TotalUnits => Rows.Sum(r => Math.Max(0, r.Available));
    public decimal TotalValue => Rows.Sum(r => r.StockValue);
    public int LowCount => Rows.Count(r => r.Status == "LOW");
    public int OutCount => Rows.Count(r => r.Status == "OUT");
}

public class ProductFormViewModel
{
    public long ProductId { get; set; }

    [Required(ErrorMessage = "Select a stock category.")]
    [Display(Name = "Stock Category")]
    public int CategoryId { get; set; }

    [Required(ErrorMessage = "Item name is required.")]
    [StringLength(150)]
    [Display(Name = "Item Name")]
    public string ProductName { get; set; } = "";

    [Display(Name = "Class (books)")]
    public int? ClassId { get; set; }

    [Display(Name = "Subject (books)")]
    public int? SubjectId { get; set; }

    [Display(Name = "For (uniform)")]
    public string? Gender { get; set; }

    [StringLength(30)]
    [Display(Name = "Size (uniform)")]
    public string? Size { get; set; }

    [Range(0, 9999999999.99, ErrorMessage = "Price cannot be negative.")]
    [Display(Name = "Sale Price to Students (Rs.)")]
    public decimal SalePrice { get; set; }

    [Range(0, int.MaxValue, ErrorMessage = "Reorder level cannot be negative.")]
    [Display(Name = "Low-stock Alert Level")]
    public int ReorderLevel { get; set; } = 5;

    [Display(Name = "Active")]
    public bool IsActive { get; set; } = true;

    [Range(0, int.MaxValue)]
    [Display(Name = "Opening Stock (optional)")]
    public int OpeningStock { get; set; }

    [Range(0, 9999999999.99)]
    [Display(Name = "Opening Unit Cost (Rs.)")]
    public decimal? OpeningUnitCost { get; set; }

    public SelectList? Categories { get; set; }
    public SelectList? Classes { get; set; }
    public SelectList? Subjects { get; set; }
    public Dictionary<int, string> CategoryCodes { get; set; } = new();
}

public class StockReceiveViewModel
{
    /// <summary>Money left in the school's Total Budget.</summary>
    public decimal FundsRemaining { get; set; }
    [Required(ErrorMessage = "Select an item.")]
    [Display(Name = "Item")]
    public long ProductId { get; set; }

    [Range(1, 1000000, ErrorMessage = "Quantity must be at least 1.")]
    public int Quantity { get; set; } = 1;

    [Range(0, 9999999999.99, ErrorMessage = "Cost cannot be negative.")]
    [Display(Name = "Unit Cost (Rs.)")]
    public decimal UnitCost { get; set; }

    [DataType(DataType.Date)]
    [Display(Name = "Received On")]
    public DateTime ReceivedOn { get; set; } = DateTime.Today;

    [StringLength(200)]
    [Display(Name = "Supplier / Note")]
    public string? Note { get; set; }

    [Display(Name = "Also record the cost as an expense")]
    public bool RecordExpense { get; set; } = true;

    [Display(Name = "Charge to Budget")]
    public long? BudgetId { get; set; }

    public SelectList? Products { get; set; }
    public SelectList? Budgets { get; set; }
    public long? PreselectedProductId { get; set; }
}

public class StockAdjustViewModel
{
    [Required(ErrorMessage = "Select an item.")]
    [Display(Name = "Item")]
    public long ProductId { get; set; }

    [Required]
    [Display(Name = "Type")]
    public string TransactionType { get; set; } = "RETURNED";

    [Range(1, 1000000, ErrorMessage = "Quantity must be at least 1.")]
    public int Quantity { get; set; } = 1;

    [Display(Name = "Student (for returns / issues)")]
    public long? StudentId { get; set; }

    [StringLength(200)]
    [Display(Name = "Reason / Note")]
    public string? Note { get; set; }

    [DataType(DataType.Date)]
    [Display(Name = "Date")]
    public DateTime Date { get; set; } = DateTime.Today;

    public SelectList? Products { get; set; }
    public SelectList? Students { get; set; }
}

public class StockLedgerViewModel
{
    public List<InventoryTransaction> Transactions { get; set; } = new();
    public long? ProductId { get; set; }
    public string? TransactionType { get; set; }
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    public SelectList? Products { get; set; }
}

// ------------------------------------------------------------------ helpers
public static class BudgetText
{
    /// <summary>CO_CURRICULAR -> "Co Curricular"</summary>
    public static string Pretty(string? code) =>
        string.IsNullOrWhiteSpace(code) ? "" :
        string.Join(' ', code.Split('_', StringSplitOptions.RemoveEmptyEntries)
            .Select(w => w.Length > 1 ? char.ToUpper(w[0]) + w[1..].ToLower() : w.ToUpper()));

    public static string Rs(decimal amount) => "Rs. " + amount.ToString("N0");

    public static string GenderLabel(string? g) => g switch
    {
        "BOYS" => "Boys",
        "GIRLS" => "Girls",
        "UNISEX" => "Unisex",
        _ => "-"
    };

    public static string TxnLabel(string type) => type switch
    {
        "RECEIVED" => "Stock received",
        "SOLD" => "Sold to student",
        "ISSUED" => "Issued",
        "RETURNED" => "Returned by student",
        "DAMAGED" => "Damaged",
        "LOST" => "Lost",
        "ADJUSTMENT" => "Adjustment (+)",
        _ => type
    };

    public static bool IsStockIn(string type) => type is "RECEIVED" or "RETURNED" or "ADJUSTMENT";
}
