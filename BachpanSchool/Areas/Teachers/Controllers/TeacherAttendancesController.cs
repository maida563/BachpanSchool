
using BachpanSchool.Data;
using BachpanSchool.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace schoolmanagement.Controllers
{
    public class TeacherAttendancesController : Controller
    {
        private readonly SchoolDbContext _context;

        public TeacherAttendancesController(SchoolDbContext context)
        {
            _context = context;
        }

        // =========================================================
        // 1. DAILY ATTENDANCE
        // =========================================================

        // GET: TeacherAttendances
        public async Task<IActionResult> Index(DateOnly? date)
        {
            DateOnly selectedDate =
                date ?? DateOnly.FromDateTime(DateTime.Today);

            // Only active teachers who have joined by selected date
            var teachers = await _context.Teachers
                .Where(t =>
                    t.CurrentStatus == "ACTIVE" &&
                    t.JoiningDate <= selectedDate)
                .OrderBy(t => t.TeacherName)
                .ToListAsync();

            var attendanceRecords = await _context.TeacherAttendances
                .Include(a => a.Teacher)
                .Where(a => a.AttendanceDate == selectedDate)
                .ToListAsync();

            var attendanceDictionary = attendanceRecords
                .GroupBy(a => a.TeacherId)
                .ToDictionary(g => g.Key, g => g.First());

            var attendanceRows = new List<TeacherAttendance>();

            foreach (var teacher in teachers)
            {
                if (attendanceDictionary.TryGetValue(
                    teacher.TeacherId, out var existingAttendance))
                {
                    attendanceRows.Add(existingAttendance);
                }
                else
                {
                    attendanceRows.Add(new TeacherAttendance
                    {
                        TeacherId = teacher.TeacherId,
                        AttendanceDate = selectedDate,
                        Teacher = teacher,
                        Status = "",
                        Remarks = ""
                    });
                }
            }

            ViewBag.PresentCount = attendanceRows.Count(
                a => a.Status == "PRESENT");

            ViewBag.AbsentCount = attendanceRows.Count(
                a => a.Status == "ABSENT");

            ViewBag.LeaveCount = attendanceRows.Count(
                a => a.Status == "LEAVE");

            ViewBag.TotalTeachers = teachers.Count;

            ViewBag.AttendanceDate = selectedDate.ToString("yyyy-MM-dd");
            ViewBag.SelectedDate = selectedDate.ToString("yyyy-MM-dd");

            return View(attendanceRows);
        }

        // =========================================================
        // 2. SAVE DAILY ATTENDANCE
        // =========================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveAttendance(
            DateOnly attendanceDate,
            List<long> teacherIds,
            List<string> statuses,
            List<string> remarks)
        {
            if (teacherIds == null || statuses == null ||
                teacherIds.Count == 0 ||
                teacherIds.Count != statuses.Count)
            {
                TempData["ErrorMessage"] =
                    "Attendance information is incomplete.";

                return RedirectToAction(nameof(Index),
                    new { date = attendanceDate });
            }

            var allowedStatuses = new[]
            {
                "PRESENT",
                "ABSENT",
                "LEAVE"
            };

            foreach (var status in statuses)
            {
                if (!allowedStatuses.Contains(
                    status?.Trim().ToUpperInvariant()))
                {
                    TempData["ErrorMessage"] =
                        "Please select a valid attendance status for every teacher.";

                    return RedirectToAction(nameof(Index),
                        new { date = attendanceDate });
                }
            }

            // Validate active status AND joining date
            var activeTeacherIds = await _context.Teachers
                .Where(t =>
                    t.CurrentStatus == "ACTIVE" &&
                    t.JoiningDate <= attendanceDate)
                .Select(t => t.TeacherId)
                .ToListAsync();

            if (teacherIds.Any(id => !activeTeacherIds.Contains(id)))
            {
                TempData["ErrorMessage"] =
                    "Invalid teacher selected or attendance date is before the teacher's joining date.";

                return RedirectToAction(nameof(Index),
                    new { date = attendanceDate });
            }

            await using var transaction =
                await _context.Database.BeginTransactionAsync();

            try
            {
                for (int i = 0; i < teacherIds.Count; i++)
                {
                    long teacherId = teacherIds[i];

                    string status = statuses[i]
                        .Trim()
                        .ToUpperInvariant();

                    string? remark = remarks != null &&
                                     i < remarks.Count
                        ? remarks[i]
                        : null;

                    var existingAttendance =
                        await _context.TeacherAttendances
                            .FirstOrDefaultAsync(a =>
                                a.TeacherId == teacherId &&
                                a.AttendanceDate == attendanceDate);

                    if (existingAttendance != null)
                    {
                        existingAttendance.Status = status;
                        existingAttendance.Remarks = remark;
                    }
                    else
                    {
                        var newAttendance = new TeacherAttendance
                        {
                            TeacherId = teacherId,
                            AttendanceDate = attendanceDate,
                            Status = status,
                            Remarks = remark,
                            RecordedBy = null
                        };

                        _context.TeacherAttendances.Add(newAttendance);
                    }
                }

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                TempData["SuccessMessage"] =
                    "Daily teacher attendance saved successfully.";
            }
            catch
            {
                await transaction.RollbackAsync();

                TempData["ErrorMessage"] =
                    "An error occurred while saving attendance.";
            }

            return RedirectToAction(nameof(Index),
                new { date = attendanceDate });
        }

        // =========================================================
        // 3. INDIVIDUAL ATTENDANCE CREATE
        // =========================================================

        // GET: TeacherAttendances/Create
        public async Task<IActionResult> Create(long? teacherId)
        {
            DateOnly today =
                DateOnly.FromDateTime(DateTime.Today);

            // Check selected teacher eligibility
            if (teacherId.HasValue)
            {
                bool eligibleTeacher = await _context.Teachers
                    .AnyAsync(t =>
                        t.TeacherId == teacherId.Value &&
                        t.CurrentStatus == "ACTIVE" &&
                        t.JoiningDate <= today);

                if (!eligibleTeacher)
                {
                    TempData["ErrorMessage"] =
                        "Attendance cannot be marked before the teacher's joining date or for an inactive teacher.";

                    return RedirectToAction(nameof(Index));
                }
            }

            var attendance = new TeacherAttendance
            {
                TeacherId = teacherId ?? 0,
                AttendanceDate = today
            };

            await PopulateDropdowns(
                teacherId,
                null,
                today,
                true);

            return View(attendance);
        }

        // POST: TeacherAttendances/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            TeacherAttendance teacherAttendance)
        {
            ModelState.Remove("Teacher");
            ModelState.Remove("RecordedByNavigation");

            if (teacherAttendance.RecordedBy == 0)
            {
                teacherAttendance.RecordedBy = null;
            }

            teacherAttendance.Status =
                teacherAttendance.Status?.Trim().ToUpperInvariant() ?? "";

            var allowedStatuses = new[]
            {
                "PRESENT",
                "ABSENT",
                "LEAVE"
            };

            if (!allowedStatuses.Contains(teacherAttendance.Status))
            {
                ModelState.AddModelError(
                    "Status",
                    "Please select Present, Absent or Leave.");
            }

            if (ModelState.IsValid)
            {
                // Teacher must be active and must have joined
                // on or before the attendance date
                bool eligibleTeacher = await _context.Teachers
                    .AnyAsync(t =>
                        t.TeacherId == teacherAttendance.TeacherId &&
                        t.CurrentStatus == "ACTIVE" &&
                        t.JoiningDate <= teacherAttendance.AttendanceDate);

                bool userExists = teacherAttendance.RecordedBy == null ||
                    await _context.Users.AnyAsync(u =>
                        u.UserId == teacherAttendance.RecordedBy);

                if (!eligibleTeacher)
                {
                    ModelState.AddModelError(
                        "TeacherId",
                        "Invalid teacher or attendance date is before the teacher's joining date.");
                }
                else if (!userExists)
                {
                    ModelState.AddModelError(
                        "RecordedBy",
                        "Please select a valid user.");
                }
                else
                {
                    var existingAttendance =
                        await _context.TeacherAttendances
                            .FirstOrDefaultAsync(a =>
                                a.TeacherId == teacherAttendance.TeacherId &&
                                a.AttendanceDate == teacherAttendance.AttendanceDate);

                    if (existingAttendance != null)
                    {
                        existingAttendance.Status = teacherAttendance.Status;
                        existingAttendance.Remarks = teacherAttendance.Remarks;
                        existingAttendance.RecordedBy =
                            teacherAttendance.RecordedBy;

                        TempData["SuccessMessage"] =
                            "Existing teacher attendance updated successfully.";
                    }
                    else
                    {
                        _context.TeacherAttendances.Add(teacherAttendance);

                        TempData["SuccessMessage"] =
                            "Teacher attendance saved successfully.";
                    }

                    await _context.SaveChangesAsync();

                    return RedirectToAction(
                        nameof(Index),
                        new { date = teacherAttendance.AttendanceDate });
                }
            }

            await PopulateDropdowns(
                teacherAttendance.TeacherId,
                teacherAttendance.RecordedBy,
                teacherAttendance.AttendanceDate,
                true);

            return View(teacherAttendance);
        }

        // =========================================================
        // 4. INDIVIDUAL ATTENDANCE HISTORY
        // =========================================================

        // GET: TeacherAttendances/History
        public async Task<IActionResult> History(
            long? teacherId,
            DateOnly? startDate,
            DateOnly? endDate)
        {
            DateOnly selectedStartDate = startDate ??
                new DateOnly(DateTime.Today.Year, DateTime.Today.Month, 1);

            DateOnly selectedEndDate = endDate ??
                DateOnly.FromDateTime(DateTime.Today);

            await PopulateDropdowns(
                teacherId,
                null,
                selectedEndDate,
                false);

            ViewBag.SelectedTeacherId = teacherId;
            ViewBag.StartDate = selectedStartDate.ToString("yyyy-MM-dd");
            ViewBag.EndDate = selectedEndDate.ToString("yyyy-MM-dd");

            var attendanceRecords = new List<TeacherAttendance>();

            if (teacherId.HasValue)
            {
                if (selectedStartDate > selectedEndDate)
                {
                    ModelState.AddModelError(
                        "",
                        "Start date cannot be later than end date.");

                    return View(attendanceRecords);
                }

                attendanceRecords = await _context.TeacherAttendances
                    .Include(a => a.Teacher)
                    .Where(a =>
                        a.TeacherId == teacherId.Value &&
                        a.AttendanceDate >= selectedStartDate &&
                        a.AttendanceDate <= selectedEndDate)
                    .OrderByDescending(a => a.AttendanceDate)
                    .ToListAsync();
            }

            ViewBag.PresentCount = attendanceRecords.Count(
                a => a.Status == "PRESENT");

            ViewBag.AbsentCount = attendanceRecords.Count(
                a => a.Status == "ABSENT");

            ViewBag.LeaveCount = attendanceRecords.Count(
                a => a.Status == "LEAVE");

            ViewBag.TotalRecords = attendanceRecords.Count;

            return View(attendanceRecords);
        }

        // =========================================================
        // 5. DETAILS
        // =========================================================

        // GET: TeacherAttendances/Details/5
        public async Task<IActionResult> Details(long? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var teacherAttendance = await _context.TeacherAttendances
                .Include(a => a.Teacher)
                .Include(a => a.RecordedByNavigation)
                .FirstOrDefaultAsync(a => a.AttendanceId == id);

            if (teacherAttendance == null)
            {
                return NotFound();
            }

            return View(teacherAttendance);
        }

        // =========================================================
        // 6. EDIT
        // =========================================================

        // GET: TeacherAttendances/Edit/5
        public async Task<IActionResult> Edit(long? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var teacherAttendance = await _context.TeacherAttendances
                .FirstOrDefaultAsync(a => a.AttendanceId == id);

            if (teacherAttendance == null)
            {
                return NotFound();
            }

            await PopulateDropdowns(
                teacherAttendance.TeacherId,
                teacherAttendance.RecordedBy,
                teacherAttendance.AttendanceDate,
                false);

            return View(teacherAttendance);
        }

        // POST: TeacherAttendances/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            long id,
            TeacherAttendance teacherAttendance)
        {
            if (id != teacherAttendance.AttendanceId)
            {
                return NotFound();
            }

            ModelState.Remove("Teacher");
            ModelState.Remove("RecordedByNavigation");

            if (teacherAttendance.RecordedBy == 0)
            {
                teacherAttendance.RecordedBy = null;
            }

            teacherAttendance.Status =
                teacherAttendance.Status?.Trim().ToUpperInvariant() ?? "";

            var allowedStatuses = new[]
            {
                "PRESENT",
                "ABSENT",
                "LEAVE"
            };

            if (!allowedStatuses.Contains(teacherAttendance.Status))
            {
                ModelState.AddModelError(
                    "Status",
                    "Please select Present, Absent or Leave.");
            }

            if (ModelState.IsValid)
            {
                // Allow historical attendance for inactive teachers,
                // but never allow a date before their joining date.
                bool eligibleTeacher = await _context.Teachers
                    .AnyAsync(t =>
                        t.TeacherId == teacherAttendance.TeacherId &&
                        t.JoiningDate <= teacherAttendance.AttendanceDate);

                bool userExists = teacherAttendance.RecordedBy == null ||
                    await _context.Users.AnyAsync(u =>
                        u.UserId == teacherAttendance.RecordedBy);

                if (!eligibleTeacher || !userExists)
                {
                    ModelState.AddModelError(
                        "",
                        "Invalid teacher or user, or attendance date is before the teacher's joining date.");
                }
                else
                {
                    bool duplicateExists =
                        await _context.TeacherAttendances.AnyAsync(a =>
                            a.TeacherId == teacherAttendance.TeacherId &&
                            a.AttendanceDate == teacherAttendance.AttendanceDate &&
                            a.AttendanceId != teacherAttendance.AttendanceId);

                    if (duplicateExists)
                    {
                        ModelState.AddModelError(
                            "",
                            "Attendance already exists for this teacher on this date.");
                    }
                    else
                    {
                        try
                        {
                            _context.Update(teacherAttendance);
                            await _context.SaveChangesAsync();

                            TempData["SuccessMessage"] =
                                "Teacher attendance updated successfully.";

                            return RedirectToAction(
                                nameof(Index),
                                new { date = teacherAttendance.AttendanceDate });
                        }
                        catch (DbUpdateConcurrencyException)
                        {
                            if (!await TeacherAttendanceExists(
                                teacherAttendance.AttendanceId))
                            {
                                return NotFound();
                            }

                            throw;
                        }
                    }
                }
            }

            await PopulateDropdowns(
                teacherAttendance.TeacherId,
                teacherAttendance.RecordedBy,
                teacherAttendance.AttendanceDate,
                false);

            return View(teacherAttendance);
        }

        // =========================================================
        // 7. DROPDOWN HELPER
        // =========================================================

        private async Task PopulateDropdowns(
            long? selectedTeacher = null,
            int? selectedUser = null,
            DateOnly? attendanceDate = null,
            bool activeOnly = false)
        {
            DateOnly selectedDate = attendanceDate ??
                DateOnly.FromDateTime(DateTime.Today);

            // Only show teachers who have joined by the attendance date.
            // Active-only filtering is used for new attendance.
            var teacherQuery = _context.Teachers
                .Where(t => t.JoiningDate <= selectedDate);

            if (activeOnly)
            {
                teacherQuery = teacherQuery
                    .Where(t => t.CurrentStatus == "ACTIVE");
            }

            var teachers = await teacherQuery
                .OrderBy(t => t.TeacherName)
                .Select(t => new
                {
                    t.TeacherId,
                    t.TeacherName,
                    t.TeacherCode
                })
                .ToListAsync();

            // Teacher dropdown displays names only
            ViewData["TeacherId"] = new SelectList(
                teachers,
                "TeacherId",
                "TeacherName",
                selectedTeacher
            );

            // Teacher codes supplied separately to Razor
            ViewBag.TeacherCodes = teachers.ToDictionary(
                t => t.TeacherId.ToString(),
                t => t.TeacherCode ?? ""
            );

            // Recorded By dropdown
            ViewData["RecordedBy"] = new SelectList(
                await _context.Users
                    .OrderBy(u => u.Username)
                    .ToListAsync(),
                "UserId",
                "Username",
                selectedUser
            );
        }

        // =========================================================
        // 8. RECORD EXISTENCE CHECK
        // =========================================================

        private async Task<bool> TeacherAttendanceExists(long id)
        {
            return await _context.TeacherAttendances
                .AnyAsync(a => a.AttendanceId == id);
        }
    }
}
