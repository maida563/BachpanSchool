using BachpanSchool.Authorization;
using BachpanSchool.Data;
using BachpanSchool.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace BachpanSchool.Areas.Students.Controllers;

[Area("Students")]
[AdminOnlyWrites]  // only ADMIN may add / edit / delete here

public class StudentAttendancesController : Controller
{
    // "LATE" removed from the status menu (old LATE records still display)
    private static readonly string[] AllowedStatuses = ["PRESENT", "ABSENT", "LEAVE"];
    private readonly SchoolDbContext _context;

    public StudentAttendancesController(SchoolDbContext context)
    {
        _context = context;
    }

    // GET: StudentAttendances
    public async Task<IActionResult> Index(
        int? academicYearId,
        int? classId,
        int? sectionId,
        DateOnly? attendanceDate,
        DateTime? attendanceMonth,
        string? status,
        string? rollNo,
        string? search,
        DateOnly? startDate,
        DateOnly? endDate)
    {
        // Date range filter: if the dates were entered the wrong way round, swap them
        if (startDate.HasValue && endDate.HasValue && startDate > endDate)
        {
            (startDate, endDate) = (endDate, startDate);
        }

        var query = _context.StudentAttendances
            .Include(a => a.Enrollment)
                .ThenInclude(e => e.Student)
            .Include(a => a.Enrollment)
                .ThenInclude(e => e.Class)
            .Include(a => a.Enrollment)
                .ThenInclude(e => e.Section)
            .Include(a => a.Enrollment)
                .ThenInclude(e => e.AcademicYear)
            .Include(a => a.RecordedByNavigation)
            .AsQueryable();

        if (academicYearId.HasValue)
        {
            query = query.Where(a => a.Enrollment.AcademicYearId == academicYearId.Value);
        }

        if (classId.HasValue)
        {
            query = query.Where(a => a.Enrollment.ClassId == classId.Value);
        }

        if (sectionId.HasValue)
        {
            query = query.Where(a => a.Enrollment.SectionId == sectionId.Value);
        }

        if (attendanceDate.HasValue)
        {
            query = query.Where(a => a.AttendanceDate == attendanceDate.Value);
        }

        if (startDate.HasValue)
        {
            query = query.Where(a => a.AttendanceDate >= startDate.Value);
        }

        if (endDate.HasValue)
        {
            query = query.Where(a => a.AttendanceDate <= endDate.Value);
        }

        if (attendanceMonth.HasValue)
        {
            query = query.Where(a => a.AttendanceDate.Month == attendanceMonth.Value.Month && a.AttendanceDate.Year == attendanceMonth.Value.Year);
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            query = query.Where(a => a.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(rollNo))
        {
            var r = rollNo.Trim().ToLower();
            query = query.Where(a =>
                (a.Enrollment.RollNo != null && a.Enrollment.RollNo.ToLower() == r) ||
                a.Enrollment.Student.RollNo.ToLower() == r);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            var termDigits = new string(term.Where(char.IsDigit).ToArray());
            var useDigits = termDigits.Length >= 4;
            query = query.Where(a =>
                (a.Enrollment.Student.CnicBform != null && a.Enrollment.Student.CnicBform.ToLower().Contains(term)) ||
                (useDigits && a.Enrollment.Student.CnicBform != null && a.Enrollment.Student.CnicBform.Replace("-", "").Contains(termDigits)) ||
                a.Enrollment.Student.StudentName.ToLower().Contains(term) ||
                a.Enrollment.Student.AdmissionNo.ToLower().Contains(term) ||
                (a.Enrollment.RollNo != null && a.Enrollment.RollNo.ToLower().Contains(term)) ||
                a.Enrollment.Student.RollNo.ToLower().Contains(term));
        }

        var items = await query
            .OrderByDescending(a => a.AttendanceDate)
            .ThenBy(a => a.Enrollment.Class.DisplayOrder)
            .ThenBy(a => a.Enrollment.RollNo ?? a.Enrollment.Student.RollNo)
            .ToListAsync();

        var model = new StudentAttendanceIndexViewModel
        {
            AcademicYearId = academicYearId,
            ClassId = classId,
            SectionId = sectionId,
            AttendanceDate = attendanceDate,
            AttendanceMonth = attendanceMonth,
            StartDate = startDate,
            EndDate = endDate,
            Status = status,
            RollNo = rollNo,
            Search = search,
            Records = items.Select(a => new StudentAttendanceRecordItem
            {
                Attendance = a,
                Enrollment = a.Enrollment,
                Student = a.Enrollment.Student,
                ClassName = a.Enrollment.Class.ClassName,
                SectionName = a.Enrollment.Section?.SectionName ?? "-",
                YearName = a.Enrollment.AcademicYear.YearName,
                RecordedByUsername = a.RecordedByNavigation?.Username ?? "-"
            }).ToList()
        };

        await PopulateFilterDropdownsAsync(model.AcademicYears, model.Classes, model.Sections, model.Statuses, classId);
        return View(model);
    }

    // GET: StudentAttendances/GetSections?classId=1
    [HttpGet]
    public async Task<IActionResult> GetSections(int classId)
    {
        var sections = await _context.Sections
            .Where(s => s.ClassId == classId && s.IsActive)
            .OrderBy(s => s.SectionName)
            .Select(s => new
            {
                sectionId = s.SectionId,
                sectionName = s.SectionName
            })
            .ToListAsync();

        return Json(sections);
    }

    // GET: StudentAttendances/Mark
    [HttpGet]
    public async Task<IActionResult> Mark(int? academicYearId, int? classId, int? sectionId, DateOnly? attendanceDate)
    {
        var selectedDate = attendanceDate ?? DateOnly.FromDateTime(DateTime.Today);

        var academicYearQuerySubmitted = Request != null && Request.Query.ContainsKey("AcademicYearId");
        if (!academicYearId.HasValue && !classId.HasValue && !academicYearQuerySubmitted)
        {
            academicYearId = await _context.AcademicYears
                .Where(y => y.IsCurrent)
                .Select(y => (int?)y.AcademicYearId)
                .FirstOrDefaultAsync();
        }

        var model = new MarkAttendanceViewModel
        {
            AcademicYearId = academicYearId,
            ClassId = classId,
            SectionId = sectionId,
            AttendanceDate = selectedDate
        };

        await PopulateFilterDropdownsAsync(model.AcademicYears, model.Classes, model.Sections, null, classId);
        model.Users = await GetActiveUsersSelectListAsync();

        if (classId.HasValue)
        {
            var enrollmentsQuery = _context.StudentEnrollments
                .Include(e => e.Student)
                .Include(e => e.Class)
                .Include(e => e.Section)
                .Include(e => e.AcademicYear)
                .Where(e => e.ClassId == classId.Value
                            && e.Status.ToUpper() == "ACTIVE");

            if (academicYearId.HasValue)
            {
                enrollmentsQuery = enrollmentsQuery.Where(e => e.AcademicYearId == academicYearId.Value);
            }

            if (sectionId.HasValue)
            {
                enrollmentsQuery = enrollmentsQuery.Where(e => e.SectionId == sectionId.Value);
            }

            var enrollments = await enrollmentsQuery
                .OrderBy(e => e.Student.RollNo)
                .ThenBy(e => e.Student.StudentName)
                .ToListAsync();

            var enrollmentIds = enrollments.Select(e => e.EnrollmentId).ToList();
            var existingMap = await _context.StudentAttendances
                .Where(a => enrollmentIds.Contains(a.EnrollmentId) && a.AttendanceDate == selectedDate)
                .ToDictionaryAsync(a => a.EnrollmentId);

            model.Entries = enrollments.Select(e =>
            {
                existingMap.TryGetValue(e.EnrollmentId, out var existing);
                return new MarkAttendanceEntryViewModel
                {
                    EnrollmentId = e.EnrollmentId,
                    StudentId = e.StudentId,
                    AdmissionNo = e.Student.AdmissionNo,
                    RollNo = e.Student.RollNo,
                    StudentName = e.Student.StudentName,
                    FatherName = e.Student.FatherName,
                    ClassName = e.Class.ClassName,
                    SectionName = e.Section?.SectionName ?? "-",
                    YearName = e.AcademicYear.YearName,
                    ExistingAttendanceId = existing?.AttendanceId,
                    AlreadyMarked = existing != null,
                    Status = existing?.Status ?? "PRESENT",
                    Remarks = existing?.Remarks
                };
            }).ToList();

            if (model.Entries.Count == 0)
            {
                var totalInClass = await _context.StudentEnrollments
                    .CountAsync(e => e.ClassId == classId.Value);
                if (totalInClass > 0)
                {
                    ViewBag.EmptyHint = $"There are {totalInClass} enrollment(s) in this class, but none matched your Academic Year / Section / ACTIVE status filter. Try selecting '-- All Academic Years --' or checking the student's Section and Status.";
                }
            }
        }

        return View(model);
    }

    // POST: StudentAttendances/Mark
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Mark(MarkAttendanceViewModel model)
    {
        if (model.Entries == null || model.Entries.Count == 0)
        {
            ModelState.AddModelError(string.Empty, "No students found to mark attendance.");
        }

        if (ModelState.IsValid && model.Entries != null)
        {
            int? recordedBy = model.RecordedBy.HasValue && model.RecordedBy.Value > 0
                ? model.RecordedBy.Value
                : null;

            await using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                var enrollmentIds = model.Entries.Select(e => e.EnrollmentId).Distinct().ToList();
                var existingMap = await _context.StudentAttendances
                    .Where(a => enrollmentIds.Contains(a.EnrollmentId) && a.AttendanceDate == model.AttendanceDate)
                    .ToDictionaryAsync(a => a.EnrollmentId);

                foreach (var entry in model.Entries)
                {
                    var normalizedStatus = NormalizeStatus(entry.Status);
                    var remarks = string.IsNullOrWhiteSpace(entry.Remarks) ? null : entry.Remarks.Trim();

                    if (existingMap.TryGetValue(entry.EnrollmentId, out var existing))
                    {
                        existing.Status = normalizedStatus;
                        existing.Remarks = remarks;
                        existing.RecordedBy = recordedBy;
                        existing.RecordedAt = DateTime.Now;
                    }
                    else
                    {
                        _context.StudentAttendances.Add(new StudentAttendance
                        {
                            EnrollmentId = entry.EnrollmentId,
                            AttendanceDate = model.AttendanceDate,
                            Status = normalizedStatus,
                            Remarks = remarks,
                            RecordedBy = recordedBy,
                            RecordedAt = DateTime.Now
                        });
                    }
                }

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                TempData["SuccessMessage"] = $"Attendance saved for {model.Entries.Count} student(s) on {model.AttendanceDate:yyyy-MM-dd}.";
                return RedirectToAction(nameof(Index), new
                {
                    academicYearId = model.AcademicYearId,
                    classId = model.ClassId,
                    sectionId = model.SectionId,
                    attendanceDate = model.AttendanceDate.ToString("yyyy-MM-dd")
                });
            }
            catch (DbUpdateException ex)
            {
                await transaction.RollbackAsync();
                ModelState.AddModelError(string.Empty, $"Unable to save attendance: {ex.InnerException?.Message ?? ex.Message}");
            }
        }

        await PopulateFilterDropdownsAsync(model.AcademicYears, model.Classes, model.Sections, null, model.ClassId);
        model.Users = await GetActiveUsersSelectListAsync();
        return View(model);
    }

    // GET: StudentAttendances/Create
    [HttpGet]
    public async Task<IActionResult> Create()
    {
        var model = new StudentAttendanceFormViewModel
        {
            Attendance = new StudentAttendance
            {
                AttendanceDate = DateOnly.FromDateTime(DateTime.Today),
                Status = "PRESENT"
            }
        };

        await PopulateFormDropdownsAsync(model);
        return View(model);
    }

    // POST: StudentAttendances/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(StudentAttendanceFormViewModel model)
    {
        PrepareFormModelState();

        var alreadyExists = await _context.StudentAttendances.AnyAsync(a =>
            a.EnrollmentId == model.Attendance.EnrollmentId &&
            a.AttendanceDate == model.Attendance.AttendanceDate);

        if (alreadyExists)
        {
            ModelState.AddModelError(string.Empty, "Attendance for this student enrollment on the selected date already exists.");
        }

        if (ModelState.IsValid)
        {
            model.Attendance.Status = NormalizeStatus(model.Attendance.Status);
            model.Attendance.Remarks = string.IsNullOrWhiteSpace(model.Attendance.Remarks) ? null : model.Attendance.Remarks.Trim();
            if (model.Attendance.RecordedBy <= 0)
            {
                model.Attendance.RecordedBy = null;
            }
            model.Attendance.RecordedAt = DateTime.Now;

            _context.StudentAttendances.Add(model.Attendance);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Attendance record created successfully.";
            return RedirectToAction(nameof(Index));
        }

        await PopulateFormDropdownsAsync(model);
        return View(model);
    }

    // GET: StudentAttendances/Details/5
    [HttpGet]
    public async Task<IActionResult> Details(long? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var model = await BuildFormViewModelAsync(id.Value);
        if (model == null)
        {
            return NotFound();
        }

        return View(model);
    }

    // GET: StudentAttendances/Edit/5
    [HttpGet]
    public async Task<IActionResult> Edit(long? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var model = await BuildFormViewModelAsync(id.Value);
        if (model == null)
        {
            return NotFound();
        }

        await PopulateFormDropdownsAsync(model);
        return View(model);
    }

    // POST: StudentAttendances/Edit/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(long id, StudentAttendanceFormViewModel model)
    {
        if (id != model.Attendance.AttendanceId)
        {
            return NotFound();
        }

        // Get actual attendance and enrollment from database
        var exist = await _context.StudentAttendances
            .Include(a => a.Enrollment)
            .FirstOrDefaultAsync(a => a.AttendanceId == id);

        if (exist == null)
        {
            return NotFound();
        }

        // Check actual student enrollment status
        if (exist.Enrollment?.Status?.Trim().Equals("DROPPED", StringComparison.OrdinalIgnoreCase) == true ||
    exist.Enrollment?.Status?.Trim().Equals("Graduated", StringComparison.OrdinalIgnoreCase) == true ||
    exist.Enrollment?.Status?.Trim().Equals("LEFT", StringComparison.OrdinalIgnoreCase) == true)
        {
            TempData["ErrorMessage"] =
                "Attendance cannot be updated because the student's status is Dropped/Left/Graduated.";

            return RedirectToAction(nameof(Index));
        }

        PrepareFormModelState();

        var duplicateExists = await _context.StudentAttendances.AnyAsync(a =>
            a.AttendanceId != id &&
            a.EnrollmentId == model.Attendance.EnrollmentId &&
            a.AttendanceDate == model.Attendance.AttendanceDate);

        if (duplicateExists)
        {
            ModelState.AddModelError(string.Empty, "Another attendance record already exists for this enrollment on the selected date.");
        }

        if (ModelState.IsValid)
        {
            var existing = await _context.StudentAttendances.FindAsync(id);
            if (existing == null)
            {
                return NotFound();
            }

            existing.EnrollmentId = model.Attendance.EnrollmentId;
            existing.AttendanceDate = model.Attendance.AttendanceDate;
            existing.Status = NormalizeStatus(model.Attendance.Status);
            existing.Remarks = string.IsNullOrWhiteSpace(model.Attendance.Remarks) ? null : model.Attendance.Remarks.Trim();
            existing.RecordedBy = model.Attendance.RecordedBy > 0 ? model.Attendance.RecordedBy : null;
            existing.RecordedAt = DateTime.Now;

            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Attendance record updated successfully.";
            return RedirectToAction(nameof(Index));
        }

        var loaded = await BuildFormViewModelAsync(id);
        if (loaded != null)
        {
            model.Student = loaded.Student;
            model.Class = loaded.Class;
            model.Section = loaded.Section;
            model.AcademicYear = loaded.AcademicYear;
        }
        await PopulateFormDropdownsAsync(model);
        return View(model);
    }

    // GET: StudentAttendances/Delete/5
    [HttpGet]
    public async Task<IActionResult> Delete(long? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var model = await BuildFormViewModelAsync(id.Value);
        if (model == null)
        {
            return NotFound();
        }

        return View(model);
    }

    // POST: StudentAttendances/Delete/5
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(long id)
    {
        var attendance = await _context.StudentAttendances.FindAsync(id);
        if (attendance != null)
        {
            _context.StudentAttendances.Remove(attendance);
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Attendance record deleted.";
        }

        return RedirectToAction(nameof(Index));
    }

    private async Task<StudentAttendanceFormViewModel?> BuildFormViewModelAsync(long attendanceId)
    {
        var attendance = await _context.StudentAttendances
            .Include(a => a.Enrollment)
                .ThenInclude(e => e.Student)
            .Include(a => a.Enrollment)
                .ThenInclude(e => e.Class)
            .Include(a => a.Enrollment)
                .ThenInclude(e => e.Section)
            .Include(a => a.Enrollment)
                .ThenInclude(e => e.AcademicYear)
            .Include(a => a.RecordedByNavigation)
            .FirstOrDefaultAsync(a => a.AttendanceId == attendanceId);

        if (attendance == null)
        {
            return null;
        }

        return new StudentAttendanceFormViewModel
        {
            Attendance = attendance,
            Enrollment = attendance.Enrollment,
            Student = attendance.Enrollment.Student,
            Class = attendance.Enrollment.Class,
            Section = attendance.Enrollment.Section,
            AcademicYear = attendance.Enrollment.AcademicYear,
            RecordedByUsername = attendance.RecordedByNavigation?.Username ?? "-"
        };
    }

    private async Task PopulateFilterDropdownsAsync(
        List<SelectListItem> academicYears,
        List<SelectListItem> classes,
        List<SelectListItem> sections,
        List<SelectListItem>? statuses,
        int? classId)
    {
        academicYears.Clear();
        academicYears.AddRange(await _context.AcademicYears
            .OrderByDescending(y => y.IsCurrent)
            .ThenBy(y => y.YearName)
            .Select(y => new SelectListItem { Value = y.AcademicYearId.ToString(), Text = y.YearName })
            .ToListAsync());

        classes.Clear();
        classes.AddRange(await _context.Classes
            .OrderBy(c => c.DisplayOrder)
            .ThenBy(c => c.ClassName)
            .Select(c => new SelectListItem { Value = c.ClassId.ToString(), Text = c.ClassName })
            .ToListAsync());

        sections.Clear();
        if (classId.HasValue && classId.Value > 0)
        {
            sections.AddRange(await _context.Sections
                .Where(s => s.ClassId == classId.Value && s.IsActive)
                .OrderBy(s => s.SectionName)
                .Select(s => new SelectListItem { Value = s.SectionId.ToString(), Text = s.SectionName })
                .ToListAsync());
        }

        if (statuses != null)
        {
            statuses.Clear();
            statuses.AddRange(AllowedStatuses.Select(s => new SelectListItem { Value = s, Text = s }));
        }
    }

    private async Task PopulateFormDropdownsAsync(StudentAttendanceFormViewModel model)
    {
        model.Enrollments = await _context.StudentEnrollments
            .Include(e => e.Student)
            .Include(e => e.Class)
            .Include(e => e.Section)
            .Include(e => e.AcademicYear)
            .OrderBy(e => e.Class.DisplayOrder)
            .ThenBy(e => e.Student.RollNo)
            .Select(e => new SelectListItem
            {
                Value = e.EnrollmentId.ToString(),
                Text = $"{e.Student.RollNo} - {e.Student.StudentName} ({e.Class.ClassName}{(e.Section != null ? " / " + e.Section.SectionName : "")} - {e.AcademicYear.YearName})"
            })
            .ToListAsync();

        model.Users = await GetActiveUsersSelectListAsync();
        model.Statuses = AllowedStatuses.Select(s => new SelectListItem { Value = s, Text = s }).ToList();
    }

    private Task<List<SelectListItem>> GetActiveUsersSelectListAsync()
    {
        return _context.Users
            .Where(u => u.IsActive)
            .OrderBy(u => u.Username)
            .Select(u => new SelectListItem { Value = u.UserId.ToString(), Text = u.Username })
            .ToListAsync();
    }

    private void PrepareFormModelState()
    {
        string[] nonFormKeys =
        [
            "Attendance.Enrollment",
            "Enrollment.AcademicYear",
            "Enrollment.Class",
            "Enrollment.Student",
            "Enrollment.Status",
            "Enrollment.RollNo",
            "Student.AdmissionNo",
            "Student.StudentName",
            "Student.FatherName",
            "Student.RollNo",
            "Student.Gender",
            "Student.Phone",
            "Student.CurrentStatus",
            "Class.ClassName",
            "AcademicYear.YearName"
        ];

        foreach (var key in nonFormKeys)
        {
            ModelState.Remove(key);
        }
    }

    private static string NormalizeStatus(string? status)
    {
        var upper = (status ?? "PRESENT").Trim().ToUpperInvariant();
        return AllowedStatuses.Contains(upper) ? upper : "PRESENT";
    }
}
