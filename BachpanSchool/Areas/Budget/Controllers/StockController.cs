using BachpanSchool.Areas.BudgetModule.Models;
using BachpanSchool.Data;
using BachpanSchool.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace BachpanSchool.Areas.BudgetModule.Controllers;

/// <summary>Stock movements: receive from supplier, returns/damage/loss, ledger and low-stock alarm.</summary>
[Area("Budget")]
public class StockController : BudgetControllerBase
{
    private static readonly string[] AdjustTypes = { "RETURNED", "ISSUED", "DAMAGED", "LOST", "ADJUSTMENT" };

    public StockController(SchoolDbContext context) : base(context) { }

    public IActionResult Index() => RedirectToAction("Index", "Products");

    // GET: Budget/Stock/Receive?productId=5
    public async Task<IActionResult> Receive(long? productId)
    {
        var vm = new StockReceiveViewModel { ProductId = productId ?? 0, PreselectedProductId = productId };
        if (productId.HasValue)
        {
            // suggest the last purchase cost
            vm.UnitCost = await _context.InventoryTransactions
                .Where(t => t.ProductId == productId && t.TransactionType == "RECEIVED" && t.UnitCost != null)
                .OrderByDescending(t => t.TransactionDate)
                .Select(t => t.UnitCost!.Value)
                .FirstOrDefaultAsync();
            vm.BudgetId = await SuggestBudgetAsync(productId.Value, DateOnly.FromDateTime(vm.ReceivedOn));
        }
        await FillReceiveAsync(vm);
        return View(vm);
    }

    // POST: Budget/Stock/Receive
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Receive(StockReceiveViewModel vm)
    {
        var product = await _context.Products.Include(p => p.Category).FirstOrDefaultAsync(p => p.ProductId == vm.ProductId);
        if (product == null) ModelState.AddModelError(nameof(vm.ProductId), "Select a valid item.");

        var receivedDate = DateOnly.FromDateTime(vm.ReceivedOn);
        var year = await YearForDateAsync(receivedDate);

        Budget? budget = null;
        if (vm.RecordExpense)
        {
            if (vm.UnitCost <= 0)
                ModelState.AddModelError(nameof(vm.UnitCost), "Enter the unit cost to record it as an expense (or untick the expense option).");
            if (year == null)
                ModelState.AddModelError(string.Empty, "No academic year exists. Create one in Students > Academic Years first.");
            // allocated budgets are no longer used; the purchase is paid from the school's Total Budget
            vm.BudgetId = null;
            if (year != null && vm.UnitCost > 0 && vm.Quantity > 0)
            {
                var cost = decimal.Round(vm.Quantity * vm.UnitCost, 2, MidpointRounding.AwayFromZero);
                var fundsError = await Funds.CheckSpendAsync(year.AcademicYearId, cost);
                if (fundsError != null) ModelState.AddModelError(nameof(vm.UnitCost), fundsError);
            }
        }

        var userId = await CurrentUserIdAsync();
        if (userId == null) ModelState.AddModelError(string.Empty, NoUserMessage);

        if (!ModelState.IsValid)
        {
            await FillReceiveAsync(vm);
            return View(vm);
        }

        await using var tx = await _context.Database.BeginTransactionAsync();

        var note = string.IsNullOrWhiteSpace(vm.Note) ? "Stock received" : vm.Note.Trim();
        var txn = new InventoryTransaction
        {
            ProductId = vm.ProductId,
            TransactionType = "RECEIVED",
            Quantity = vm.Quantity,
            UnitCost = vm.UnitCost,
            Description = note,
            RecordedBy = userId!.Value,
            TransactionDate = vm.ReceivedOn.Date == DateTime.Today ? DateTime.Now : vm.ReceivedOn.Date.AddHours(12)
        };
        _context.InventoryTransactions.Add(txn);
        await _context.SaveChangesAsync();

        var message = $"{vm.Quantity} x {product!.ProductName} added to stock.";
        if (vm.RecordExpense)
        {
            int? categoryId = budget?.BudgetCategoryId;
            if (categoryId == null && StockToBudgetCategory.TryGetValue(product.Category.CategoryName, out var budgetCat))
            {
                categoryId = await _context.BudgetCategories
                    .Where(c => c.CategoryName == budgetCat)
                    .Select(c => (int?)c.BudgetCategoryId)
                    .FirstOrDefaultAsync();
            }

            var amount = decimal.Round(vm.Quantity * vm.UnitCost, 2, MidpointRounding.AwayFromZero);
            var desc = $"Stock purchase: {DescribeProduct(product)} x{vm.Quantity} @ Rs. {vm.UnitCost:N2} ({note}) [STOCK#{txn.InventoryTransactionId}]";
            if (desc.Length > 500) desc = desc[..497] + "...";

            _context.Expenses.Add(new Expense
            {
                AcademicYearId = budget?.AcademicYearId ?? year!.AcademicYearId,
                BudgetCategoryId = categoryId,
                BudgetId = budget?.BudgetId,
                ExpenseDate = receivedDate,
                Description = desc,
                Amount = amount,
                RecordedBy = userId.Value
            });
            await _context.SaveChangesAsync();
            message += $" Expense of Rs. {amount:N0} recorded" + (budget != null ? $" against '{budget.BudgetName}'." : ".");
        }

        await tx.CommitAsync();
        TempData["SuccessMessage"] = message;
        return RedirectToAction(nameof(Ledger), new { productId = vm.ProductId });
    }

    // GET: Budget/Stock/Adjust?productId=5&type=RETURNED
    public async Task<IActionResult> Adjust(long? productId, string? type)
    {
        var vm = new StockAdjustViewModel
        {
            ProductId = productId ?? 0,
            TransactionType = AdjustTypes.Contains(type?.ToUpper()) ? type!.ToUpper() : "RETURNED"
        };
        await FillAdjustAsync(vm);
        return View(vm);
    }

    // POST: Budget/Stock/Adjust
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Adjust(StockAdjustViewModel vm)
    {
        vm.TransactionType = (vm.TransactionType ?? "").ToUpper();
        if (!AdjustTypes.Contains(vm.TransactionType))
            ModelState.AddModelError(nameof(vm.TransactionType), "Choose a valid adjustment type.");

        var product = await _context.Products.FindAsync(vm.ProductId);
        if (product == null) ModelState.AddModelError(nameof(vm.ProductId), "Select a valid item.");

        if (vm.StudentId.HasValue && !await _context.Students.AnyAsync(s => s.StudentId == vm.StudentId))
            ModelState.AddModelError(nameof(vm.StudentId), "Select a valid student.");

        if (product != null && StockOutTypes.Contains(vm.TransactionType))
        {
            var available = (await StockLevelsAsync()).GetValueOrDefault(product.ProductId, 0);
            if (vm.Quantity > available)
                ModelState.AddModelError(nameof(vm.Quantity), $"Only {available} in stock - cannot remove {vm.Quantity}.");
        }

        var userId = await CurrentUserIdAsync();
        if (userId == null) ModelState.AddModelError(string.Empty, NoUserMessage);

        if (!ModelState.IsValid)
        {
            await FillAdjustAsync(vm);
            return View(vm);
        }

        _context.InventoryTransactions.Add(new InventoryTransaction
        {
            ProductId = vm.ProductId,
            TransactionType = vm.TransactionType,
            Quantity = vm.Quantity,
            StudentId = vm.StudentId,
            Description = string.IsNullOrWhiteSpace(vm.Note) ? BudgetText.TxnLabel(vm.TransactionType) : vm.Note.Trim(),
            RecordedBy = userId!.Value,
            TransactionDate = vm.Date.Date == DateTime.Today ? DateTime.Now : vm.Date.Date.AddHours(12)
        });
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"{BudgetText.TxnLabel(vm.TransactionType)}: {vm.Quantity} x {product!.ProductName} recorded.";
        return RedirectToAction(nameof(Ledger), new { productId = vm.ProductId });
    }

    // GET: Budget/Stock/Ledger
    public async Task<IActionResult> Ledger(long? productId, string? transactionType, DateTime? from, DateTime? to)
    {
        var query = _context.InventoryTransactions
            .Include(t => t.Product).ThenInclude(p => p.Category)
            .Include(t => t.Product).ThenInclude(p => p.Class)
            .Include(t => t.Student)
            .Include(t => t.RecordedByNavigation)
            .AsQueryable();

        if (productId.HasValue) query = query.Where(t => t.ProductId == productId);
        if (!string.IsNullOrWhiteSpace(transactionType)) query = query.Where(t => t.TransactionType == transactionType.ToUpper());
        if (from.HasValue) query = query.Where(t => t.TransactionDate >= from.Value.Date);
        if (to.HasValue) query = query.Where(t => t.TransactionDate < to.Value.Date.AddDays(1));

        var vm = new StockLedgerViewModel
        {
            ProductId = productId,
            TransactionType = transactionType?.ToUpper(),
            From = from,
            To = to,
            Products = await ProductSelectListAsync(productId, activeOnly: false),
            Transactions = await query.OrderByDescending(t => t.TransactionDate).ThenByDescending(t => t.InventoryTransactionId).Take(500).ToListAsync()
        };

        if (productId.HasValue)
            ViewBag.Available = (await StockLevelsAsync()).GetValueOrDefault(productId.Value, 0);

        return View(vm);
    }

    // GET: Budget/Stock/LowStock  (alarm: items at or below their alert level)
    public async Task<IActionResult> LowStock()
    {
        var rows = (await BuildStockRowsAsync(_context.Products.Where(p => p.IsActive)))
            .Where(r => r.Status != "OK")
            .OrderBy(r => r.Status == "OUT" ? 0 : 1)
            .ThenBy(r => r.CategoryName)
            .ThenBy(r => r.Product.ProductName)
            .ToList();
        return View(rows);
    }

    // ------------------------------------------------------------------ helpers
    private async Task<long?> SuggestBudgetAsync(long productId, DateOnly date)
    {
        var product = await _context.Products.Include(p => p.Category).FirstOrDefaultAsync(p => p.ProductId == productId);
        var year = await YearForDateAsync(date);
        if (product == null || year == null || !StockToBudgetCategory.TryGetValue(product.Category.CategoryName, out var catName))
            return null;

        var budgets = await _context.Budgets
            .Where(b => b.AcademicYearId == year.AcademicYearId && b.BudgetCategory != null && b.BudgetCategory.CategoryName == catName)
            .Select(b => b.BudgetId)
            .ToListAsync();
        return budgets.Count == 1 ? budgets[0] : null;
    }

    private async Task FillReceiveAsync(StockReceiveViewModel vm)
    {
        vm.Products = await ProductSelectListAsync(vm.ProductId == 0 ? null : vm.ProductId);
        var year = await YearForDateAsync(DateOnly.FromDateTime(vm.ReceivedOn));
        vm.Budgets = await BudgetSelectListAsync(year?.AcademicYearId, vm.BudgetId);
        vm.FundsRemaining = year != null ? (await Funds.GetAsync(year.AcademicYearId)).Remaining : 0m;
    }

    private async Task FillAdjustAsync(StockAdjustViewModel vm)
    {
        vm.Products = await ProductSelectListAsync(vm.ProductId == 0 ? null : vm.ProductId);
        var students = await _context.Students
            .Where(s => s.CurrentStatus == "ACTIVE")
            .OrderBy(s => s.StudentName)
            .Select(s => new { s.StudentId, Text = s.StudentName + " (" + s.AdmissionNo + ")" })
            .ToListAsync();
        vm.Students = new SelectList(students, "StudentId", "Text", vm.StudentId);
    }
}
