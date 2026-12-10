using BachpanSchool.Areas.BudgetModule.Models;
using BachpanSchool.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using BudgetEntity = BachpanSchool.Models.Budget;

namespace BachpanSchool.Areas.BudgetModule.Controllers;

[Area("Budget")]
public class BudgetsController : BudgetControllerBase
{
    public BudgetsController(SchoolDbContext context) : base(context) { }

    /// <summary>
    /// Allocated (category) budgets have been removed: the school now spends from one Total Budget.
    /// Old links to these pages go to the Budget Overview.
    /// </summary>
    public override void OnActionExecuting(ActionExecutingContext context)
    {
        TempData["SuccessMessage"] = "Allocated budgets are no longer used. All spending comes from the school's Total Budget.";
        context.Result = RedirectToAction("Index", "Home");
    }

    // GET: Budget/Budgets
    public async Task<IActionResult> Index(int? academicYearId)
    {
        await SyncPayrollExpensesAsync();
        var year = await ResolveYearAsync(academicYearId);
        ViewBag.Years = await YearSelectListAsync(year?.AcademicYearId);
        ViewBag.Year = year;
        ViewBag.TotalBudget = year == null ? null : (await AnnualBudgetAsync(year.AcademicYearId))?.TotalAmount;

        var rows = new List<BudgetRow>();
        if (year != null)
        {
            var budgets = await _context.Budgets
                .Include(b => b.BudgetCategory)
                .Include(b => b.CreatedByNavigation)
                .Where(b => b.AcademicYearId == year.AcademicYearId)
                .OrderBy(b => b.BudgetCategory != null ? b.BudgetCategory.CategoryName : "zzz")
                .ThenBy(b => b.BudgetName)
                .ToListAsync();

            var ids = budgets.Select(b => b.BudgetId).ToList();
            var used = await _context.Expenses
                .Where(e => e.BudgetId != null && ids.Contains(e.BudgetId.Value))
                .GroupBy(e => e.BudgetId!.Value)
                .Select(g => new { BudgetId = g.Key, Used = g.Sum(e => e.Amount) })
                .ToDictionaryAsync(x => x.BudgetId, x => x.Used);

            rows = budgets.Select(b => new BudgetRow { Budget = b, Used = used.GetValueOrDefault(b.BudgetId, 0m) }).ToList();

            ViewBag.UnbudgetedSpent = await _context.Expenses
                .Where(e => e.AcademicYearId == year.AcademicYearId && e.BudgetId == null)
                .SumAsync(e => (decimal?)e.Amount) ?? 0m;
        }

        return View(rows);
    }

    // GET: Budget/Budgets/Details/5
    public async Task<IActionResult> Details(long? id)
    {
        if (id == null) return NotFound();

        var budget = await _context.Budgets
            .Include(b => b.AcademicYear)
            .Include(b => b.BudgetCategory)
            .Include(b => b.CreatedByNavigation)
            .Include(b => b.Expenses.OrderByDescending(e => e.ExpenseDate))
                .ThenInclude(e => e.RecordedByNavigation)
            .FirstOrDefaultAsync(b => b.BudgetId == id);

        if (budget == null) return NotFound();

        return View(new BudgetRow { Budget = budget, Used = budget.Expenses.Sum(e => e.Amount) });
    }

    // GET: Budget/Budgets/Create
    public async Task<IActionResult> Create(int? academicYearId, int? budgetCategoryId)
    {
        var year = await ResolveYearAsync(academicYearId);
        if (year != null && await AnnualBudgetAsync(year.AcademicYearId) == null)
        {
            TempData["ErrorMessage"] = $"First enter the total school budget for {year.YearName}, then allocate it to categories.";
            return RedirectToAction("SetTotal", "Home", new { academicYearId = year.AcademicYearId });
        }
        var vm = new BudgetFormViewModel
        {
            AcademicYearId = year?.AcademicYearId ?? 0,
            BudgetCategoryId = budgetCategoryId
        };
        if (budgetCategoryId.HasValue)
        {
            var cat = await _context.BudgetCategories.FindAsync(budgetCategoryId.Value);
            if (cat != null && year != null) vm.BudgetName = $"{Pretty(cat.CategoryName)} {year.YearName}";
        }
        await FillFormAsync(vm);
        return View(vm);
    }

    // POST: Budget/Budgets/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(BudgetFormViewModel vm)
    {
        vm.BudgetName = (vm.BudgetName ?? string.Empty).Trim();
        await ValidateAsync(vm);

        var userId = await CurrentUserIdAsync();
        if (userId == null) ModelState.AddModelError(string.Empty, NoUserMessage);

        if (!ModelState.IsValid)
        {
            await FillFormAsync(vm);
            return View(vm);
        }

        var budget = new BudgetEntity
        {
            AcademicYearId = vm.AcademicYearId,
            BudgetCategoryId = vm.BudgetCategoryId,
            BudgetName = vm.BudgetName,
            AllocatedAmount = vm.AllocatedAmount,
            CreatedBy = userId!.Value
        };
        _context.Budgets.Add(budget);
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"Budget '{budget.BudgetName}' created with Rs. {budget.AllocatedAmount:N0} allocated.";
        return RedirectToAction(nameof(Index), new { academicYearId = budget.AcademicYearId });
    }

    // GET: Budget/Budgets/Edit/5
    public async Task<IActionResult> Edit(long? id)
    {
        if (id == null) return NotFound();
        var b = await _context.Budgets.FindAsync(id);
        if (b == null) return NotFound();

        var vm = new BudgetFormViewModel
        {
            BudgetId = b.BudgetId,
            AcademicYearId = b.AcademicYearId,
            BudgetCategoryId = b.BudgetCategoryId,
            BudgetName = b.BudgetName,
            AllocatedAmount = b.AllocatedAmount
        };
        await FillFormAsync(vm);
        return View(vm);
    }

    // POST: Budget/Budgets/Edit/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(long id, BudgetFormViewModel vm)
    {
        if (id != vm.BudgetId) return NotFound();
        var b = await _context.Budgets.FindAsync(id);
        if (b == null) return NotFound();

        vm.BudgetName = (vm.BudgetName ?? string.Empty).Trim();
        await ValidateAsync(vm);

        if (!ModelState.IsValid)
        {
            await FillFormAsync(vm);
            return View(vm);
        }

        b.AcademicYearId = vm.AcademicYearId;
        b.BudgetCategoryId = vm.BudgetCategoryId;
        b.BudgetName = vm.BudgetName;
        b.AllocatedAmount = vm.AllocatedAmount;
        await _context.SaveChangesAsync();

        var used = await _context.Expenses.Where(e => e.BudgetId == id).SumAsync(e => (decimal?)e.Amount) ?? 0m;
        TempData[used > b.AllocatedAmount ? "ErrorMessage" : "SuccessMessage"] = used > b.AllocatedAmount
            ? $"Budget '{b.BudgetName}' saved, but expenses (Rs. {used:N0}) are now above the allocation."
            : $"Budget '{b.BudgetName}' updated.";
        return RedirectToAction(nameof(Index), new { academicYearId = b.AcademicYearId });
    }

    // GET: Budget/Budgets/Delete/5
    public async Task<IActionResult> Delete(long? id)
    {
        if (id == null) return NotFound();
        var b = await _context.Budgets
            .Include(x => x.AcademicYear)
            .Include(x => x.BudgetCategory)
            .FirstOrDefaultAsync(x => x.BudgetId == id);
        if (b == null) return NotFound();

        ViewBag.ExpenseCount = await _context.Expenses.CountAsync(e => e.BudgetId == id);
        return View(b);
    }

    // POST: Budget/Budgets/Delete/5
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(long id)
    {
        var b = await _context.Budgets.FindAsync(id);
        if (b == null) return RedirectToAction(nameof(Index));

        if (await _context.Expenses.AnyAsync(e => e.BudgetId == id))
        {
            TempData["ErrorMessage"] = $"Budget '{b.BudgetName}' has expenses charged to it and cannot be deleted. Move or delete those expenses first.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var yearId = b.AcademicYearId;
        _context.Budgets.Remove(b);
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = $"Budget '{b.BudgetName}' deleted.";
        return RedirectToAction(nameof(Index), new { academicYearId = yearId });
    }

    // ------------------------------------------------------------------ helpers
    private async Task ValidateAsync(BudgetFormViewModel vm)
    {
        // allocations come out of the total school budget
        var annual = await AnnualBudgetAsync(vm.AcademicYearId);
        if (annual == null)
        {
            ModelState.AddModelError(string.Empty, "Enter the total school budget for this academic year first (Budget Overview > Set Total Budget).");
        }
        else
        {
            var others = await AllocatedAsync(vm.AcademicYearId, vm.BudgetId == 0 ? null : vm.BudgetId);
            if (others + vm.AllocatedAmount > annual.TotalAmount)
            {
                ModelState.AddModelError(nameof(vm.AllocatedAmount),
                    $"Only Rs. {Math.Max(0m, annual.TotalAmount - others):N0} of the Rs. {annual.TotalAmount:N0} total budget is still unallocated.");
            }
        }

        if (!await _context.AcademicYears.AnyAsync(y => y.AcademicYearId == vm.AcademicYearId))
            ModelState.AddModelError(nameof(vm.AcademicYearId), "Select a valid academic year.");

        if (vm.BudgetCategoryId.HasValue && !await _context.BudgetCategories.AnyAsync(c => c.BudgetCategoryId == vm.BudgetCategoryId))
            ModelState.AddModelError(nameof(vm.BudgetCategoryId), "Select a valid category.");

        if (!string.IsNullOrWhiteSpace(vm.BudgetName) &&
            await _context.Budgets.AnyAsync(b => b.BudgetId != vm.BudgetId && b.AcademicYearId == vm.AcademicYearId
                                                 && b.BudgetName.ToLower() == vm.BudgetName.ToLower()))
            ModelState.AddModelError(nameof(vm.BudgetName), "A budget with this name already exists for this academic year.");
    }

    private async Task FillFormAsync(BudgetFormViewModel vm)
    {
        vm.TotalBudget = (await AnnualBudgetAsync(vm.AcademicYearId))?.TotalAmount;
        vm.AllocatedToOthers = await AllocatedAsync(vm.AcademicYearId, vm.BudgetId == 0 ? null : vm.BudgetId);
        vm.Years = await YearSelectListAsync(vm.AcademicYearId);
        vm.Categories = await CategorySelectListAsync(vm.BudgetCategoryId);
    }

    private static string Pretty(string code) => BudgetText.Pretty(code);
}
