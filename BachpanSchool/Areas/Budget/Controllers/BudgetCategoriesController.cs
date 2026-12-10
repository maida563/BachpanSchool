using BachpanSchool.Data;
using BachpanSchool.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BachpanSchool.Areas.BudgetModule.Controllers;

[Area("Budget")]
public class BudgetCategoriesController : BudgetControllerBase
{
    public BudgetCategoriesController(SchoolDbContext context) : base(context) { }

    // GET: Budget/BudgetCategories
    public async Task<IActionResult> Index()
    {
        var items = await _context.BudgetCategories
            .OrderBy(c => c.CategoryName)
            .Select(c => new
            {
                Category = c,
                BudgetCount = c.Budgets.Count,
                ExpenseCount = c.Expenses.Count,
                Spent = c.Expenses.Sum(e => (decimal?)e.Amount) ?? 0m
            })
            .ToListAsync();

        ViewBag.Stats = items.ToDictionary(i => i.Category.BudgetCategoryId, i => (i.BudgetCount, i.ExpenseCount, i.Spent));
        return View(items.Select(i => i.Category).ToList());
    }

    // GET: Budget/BudgetCategories/Create
    public IActionResult Create() => View(new BudgetCategory());

    // POST: Budget/BudgetCategories/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("CategoryName")] BudgetCategory model)
    {
        model.CategoryName = Normalise(model.CategoryName);
        await ValidateAsync(model);

        if (!ModelState.IsValid) return View(model);

        _context.BudgetCategories.Add(model);
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = $"Category '{model.CategoryName}' created.";
        return RedirectToAction(nameof(Index));
    }

    // GET: Budget/BudgetCategories/Edit/5
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null) return NotFound();
        var c = await _context.BudgetCategories.FindAsync(id);
        return c == null ? NotFound() : View(c);
    }

    // POST: Budget/BudgetCategories/Edit/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, [Bind("BudgetCategoryId,CategoryName")] BudgetCategory model)
    {
        if (id != model.BudgetCategoryId) return NotFound();
        var c = await _context.BudgetCategories.FindAsync(id);
        if (c == null) return NotFound();

        model.CategoryName = Normalise(model.CategoryName);
        await ValidateAsync(model);
        if (!ModelState.IsValid) return View(model);

        c.CategoryName = model.CategoryName;
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = $"Category renamed to '{c.CategoryName}'.";
        return RedirectToAction(nameof(Index));
    }

    // GET: Budget/BudgetCategories/Delete/5
    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null) return NotFound();
        var c = await _context.BudgetCategories.FindAsync(id);
        if (c == null) return NotFound();
        ViewBag.InUse = await _context.Budgets.AnyAsync(b => b.BudgetCategoryId == id)
                        || await _context.Expenses.AnyAsync(e => e.BudgetCategoryId == id);
        return View(c);
    }

    // POST: Budget/BudgetCategories/Delete/5
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var c = await _context.BudgetCategories.FindAsync(id);
        if (c == null) return RedirectToAction(nameof(Index));

        if (await _context.Budgets.AnyAsync(b => b.BudgetCategoryId == id) ||
            await _context.Expenses.AnyAsync(e => e.BudgetCategoryId == id))
        {
            TempData["ErrorMessage"] = $"Category '{c.CategoryName}' is used by budgets or expenses and cannot be deleted.";
            return RedirectToAction(nameof(Index));
        }

        _context.BudgetCategories.Remove(c);
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = $"Category '{c.CategoryName}' deleted.";
        return RedirectToAction(nameof(Index));
    }

    private static string Normalise(string? name) =>
        string.Join('_', (name ?? string.Empty).Trim().ToUpperInvariant()
            .Split(new[] { ' ', '-' }, StringSplitOptions.RemoveEmptyEntries));

    private async Task ValidateAsync(BudgetCategory model)
    {
        if (string.IsNullOrWhiteSpace(model.CategoryName))
            ModelState.AddModelError(nameof(model.CategoryName), "Category name is required.");
        else if (model.CategoryName.Length > 100)
            ModelState.AddModelError(nameof(model.CategoryName), "Category name cannot exceed 100 characters.");
        else if (await _context.BudgetCategories.AnyAsync(c => c.BudgetCategoryId != model.BudgetCategoryId
                                                               && c.CategoryName == model.CategoryName))
            ModelState.AddModelError(nameof(model.CategoryName), "This category already exists.");
    }
}
