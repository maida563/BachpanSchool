using System.Globalization;
using System.Text.RegularExpressions;
using BachpanSchool.Areas.BudgetModule.Models;
using BachpanSchool.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BachpanSchool.Areas.BudgetModule.Controllers;

[Area("Budget")]
public class HomeController : BudgetControllerBase
{
    public HomeController(SchoolDbContext context) : base(context) { }

    // GET: Budget  (the "Total" overview for one academic year)
    public async Task<IActionResult> Index(int? academicYearId)
    {
        var year = await ResolveYearAsync(academicYearId);
        var vm = new BudgetDashboardViewModel
        {
            Year = year,
            Years = await YearSelectListAsync(year?.AcademicYearId)
        };

        if (year == null)
        {
            return View(vm);
        }

        var yearId = year.AcademicYearId;

        // Teacher salaries: paid payroll is kept in step with Salary expenses
        vm.SalariesSynced = await SyncPayrollExpensesAsync();

        // Total Budget = money already there + fees + store sales + other funds
        var annual = await AnnualBudgetAsync(yearId);
        var funds = await Funds.GetAsync(yearId);
        vm.TotalBudget = funds.TotalBudget;
        vm.TotalBudgetNotes = annual?.Notes;
        vm.OpeningBalance = funds.OpeningBalance;
        vm.OpeningBalanceSet = annual != null;
        vm.OtherFunds = funds.OtherFunds;
        if (SalariesBlocked.Any())
            TempData["ErrorMessage"] = $"{BachpanSchool.Services.SchoolFunds.InsufficientMessage}: not enough money in the school budget for the salary of {string.Join(", ", SalariesBlocked)}.";

        // Student fees connected to the budget
        var funding = await FeeFundingAsync(year);
        vm.ExpectedFeeIncome = funding.Expected;
        vm.FeeOutstanding = funding.Outstanding;
        vm.EnrolledStudents = funding.Students;

        // ---- Budgets vs expenses per category
        var budgets = await _context.Budgets
            .Where(b => b.AcademicYearId == yearId)
            .Select(b => new { b.BudgetCategoryId, b.AllocatedAmount })
            .ToListAsync();

        var expenses = await _context.Expenses
            .Where(e => e.AcademicYearId == yearId)
            .Select(e => new { e.BudgetCategoryId, e.BudgetId, e.Amount, e.ExpenseDate })
            .ToListAsync();

        var categories = await _context.BudgetCategories.OrderBy(c => c.CategoryName).ToListAsync();

        vm.TotalAllocated = budgets.Sum(b => b.AllocatedAmount);
        vm.TotalSpent = expenses.Sum(e => e.Amount);
        var salaryCatId = categories.FirstOrDefault(c => c.CategoryName == "SALARY")?.BudgetCategoryId;
        vm.SalarySpent = expenses.Where(e => e.BudgetCategoryId == salaryCatId && salaryCatId != null).Sum(e => e.Amount);
        vm.UnbudgetedSpent = expenses.Where(e => e.BudgetId == null).Sum(e => e.Amount);

        vm.Categories = categories
            .Select(c => new CategoryUsageRow
            {
                BudgetCategoryId = c.BudgetCategoryId,
                CategoryName = c.CategoryName,
                Allocated = budgets.Where(b => b.BudgetCategoryId == c.BudgetCategoryId).Sum(b => b.AllocatedAmount),
                Spent = expenses.Where(e => e.BudgetCategoryId == c.BudgetCategoryId).Sum(e => e.Amount)
            })
            .ToList();

        var uncategorised = new CategoryUsageRow
        {
            CategoryName = "Uncategorised",
            Allocated = budgets.Where(b => b.BudgetCategoryId == null).Sum(b => b.AllocatedAmount),
            Spent = expenses.Where(e => e.BudgetCategoryId == null).Sum(e => e.Amount)
        };
        if (uncategorised.Spent > 0) vm.Categories.Add(uncategorised);

        // ---- Monthly spending across the academic year
        var cursor = new DateOnly(year.StartDate.Year, year.StartDate.Month, 1);
        var end = new DateOnly(year.EndDate.Year, year.EndDate.Month, 1);
        while (cursor <= end && vm.MonthlySpend.Count < 24)
        {
            var m = cursor;
            vm.MonthlySpend.Add(new MonthAmount
            {
                Label = m.ToString("MMM", CultureInfo.InvariantCulture),
                FullLabel = m.ToString("MMMM yyyy", CultureInfo.InvariantCulture),
                Amount = expenses.Where(e => e.ExpenseDate.Year == m.Year && e.ExpenseDate.Month == m.Month).Sum(e => e.Amount)
            });
            cursor = cursor.AddMonths(1);
        }

        // ---- Income: fee collections + store sales paid on the spot
        vm.FeeIncome = await _context.FeePayments
            .Where(p => p.PaymentDate >= year.StartDate && p.PaymentDate <= year.EndDate)
            .SumAsync(p => (decimal?)p.Amount) ?? 0m;

        var startDt = year.StartDate.ToDateTime(TimeOnly.MinValue);
        var endDt = year.EndDate.ToDateTime(TimeOnly.MaxValue);
        var purchases = await _context.StudentPurchases
            .Where(p => p.PurchaseDate >= startDt && p.PurchaseDate <= endDt)
            .Select(p => new { p.PurchaseId, p.TotalAmount })
            .ToListAsync();

        // Purchases that were added to the student's fee account are collected
        // later through fee payments, so they are not counted twice.
        var chargedPurchaseIds = (await _context.StudentCharges
                .Where(c => c.Description != null && c.Description.StartsWith("Purchase #"))
                .Select(c => c.Description!)
                .ToListAsync())
            .Select(d => Regex.Match(d, @"^Purchase #(\d+)"))
            .Where(m => m.Success)
            .Select(m => long.Parse(m.Groups[1].Value))
            .ToHashSet();

        vm.StoreIncome = purchases.Where(p => !chargedPurchaseIds.Contains(p.PurchaseId)).Sum(p => p.TotalAmount);

        // ---- Salary payments counted (all synced from Teacher > Payroll)
        vm.SalaryPayments = await _context.TeacherPayrolls.CountAsync(p => p.AcademicYearId == yearId && p.Status == "PAID");

        // ---- Stock
        var stockRows = await BuildStockRowsAsync(_context.Products.Where(p => p.IsActive));
        vm.StockValue = stockRows.Sum(r => r.StockValue);
        vm.LowStock = stockRows
            .Where(r => r.Status != "OK")
            .OrderBy(r => r.Available)
            .ThenBy(r => r.Product.ProductName)
            .Take(8)
            .ToList();

        vm.RecentExpenses = await _context.Expenses
            .Include(e => e.BudgetCategory)
            .Include(e => e.Budget)
            .Where(e => e.AcademicYearId == yearId)
            .OrderByDescending(e => e.ExpenseDate)
            .ThenByDescending(e => e.ExpenseId)
            .Take(6)
            .ToListAsync();

        return View(vm);
    }

    // GET: Budget/Home/SetTotal?academicYearId=1   (step 1: total school budget)
    public async Task<IActionResult> SetTotal(int? academicYearId)
    {
        var year = await ResolveYearAsync(academicYearId);
        if (year == null)
        {
            TempData["ErrorMessage"] = "Create an academic year first (Students > Academic Years).";
            return RedirectToAction(nameof(Index));
        }
        var annual = await AnnualBudgetAsync(year.AcademicYearId);
        var vm = new SetTotalBudgetViewModel
        {
            AcademicYearId = year.AcademicYearId,
            TotalAmount = annual?.TotalAmount ?? 0m,
            Notes = annual?.Notes,
            IsUpdate = annual != null
        };
        vm.FundDate = DateOnly.FromDateTime(DateTime.Today);
        await FillSetTotalAsync(vm, year);
        return View(vm);
    }

    // POST: Budget/Home/SetTotal
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetTotal(SetTotalBudgetViewModel vm)
    {
        var year = await _context.AcademicYears.FindAsync(vm.AcademicYearId);
        if (year == null) ModelState.AddModelError(nameof(vm.AcademicYearId), "Select a valid academic year.");

        if (year != null)
        {
            // the budget can never fall below what has already been spent
            var pos = await Funds.GetAsync(year.AcademicYearId);
            var newTotal = pos.TotalBudget - pos.OpeningBalance + vm.TotalAmount;
            if (newTotal < pos.Spent)
                ModelState.AddModelError(nameof(vm.TotalAmount),
                    $"{BachpanSchool.Services.SchoolFunds.InsufficientMessage}: Rs. {pos.Spent:N0} has already been spent, so the Total Budget cannot go below it " +
                    $"(this amount must be at least Rs. {Math.Max(0m, pos.Spent - (pos.TotalBudget - pos.OpeningBalance)):N0}).");
        }

        var userId = await CurrentUserIdAsync();
        if (userId == null) ModelState.AddModelError(string.Empty, NoUserMessage);

        if (!ModelState.IsValid)
        {
            if (year != null) await FillSetTotalAsync(vm, year);
            return View(vm);
        }

        var annual = await AnnualBudgetAsync(vm.AcademicYearId);
        if (annual == null)
        {
            _context.AnnualBudgets.Add(new BachpanSchool.Models.AnnualBudget
            {
                AcademicYearId = vm.AcademicYearId,
                TotalAmount = vm.TotalAmount,
                Notes = string.IsNullOrWhiteSpace(vm.Notes) ? null : vm.Notes.Trim(),
                SetBy = userId!.Value,
                SetAt = DateTime.Now
            });
        }
        else
        {
            annual.TotalAmount = vm.TotalAmount;
            annual.Notes = string.IsNullOrWhiteSpace(vm.Notes) ? null : vm.Notes.Trim();
            annual.SetBy = userId!.Value;
            annual.SetAt = DateTime.Now;
        }
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"Money the school already has for {year!.YearName} set to Rs. {vm.TotalAmount:N0}. Fees and other funds received are added to it.";
        return RedirectToAction(nameof(SetTotal), new { academicYearId = vm.AcademicYearId });
    }

    // POST: Budget/Home/AddFund   (other money received: donation, grant, ...)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddFund(SetTotalBudgetViewModel vm)
    {
        var year = await _context.AcademicYears.FindAsync(vm.AcademicYearId);
        var source = (vm.FundSource ?? string.Empty).Trim();
        var errors = new List<string>();
        if (year == null) errors.Add("Select a valid academic year.");
        if (source.Length == 0 || source.Length > 100) errors.Add("Enter who the money was received from (up to 100 characters).");
        if (vm.FundAmount is null or <= 0) errors.Add("The amount must be more than 0.");
        var userId = await CurrentUserIdAsync();
        if (userId == null) errors.Add(NoUserMessage);
        if (errors.Any())
        {
            TempData["ErrorMessage"] = string.Join(" ", errors);
            return RedirectToAction(nameof(SetTotal), new { academicYearId = vm.AcademicYearId });
        }

        _context.BudgetFunds.Add(new BachpanSchool.Models.BudgetFund
        {
            AcademicYearId = vm.AcademicYearId,
            FundDate = vm.FundDate ?? DateOnly.FromDateTime(DateTime.Today),
            Source = source,
            Amount = vm.FundAmount!.Value,
            Description = string.IsNullOrWhiteSpace(vm.FundDescription) ? null : vm.FundDescription.Trim()[..Math.Min(300, vm.FundDescription.Trim().Length)],
            RecordedBy = userId!.Value,
            CreatedAt = DateTime.Now
        });
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = $"Rs. {vm.FundAmount:N0} received from {source} added to the Total Budget.";
        return RedirectToAction(nameof(SetTotal), new { academicYearId = vm.AcademicYearId });
    }

    // POST: Budget/Home/DeleteFund/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteFund(long id)
    {
        var fund = await _context.BudgetFunds.FindAsync(id);
        if (fund == null) return NotFound();
        var pos = await Funds.GetAsync(fund.AcademicYearId);
        if (pos.TotalBudget - fund.Amount < pos.Spent)
        {
            TempData["ErrorMessage"] = $"{BachpanSchool.Services.SchoolFunds.InsufficientMessage}: this fund cannot be removed because Rs. {pos.Spent:N0} has already been spent and the Total Budget would drop below it.";
        }
        else
        {
            _context.BudgetFunds.Remove(fund);
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = $"Fund of Rs. {fund.Amount:N0} from {fund.Source} removed.";
        }
        return RedirectToAction(nameof(SetTotal), new { academicYearId = fund.AcademicYearId });
    }

    private async Task FillSetTotalAsync(SetTotalBudgetViewModel vm, BachpanSchool.Models.AcademicYear year)
    {
        var pos = await Funds.GetAsync(year.AcademicYearId);
        vm.FeeIncome = pos.FeeIncome;
        vm.StoreIncome = pos.StoreIncome;
        vm.OtherFunds = pos.OtherFunds;
        vm.Funds = await _context.BudgetFunds.Where(f => f.AcademicYearId == year.AcademicYearId)
            .OrderByDescending(f => f.FundDate).ThenByDescending(f => f.FundId).ToListAsync();
        vm.YearName = year.YearName;
        vm.Years = await YearSelectListAsync(year.AcademicYearId);
        vm.AlreadyAllocated = await AllocatedAsync(year.AcademicYearId);
        vm.AlreadySpent = await _context.Expenses.Where(e => e.AcademicYearId == year.AcademicYearId).SumAsync(e => (decimal?)e.Amount) ?? 0m;
        var funding = await FeeFundingAsync(year);
        vm.ExpectedFeeIncome = funding.Expected;
        vm.FeeCollected = funding.Collected;
        vm.EnrolledStudents = funding.Students;
        var months = Math.Max(1, (year.EndDate.Year - year.StartDate.Year) * 12 + year.EndDate.Month - year.StartDate.Month + 1);
        var salaries = await _context.Teachers.Where(t => t.CurrentStatus == "ACTIVE").Select(t => t.MonthlySalary).ToListAsync();
        vm.ActiveTeachers = salaries.Count;
        vm.YearlySalaryBill = salaries.Sum() * months;
    }
}
