using BachpanSchool.Data;
using BachpanSchool.Authorization;

using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using BachpanSchool.Models;

namespace BachpanSchool.Areas.Teachers.Controllers
{
    [Area("Teachers")]
    [AdminOnlyWrites]  // teacher details are changed by the Admin only
    public class TeacherAssignmentsController : Controller
    {
        private readonly SchoolDbContext _context;

        public TeacherAssignmentsController(SchoolDbContext context)
        {
            _context = context;
        }

        // GET: TeacherAssignments
        public async Task<IActionResult> Index()
        {
            var assignments = await _context.TeacherAssignments
                .Include(t => t.AcademicYear)
                .Include(t => t.Class)
                .Include(t => t.Section)
                .Include(t => t.Subject)
                .Include(t => t.Teacher)
                .ToListAsync();

            return View(assignments);
        }

        // GET: TeacherAssignments/Details/5
        public async Task<IActionResult> Details(long? id)
        {
            if (id == null)
                return NotFound();

            var teacherAssignment = await _context.TeacherAssignments
                .Include(t => t.AcademicYear)
                .Include(t => t.Class)
                .Include(t => t.Section)
                .Include(t => t.Subject)
                .Include(t => t.Teacher)
                .FirstOrDefaultAsync(m => m.AssignmentId == id);

            if (teacherAssignment == null)
                return NotFound();

            return View(teacherAssignment);
        }

        // Populate dropdowns
        // Only ACTIVE teachers can be selected for assignments.
        private void PopulateDropdowns(TeacherAssignment? assignment = null)
        {
            var teachers = _context.Teachers
                .Where(t => t.CurrentStatus != null &&
                            t.CurrentStatus.ToUpper() == "ACTIVE")
                .OrderBy(t => t.TeacherName)
                .Select(t => new
                {
                    t.TeacherId,
                    DisplayName = t.TeacherName + " (" + t.TeacherCode + ")"
                })
                .ToList();

            ViewData["TeacherId"] = new SelectList(
                teachers,
                "TeacherId",
                "DisplayName",
                assignment?.TeacherId
            );

            ViewData["AcademicYearId"] = new SelectList(
                _context.AcademicYears.OrderBy(a => a.YearName).ToList(),
                "AcademicYearId",
                "YearName",
                assignment?.AcademicYearId
            );

            ViewData["ClassId"] = new SelectList(
                _context.Classes.OrderBy(c => c.DisplayOrder).ToList(),
                "ClassId",
                "ClassName",
                assignment?.ClassId
            );

            // sections and subjects of the selected class only (filled by the class picker on the page)
            ViewData["SectionId"] = new SelectList(
                _context.Sections.Where(s => assignment != null && s.ClassId == assignment.ClassId && s.IsActive)
                    .OrderBy(s => s.SectionName).ToList(),
                "SectionId",
                "SectionName",
                assignment?.SectionId
            );

            var classSubjectIds = assignment == null ? new List<int>() : ClassSubjectIds(assignment.ClassId);
            if (assignment != null && assignment.SubjectId > 0 && !classSubjectIds.Contains(assignment.SubjectId))
                classSubjectIds.Add(assignment.SubjectId);   // keep the saved subject visible when editing
            ViewData["SubjectId"] = new SelectList(
                _context.Subjects.Where(s => classSubjectIds.Contains(s.SubjectId)).OrderBy(s => s.SubjectName).ToList(),
                "SubjectId",
                "SubjectName",
                assignment?.SubjectId
            );
        }

        // Active subjects taught in a class (Student Dashboard -> Subjects)
        private List<int> ClassSubjectIds(int classId) =>
            _context.ClassSubjects
                .Where(cs => cs.ClassId == classId && cs.IsActive && cs.Subject.IsActive)
                .Select(cs => cs.SubjectId)
                .ToList();

        // GET: TeacherAssignments/ClassOptions?classId=3  -> sections and subjects of that class
        [HttpGet]
        public async Task<IActionResult> ClassOptions(int classId)
        {
            var sections = await _context.Sections
                .Where(s => s.ClassId == classId && s.IsActive)
                .OrderBy(s => s.SectionName)
                .Select(s => new { value = s.SectionId, text = s.SectionName })
                .ToListAsync();
            var subjects = await _context.ClassSubjects
                .Where(cs => cs.ClassId == classId && cs.IsActive && cs.Subject.IsActive)
                .OrderBy(cs => cs.Subject.SubjectName)
                .Select(cs => new { value = cs.SubjectId, text = cs.Subject.SubjectName })
                .ToListAsync();
            return Json(new { sections, subjects });
        }

        // The section must belong to the class; on create the subject must be one of the class's subjects.
        private void ValidateClassScope(TeacherAssignment a, int? originalSubjectId = null)
        {
            if (a.SectionId.HasValue && !_context.Sections.Any(s => s.SectionId == a.SectionId && s.ClassId == a.ClassId))
            {
                ModelState.AddModelError("SectionId", "This section does not belong to the selected class.");
            }
            if (a.SubjectId > 0 && a.SubjectId != originalSubjectId && !ClassSubjectIds(a.ClassId).Contains(a.SubjectId))
            {
                ModelState.AddModelError("SubjectId", "This subject is not taught in the selected class.");
            }
        }

        // Verify that the selected teacher exists and is ACTIVE.
        private async Task ValidateActiveTeacher(long teacherId)
        {
            var teacher = await _context.Teachers
                .AsNoTracking()
                .FirstOrDefaultAsync(t => t.TeacherId == teacherId);

            if (teacher == null)
            {
                ModelState.AddModelError(
                    "TeacherId",
                    "The selected teacher does not exist."
                );

                return;
            }

            if (!string.Equals(
                teacher.CurrentStatus?.Trim(),
                "ACTIVE",
                StringComparison.OrdinalIgnoreCase))
            {
                ModelState.AddModelError(
                    "TeacherId",
                    "This teacher is not ACTIVE. Only active teachers can be assigned."
                );
            }
        }

        // Remove navigation properties from validation
        private void RemoveNavigationValidation()
        {
            ModelState.Remove("AcademicYear");
            ModelState.Remove("Class");
            ModelState.Remove("Section");
            ModelState.Remove("Subject");
            ModelState.Remove("Teacher");
        }

        // Validate assignment dates
        private void ValidateAssignmentDates(TeacherAssignment assignment)
        {
            if (assignment.EndDate.HasValue &&
                assignment.EndDate.Value < assignment.StartDate)
            {
                ModelState.AddModelError(
                    "EndDate",
                    "End Date cannot be earlier than Start Date."
                );
            }
        }

        // Check whether another teacher already has this class,
        // section and subject during an overlapping date period.
        private async Task ValidateAssignmentConflict(
            TeacherAssignment assignment,
            long? excludeAssignmentId = null)
        {
            var conflictingAssignment = await _context.TeacherAssignments
                .AsNoTracking()
                .AnyAsync(existing =>

                    existing.AcademicYearId == assignment.AcademicYearId &&

                    existing.ClassId == assignment.ClassId &&

                    existing.SectionId == assignment.SectionId &&

                    existing.SubjectId == assignment.SubjectId &&

                    (!excludeAssignmentId.HasValue ||
                     existing.AssignmentId != excludeAssignmentId.Value) &&

                    (!assignment.EndDate.HasValue ||
                     existing.StartDate <= assignment.EndDate.Value) &&

                    (!existing.EndDate.HasValue ||
                     existing.EndDate.Value >= assignment.StartDate)
                );

            if (conflictingAssignment)
            {
                ModelState.AddModelError(
                    "",
                    "This subject is already assigned to another teacher " +
                    "for this class and section during the selected dates. " +
                    "Please choose another teacher, section, subject, or date range."
                );
            }
        }

        // GET: TeacherAssignments/Create
        public IActionResult Create()
        {
            PopulateDropdowns();
            return View();
        }

        // POST: TeacherAssignments/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            [Bind("TeacherId,AcademicYearId,ClassId,SectionId,SubjectId,StartDate,EndDate")]
            TeacherAssignment teacherAssignment)
        {
            RemoveNavigationValidation();

            ValidateAssignmentDates(teacherAssignment);
            ValidateClassScope(teacherAssignment);

            // Verify that the selected teacher is ACTIVE.
            if (ModelState.IsValid)
            {
                await ValidateActiveTeacher(teacherAssignment.TeacherId);
            }

            // Check duplicate assignments only when previous validation passes.
            if (ModelState.IsValid)
            {
                await ValidateAssignmentConflict(teacherAssignment);
            }

            if (!ModelState.IsValid)
            {
                PopulateDropdowns(teacherAssignment);
                return View(teacherAssignment);
            }

            try
            {
                _context.TeacherAssignments.Add(teacherAssignment);

                await _context.SaveChangesAsync();

                TempData["SuccessMessage"] =
                    "Teacher assignment created successfully.";

                return RedirectToAction(nameof(Index));
            }
            catch (DbUpdateException)
            {
                ModelState.AddModelError(
                    "",
                    "Unable to save Teacher Assignment. Please check the selected records and database constraints."
                );

                PopulateDropdowns(teacherAssignment);
                return View(teacherAssignment);
            }
        }

        // GET: TeacherAssignments/Edit/5
        public async Task<IActionResult> Edit(long? id)
        {
            if (id == null)
                return NotFound();

            var teacherAssignment = await _context.TeacherAssignments
                .FindAsync(id);

            if (teacherAssignment == null)
                return NotFound();

            PopulateDropdowns(teacherAssignment);

            return View(teacherAssignment);
        }

        // POST: TeacherAssignments/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            long id,
            [Bind("AssignmentId,TeacherId,AcademicYearId,ClassId,SectionId,SubjectId,StartDate,EndDate")]
            TeacherAssignment teacherAssignment)
        {
            if (id != teacherAssignment.AssignmentId)
                return NotFound();

            // Load existing database record.
            var existingAssignment = await _context.TeacherAssignments
                .FirstOrDefaultAsync(t => t.AssignmentId == id);

            if (existingAssignment == null)
                return NotFound();

            RemoveNavigationValidation();

            ValidateAssignmentDates(teacherAssignment);
            ValidateClassScope(teacherAssignment,
                existingAssignment.ClassId == teacherAssignment.ClassId ? existingAssignment.SubjectId : null);

            // Verify that the selected teacher is ACTIVE.
            if (ModelState.IsValid)
            {
                await ValidateActiveTeacher(teacherAssignment.TeacherId);
            }

            // Check conflicts while excluding this assignment itself.
            if (ModelState.IsValid)
            {
                await ValidateAssignmentConflict(
                    teacherAssignment,
                    id
                );
            }

            if (!ModelState.IsValid)
            {
                PopulateDropdowns(teacherAssignment);
                return View(teacherAssignment);
            }

            // Update only editable properties.
            existingAssignment.TeacherId = teacherAssignment.TeacherId;
            existingAssignment.AcademicYearId = teacherAssignment.AcademicYearId;
            existingAssignment.ClassId = teacherAssignment.ClassId;
            existingAssignment.SectionId = teacherAssignment.SectionId;
            existingAssignment.SubjectId = teacherAssignment.SubjectId;
            existingAssignment.StartDate = teacherAssignment.StartDate;
            existingAssignment.EndDate = teacherAssignment.EndDate;

            try
            {
                await _context.SaveChangesAsync();

                TempData["SuccessMessage"] =
                    "Teacher assignment updated successfully.";

                return RedirectToAction(nameof(Index));
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!TeacherAssignmentExists(id))
                    return NotFound();

                throw;
            }
            catch (DbUpdateException)
            {
                ModelState.AddModelError(
                    "",
                    "Unable to update Teacher Assignment. Please check the database constraints."
                );

                PopulateDropdowns(teacherAssignment);
                return View(teacherAssignment);
            }
        }

        // GET: TeacherAssignments/Delete/5
        public async Task<IActionResult> Delete(long? id)
        {
            if (id == null)
                return NotFound();

            var teacherAssignment = await _context.TeacherAssignments
                .Include(t => t.AcademicYear)
                .Include(t => t.Class)
                .Include(t => t.Section)
                .Include(t => t.Subject)
                .Include(t => t.Teacher)
                .FirstOrDefaultAsync(m => m.AssignmentId == id);

            if (teacherAssignment == null)
                return NotFound();

            return View(teacherAssignment);
        }

        // POST: TeacherAssignments/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(long id)
        {
            var teacherAssignment = await _context.TeacherAssignments
                .FindAsync(id);

            if (teacherAssignment == null)
                return NotFound();

            try
            {
                _context.TeacherAssignments.Remove(teacherAssignment);

                await _context.SaveChangesAsync();

                return RedirectToAction(nameof(Index));
            }
            catch (DbUpdateException)
            {
                _context.Entry(teacherAssignment).State =
                    EntityState.Detached;

                var assignmentDetails = await _context.TeacherAssignments
                    .AsNoTracking()
                    .Include(t => t.Teacher)
                    .Include(t => t.AcademicYear)
                    .Include(t => t.Class)
                    .Include(t => t.Section)
                    .Include(t => t.Subject)
                    .FirstOrDefaultAsync(t => t.AssignmentId == id);

                if (assignmentDetails == null)
                    return NotFound();

                ModelState.AddModelError(
                    "",
                    "This assignment cannot be deleted because it is referenced by other records. Please check its related records first."
                );

                return View("Delete", assignmentDetails);
            }
        }

        // Check whether assignment exists
        private bool TeacherAssignmentExists(long id)
        {
            return _context.TeacherAssignments
                .Any(e => e.AssignmentId == id);
        }
    }
}
