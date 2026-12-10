using BachpanSchool.Authorization;
using BachpanSchool.Data;

using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using BachpanSchool.Models;

namespace BachpanSchool.Areas.Teachers.Controllers
{
    [Area("Teachers")]
    [AdminOnlyWrites]  // only ADMIN may add / edit / delete here
    public class TeachersController : Controller
    {
        private readonly SchoolDbContext _context;

        public TeachersController(SchoolDbContext context)
        {
            _context = context;
        }

        // GET: Teachers
        public async Task<IActionResult> Index()
        {
            return View(await _context.Teachers.ToListAsync());
        }

        // GET: Teachers/Details/5
        public async Task<IActionResult> Details(long? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var teacher = await _context.Teachers
                .FirstOrDefaultAsync(m => m.TeacherId == id);

            if (teacher == null)
            {
                return NotFound();
            }

            return View(teacher);
        }

        // GET: Teachers/Create
        public IActionResult Create()
        {
            var teacher = new Teacher
            {
                MonthlySalary = 0,
                AttendanceBonus = 0,
                ResignationPenalty = 0,
                JoiningDate = DateOnly.FromDateTime(DateTime.Today),
                CurrentStatus = "ACTIVE"
            };

            return View(teacher);
        }

        // POST: Teachers/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            [Bind("TeacherCode,TeacherName,FatherName,Address,Phone,Cnic,MonthlySalary,AttendanceBonus,ResignationPenalty,JoiningDate")]
            Teacher teacher)
        {
            // Set default employment status.
            // Status changes will be handled through Teacher Status History.
            teacher.CurrentStatus = "ACTIVE";

            // Remove unnecessary spaces.
            teacher.TeacherCode = teacher.TeacherCode?.Trim() ?? "";
            teacher.Cnic = teacher.Cnic?.Trim();

            // Financial validation
            ValidateFinancialValues(teacher);

            // Duplicate Teacher Code validation
            if (await _context.Teachers.AnyAsync(t =>
                t.TeacherCode == teacher.TeacherCode))
            {
                ModelState.AddModelError(
                    nameof(teacher.TeacherCode),
                    "This Teacher Code already exists.");
            }

            // Duplicate CNIC validation
            if (!string.IsNullOrWhiteSpace(teacher.Cnic))
            {
                if (await _context.Teachers.AnyAsync(t =>
                    t.Cnic == teacher.Cnic))
                {
                    ModelState.AddModelError(
                        nameof(teacher.Cnic),
                        "A teacher with this CNIC already exists.");
                }
            }

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Teachers.Add(teacher);
                    await _context.SaveChangesAsync();

                    TempData["Success"] = "Teacher added successfully.";

                    return RedirectToAction(nameof(Index));
                }
                catch (DbUpdateException)
                {
                    ModelState.AddModelError(
                        "",
                        "Unable to save the teacher. The Teacher Code or CNIC may already exist. Please check your information and try again.");
                }
            }

            return View(teacher);
        }

        // GET: Teachers/Edit/5
        public async Task<IActionResult> Edit(long? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var teacher = await _context.Teachers.FindAsync(id);

            if (teacher == null)
            {
                return NotFound();
            }

            return View(teacher);
        }

        // POST: Teachers/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            long id,
            [Bind("TeacherId,TeacherCode,TeacherName,FatherName,Address,Phone,Cnic,MonthlySalary,AttendanceBonus,ResignationPenalty,JoiningDate")]
            Teacher teacher)
        {
            if (id != teacher.TeacherId)
            {
                return NotFound();
            }

            var existingTeacher = await _context.Teachers.FindAsync(id);

            if (existingTeacher == null)
            {
                return NotFound();
            }

            // Preserve the actual employment status.
            // It cannot be changed directly through this form.
            teacher.CurrentStatus = existingTeacher.CurrentStatus;

            // Remove unnecessary spaces.
            teacher.TeacherCode = teacher.TeacherCode?.Trim() ?? "";
            teacher.Cnic = teacher.Cnic?.Trim();

            // Financial validation
            ValidateFinancialValues(teacher);

            // Duplicate Teacher Code validation
            if (await _context.Teachers.AnyAsync(t =>
                t.TeacherCode == teacher.TeacherCode &&
                t.TeacherId != id))
            {
                ModelState.AddModelError(
                    nameof(teacher.TeacherCode),
                    "This Teacher Code already belongs to another teacher.");
            }

            // Duplicate CNIC validation
            if (!string.IsNullOrWhiteSpace(teacher.Cnic))
            {
                if (await _context.Teachers.AnyAsync(t =>
                    t.Cnic == teacher.Cnic &&
                    t.TeacherId != id))
                {
                    ModelState.AddModelError(
                        nameof(teacher.Cnic),
                        "This CNIC already belongs to another teacher.");
                }
            }

            if (ModelState.IsValid)
            {
                try
                {
                    // Update only editable properties.
                    existingTeacher.TeacherCode = teacher.TeacherCode;
                    existingTeacher.TeacherName = teacher.TeacherName;
                    existingTeacher.FatherName = teacher.FatherName;
                    existingTeacher.Address = teacher.Address;
                    existingTeacher.Phone = teacher.Phone;
                    existingTeacher.Cnic = teacher.Cnic;
                    existingTeacher.MonthlySalary = teacher.MonthlySalary;
                    existingTeacher.AttendanceBonus = teacher.AttendanceBonus;
                    existingTeacher.ResignationPenalty = teacher.ResignationPenalty;
                    existingTeacher.JoiningDate = teacher.JoiningDate;

                    // CurrentStatus is deliberately not updated here.

                    await _context.SaveChangesAsync();

                    TempData["Success"] = "Teacher updated successfully.";

                    return RedirectToAction(nameof(Index));
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!TeacherExists(teacher.TeacherId))
                    {
                        return NotFound();
                    }

                    ModelState.AddModelError(
                        "",
                        "This teacher was modified by another user. Please reload the page and try again.");
                }
                catch (DbUpdateException)
                {
                    ModelState.AddModelError(
                        "",
                        "Unable to update the teacher. Please check the information and try again.");
                }
            }

            return View(teacher);
        }

        // GET: Teachers/Delete/5
        public async Task<IActionResult> Delete(long? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var teacher = await _context.Teachers
                .FirstOrDefaultAsync(m => m.TeacherId == id);

            if (teacher == null)
            {
                return NotFound();
            }

            return View(teacher);
        }

        // POST: Teachers/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(long id)
        {
            var teacher = await _context.Teachers.FindAsync(id);

            if (teacher == null)
            {
                return NotFound();
            }

            // Check whether related records exist.
            bool hasAssignments = await _context.Entry(teacher)
                .Collection(t => t.TeacherAssignments)
                .Query()
                .AnyAsync();

            bool hasAttendance = await _context.Entry(teacher)
                .Collection(t => t.TeacherAttendances)
                .Query()
                .AnyAsync();

            bool hasPayroll = await _context.Entry(teacher)
                .Collection(t => t.TeacherPayrolls)
                .Query()
                .AnyAsync();

            bool hasStatusHistory = await _context.Entry(teacher)
                .Collection(t => t.TeacherStatusHistories)
                .Query()
                .AnyAsync();

            bool hasDiaryEntries = await _context.Entry(teacher)
                .Collection(t => t.DiaryEntries)
                .Query()
                .AnyAsync();

            bool hasUsers = await _context.Entry(teacher)
                .Collection(t => t.Users)
                .Query()
                .AnyAsync();

            if (hasAssignments || hasAttendance || hasPayroll ||
                hasStatusHistory || hasDiaryEntries || hasUsers)
            {
                TempData["Error"] =
                    "This teacher cannot be deleted because related records exist. You can change the teacher's employment status instead.";

                return RedirectToAction(nameof(Index));
            }

            try
            {
                _context.Teachers.Remove(teacher);
                await _context.SaveChangesAsync();

                TempData["Success"] = "Teacher deleted successfully.";
            }
            catch (DbUpdateException)
            {
                TempData["Error"] =
                    "Unable to delete this teacher because related records exist.";
            }

            return RedirectToAction(nameof(Index));
        }

        // Validate salary, bonus and penalty
        private void ValidateFinancialValues(Teacher teacher)
        {
            if (teacher.MonthlySalary < 0)
            {
                ModelState.AddModelError(
                    nameof(teacher.MonthlySalary),
                    "Monthly salary cannot be negative.");
            }

            if (teacher.AttendanceBonus < 0)
            {
                ModelState.AddModelError(
                    nameof(teacher.AttendanceBonus),
                    "Attendance bonus cannot be negative.");
            }

            if (teacher.ResignationPenalty < 0)
            {
                ModelState.AddModelError(
                    nameof(teacher.ResignationPenalty),
                    "Resignation penalty cannot be negative.");
            }
        }

        // Check if teacher exists
        private bool TeacherExists(long id)
        {
            return _context.Teachers.Any(e => e.TeacherId == id);
        }
    }
}
