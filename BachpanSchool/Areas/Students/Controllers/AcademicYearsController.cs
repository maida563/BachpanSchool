using BachpanSchool.Data;
using BachpanSchool.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BachpanSchool.Areas.Students.Controllers;

[Area("Students")]

public class AcademicYearsController : Controller
{
    private readonly SchoolDbContext _context;

    public AcademicYearsController(SchoolDbContext context)
    {
        _context = context;
    }

    // GET: AcademicYears
    public async Task<IActionResult> Index()
    {
        var items = await _context.AcademicYears
            .OrderByDescending(y => y.IsCurrent)
            .ThenByDescending(y => y.StartDate)
            .Select(y => new AcademicYearSummaryItem
            {
                YearEntity = y,
                EnrollmentCount = y.StudentEnrollments.Count(),
                FeeStructureCount = y.FeeStructures.Count(),
                ChargeCount = y.StudentCharges.Count()
            })
            .ToListAsync();

        return View(items);
    }

    // GET: AcademicYears/Details/5
    public async Task<IActionResult> Details(int? id)
    {
        if (id == null) return NotFound();

        var year = await _context.AcademicYears
            .Include(y => y.FeeStructures)
                .ThenInclude(f => f.Class)
            .FirstOrDefaultAsync(y => y.AcademicYearId == id);

        if (year == null) return NotFound();

        ViewBag.EnrollmentCount = await _context.StudentEnrollments.CountAsync(e => e.AcademicYearId == year.AcademicYearId);
        ViewBag.ChargeCount = await _context.StudentCharges.CountAsync(c => c.AcademicYearId == year.AcademicYearId);
        return View(year);
    }

    // GET: AcademicYears/Create
    public IActionResult Create()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        return View(new AcademicYear
        {
            StartDate = new DateOnly(today.Year, 4, 1),
            EndDate = new DateOnly(today.Year + 1, 3, 31)
        });
    }

    // POST: AcademicYears/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("YearName,StartDate,EndDate,IsCurrent")] AcademicYear model)
    {
        model.YearName = (model.YearName ?? string.Empty).Trim();

        if (string.IsNullOrWhiteSpace(model.YearName))
        {
            ModelState.AddModelError(nameof(model.YearName), "Academic year name is required (e.g. 2026-2027).");
        }
        else if (model.YearName.Length > 20)
        {
            ModelState.AddModelError(nameof(model.YearName), "Academic year name cannot exceed 20 characters.");
        }
        else if (await _context.AcademicYears.AnyAsync(y => y.YearName.ToLower() == model.YearName.ToLower()))
        {
            ModelState.AddModelError(nameof(model.YearName), "An academic year with this name already exists.");
        }

        if (model.EndDate <= model.StartDate)
        {
            ModelState.AddModelError(nameof(model.EndDate), "End date must be after start date.");
        }

        if (ModelState.IsValid)
        {
            await using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                if (model.IsCurrent)
                {
                    var currentYears = await _context.AcademicYears.Where(y => y.IsCurrent).ToListAsync();
                    foreach (var y in currentYears)
                    {
                        y.IsCurrent = false;
                    }
                }

                _context.AcademicYears.Add(model);
                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                TempData["SuccessMessage"] = $"Academic Year '{model.YearName}' created successfully.";
                return RedirectToAction(nameof(Index));
            }
            catch (DbUpdateException ex)
            {
                await transaction.RollbackAsync();
                ModelState.AddModelError(string.Empty, $"Unable to create academic year: {ex.InnerException?.Message ?? ex.Message}");
            }
        }

        return View(model);
    }

    // GET: AcademicYears/Edit/5
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null) return NotFound();

        var year = await _context.AcademicYears.FindAsync(id);
        return year == null ? NotFound() : View(year);
    }

    // POST: AcademicYears/Edit/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, [Bind("AcademicYearId,YearName,StartDate,EndDate,IsCurrent")] AcademicYear model)
    {
        if (id != model.AcademicYearId) return NotFound();

        model.YearName = (model.YearName ?? string.Empty).Trim();

        if (string.IsNullOrWhiteSpace(model.YearName))
        {
            ModelState.AddModelError(nameof(model.YearName), "Academic year name is required.");
        }
        else if (model.YearName.Length > 20)
        {
            ModelState.AddModelError(nameof(model.YearName), "Academic year name cannot exceed 20 characters.");
        }
        else if (await _context.AcademicYears.AnyAsync(y => y.AcademicYearId != id && y.YearName.ToLower() == model.YearName.ToLower()))
        {
            ModelState.AddModelError(nameof(model.YearName), "Another academic year with this name already exists.");
        }

        if (model.EndDate <= model.StartDate)
        {
            ModelState.AddModelError(nameof(model.EndDate), "End date must be after start date.");
        }

        if (ModelState.IsValid)
        {
            await using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                var existing = await _context.AcademicYears.FindAsync(id);
                if (existing == null) return NotFound();

                if (model.IsCurrent)
                {
                    var otherYears = await _context.AcademicYears
                        .Where(y => y.AcademicYearId != id && y.IsCurrent)
                        .ToListAsync();
                    foreach (var y in otherYears)
                    {
                        y.IsCurrent = false;
                    }
                }

                existing.YearName = model.YearName;
                existing.StartDate = model.StartDate;
                existing.EndDate = model.EndDate;
                existing.IsCurrent = model.IsCurrent;
                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                TempData["SuccessMessage"] = $"Academic Year '{existing.YearName}' updated successfully.";
                return RedirectToAction(nameof(Index));
            }
            catch (DbUpdateException ex)
            {
                await transaction.RollbackAsync();
                ModelState.AddModelError(string.Empty, $"Unable to update academic year: {ex.InnerException?.Message ?? ex.Message}");
            }
        }

        return View(model);
    }

    // POST: AcademicYears/SetCurrent/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetCurrent(int id)
    {
        var target = await _context.AcademicYears.FindAsync(id);
        if (target == null) return NotFound();

        var allYears = await _context.AcademicYears.ToListAsync();
        foreach (var y in allYears)
        {
            y.IsCurrent = y.AcademicYearId == id;
        }
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"Academic Year '{target.YearName}' is now marked as Current.";
        return RedirectToAction(nameof(Index));
    }

    // GET: AcademicYears/Delete/5
    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null) return NotFound();

        var year = await _context.AcademicYears.FirstOrDefaultAsync(y => y.AcademicYearId == id);
        if (year == null) return NotFound();

        ViewBag.HasDependencies = await HasDependenciesAsync(year.AcademicYearId);
        return View(year);
    }

    // POST: AcademicYears/Delete/5
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var year = await _context.AcademicYears.FindAsync(id);
        if (year == null) return RedirectToAction(nameof(Index));

        if (await HasDependenciesAsync(id))
        {
            TempData["ErrorMessage"] = $"Academic Year '{year.YearName}' cannot be deleted because it has linked enrollments, fee structures, charges, or financial records.";
            return RedirectToAction(nameof(Delete), new { id });
        }

        _context.AcademicYears.Remove(year);
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"Academic Year '{year.YearName}' deleted successfully.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<bool> HasDependenciesAsync(int academicYearId)
    {
        return await _context.StudentEnrollments.AnyAsync(x => x.AcademicYearId == academicYearId)
            || await _context.FeeStructures.AnyAsync(x => x.AcademicYearId == academicYearId)
            || await _context.StudentCharges.AnyAsync(x => x.AcademicYearId == academicYearId)
            || await _context.Budgets.AnyAsync(x => x.AcademicYearId == academicYearId)
            || await _context.Expenses.AnyAsync(x => x.AcademicYearId == academicYearId)
            || await _context.Assessments.AnyAsync(x => x.AcademicYearId == academicYearId)
            || await _context.DiaryEntries.AnyAsync(x => x.AcademicYearId == academicYearId)
            || await _context.TeacherAssignments.AnyAsync(x => x.AcademicYearId == academicYearId)
            || await _context.TeacherPayrolls.AnyAsync(x => x.AcademicYearId == academicYearId);
    }
}
