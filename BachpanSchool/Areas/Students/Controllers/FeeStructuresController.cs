using BachpanSchool.Data;
using BachpanSchool.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace BachpanSchool.Areas.Students.Controllers;

[Area("Students")]

public class FeeStructuresController : Controller
{
    private readonly SchoolDbContext _context;

    public FeeStructuresController(SchoolDbContext context)
    {
        _context = context;
    }

    // GET: FeeStructures
    public async Task<IActionResult> Index(int? academicYearId, int? classId)
    {
        if (!academicYearId.HasValue && !Request.Query.ContainsKey("academicYearId"))
        {
            academicYearId = await _context.AcademicYears
                .OrderByDescending(y => y.IsCurrent)
                .ThenByDescending(y => y.StartDate)
                .Select(y => (int?)y.AcademicYearId)
                .FirstOrDefaultAsync();
        }

        var query = _context.FeeStructures
            .Include(f => f.AcademicYear)
            .Include(f => f.Class)
            .AsQueryable();

        if (academicYearId.HasValue)
        {
            query = query.Where(f => f.AcademicYearId == academicYearId.Value);
        }

        if (classId.HasValue)
        {
            query = query.Where(f => f.ClassId == classId.Value);
        }

        var feeStructures = await query
            .OrderByDescending(f => f.AcademicYear.IsCurrent)
            .ThenBy(f => f.Class.DisplayOrder)
            .ThenBy(f => f.Class.ClassName)
            .ToListAsync();

        var missingClasses = new List<Class>();
        if (academicYearId.HasValue)
        {
            var definedClassIds = await _context.FeeStructures
                .Where(f => f.AcademicYearId == academicYearId.Value)
                .Select(f => f.ClassId)
                .ToListAsync();

            missingClasses = await _context.Classes
                .Where(c => !definedClassIds.Contains(c.ClassId))
                .OrderBy(c => c.DisplayOrder)
                .ThenBy(c => c.ClassName)
                .ToListAsync();
        }

        var model = new FeeStructureIndexViewModel
        {
            AcademicYearId = academicYearId,
            ClassId = classId,
            AcademicYears = await GetAcademicYearSelectListAsync(),
            Classes = await GetClassSelectListAsync(),
            FeeStructures = feeStructures,
            MissingClassesForSelectedYear = missingClasses
        };

        return View(model);
    }

    // GET: FeeStructures/Details/5
    public async Task<IActionResult> Details(long? id)
    {
        if (id == null) return NotFound();

        var fee = await _context.FeeStructures
            .Include(f => f.AcademicYear)
            .Include(f => f.Class)
            .FirstOrDefaultAsync(f => f.FeeStructureId == id);

        if (fee == null) return NotFound();

        ViewBag.ActiveStudentCount = await _context.StudentEnrollments
            .CountAsync(e => e.AcademicYearId == fee.AcademicYearId && e.ClassId == fee.ClassId && e.Status.ToUpper() == "ACTIVE");

        return View(fee);
    }

    // GET: FeeStructures/Create
    public async Task<IActionResult> Create(int? academicYearId, int? classId)
    {
        var currentYear = await _context.AcademicYears
            .OrderByDescending(y => y.IsCurrent)
            .ThenByDescending(y => y.StartDate)
            .FirstOrDefaultAsync();

        var selectedYearId = academicYearId ?? currentYear?.AcademicYearId ?? 0;
        var selectedYear = selectedYearId > 0
            ? await _context.AcademicYears.FindAsync(selectedYearId)
            : currentYear;

        var model = new FeeStructureFormViewModel
        {
            FeeStructure = new FeeStructure
            {
                AcademicYearId = selectedYearId,
                ClassId = classId ?? 0,
                EffectiveFrom = selectedYear?.StartDate ?? DateOnly.FromDateTime(DateTime.Today)
            },
            AcademicYears = await GetAcademicYearSelectListAsync(),
            Classes = await GetClassSelectListAsync()
        };

        return View(model);
    }

    // POST: FeeStructures/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(FeeStructureFormViewModel model)
    {
        ModelState.Remove("FeeStructure.AcademicYear");
        ModelState.Remove("FeeStructure.Class");

        if (model.FeeStructure.AcademicYearId <= 0 || !await _context.AcademicYears.AnyAsync(y => y.AcademicYearId == model.FeeStructure.AcademicYearId))
        {
            ModelState.AddModelError("FeeStructure.AcademicYearId", "Select a valid academic year.");
        }

        if (model.FeeStructure.ClassId <= 0 || !await _context.Classes.AnyAsync(c => c.ClassId == model.FeeStructure.ClassId))
        {
            ModelState.AddModelError("FeeStructure.ClassId", "Select a valid class.");
        }

        if (model.MonthlyFee < 0)
        {
            ModelState.AddModelError(nameof(model.MonthlyFee), "Monthly fee cannot be negative.");
        }

        if (model.AnnualFund < 0)
        {
            ModelState.AddModelError(nameof(model.AnnualFund), "Annual fund cannot be negative.");
        }

        if (model.FeeStructure.EffectiveTo.HasValue && model.FeeStructure.EffectiveTo.Value < model.FeeStructure.EffectiveFrom)
        {
            ModelState.AddModelError("FeeStructure.EffectiveTo", "Effective To date cannot be earlier than Effective From date.");
        }

        var duplicate = await _context.FeeStructures.AnyAsync(f =>
            f.AcademicYearId == model.FeeStructure.AcademicYearId &&
            f.ClassId == model.FeeStructure.ClassId);

        if (duplicate)
        {
            ModelState.AddModelError(string.Empty, "A fee structure already exists for this Class and Academic Year. Edit the existing record instead.");
        }

        if (ModelState.IsValid)
        {
            model.FeeStructure.MonthlyFee = model.MonthlyFee;
            model.FeeStructure.AnnualFund = model.AnnualFund;
            _context.FeeStructures.Add(model.FeeStructure);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Class fee structure saved successfully. It will auto-populate on new admissions.";
            return RedirectToAction(nameof(Index), new { academicYearId = model.FeeStructure.AcademicYearId });
        }

        model.AcademicYears = await GetAcademicYearSelectListAsync();
        model.Classes = await GetClassSelectListAsync();
        return View(model);
    }

    // GET: FeeStructures/Edit/5
    public async Task<IActionResult> Edit(long? id)
    {
        if (id == null) return NotFound();

        var fee = await _context.FeeStructures.FindAsync(id);
        if (fee == null) return NotFound();

        var model = new FeeStructureFormViewModel
        {
            FeeStructure = fee,
            MonthlyFee = fee.MonthlyFee,
            AnnualFund = fee.AnnualFund,
            AcademicYears = await GetAcademicYearSelectListAsync(),
            Classes = await GetClassSelectListAsync()
        };

        return View(model);
    }

    // POST: FeeStructures/Edit/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(long id, FeeStructureFormViewModel model)
    {
        if (id != model.FeeStructure.FeeStructureId) return NotFound();

        ModelState.Remove("FeeStructure.AcademicYear");
        ModelState.Remove("FeeStructure.Class");

        if (model.MonthlyFee < 0)
        {
            ModelState.AddModelError(nameof(model.MonthlyFee), "Monthly fee cannot be negative.");
        }

        if (model.AnnualFund < 0)
        {
            ModelState.AddModelError(nameof(model.AnnualFund), "Annual fund cannot be negative.");
        }

        if (model.FeeStructure.EffectiveTo.HasValue && model.FeeStructure.EffectiveTo.Value < model.FeeStructure.EffectiveFrom)
        {
            ModelState.AddModelError("FeeStructure.EffectiveTo", "Effective To date cannot be earlier than Effective From date.");
        }

        var duplicate = await _context.FeeStructures.AnyAsync(f =>
            f.FeeStructureId != id &&
            f.AcademicYearId == model.FeeStructure.AcademicYearId &&
            f.ClassId == model.FeeStructure.ClassId);

        if (duplicate)
        {
            ModelState.AddModelError(string.Empty, "Another fee structure already exists for this Class and Academic Year.");
        }

        if (ModelState.IsValid)
        {
            var existing = await _context.FeeStructures.FindAsync(id);
            if (existing == null) return NotFound();

            existing.AcademicYearId = model.FeeStructure.AcademicYearId;
            existing.ClassId = model.FeeStructure.ClassId;
            existing.MonthlyFee = model.MonthlyFee;
            existing.AnnualFund = model.AnnualFund;
            existing.EffectiveFrom = model.FeeStructure.EffectiveFrom;
            existing.EffectiveTo = model.FeeStructure.EffectiveTo;

            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Class fee structure updated successfully.";
            return RedirectToAction(nameof(Index), new { academicYearId = existing.AcademicYearId });
        }

        model.AcademicYears = await GetAcademicYearSelectListAsync();
        model.Classes = await GetClassSelectListAsync();
        return View(model);
    }

    // GET: FeeStructures/Delete/5
    public async Task<IActionResult> Delete(long? id)
    {
        if (id == null) return NotFound();

        var fee = await _context.FeeStructures
            .Include(f => f.AcademicYear)
            .Include(f => f.Class)
            .FirstOrDefaultAsync(f => f.FeeStructureId == id);

        return fee == null ? NotFound() : View(fee);
    }

    // POST: FeeStructures/Delete/5
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(long id)
    {
        var fee = await _context.FeeStructures.FindAsync(id);
        if (fee == null) return RedirectToAction(nameof(Index));

        var yearId = fee.AcademicYearId;
        _context.FeeStructures.Remove(fee);
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = "Fee structure deleted successfully.";
        return RedirectToAction(nameof(Index), new { academicYearId = yearId });
    }

    private async Task<List<SelectListItem>> GetAcademicYearSelectListAsync()
    {
        return await _context.AcademicYears
            .OrderByDescending(y => y.IsCurrent)
            .ThenByDescending(y => y.StartDate)
            .Select(y => new SelectListItem
            {
                Value = y.AcademicYearId.ToString(),
                Text = y.IsCurrent ? $"{y.YearName} (Current)" : y.YearName
            })
            .ToListAsync();
    }

    private async Task<List<SelectListItem>> GetClassSelectListAsync()
    {
        return await _context.Classes
            .OrderBy(c => c.DisplayOrder)
            .ThenBy(c => c.ClassName)
            .Select(c => new SelectListItem
            {
                Value = c.ClassId.ToString(),
                Text = c.ClassName
            })
            .ToListAsync();
    }
}
