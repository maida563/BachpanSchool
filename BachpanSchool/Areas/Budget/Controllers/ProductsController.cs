using BachpanSchool.Areas.BudgetModule.Models;
using BachpanSchool.Data;
using BachpanSchool.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace BachpanSchool.Areas.BudgetModule.Controllers;

/// <summary>Stock items: books (per class/subject), copies & stationery, uniforms (per gender/size).</summary>
[Area("Budget")]
public class ProductsController : BudgetControllerBase
{
    // Uniform items from the school requirements
    public static readonly string[] BoysUniformItems = { "Shirt", "Pants", "Belt", "Cap", "Tie", "Badge", "Shoulder" };
    public static readonly string[] GirlsUniformItems = { "Frock", "Trousers", "Sash", "Tie", "Shoulder", "Badge", "Kameez" };

    public ProductsController(SchoolDbContext context) : base(context) { }

    // GET: Budget/Products?category=BOOK&classId=3&gender=BOYS&search=eng
    public async Task<IActionResult> Index(string? category, int? classId, string? gender, string? search, bool showInactive = false)
    {
        var vm = await BuildListAsync(category, classId, gender, search, showInactive);
        vm.Title = category?.ToUpper() switch
        {
            "BOOK" => "Books",
            "STATIONERY" => "Copies & Stationery",
            "UNIFORM" => "Uniforms",
            _ => "Stock Overview"
        };
        vm.Subtitle = category?.ToUpper() switch
        {
            "BOOK" => "Class-wise books for every subject. Books are sold to students and given permanently.",
            "STATIONERY" => "Copies, registers and stationery items sold by the school.",
            "UNIFORM" => "Boys and girls uniform items in multiple sizes.",
            _ => "Every stock item with available quantity, value and low-stock alarms."
        };
        return View(vm);
    }

    // GET: Budget/Products/Books  (grouped by class)
    public async Task<IActionResult> Books(int? classId, string? search)
    {
        var vm = await BuildListAsync("BOOK", classId, null, search, false);
        vm.Title = "Books";
        return View(vm);
    }

    // GET: Budget/Products/Uniforms  (boys / girls, item -> sizes)
    public async Task<IActionResult> Uniforms(string? search)
    {
        var vm = await BuildListAsync("UNIFORM", null, null, search, false);
        vm.Title = "Uniforms";
        ViewBag.BoysItems = BoysUniformItems;
        ViewBag.GirlsItems = GirlsUniformItems;
        return View(vm);
    }

    // GET: Budget/Products/Create?category=UNIFORM&name=Shirt&gender=BOYS
    public async Task<IActionResult> Create(string? category, string? name, string? gender, int? classId)
    {
        var vm = new ProductFormViewModel { ProductName = name ?? "", Gender = gender, ClassId = classId };
        if (!string.IsNullOrWhiteSpace(category))
        {
            vm.CategoryId = await _context.InventoryCategories
                .Where(c => c.CategoryName == category.ToUpper())
                .Select(c => c.CategoryId)
                .FirstOrDefaultAsync();
        }
        await FillFormAsync(vm);
        return View(vm);
    }

    // POST: Budget/Products/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ProductFormViewModel vm)
    {
        await NormaliseAndValidateAsync(vm);

        int? userId = null;
        if (vm.OpeningStock > 0)
        {
            userId = await CurrentUserIdAsync();
            if (userId == null) ModelState.AddModelError(string.Empty, NoUserMessage);
        }

        if (!ModelState.IsValid)
        {
            await FillFormAsync(vm);
            return View(vm);
        }

        var product = new Product
        {
            CategoryId = vm.CategoryId,
            ProductName = vm.ProductName,
            ClassId = vm.ClassId,
            SubjectId = vm.SubjectId,
            Gender = vm.Gender,
            Size = vm.Size,
            SalePrice = vm.SalePrice,
            ReorderLevel = vm.ReorderLevel,
            IsActive = vm.IsActive
        };
        _context.Products.Add(product);
        await _context.SaveChangesAsync();

        if (vm.OpeningStock > 0)
        {
            _context.InventoryTransactions.Add(new InventoryTransaction
            {
                ProductId = product.ProductId,
                TransactionType = "RECEIVED",
                Quantity = vm.OpeningStock,
                UnitCost = vm.OpeningUnitCost,
                Description = "Opening stock",
                RecordedBy = userId!.Value,
                TransactionDate = DateTime.Now
            });
            await _context.SaveChangesAsync();
        }

        var catName = await _context.InventoryCategories.Where(c => c.CategoryId == product.CategoryId).Select(c => c.CategoryName).FirstAsync();
        TempData["SuccessMessage"] = $"Stock item '{product.ProductName}' added" + (vm.OpeningStock > 0 ? $" with opening stock of {vm.OpeningStock}." : ".");
        return RedirectToCategory(catName);
    }

    // GET: Budget/Products/Edit/5
    public async Task<IActionResult> Edit(long? id)
    {
        if (id == null) return NotFound();
        var p = await _context.Products.FindAsync(id);
        if (p == null) return NotFound();

        var vm = new ProductFormViewModel
        {
            ProductId = p.ProductId,
            CategoryId = p.CategoryId,
            ProductName = p.ProductName,
            ClassId = p.ClassId,
            SubjectId = p.SubjectId,
            Gender = p.Gender,
            Size = p.Size,
            SalePrice = p.SalePrice,
            ReorderLevel = p.ReorderLevel,
            IsActive = p.IsActive
        };
        await FillFormAsync(vm);
        return View(vm);
    }

    // POST: Budget/Products/Edit/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(long id, ProductFormViewModel vm)
    {
        if (id != vm.ProductId) return NotFound();
        var p = await _context.Products.FindAsync(id);
        if (p == null) return NotFound();

        vm.OpeningStock = 0;   // opening stock only applies when creating
        await NormaliseAndValidateAsync(vm);

        if (!ModelState.IsValid)
        {
            await FillFormAsync(vm);
            return View(vm);
        }

        p.CategoryId = vm.CategoryId;
        p.ProductName = vm.ProductName;
        p.ClassId = vm.ClassId;
        p.SubjectId = vm.SubjectId;
        p.Gender = vm.Gender;
        p.Size = vm.Size;
        p.SalePrice = vm.SalePrice;
        p.ReorderLevel = vm.ReorderLevel;
        p.IsActive = vm.IsActive;
        await _context.SaveChangesAsync();

        var catName = await _context.InventoryCategories.Where(c => c.CategoryId == p.CategoryId).Select(c => c.CategoryName).FirstAsync();
        TempData["SuccessMessage"] = $"Stock item '{p.ProductName}' updated.";
        return RedirectToCategory(catName);
    }

    // GET: Budget/Products/Delete/5
    public async Task<IActionResult> Delete(long? id)
    {
        if (id == null) return NotFound();
        var rows = await BuildStockRowsAsync(_context.Products.Where(p => p.ProductId == id));
        if (rows.Count == 0) return NotFound();

        ViewBag.HasHistory = await _context.InventoryTransactions.AnyAsync(t => t.ProductId == id)
                             || await _context.StudentPurchaseItems.AnyAsync(i => i.ProductId == id);
        return View(rows[0]);
    }

    // POST: Budget/Products/Delete/5
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(long id)
    {
        var p = await _context.Products.Include(x => x.Category).FirstOrDefaultAsync(x => x.ProductId == id);
        if (p == null) return RedirectToAction(nameof(Index));

        var hasHistory = await _context.InventoryTransactions.AnyAsync(t => t.ProductId == id)
                         || await _context.StudentPurchaseItems.AnyAsync(i => i.ProductId == id);
        if (hasHistory)
        {
            // keep the stock history; just hide the item
            p.IsActive = false;
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = $"'{p.ProductName}' has stock history, so it was deactivated instead of deleted.";
        }
        else
        {
            _context.Products.Remove(p);
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = $"Stock item '{p.ProductName}' deleted.";
        }
        return RedirectToCategory(p.Category.CategoryName);
    }

    // ------------------------------------------------------------------ helpers
    private async Task<StockListViewModel> BuildListAsync(string? category, int? classId, string? gender, string? search, bool showInactive)
    {
        var query = _context.Products.AsQueryable();
        if (!showInactive) query = query.Where(p => p.IsActive);
        if (!string.IsNullOrWhiteSpace(category))
        {
            var cat = category.ToUpper();
            query = query.Where(p => p.Category.CategoryName == cat);
        }
        if (classId.HasValue) query = query.Where(p => p.ClassId == classId);
        if (!string.IsNullOrWhiteSpace(gender)) query = query.Where(p => p.Gender == gender.ToUpper());
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            query = query.Where(p => p.ProductName.ToLower().Contains(s) || (p.Size != null && p.Size.ToLower().Contains(s)));
        }

        var rows = await BuildStockRowsAsync(query);
        rows = rows
            .OrderBy(r => r.CategoryName)
            .ThenBy(r => r.Product.Class?.DisplayOrder ?? int.MaxValue)
            .ThenBy(r => r.Product.Gender)
            .ThenBy(r => r.Product.ProductName)
            .ThenBy(r => r.Product.Size)
            .ToList();

        return new StockListViewModel
        {
            Rows = rows,
            Category = category?.ToUpper(),
            ClassId = classId,
            Gender = gender?.ToUpper(),
            Search = search,
            ShowInactive = showInactive,
            Classes = new SelectList(await _context.Classes.OrderBy(c => c.DisplayOrder).ToListAsync(), "ClassId", "ClassName", classId)
        };
    }

    private async Task NormaliseAndValidateAsync(ProductFormViewModel vm)
    {
        vm.ProductName = (vm.ProductName ?? string.Empty).Trim();
        vm.Size = string.IsNullOrWhiteSpace(vm.Size) ? null : vm.Size.Trim();
        vm.Gender = string.IsNullOrWhiteSpace(vm.Gender) ? null : vm.Gender.Trim().ToUpper();

        var cat = await _context.InventoryCategories.FindAsync(vm.CategoryId);
        if (cat == null)
        {
            ModelState.AddModelError(nameof(vm.CategoryId), "Select a valid stock category.");
            return;
        }

        // Only keep the fields that belong to the chosen category
        if (cat.CategoryName != "BOOK") { vm.SubjectId = null; }
        if (cat.CategoryName == "STATIONERY") { vm.Gender = null; }
        if (cat.CategoryName != "UNIFORM") { vm.Size = null; if (cat.CategoryName == "BOOK") vm.Gender = null; }

        if (vm.Gender != null && vm.Gender is not ("BOYS" or "GIRLS" or "UNISEX"))
            ModelState.AddModelError(nameof(vm.Gender), "Choose Boys, Girls or Unisex.");

        if (cat.CategoryName == "BOOK" && vm.ClassId == null)
            ModelState.AddModelError(nameof(vm.ClassId), "Select the class this book is for.");

        if (cat.CategoryName == "UNIFORM" && vm.Gender == null)
            ModelState.AddModelError(nameof(vm.Gender), "Select Boys, Girls or Unisex.");

        if (vm.ClassId.HasValue && !await _context.Classes.AnyAsync(c => c.ClassId == vm.ClassId))
            ModelState.AddModelError(nameof(vm.ClassId), "Select a valid class.");
        if (vm.SubjectId.HasValue && !await _context.Subjects.AnyAsync(s => s.SubjectId == vm.SubjectId))
            ModelState.AddModelError(nameof(vm.SubjectId), "Select a valid subject.");

        if (vm.OpeningStock > 0 && vm.OpeningUnitCost == null)
            vm.OpeningUnitCost = 0m;

        if (!string.IsNullOrWhiteSpace(vm.ProductName))
        {
            var duplicate = await _context.Products.AnyAsync(p =>
                p.ProductId != vm.ProductId &&
                p.CategoryId == vm.CategoryId &&
                p.ProductName.ToLower() == vm.ProductName.ToLower() &&
                p.ClassId == vm.ClassId &&
                p.SubjectId == vm.SubjectId &&
                p.Gender == vm.Gender &&
                p.Size == vm.Size);
            if (duplicate)
                ModelState.AddModelError(nameof(vm.ProductName), "This exact item (same class / gender / size) already exists.");
        }
    }

    private async Task FillFormAsync(ProductFormViewModel vm)
    {
        var cats = await _context.InventoryCategories.OrderBy(c => c.CategoryName).ToListAsync();
        vm.Categories = new SelectList(cats, "CategoryId", "CategoryName", vm.CategoryId);
        vm.CategoryCodes = cats.ToDictionary(c => c.CategoryId, c => c.CategoryName);
        vm.Classes = new SelectList(await _context.Classes.OrderBy(c => c.DisplayOrder).ToListAsync(), "ClassId", "ClassName", vm.ClassId);
        vm.Subjects = new SelectList(await _context.Subjects.Where(s => s.IsActive).OrderBy(s => s.SubjectName).ToListAsync(), "SubjectId", "SubjectName", vm.SubjectId);
    }

    private IActionResult RedirectToCategory(string categoryName) => categoryName switch
    {
        "BOOK" => RedirectToAction(nameof(Books)),
        "UNIFORM" => RedirectToAction(nameof(Uniforms)),
        _ => RedirectToAction(nameof(Index), new { category = categoryName })
    };
}
