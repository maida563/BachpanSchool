using BachpanSchool.Data;
using BachpanSchool.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace BachpanSchool.Areas.Students.Controllers;

[Area("Students")]

public class SectionsController : Controller
{
    private readonly SchoolDbContext _context;

    public SectionsController(SchoolDbContext context)
    {
        _context = context;
    }

    // GET: Sections
    public async Task<IActionResult> Index(int? classId)
    {
        var query = _context.Sections
            .Include(s => s.Class)
            .AsQueryable();

        if (classId.HasValue)
        {
            query = query.Where(s => s.ClassId == classId.Value);
        }

        var sections = await query
            .OrderBy(s => s.Class.DisplayOrder)
            .ThenBy(s => s.Class.ClassName)
            .ThenBy(s => s.SectionName)
            .Select(s => new SectionSummaryItem
            {
                SectionEntity = s,
                ClassName = s.Class.ClassName,
                EnrollmentCount = s.StudentEnrollments.Count()
            })
            .ToListAsync();

        var model = new SectionIndexViewModel
        {
            ClassId = classId,
            Classes = await GetClassSelectListAsync(),
            Sections = sections
        };

        return View(model);
    }

    // GET: Sections/Details/5
    public async Task<IActionResult> Details(int? id)
    {
        if (id == null) return NotFound();

        var section = await _context.Sections
            .Include(s => s.Class)
            .FirstOrDefaultAsync(s => s.SectionId == id);

        if (section == null) return NotFound();

        ViewBag.EnrollmentCount = await _context.StudentEnrollments.CountAsync(e => e.SectionId == section.SectionId);
        return View(section);
    }

    // GET: Sections/Create
    public async Task<IActionResult> Create(int? classId)
    {
        ViewBag.Classes = await GetClassSelectListAsync();
        return View(new Section { ClassId = classId ?? 0, IsActive = true });
    }

    // POST: Sections/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("ClassId,SectionName")] Section model)
    {
        ModelState.Remove(nameof(Section.Class));
        model.IsActive = true;   // a new section is always active
        model.SectionName = (model.SectionName ?? string.Empty).Trim();

        if (model.ClassId <= 0 || !await _context.Classes.AnyAsync(c => c.ClassId == model.ClassId))
        {
            ModelState.AddModelError(nameof(model.ClassId), "Select a valid class.");
        }

        if (string.IsNullOrWhiteSpace(model.SectionName))
        {
            ModelState.AddModelError(nameof(model.SectionName), "Section name is required.");
        }
        else if (model.SectionName.Length > 30)
        {
            ModelState.AddModelError(nameof(model.SectionName), "Section name cannot exceed 30 characters.");
        }
        else if (await _context.Sections.AnyAsync(s => s.ClassId == model.ClassId && s.SectionName.ToLower() == model.SectionName.ToLower()))
        {
            ModelState.AddModelError(nameof(model.SectionName), "This section already exists for the selected class.");
        }

        if (ModelState.IsValid)
        {
            _context.Sections.Add(model);
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = $"Section '{model.SectionName}' created successfully.";
            return RedirectToAction(nameof(Index), new { classId = model.ClassId });
        }

        ViewBag.Classes = await GetClassSelectListAsync();
        return View(model);
    }

    // GET: Sections/Edit/5
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null) return NotFound();

        var section = await _context.Sections.FindAsync(id);
        if (section == null) return NotFound();

        ViewBag.Classes = await GetClassSelectListAsync();
        return View(section);
    }

    // POST: Sections/Edit/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, [Bind("SectionId,ClassId,SectionName,IsActive")] Section model)
    {
        if (id != model.SectionId) return NotFound();

        ModelState.Remove(nameof(Section.Class));
        model.SectionName = (model.SectionName ?? string.Empty).Trim();

        if (model.ClassId <= 0 || !await _context.Classes.AnyAsync(c => c.ClassId == model.ClassId))
        {
            ModelState.AddModelError(nameof(model.ClassId), "Select a valid class.");
        }

        if (string.IsNullOrWhiteSpace(model.SectionName))
        {
            ModelState.AddModelError(nameof(model.SectionName), "Section name is required.");
        }
        else if (model.SectionName.Length > 30)
        {
            ModelState.AddModelError(nameof(model.SectionName), "Section name cannot exceed 30 characters.");
        }
        else if (await _context.Sections.AnyAsync(s => s.SectionId != id && s.ClassId == model.ClassId && s.SectionName.ToLower() == model.SectionName.ToLower()))
        {
            ModelState.AddModelError(nameof(model.SectionName), "Another section with this name already exists in the selected class.");
        }

        if (ModelState.IsValid)
        {
            var existing = await _context.Sections.FindAsync(id);
            if (existing == null) return NotFound();

            existing.ClassId = model.ClassId;
            existing.SectionName = model.SectionName;
            existing.IsActive = true;
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"Section '{existing.SectionName}' updated successfully.";
            return RedirectToAction(nameof(Index), new { classId = existing.ClassId });
        }

        ViewBag.Classes = await GetClassSelectListAsync();
        return View(model);
    }

    // GET: Sections/Delete/5
    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null) return NotFound();

        var section = await _context.Sections
            .Include(s => s.Class)
            .FirstOrDefaultAsync(s => s.SectionId == id);
        if (section == null) return NotFound();

        ViewBag.HasDependencies = await HasDependenciesAsync(section.SectionId);
        return View(section);
    }

    // POST: Sections/Delete/5
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var section = await _context.Sections.FindAsync(id);
        if (section == null) return RedirectToAction(nameof(Index));

        if (await HasDependenciesAsync(id))
        {
            TempData["ErrorMessage"] = $"Section '{section.SectionName}' cannot be deleted because it is used by enrollments, assessments, diary entries, or teacher assignments.";
            return RedirectToAction(nameof(Delete), new { id });
        }

        var classId = section.ClassId;
        _context.Sections.Remove(section);
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"Section '{section.SectionName}' deleted successfully.";
        return RedirectToAction(nameof(Index), new { classId });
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

    private async Task<bool> HasDependenciesAsync(int sectionId)
    {
        return await _context.StudentEnrollments.AnyAsync(x => x.SectionId == sectionId)
            || await _context.Assessments.AnyAsync(x => x.SectionId == sectionId)
            || await _context.DiaryEntries.AnyAsync(x => x.SectionId == sectionId)
            || await _context.TeacherAssignments.AnyAsync(x => x.SectionId == sectionId);
    }
}
