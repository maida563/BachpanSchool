using BachpanSchool.Data;
using BachpanSchool.Authorization;

using System;
using System.Linq;
using System.Threading.Tasks;
using System.Collections.Generic;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using BachpanSchool.Models;

namespace BachpanSchool.Areas.Teachers.Controllers
{
    [Area("Teachers")]
    [AdminOnlyWrites]  // teacher details are changed by the Admin only
    public class TeacherStatusHistoriesController : Controller
    {
        private readonly SchoolDbContext _context;

        private readonly string[] _allowedStatuses =
        {
            "ACTIVE",
            "RESIGNED",
            "TERMINATED"
        };

        public TeacherStatusHistoriesController(SchoolDbContext context)
        {
            _context = context;
        }

        // =========================================================
        // INDEX
        // =========================================================

        public async Task<IActionResult> Index()
        {
            var teachers = await _context.Teachers
                .OrderBy(t => t.TeacherName)
                .ToListAsync();

            var records = await _context.TeacherStatusHistories
                .Include(h => h.Teacher)
                .OrderByDescending(h => h.StatusHistoryId)
                .ToListAsync();

            // Get the latest status change for each teacher.
            var latestHistories = records
                .GroupBy(h => h.TeacherId)
                .ToDictionary(
                    g => g.Key,
                    g => g.First()
                );

            ViewBag.Teachers = teachers;
            ViewBag.LatestHistoryByTeacher = latestHistories;

            ViewBag.TotalTeachers = teachers.Count;

            ViewBag.ActiveCount = teachers.Count(t =>
                string.Equals(
                    t.CurrentStatus?.Trim(),
                    "ACTIVE",
                    StringComparison.OrdinalIgnoreCase));

            ViewBag.ResignedCount = teachers.Count(t =>
                string.Equals(
                    t.CurrentStatus?.Trim(),
                    "RESIGNED",
                    StringComparison.OrdinalIgnoreCase));

            ViewBag.TerminatedCount = teachers.Count(t =>
                string.Equals(
                    t.CurrentStatus?.Trim(),
                    "TERMINATED",
                    StringComparison.OrdinalIgnoreCase));

            return View(records);
        }


        // =========================================================
        // DETAILS
        // =========================================================
        public async Task<IActionResult> Details(long? id)
        {
            if (id == null)
                return NotFound();

            var record = await _context.TeacherStatusHistories
                .Include(t => t.Teacher)
                .FirstOrDefaultAsync(t => t.StatusHistoryId == id);

            if (record == null)
                return NotFound();

            return View(record);
        }

        // =========================================================
        // AUTOMATICALLY END TEACHER ASSIGNMENTS
        // =========================================================
        private async Task EndOngoingAssignments(
            long teacherId,
            DateOnly effectiveDate)
        {
            // Find assignments that are active on the
            // teacher's status-change effective date.
            var ongoingAssignments = await _context.TeacherAssignments
                .Where(a =>
                    a.TeacherId == teacherId &&
                    a.StartDate <= effectiveDate &&
                    (!a.EndDate.HasValue ||
                     a.EndDate.Value >= effectiveDate))
                .ToListAsync();

            foreach (var assignment in ongoingAssignments)
            {
                // Preserve the assignment record.
                // Only update its ending date.
                assignment.EndDate = effectiveDate;
            }
        }

        // =========================================================
        // CREATE GET
        // =========================================================
        public async Task<IActionResult> Create(long? teacherId)
        {
            if (teacherId.HasValue)
            {
                var teacherExists = await _context.Teachers
                    .AnyAsync(t => t.TeacherId == teacherId.Value);

                if (!teacherExists)
                    return NotFound();
            }

            LoadDropdowns(teacherId);

            return View(new TeacherStatusHistory
            {
                TeacherId = teacherId ?? 0,
                EffectiveDate = DateOnly.FromDateTime(DateTime.Today)
            });
        }

        // =========================================================
        // CREATE POST
        // =========================================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            [Bind("TeacherId,NewStatus,Reason,NoticeGivenDate")]
            TeacherStatusHistory teacherStatusHistory)
        {
            var teacher = await _context.Teachers
                .FirstOrDefaultAsync(t =>
                    t.TeacherId == teacherStatusHistory.TeacherId);

            if (teacher == null)
            {
                ModelState.AddModelError(
                    "TeacherId",
                    "Please select a valid teacher.");
            }
            else
            {
                var previousStatus = teacher.CurrentStatus?
                    .Trim().ToUpperInvariant();

                if (string.IsNullOrWhiteSpace(previousStatus) ||
                    !_allowedStatuses.Contains(previousStatus))
                {
                    ModelState.AddModelError(
                        "TeacherId",
                        "The teacher's current status is invalid.");
                }

                var newStatus = teacherStatusHistory.NewStatus?
                    .Trim().ToUpperInvariant();

                if (string.IsNullOrWhiteSpace(newStatus) ||
                    !_allowedStatuses.Contains(newStatus))
                {
                    ModelState.AddModelError(
                        "NewStatus",
                        "Please select a valid status.");
                }
                else if (previousStatus == newStatus)
                {
                    ModelState.AddModelError(
                        "NewStatus",
                        "The teacher already has this status.");
                }

                if (!string.IsNullOrWhiteSpace(previousStatus))
                {
                    teacherStatusHistory.OldStatus = previousStatus;
                }

                if (!string.IsNullOrWhiteSpace(newStatus))
                {
                    teacherStatusHistory.NewStatus = newStatus;
                }
            }

            // Generate effective date automatically.
            teacherStatusHistory.EffectiveDate =
                DateOnly.FromDateTime(DateTime.Today);

            ModelState.Remove("Teacher");
            ModelState.Remove("OldStatus");
            ModelState.Remove("EffectiveDate");

            if (ModelState.IsValid && teacher != null)
            {
                // Update teacher's current status.
                teacher.CurrentStatus =
                    teacherStatusHistory.NewStatus;

                // Save status history.
                _context.TeacherStatusHistories.Add(
                    teacherStatusHistory);

                // Automatically end ongoing assignments
                // for resigned or terminated teachers.
                if (teacherStatusHistory.NewStatus == "RESIGNED" ||
                    teacherStatusHistory.NewStatus == "TERMINATED")
                {
                    await EndOngoingAssignments(
                        teacher.TeacherId,
                        teacherStatusHistory.EffectiveDate);
                }

                await _context.SaveChangesAsync();

                TempData["SuccessMessage"] =
                    "Teacher status has been updated successfully. " +
                    (teacherStatusHistory.NewStatus == "RESIGNED" ||
                     teacherStatusHistory.NewStatus == "TERMINATED"
                        ? "Ongoing teacher assignments have also been ended."
                        : "");

                return RedirectToAction(nameof(Index));
            }

            LoadDropdowns(
                teacherStatusHistory.TeacherId,
                teacherStatusHistory.NewStatus);

            return View(teacherStatusHistory);
        }

        // =========================================================
        // EDIT GET
        // =========================================================
        public async Task<IActionResult> Edit(long? id)
        {
            if (id == null)
                return NotFound();

            var record = await _context.TeacherStatusHistories
                .Include(t => t.Teacher)
                .FirstOrDefaultAsync(t => t.StatusHistoryId == id);

            if (record == null)
                return NotFound();

            LoadDropdowns(
                record.TeacherId,
                record.NewStatus);

            return View(record);
        }

        // =========================================================
        // EDIT POST
        // =========================================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            long id,
            [Bind("StatusHistoryId,OldStatus,NewStatus,NoticeGivenDate,Reason")]
            TeacherStatusHistory postedRecord)
        {
            if (id != postedRecord.StatusHistoryId)
                return NotFound();

            var record = await _context.TeacherStatusHistories
                .Include(t => t.Teacher)
                .FirstOrDefaultAsync(t => t.StatusHistoryId == id);

            if (record == null)
                return NotFound();

            var histories = await _context.TeacherStatusHistories
                .Where(h => h.TeacherId == record.TeacherId)
                .OrderBy(h => h.StatusHistoryId)
                .ToListAsync();

            var index = histories.FindIndex(
                h => h.StatusHistoryId == id);

            if (index < 0)
                return NotFound();

            var oldStatus = postedRecord.OldStatus?
                .Trim().ToUpperInvariant();

            var newStatus = postedRecord.NewStatus?
                .Trim().ToUpperInvariant();

            if (string.IsNullOrWhiteSpace(oldStatus) ||
                !_allowedStatuses.Contains(oldStatus))
            {
                ModelState.AddModelError(
                    "OldStatus",
                    "Please select a valid previous status.");
            }

            if (string.IsNullOrWhiteSpace(newStatus) ||
                !_allowedStatuses.Contains(newStatus))
            {
                ModelState.AddModelError(
                    "NewStatus",
                    "Please select a valid new status.");
            }

            if (index > 0 &&
                oldStatus != histories[index - 1].NewStatus)
            {
                ModelState.AddModelError(
                    "OldStatus",
                    "Previous Status must match the New Status of the preceding history record.");
            }

            if (oldStatus == newStatus)
            {
                ModelState.AddModelError(
                    "NewStatus",
                    "Previous and New Status cannot be the same.");
            }

            ModelState.Remove("Teacher");
            ModelState.Remove("TeacherId");
            ModelState.Remove("EffectiveDate");

            if (ModelState.IsValid)
            {
                record.OldStatus = oldStatus;
                record.NewStatus = newStatus;
                record.NoticeGivenDate =
                    postedRecord.NoticeGivenDate;
                record.Reason = postedRecord.Reason;

                // Preserve the original effective date.

                // Maintain the next history record's
                // previous status.
                if (index < histories.Count - 1)
                {
                    histories[index + 1].OldStatus =
                        newStatus;
                }

                // Determine the latest history record.
                var latestHistory = histories
                    .OrderByDescending(h => h.StatusHistoryId)
                    .First();

                bool isLatestRecord =
                    latestHistory.StatusHistoryId ==
                    record.StatusHistoryId;

                // Update teacher's current status only
                // when editing the latest history record.
                if (isLatestRecord && record.Teacher != null)
                {
                    record.Teacher.CurrentStatus = newStatus;
                }

                // If the latest status is RESIGNED or
                // TERMINATED, synchronize assignment dates.
                if (isLatestRecord &&
                    (newStatus == "RESIGNED" ||
                     newStatus == "TERMINATED"))
                {
                    await EndOngoingAssignments(
                        record.TeacherId,
                        record.EffectiveDate);
                }

                // If status changes back to ACTIVE,
                // previously ended assignments are NOT reopened.

                await _context.SaveChangesAsync();

                TempData["SuccessMessage"] =
                    "Status history and teacher's current status have been updated successfully.";

                return RedirectToAction(nameof(Index));
            }

            await _context.Entry(record)
                .Reference(r => r.Teacher)
                .LoadAsync();

            postedRecord.Teacher = record.Teacher;

            postedRecord.EffectiveDate =
                record.EffectiveDate;

            LoadDropdowns(
                record.TeacherId,
                postedRecord.NewStatus);

            return View(postedRecord);
        }

        // =========================================================
        // DELETE GET
        // =========================================================
        public async Task<IActionResult> Delete(long? id)
        {
            if (id == null)
                return NotFound();

            var record = await _context.TeacherStatusHistories
                .Include(t => t.Teacher)
                .FirstOrDefaultAsync(t => t.StatusHistoryId == id);

            if (record == null)
                return NotFound();

            return View(record);
        }

        // =========================================================
        // DELETE POST
        // =========================================================
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(long id)
        {
            var record = await _context.TeacherStatusHistories
                .FirstOrDefaultAsync(t => t.StatusHistoryId == id);

            if (record == null)
                return NotFound();

            var latestHistory = await GetLatestHistory(
                record.TeacherId);

            // Only latest record can be deleted.
            if (latestHistory == null ||
                latestHistory.StatusHistoryId != id)
            {
                TempData["StatusHistoryError"] =
                    "Only the latest status history record can be deleted.";

                return RedirectToAction(nameof(Index));
            }

            var teacher = await _context.Teachers
                .FirstOrDefaultAsync(t =>
                    t.TeacherId == record.TeacherId);

            // Find the previous history before deletion.
            var previousHistory = await _context.TeacherStatusHistories
                .Where(h =>
                    h.TeacherId == record.TeacherId &&
                    h.StatusHistoryId != id)
                .OrderByDescending(h => h.StatusHistoryId)
                .FirstOrDefaultAsync();

            if (teacher != null)
            {
                teacher.CurrentStatus =
                    string.IsNullOrWhiteSpace(record.OldStatus)
                        ? "ACTIVE"
                        : record.OldStatus.Trim().ToUpperInvariant();
            }

            _context.TeacherStatusHistories.Remove(record);

            // If the restored status is RESIGNED or TERMINATED,
            // ensure ongoing assignments are ended.
            // Never reopen previously ended assignments.
            if (teacher != null &&
                previousHistory != null &&
                (previousHistory.NewStatus == "RESIGNED" ||
                 previousHistory.NewStatus == "TERMINATED"))
            {
                await EndOngoingAssignments(
                    teacher.TeacherId,
                    previousHistory.EffectiveDate);
            }

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] =
                "History deleted and previous teacher status restored successfully.";

            return RedirectToAction(nameof(Index));
        }

        // =========================================================
        // GET LATEST HISTORY
        // =========================================================
        private async Task<TeacherStatusHistory?> GetLatestHistory(
            long teacherId)
        {
            return await _context.TeacherStatusHistories
                .Where(h => h.TeacherId == teacherId)
                .OrderByDescending(h => h.StatusHistoryId)
                .FirstOrDefaultAsync();
        }

        // =========================================================
        // DROPDOWNS
        // =========================================================
        private void LoadDropdowns(
            long? selectedTeacherId = null,
            string? selectedStatus = null)
        {
            var teachers = _context.Teachers
                .OrderBy(t => t.TeacherName)
                .ToList();

            ViewData["TeacherId"] = new SelectList(
                teachers.Select(t => new
                {
                    t.TeacherId,
                    DisplayName =
                        t.TeacherName + " (" + t.TeacherCode + ")"
                }),
                "TeacherId",
                "DisplayName",
                selectedTeacherId);

            ViewBag.TeacherStatuses = teachers.ToDictionary(
                t => t.TeacherId,
                t => t.CurrentStatus ?? "ACTIVE"
            );

            ViewBag.StatusList = new SelectList(
                _allowedStatuses.Select(s => new
                {
                    Value = s,
                    Text = s
                }),
                "Value",
                "Text",
                selectedStatus);
        }
    }
}
