using System.Globalization;
using System.Text.RegularExpressions;
using BachpanSchool.Areas.BudgetModule.Models;
using BachpanSchool.Data;
using BachpanSchool.Services;
using BachpanSchool.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BachpanSchool.Areas.BudgetModule.Controllers;

[Area("Budget")]
public class ExpensesController : BudgetControllerBase
{
    private const string CoCurricular = "CO_CURRICULAR";
    private const string Salary = "SALARY";

    public ExpensesController(SchoolDbContext context) : base(context) { }

    // GET: Budget/Expenses
    public async Task<IActionResult> Index(int? academicYearId, int? budgetCategoryId, long? budgetId, string? month, string? search)
    {
        await SyncPayrollExpensesAsync();
        var vm = await BuildListAsync(academicYearId, budgetCategoryId, budgetId, month, search, activitiesMode: false);
        return View(vm);
    }

    // GET: Budget/Expenses/Activities  (co-curricular activities = expenses in CO_CURRICULAR)
    public async Task<IActionResult> Activities(int? academicYearId, string? month, string? search)
    {
        var catId = await CategoryIdAsync(CoCurricular);
        var vm = await BuildListAsync(academicYearId, catId, null, month, search, activitiesMode: true);
        return View("Index", vm);
    }

    // GET: Budget/Expenses/Create
    public async Task<IActionResult> Create(int? academicYearId, int? budgetCategoryId, long? budgetId, bool activities = false)
    {
        var year = await ResolveYearAsync(academicYearId);
        var vm = new ExpenseFormViewModel
        {
            AcademicYearId = year?.AcademicYearId ?? 0,
            BudgetCategoryId = budgetCategoryId,
            BudgetId = budgetId,
            ActivitiesMode = activities
        };

        if (budgetId.HasValue)
        {
            var b = await _context.Budgets.FindAsync(budgetId.Value);
            if (b != null)
            {
                vm.AcademicYearId = b.AcademicYearId;
                vm.BudgetCategoryId ??= b.BudgetCategoryId;
            }
        }
        if (activities) vm.BudgetCategoryId ??= await CategoryIdAsync(CoCurricular);

        await FillFormAsync(vm);
        return View(vm);
    }

    // POST: Budget/Expenses/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ExpenseFormViewModel vm)
    {
        vm.Description = (vm.Description ?? string.Empty).Trim();
        vm.BudgetId = null;   // allocated budgets are no longer used
        await ValidateAsync(vm);

        var userId = await CurrentUserIdAsync();
        if (userId == null) ModelState.AddModelError(string.Empty, NoUserMessage);

        if (!ModelState.IsValid)
        {
            await FillFormAsync(vm);
            return View(vm);
        }

        var expense = new Expense
        {
            AcademicYearId = vm.AcademicYearId,
            BudgetCategoryId = vm.BudgetCategoryId,
            BudgetId = vm.BudgetId,
            ExpenseDate = vm.ExpenseDate,
            Description = vm.Description,
            Amount = vm.Amount,
            RecordedBy = userId!.Value
        };
        _context.Expenses.Add(expense);
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"Expense of Rs. {expense.Amount:N0} recorded.";
        return vm.ActivitiesMode
            ? RedirectToAction(nameof(Activities), new { academicYearId = expense.AcademicYearId })
            : RedirectToAction(nameof(Index), new { academicYearId = expense.AcademicYearId });
    }

    // GET: Budget/Expenses/Edit/5
    public async Task<IActionResult> Edit(long? id)
    {
        if (id == null) return NotFound();
        var e = await _context.Expenses.FindAsync(id);
        if (e == null) return NotFound();

        var vm = new ExpenseFormViewModel
        {
            ExpenseId = e.ExpenseId,
            AcademicYearId = e.AcademicYearId,
            BudgetCategoryId = e.BudgetCategoryId,
            BudgetId = e.BudgetId,
            ExpenseDate = e.ExpenseDate,
            Description = e.Description,
            Amount = e.Amount
        };
        await FillFormAsync(vm);
        return View(vm);
    }

    // POST: Budget/Expenses/Edit/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(long id, ExpenseFormViewModel vm)
    {
        if (id != vm.ExpenseId) return NotFound();
        var e = await _context.Expenses.FindAsync(id);
        if (e == null) return NotFound();

        vm.Description = (vm.Description ?? string.Empty).Trim();
        vm.BudgetId = e.BudgetId;   // allocated budgets are no longer used (old links are kept as they were)
        await ValidateAsync(vm, e.AcademicYearId == vm.AcademicYearId ? e.Amount : 0m);

        if (!ModelState.IsValid)
        {
            await FillFormAsync(vm);
            return View(vm);
        }

        e.AcademicYearId = vm.AcademicYearId;
        e.BudgetCategoryId = vm.BudgetCategoryId;
        e.ExpenseDate = vm.ExpenseDate;
        e.Description = vm.Description;
        e.Amount = vm.Amount;
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = "Expense updated.";
        return RedirectToAction(nameof(Index), new { academicYearId = e.AcademicYearId });
    }

    // GET: Budget/Expenses/Delete/5
    public async Task<IActionResult> Delete(long? id)
    {
        if (id == null) return NotFound();
        var e = await _context.Expenses
            .Include(x => x.AcademicYear)
            .Include(x => x.BudgetCategory)
            .Include(x => x.Budget)
            .Include(x => x.RecordedByNavigation)
            .FirstOrDefaultAsync(x => x.ExpenseId == id);
        return e == null ? NotFound() : View(e);
    }

    // POST: Budget/Expenses/Delete/5
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(long id)
    {
        var e = await _context.Expenses.FindAsync(id);
        if (e != null)
        {
            _context.Expenses.Remove(e);
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = $"Expense '{e.Description}' (Rs. {e.Amount:N0}) deleted.";
            return RedirectToAction(nameof(Index), new { academicYearId = e.AcademicYearId });
        }
        return RedirectToAction(nameof(Index));
    }

    // GET: Budget/Expenses/GetBudgets?academicYearId=1&budgetCategoryId=2  (used by the expense form)
    [HttpGet]
    public async Task<IActionResult> GetBudgets(int academicYearId, int? budgetCategoryId)
    {
        var query = _context.Budgets.Include(b => b.BudgetCategory).Where(b => b.AcademicYearId == academicYearId);
        if (budgetCategoryId.HasValue) query = query.Where(b => b.BudgetCategoryId == budgetCategoryId);

        var budgets = await query.OrderBy(b => b.BudgetName).ToListAsync();
        var ids = budgets.Select(b => b.BudgetId).ToList();
        var used = await _context.Expenses
            .Where(e => e.BudgetId != null && ids.Contains(e.BudgetId.Value))
            .GroupBy(e => e.BudgetId!.Value)
            .Select(g => new { g.Key, Used = g.Sum(e => e.Amount) })
            .ToDictionaryAsync(x => x.Key, x => x.Used);

        return Json(budgets.Select(b => new
        {
            value = b.BudgetId,
            text = b.BudgetName + (b.BudgetCategory != null ? $" ({b.BudgetCategory.CategoryName})" : ""),
            categoryId = b.BudgetCategoryId,
            remaining = b.AllocatedAmount - used.GetValueOrDefault(b.BudgetId, 0m)
        }));
    }

    // GET: Budget/Expenses/ImportPayroll  -> salaries marked PAID in the Teacher module
    public async Task<IActionResult> ImportPayroll(int? academicYearId)
    {
        // Salaries are now synced automatically from Teacher > Payroll
        var changes = await SyncPayrollExpensesAsync();
        TempData["SuccessMessage"] = changes > 0
            ? $"{changes} salary change(s) synced from Teacher > Payroll. Paid salaries are added to expenses automatically."
            : "Teacher salaries are up to date. Paid salaries in Teacher > Payroll are added to expenses automatically.";
        if (SalariesBlocked.Any())
            TempData["ErrorMessage"] = $"{SchoolFunds.InsufficientMessage}: not enough money in the school budget for the salary of {string.Join(", ", SalariesBlocked)}. Add funds first.";
        return RedirectToAction(nameof(Index), new { academicYearId, budgetCategoryId = await CategoryIdAsync(Salary) });
    }

    // (kept for reference: the original manual posting page)
    private async Task<IActionResult> ImportPayrollManual(int? academicYearId)
    {
        var year = await ResolveYearAsync(academicYearId);
        var vm = new PayrollImportViewModel
        {
            AcademicYearId = year?.AcademicYearId,
            Years = await YearSelectListAsync(year?.AcademicYearId)
        };
        if (year == null) return View(vm);

        var salaryCatId = await CategoryIdAsync(Salary);
        var salaryBudgets = await _context.Budgets
            .Where(b => b.AcademicYearId == year.AcademicYearId && b.BudgetCategoryId == salaryCatId)
            .ToListAsync();
        vm.BudgetId = salaryBudgets.Count == 1 ? salaryBudgets[0].BudgetId : null;
        vm.Budgets = await BudgetSelectListAsync(year.AcademicYearId, vm.BudgetId);
        vm.Rows = await UnpostedPayrollAsync(year.AcademicYearId);
        return View(vm);
    }

    // POST: Budget/Expenses/ImportPayroll
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ImportPayroll(int academicYearId, long? budgetId, long[] selectedPayrollIds)
    {
        var userId = await CurrentUserIdAsync();
        if (userId == null)
        {
            TempData["ErrorMessage"] = NoUserMessage;
            return RedirectToAction(nameof(ImportPayroll), new { academicYearId });
        }
        if (selectedPayrollIds == null || selectedPayrollIds.Length == 0)
        {
            TempData["ErrorMessage"] = "Select at least one salary to post.";
            return RedirectToAction(nameof(ImportPayroll), new { academicYearId });
        }

        var pending = (await UnpostedPayrollAsync(academicYearId))
            .Where(r => selectedPayrollIds.Contains(r.PayrollId))
            .ToList();
        var salaryCatId = await CategoryIdAsync(Salary);
        var fundsError = await Funds.CheckSpendAsync(academicYearId, pending.Sum(p => p.NetSalary));
        if (fundsError != null)
        {
            TempData["ErrorMessage"] = fundsError;
            return RedirectToAction(nameof(ImportPayroll), new { academicYearId });
        }

        foreach (var r in pending)
        {
            var date = r.PaidDate ?? new DateOnly(r.SalaryMonth.Year, r.SalaryMonth.Month, 1).AddMonths(1).AddDays(-1);
            _context.Expenses.Add(new Expense
            {
                AcademicYearId = academicYearId,
                BudgetCategoryId = salaryCatId,
                BudgetId = null,
                ExpenseDate = date,
                Amount = r.NetSalary,
                Description = $"Salary - {r.TeacherName} - {r.SalaryMonth.ToString("MMM yyyy", CultureInfo.InvariantCulture)} [PAYROLL#{r.PayrollId}]",
                RecordedBy = userId.Value
            });
        }
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"{pending.Count} salary payment(s) posted to expenses (Rs. {pending.Sum(p => p.NetSalary):N0}).";
        return RedirectToAction(nameof(Index), new { academicYearId, budgetCategoryId = salaryCatId });
    }

    // ------------------------------------------------------------------ helpers
    private async Task<ExpenseListViewModel> BuildListAsync(int? academicYearId, int? budgetCategoryId, long? budgetId,
        string? month, string? search, bool activitiesMode)
    {
        var year = await ResolveYearAsync(academicYearId);
        var vm = new ExpenseListViewModel
        {
            AcademicYearId = year?.AcademicYearId,
            BudgetCategoryId = budgetCategoryId,
            BudgetId = budgetId,
            Month = month,
            Search = search,
            ActivitiesMode = activitiesMode,
            Years = await YearSelectListAsync(year?.AcademicYearId),
            Categories = await CategorySelectListAsync(budgetCategoryId),
            Budgets = await BudgetSelectListAsync(year?.AcademicYearId, budgetId)
        };
        if (year == null) return vm;

        var query = _context.Expenses
            .Include(e => e.BudgetCategory)
            .Include(e => e.Budget)
            .Include(e => e.RecordedByNavigation)
            .Where(e => e.AcademicYearId == year.AcademicYearId);

        if (budgetCategoryId.HasValue) query = query.Where(e => e.BudgetCategoryId == budgetCategoryId);
        if (budgetId.HasValue) query = query.Where(e => e.BudgetId == budgetId);
        if (!string.IsNullOrWhiteSpace(month) &&
            DateOnly.TryParseExact(month + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var m))
        {
            var next = m.AddMonths(1);
            query = query.Where(e => e.ExpenseDate >= m && e.ExpenseDate < next);
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            query = query.Where(e => e.Description.ToLower().Contains(s));
        }

        vm.Expenses = await query.OrderByDescending(e => e.ExpenseDate).ThenByDescending(e => e.ExpenseId).ToListAsync();
        return vm;
    }

    private async Task ValidateAsync(ExpenseFormViewModel vm, decimal oldAmount = 0m)
    {
        if (!await _context.AcademicYears.AnyAsync(y => y.AcademicYearId == vm.AcademicYearId))
            ModelState.AddModelError(nameof(vm.AcademicYearId), "Select a valid academic year.");
        else if (vm.Amount > 0)
        {
            // spent can never be more than the Total Budget
            var fundsError = await Funds.CheckSpendAsync(vm.AcademicYearId, vm.Amount, oldAmount);
            if (fundsError != null) ModelState.AddModelError(nameof(vm.Amount), fundsError);
        }

        if (vm.BudgetCategoryId.HasValue && !await _context.BudgetCategories.AnyAsync(c => c.BudgetCategoryId == vm.BudgetCategoryId))
            ModelState.AddModelError(nameof(vm.BudgetCategoryId), "Select a valid category.");

        if (vm.BudgetId.HasValue)
        {
            var b = await _context.Budgets.FindAsync(vm.BudgetId.Value);
            if (b == null)
                ModelState.AddModelError(nameof(vm.BudgetId), "Select a valid budget.");
            else if (b.AcademicYearId != vm.AcademicYearId)
                ModelState.AddModelError(nameof(vm.BudgetId), "This budget belongs to a different academic year.");
            else if (vm.BudgetCategoryId == null)
                vm.BudgetCategoryId = b.BudgetCategoryId;   // inherit the budget's category
        }
    }

    private async Task FillFormAsync(ExpenseFormViewModel vm)
    {
        vm.Years = await YearSelectListAsync(vm.AcademicYearId);
        vm.Categories = await CategorySelectListAsync(vm.BudgetCategoryId);
        vm.Budgets = await BudgetSelectListAsync(vm.AcademicYearId, vm.BudgetId);
        vm.FundsRemaining = vm.AcademicYearId > 0 ? (await Funds.GetAsync(vm.AcademicYearId)).Remaining : 0m;
    }

    private async Task SetBudgetWarningAsync(long? budgetId, string okMessage)
    {
        if (budgetId.HasValue)
        {
            var b = await _context.Budgets.FindAsync(budgetId.Value);
            var used = await _context.Expenses.Where(x => x.BudgetId == budgetId).SumAsync(x => (decimal?)x.Amount) ?? 0m;
            if (b != null && used > b.AllocatedAmount)
            {
                TempData["ErrorMessage"] = $"{okMessage} Warning: budget '{b.BudgetName}' is now over-spent by Rs. {used - b.AllocatedAmount:N0}.";
                return;
            }
        }
        TempData["SuccessMessage"] = okMessage;
    }

    private async Task<int?> CategoryIdAsync(string name) =>
        await _context.BudgetCategories
            .Where(c => c.CategoryName == name)
            .Select(c => (int?)c.BudgetCategoryId)
            .FirstOrDefaultAsync();

    private async Task<List<PayrollImportRow>> UnpostedPayrollAsync(int academicYearId)
    {
        var posted = (await _context.Expenses
                .Where(e => e.Description.Contains("[PAYROLL#"))
                .Select(e => e.Description)
                .ToListAsync())
            .Select(d => Regex.Match(d, @"\[PAYROLL#(\d+)\]"))
            .Where(m => m.Success)
            .Select(m => long.Parse(m.Groups[1].Value))
            .ToHashSet();

        var paid = await _context.TeacherPayrolls
            .Include(p => p.Teacher)
            .Where(p => p.AcademicYearId == academicYearId && p.Status == "PAID")
            .OrderBy(p => p.SalaryMonth)
            .ThenBy(p => p.Teacher.TeacherName)
            .ToListAsync();

        return paid
            .Where(p => !posted.Contains(p.PayrollId))
            .Select(p => new PayrollImportRow
            {
                PayrollId = p.PayrollId,
                TeacherName = p.Teacher.TeacherName,
                SalaryMonth = p.SalaryMonth,
                NetSalary = p.NetSalary,
                PaidDate = p.PaidDate
            })
            .ToList();
    }
}
