using BachpanSchool.Areas.BudgetModule.Models;
using BachpanSchool.Data;
using BachpanSchool.Models;
using BachpanSchool.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace BachpanSchool.Areas.BudgetModule.Controllers;

/// <summary>
/// Shared helpers for all Budget module controllers
/// (academic year selection, logged-in user id, stock levels).
/// </summary>
[Area("Budget")]
public abstract class BudgetControllerBase : Controller
{
    protected readonly SchoolDbContext _context;

    // Stock movement directions (same rules as the v_inventory_stock view)
    protected static readonly string[] StockInTypes = { "RECEIVED", "RETURNED", "ADJUSTMENT" };
    protected static readonly string[] StockOutTypes = { "SOLD", "ISSUED", "DAMAGED", "LOST" };

    // Inventory category -> budget category (used when stock purchases become expenses)
    protected static readonly Dictionary<string, string> StockToBudgetCategory = new(StringComparer.OrdinalIgnoreCase)
    {
        ["BOOK"] = "BOOKS",
        ["STATIONERY"] = "STATIONERY",
        ["UNIFORM"] = "UNIFORM"
    };

    protected const string NoUserMessage =
        "No user account exists in the users table, so the entry cannot be recorded. " +
        "Run Database/02_Upgrade_Existing_Database.sql to create the admin user.";

    protected BudgetControllerBase(SchoolDbContext context)
    {
        _context = context;
    }

    private SchoolFunds? _funds;
    /// <summary>Total Budget / Spent / Remaining of the school (spending is blocked when the money is not there).</summary>
    protected SchoolFunds Funds => _funds ??= new SchoolFunds(_context);

    /// <summary>Paid salaries that could not be added to expenses because the budget was insufficient (last sync).</summary>
    protected List<string> SalariesBlocked { get; } = new();

    /// <summary>Selected year, or the current year, or the latest year.</summary>
    protected async Task<AcademicYear?> ResolveYearAsync(int? academicYearId)
    {
        if (academicYearId.HasValue)
        {
            var year = await _context.AcademicYears.FindAsync(academicYearId.Value);
            if (year != null) return year;
        }

        return await _context.AcademicYears
            .OrderByDescending(y => y.IsCurrent)
            .ThenByDescending(y => y.StartDate)
            .FirstOrDefaultAsync();
    }

    /// <summary>Academic year that contains a date (falls back to current year).</summary>
    protected async Task<AcademicYear?> YearForDateAsync(DateOnly date)
    {
        return await _context.AcademicYears
                   .Where(y => y.StartDate <= date && y.EndDate >= date)
                   .OrderByDescending(y => y.IsCurrent)
                   .FirstOrDefaultAsync()
               ?? await ResolveYearAsync(null);
    }

    protected async Task<SelectList> YearSelectListAsync(int? selected)
    {
        var years = await _context.AcademicYears.OrderByDescending(y => y.StartDate).ToListAsync();
        return new SelectList(years, nameof(AcademicYear.AcademicYearId), nameof(AcademicYear.YearName), selected);
    }

    protected async Task<SelectList> CategorySelectListAsync(int? selected)
    {
        var cats = await _context.BudgetCategories.OrderBy(c => c.CategoryName).ToListAsync();
        return new SelectList(cats, nameof(BudgetCategory.BudgetCategoryId), nameof(BudgetCategory.CategoryName), selected);
    }

    protected async Task<SelectList> BudgetSelectListAsync(int? academicYearId, long? selected, int? categoryId = null)
    {
        var query = _context.Budgets.Include(b => b.BudgetCategory).AsQueryable();
        if (academicYearId.HasValue) query = query.Where(b => b.AcademicYearId == academicYearId.Value);
        if (categoryId.HasValue) query = query.Where(b => b.BudgetCategoryId == categoryId.Value);

        var items = await query
            .OrderBy(b => b.BudgetName)
            .Select(b => new
            {
                b.BudgetId,
                Text = b.BudgetName + (b.BudgetCategory != null ? " (" + b.BudgetCategory.CategoryName + ")" : "")
            })
            .ToListAsync();

        return new SelectList(items, "BudgetId", "Text", selected);
    }

    /// <summary>users.user_id of the logged-in admin (used for created_by / recorded_by).</summary>
    protected async Task<int?> CurrentUserIdAsync()
    {
        var name = User.Identity?.Name;
        if (!string.IsNullOrEmpty(name))
        {
            var lowered = name.ToLower();
            var id = await _context.Users
                .Where(u => u.Username.ToLower() == lowered)
                .Select(u => (int?)u.UserId)
                .FirstOrDefaultAsync();
            if (id.HasValue) return id;
        }

        // Fallback: first active admin account
        return await _context.Users
            .Where(u => u.IsActive)
            .OrderBy(u => u.Role.RoleName == "ADMIN" ? 0 : 1)
            .ThenBy(u => u.UserId)
            .Select(u => (int?)u.UserId)
            .FirstOrDefaultAsync();
    }

    /// <summary>Available stock per product (from the v_inventory_stock view).</summary>
    protected async Task<Dictionary<long, long>> StockLevelsAsync()
    {
        var rows = await _context.VInventoryStocks.Where(v => v.ProductId != null).ToListAsync();
        return rows.ToDictionary(v => v.ProductId!.Value, v => v.AvailableStock ?? 0);
    }

    /// <summary>Builds stock rows (available qty, last purchase cost, value) for the given products.</summary>
    protected async Task<List<StockRow>> BuildStockRowsAsync(IQueryable<Product> products)
    {
        var list = await products
            .Include(p => p.Category)
            .Include(p => p.Class)
            .Include(p => p.Subject)
            .ToListAsync();

        var ids = list.Select(p => p.ProductId).ToList();
        var stock = await StockLevelsAsync();

        var movements = await _context.InventoryTransactions
            .Where(t => ids.Contains(t.ProductId))
            .Select(t => new { t.ProductId, t.TransactionType, t.Quantity, t.UnitCost, t.TransactionDate, t.InventoryTransactionId })
            .ToListAsync();

        var lastCost = movements
            .Where(t => t.TransactionType == "RECEIVED" && t.UnitCost != null)
            .GroupBy(t => t.ProductId)
            .ToDictionary(g => g.Key,
                g => g.OrderByDescending(t => t.TransactionDate).ThenByDescending(t => t.InventoryTransactionId).First().UnitCost ?? 0m);

        return list.Select(p => new StockRow
        {
            Product = p,
            Available = stock.GetValueOrDefault(p.ProductId, 0),
            LastUnitCost = lastCost.GetValueOrDefault(p.ProductId, 0m),
            Received = movements.Where(t => t.ProductId == p.ProductId && t.TransactionType == "RECEIVED").Sum(t => (long)t.Quantity),
            Sold = movements.Where(t => t.ProductId == p.ProductId && t.TransactionType == "SOLD").Sum(t => (long)t.Quantity)
        }).ToList();
    }

    // ------------------------------------------------------------------ total school budget

    /// <summary>The total school budget entered for a year (null = not set yet).</summary>
    protected async Task<AnnualBudget?> AnnualBudgetAsync(int academicYearId) =>
        await _context.AnnualBudgets.FirstOrDefaultAsync(a => a.AcademicYearId == academicYearId);

    /// <summary>Sum of category budgets allocated in a year (optionally excluding one budget).</summary>
    protected async Task<decimal> AllocatedAsync(int academicYearId, long? exceptBudgetId = null) =>
        await _context.Budgets
            .Where(b => b.AcademicYearId == academicYearId && (exceptBudgetId == null || b.BudgetId != exceptBudgetId))
            .SumAsync(b => (decimal?)b.AllocatedAmount) ?? 0m;

    // ------------------------------------------------------------------ teacher salaries -> expenses

    /// <summary>
    /// Keeps Salary expenses in step with Teacher > Payroll: every payroll marked PAID
    /// becomes one expense (tag [PAYROLL#id]); if a payroll is changed back to unpaid
    /// or deleted its expense is removed; if its net salary changes the amount follows.
    /// Returns the number of expenses added, updated or removed.
    /// </summary>
    protected async Task<int> SyncPayrollExpensesAsync()
    {
        var paid = await _context.TeacherPayrolls
            .Include(p => p.Teacher)
            .Where(p => p.Status == "PAID")
            .ToListAsync();
        var linked = (await _context.Expenses.Where(e => e.Description.Contains("[PAYROLL#")).ToListAsync())
            .Select(e => (Expense: e, Match: System.Text.RegularExpressions.Regex.Match(e.Description, @"\[PAYROLL#(\d+)\]")))
            .Where(x => x.Match.Success)
            .GroupBy(x => long.Parse(x.Match.Groups[1].Value))
            .ToDictionary(g => g.Key, g => g.Select(x => x.Expense).ToList());

        var changes = 0;
        var paidIds = paid.Select(p => p.PayrollId).ToHashSet();

        // removed / no longer paid
        foreach (var (payrollId, expenses) in linked)
        {
            if (!paidIds.Contains(payrollId))
            {
                _context.Expenses.RemoveRange(expenses);
                changes += expenses.Count;
            }
        }

        var toCreate = paid.Where(p => !linked.ContainsKey(p.PayrollId)).ToList();
        int? userId = toCreate.Count > 0 ? await CurrentUserIdAsync() : null;
        var salaryCatId = await _context.BudgetCategories
            .Where(c => c.CategoryName == "SALARY").Select(c => (int?)c.BudgetCategoryId).FirstOrDefaultAsync();
        // remaining money per academic year, reduced as salaries are added
        var remaining = new Dictionary<int, decimal>();
        async Task<decimal> RemainingAsync(int yearId)
        {
            if (!remaining.TryGetValue(yearId, out var r))
            {
                // removals above are not saved yet, so give their amounts back
                var removedNow = _context.ChangeTracker.Entries<Expense>()
                    .Where(x => x.State == EntityState.Deleted && x.Entity.AcademicYearId == yearId).Sum(x => x.Entity.Amount);
                r = (await Funds.GetAsync(yearId)).Remaining + removedNow;
                remaining[yearId] = r;
            }
            return r;
        }

        foreach (var p in paid)
        {
            if (linked.TryGetValue(p.PayrollId, out var existing))
            {
                // amount follows the payroll
                var first = existing[0];
                if (first.Amount != p.NetSalary && p.NetSalary > 0)
                {
                    var extra = p.NetSalary - first.Amount;
                    if (extra > 0 && extra > await RemainingAsync(first.AcademicYearId))
                    {
                        SalariesBlocked.Add($"{p.Teacher.TeacherName} ({p.SalaryMonth:MMM yyyy})");
                        continue;
                    }
                    if (extra > 0) remaining[first.AcademicYearId] -= extra;
                    first.Amount = p.NetSalary;
                    changes++;
                }
                continue;
            }
            if (userId == null || p.NetSalary <= 0) continue;

            var date = p.PaidDate ?? new DateOnly(p.SalaryMonth.Year, p.SalaryMonth.Month, 1).AddMonths(1).AddDays(-1);
            // never spend more than the school has
            if (p.NetSalary > await RemainingAsync(p.AcademicYearId))
            {
                SalariesBlocked.Add($"{p.Teacher.TeacherName} ({p.SalaryMonth:MMM yyyy})");
                continue;
            }
            remaining[p.AcademicYearId] -= p.NetSalary;
            _context.Expenses.Add(new Expense
            {
                AcademicYearId = p.AcademicYearId,
                BudgetCategoryId = salaryCatId,
                BudgetId = null,
                ExpenseDate = date,
                Amount = p.NetSalary,
                Description = $"Salary - {p.Teacher.TeacherName} - {p.SalaryMonth.ToString("MMM yyyy", System.Globalization.CultureInfo.InvariantCulture)} [PAYROLL#{p.PayrollId}]",
                RecordedBy = userId.Value
            });
            changes++;
        }

        if (changes > 0) await _context.SaveChangesAsync();
        return changes;
    }

    // ------------------------------------------------------------------ student fees -> budget

    /// <summary>
    /// Student fee position for a year: expected income from fee structures x enrolled
    /// students, amount collected (fee payments in the year) and amount still outstanding.
    /// </summary>
    protected async Task<(decimal Expected, decimal Collected, decimal Outstanding, int Students)> FeeFundingAsync(AcademicYear year)
    {
        var months = Math.Max(1, (year.EndDate.Year - year.StartDate.Year) * 12 + year.EndDate.Month - year.StartDate.Month + 1);

        var enrollments = await _context.StudentEnrollments
            .Where(e => e.AcademicYearId == year.AcademicYearId && e.Status.ToUpper() == "ACTIVE")
            .Select(e => e.ClassId)
            .ToListAsync();
        var fees = await _context.FeeStructures
            .Where(f => f.AcademicYearId == year.AcademicYearId)
            .ToListAsync();
        var feeByClass = fees.GroupBy(f => f.ClassId).ToDictionary(g => g.Key, g => g.OrderByDescending(f => f.EffectiveFrom).First());
        var expected = enrollments.Sum(classId =>
            feeByClass.TryGetValue(classId, out var f) ? f.MonthlyFee * months + f.AnnualFund : 0m);

        var collected = await _context.FeePayments
            .Where(p => p.PaymentDate >= year.StartDate && p.PaymentDate <= year.EndDate)
            .SumAsync(p => (decimal?)p.Amount) ?? 0m;

        var charges = await _context.StudentCharges
            .Where(c => c.AcademicYearId == year.AcademicYearId)
            .Select(c => new
            {
                c.Amount,
                Discount = c.FeeDiscounts.Sum(d => (decimal?)d.DiscountAmount) ?? 0m,
                Paid = c.PaymentAllocations.Sum(a => (decimal?)a.AllocatedAmount) ?? 0m
            })
            .ToListAsync();
        var outstanding = charges.Sum(c => Math.Max(0m, c.Amount - c.Discount - c.Paid));

        return (expected, collected, outstanding, enrollments.Count);
    }

    /// <summary>Product dropdown text with category, class, size and current stock.</summary>
    protected async Task<SelectList> ProductSelectListAsync(long? selected, bool activeOnly = true)
    {
        var stock = await StockLevelsAsync();
        var query = _context.Products.Include(p => p.Category).Include(p => p.Class).AsQueryable();
        if (activeOnly) query = query.Where(p => p.IsActive);

        var items = (await query.OrderBy(p => p.Category.CategoryName).ThenBy(p => p.ProductName).ToListAsync())
            .Select(p => new
            {
                p.ProductId,
                Text = $"{p.Category.CategoryName} · {DescribeProduct(p)} — in stock: {stock.GetValueOrDefault(p.ProductId, 0)}"
            });

        return new SelectList(items, "ProductId", "Text", selected);
    }

    protected static string DescribeProduct(Product p)
    {
        var parts = new List<string> { p.ProductName };
        if (p.Class != null) parts.Add(p.Class.ClassName);
        if (!string.IsNullOrWhiteSpace(p.Gender)) parts.Add(p.Gender == "BOYS" ? "Boys" : p.Gender == "GIRLS" ? "Girls" : "Unisex");
        if (!string.IsNullOrWhiteSpace(p.Size)) parts.Add("Size " + p.Size);
        return string.Join(" · ", parts);
    }
}
