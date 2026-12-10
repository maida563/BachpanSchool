using BachpanSchool.Data;
using BachpanSchool.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BachpanSchool.Areas.Students.Controllers;

[Area("Students")]

public class ClassesController : Controller
{
    private readonly SchoolDbContext _context;

    public ClassesController(SchoolDbContext context)
    {
        _context = context;
    }

    // GET: Classes
    public async Task<IActionResult> Index()
    {
        var items = await _context.Classes
            .OrderBy(c => c.DisplayOrder)
            .ThenBy(c => c.ClassName)
            .Select(c => new ClassSummaryItem
            {
                ClassEntity = c,
                SectionCount = c.Sections.Count(),
                ActiveStudentCount = c.StudentEnrollments.Count(e => e.Status.ToUpper() == "ACTIVE"),
                FeeStructureCount = c.FeeStructures.Count(),
                SubjectCount = _context.ClassSubjects.Count(cs => cs.ClassId == c.ClassId)
            })
            .ToListAsync();

        return View(items);
    }

    // GET: Classes/Subjects?classId=3   (subjects taught in each class)
    public async Task<IActionResult> Subjects(int? classId)
    {
        var classes = await _context.Classes.OrderBy(c => c.DisplayOrder).ThenBy(c => c.ClassName).ToListAsync();
        var selected = classId.HasValue ? classes.FirstOrDefault(c => c.ClassId == classId) : classes.FirstOrDefault();

        var links = await _context.ClassSubjects.Select(cs => new { cs.ClassId, cs.SubjectId, cs.IsActive }).ToListAsync();
        var classOrder = classes.Select((c, i) => new { c.ClassId, i }).ToDictionary(x => x.ClassId, x => x.i);
        var classNames = classes.ToDictionary(c => c.ClassId, c => c.ClassName);

        var vm = new ClassSubjectsViewModel
        {
            ClassId = selected?.ClassId,
            ClassName = selected?.ClassName,
            Classes = classes,
            SubjectCountByClass = links.GroupBy(l => l.ClassId).ToDictionary(g => g.Key, g => g.Count()),
            ClassCountBySubject = links.GroupBy(l => l.SubjectId).ToDictionary(g => g.Key, g => g.Count()),
            AllSubjects = await _context.Subjects.OrderByDescending(s => s.IsActive).ThenBy(s => s.SubjectName).ToListAsync(),
            AssignedSubjectIds = selected == null ? new HashSet<int>()
                : links.Where(l => l.ClassId == selected.ClassId).Select(l => l.SubjectId).ToHashSet(),
            InactiveForClassIds = selected == null ? new HashSet<int>()
                : links.Where(l => l.ClassId == selected.ClassId && !l.IsActive).Select(l => l.SubjectId).ToHashSet(),
            ClassesBySubject = links.GroupBy(l => l.SubjectId).ToDictionary(g => g.Key, g => g
                .OrderBy(l => classOrder.GetValueOrDefault(l.ClassId, int.MaxValue))
                .Select(l => new SubjectClassLink { ClassId = l.ClassId, ClassName = classNames.GetValueOrDefault(l.ClassId, "?"), IsActive = l.IsActive })
                .ToList())
        };
        return View(vm);
    }

    // POST: Classes/SaveSubjects  (tick / untick subjects of one class)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveSubjects(int classId, int[]? subjectIds)
    {
        var cls = await _context.Classes.FindAsync(classId);
        if (cls == null) return NotFound();

        var wanted = (subjectIds ?? Array.Empty<int>()).Distinct().ToHashSet();
        var validIds = await _context.Subjects.Where(s => wanted.Contains(s.SubjectId)).Select(s => s.SubjectId).ToListAsync();
        var existing = await _context.ClassSubjects.Where(cs => cs.ClassId == classId).ToListAsync();

        _context.ClassSubjects.RemoveRange(existing.Where(cs => !validIds.Contains(cs.SubjectId)));
        foreach (var sid in validIds.Where(id => existing.All(cs => cs.SubjectId != id)))
        {
            _context.ClassSubjects.Add(new ClassSubject { ClassId = classId, SubjectId = sid, IsCompulsory = true });
        }
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"{validIds.Count} subject(s) saved for {cls.ClassName}.";
        return RedirectToAction(nameof(Subjects), new { classId });
    }

    // POST: Classes/AddSubject  (create a new subject, optionally add it to a class)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddSubject(string? subjectName, int? classId)
    {
        var name = (subjectName ?? string.Empty).Trim();
        if (name.Length == 0 || name.Length > 100)
        {
            TempData["ErrorMessage"] = "Enter a subject name (up to 100 characters).";
            return RedirectToAction(nameof(Subjects), new { classId });
        }

        var subject = await _context.Subjects.FirstOrDefaultAsync(s => s.SubjectName.ToLower() == name.ToLower());
        if (subject == null)
        {
            subject = new Subject { SubjectName = name, IsActive = true };
            _context.Subjects.Add(subject);
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = $"Subject '{name}' added.";
        }
        else
        {
            if (!subject.IsActive) { subject.IsActive = true; }
            TempData["SuccessMessage"] = $"Subject '{subject.SubjectName}' already exists.";
        }

        if (classId.HasValue && await _context.Classes.AnyAsync(c => c.ClassId == classId)
            && !await _context.ClassSubjects.AnyAsync(cs => cs.ClassId == classId && cs.SubjectId == subject.SubjectId))
        {
            _context.ClassSubjects.Add(new ClassSubject { ClassId = classId.Value, SubjectId = subject.SubjectId, IsCompulsory = true });
            TempData["SuccessMessage"] += " It was added to the selected class.";
        }
        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Subjects), new { classId });
    }

    // POST: Classes/ToggleClassSubject  (activate / deactivate a subject for ONE class only)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleClassSubject(int subjectId, int targetClassId, int? classId)
    {
        var link = await _context.ClassSubjects
            .Include(cs => cs.Subject).Include(cs => cs.Class)
            .FirstOrDefaultAsync(cs => cs.SubjectId == subjectId && cs.ClassId == targetClassId);
        if (link != null)
        {
            link.IsActive = !link.IsActive;
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = $"'{link.Subject?.SubjectName}' is now {(link.IsActive ? "active" : "inactive")} in {link.Class?.ClassName}. Other classes are not affected.";
        }
        return RedirectToAction(nameof(Subjects), new { classId });
    }

    // POST: Classes/ToggleSubject  (activate / deactivate a subject everywhere)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleSubject(int subjectId, int? classId)
    {
        var subject = await _context.Subjects.FindAsync(subjectId);
        if (subject != null)
        {
            subject.IsActive = !subject.IsActive;
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = $"Subject '{subject.SubjectName}' is now {(subject.IsActive ? "active" : "inactive")}.";
        }
        return RedirectToAction(nameof(Subjects), new { classId });
    }

    // GET: Classes/Details/5
    public async Task<IActionResult> Details(int? id)
    {
        if (id == null) return NotFound();

        var item = await _context.Classes
            .Include(c => c.Sections.OrderBy(s => s.SectionName))
            .Include(c => c.FeeStructures)
                .ThenInclude(f => f.AcademicYear)
            .FirstOrDefaultAsync(c => c.ClassId == id);

        if (item == null) return NotFound();

        ViewBag.ActiveStudentCount = await _context.StudentEnrollments
            .CountAsync(e => e.ClassId == item.ClassId && e.Status.ToUpper() == "ACTIVE");

        return View(item);
    }

    // GET: Classes/Create
    public async Task<IActionResult> Create()
    {
        var maxOrder = await _context.Classes.MaxAsync(c => (int?)c.DisplayOrder) ?? 0;
        return View(new Class { DisplayOrder = maxOrder + 1 });
    }

    // POST: Classes/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("ClassName,DisplayOrder")] Class model)
    {
        model.ClassName = (model.ClassName ?? string.Empty).Trim();

        if (string.IsNullOrWhiteSpace(model.ClassName))
        {
            ModelState.AddModelError(nameof(model.ClassName), "Class name is required.");
        }
        else if (model.ClassName.Length > 30)
        {
            ModelState.AddModelError(nameof(model.ClassName), "Class name cannot exceed 30 characters.");
        }
        else if (await _context.Classes.AnyAsync(c => c.ClassName.ToLower() == model.ClassName.ToLower()))
        {
            ModelState.AddModelError(nameof(model.ClassName), "A class with this name already exists.");
        }

        if (ModelState.IsValid)
        {
            _context.Classes.Add(model);
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = $"Class '{model.ClassName}' created successfully.";
            return RedirectToAction(nameof(Index));
        }

        return View(model);
    }

    // GET: Classes/Edit/5
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null) return NotFound();

        var item = await _context.Classes.FindAsync(id);
        return item == null ? NotFound() : View(item);
    }

    // POST: Classes/Edit/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, [Bind("ClassId,ClassName,DisplayOrder")] Class model)
    {
        if (id != model.ClassId) return NotFound();

        model.ClassName = (model.ClassName ?? string.Empty).Trim();

        if (string.IsNullOrWhiteSpace(model.ClassName))
        {
            ModelState.AddModelError(nameof(model.ClassName), "Class name is required.");
        }
        else if (model.ClassName.Length > 30)
        {
            ModelState.AddModelError(nameof(model.ClassName), "Class name cannot exceed 30 characters.");
        }
        else if (await _context.Classes.AnyAsync(c => c.ClassId != id && c.ClassName.ToLower() == model.ClassName.ToLower()))
        {
            ModelState.AddModelError(nameof(model.ClassName), "Another class with this name already exists.");
        }

        if (ModelState.IsValid)
        {
            var existing = await _context.Classes.FindAsync(id);
            if (existing == null) return NotFound();

            existing.ClassName = model.ClassName;
            existing.DisplayOrder = model.DisplayOrder;
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"Class '{existing.ClassName}' updated successfully.";
            return RedirectToAction(nameof(Index));
        }

        return View(model);
    }

    // GET: Classes/Delete/5
    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null) return NotFound();

        var item = await _context.Classes.FirstOrDefaultAsync(c => c.ClassId == id);
        if (item == null) return NotFound();

        ViewBag.HasDependencies = await HasDependenciesAsync(item.ClassId);
        return View(item);
    }

    // POST: Classes/Delete/5
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var item = await _context.Classes.FindAsync(id);
        if (item == null) return RedirectToAction(nameof(Index));

        if (await HasDependenciesAsync(id))
        {
            TempData["ErrorMessage"] = $"Class '{item.ClassName}' cannot be deleted because it has linked sections, enrollments, fee structures, or academic records.";
            return RedirectToAction(nameof(Delete), new { id });
        }

        _context.Classes.Remove(item);
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"Class '{item.ClassName}' deleted successfully.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<bool> HasDependenciesAsync(int classId)
    {
        return await _context.Sections.AnyAsync(x => x.ClassId == classId)
            || await _context.StudentEnrollments.AnyAsync(x => x.ClassId == classId)
            || await _context.FeeStructures.AnyAsync(x => x.ClassId == classId)
            || await _context.Assessments.AnyAsync(x => x.ClassId == classId)
            || await _context.DiaryEntries.AnyAsync(x => x.ClassId == classId)
            || await _context.Products.AnyAsync(x => x.ClassId == classId)
            || await _context.TeacherAssignments.AnyAsync(x => x.ClassId == classId);
    }
}
