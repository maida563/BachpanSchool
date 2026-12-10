using BachpanSchool.Authorization;
using BachpanSchool.Data;

using System;
using System.Linq;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using BachpanSchool.Models;
using BachpanSchool.Services;

namespace BachpanSchool.Areas.Teachers.Controllers
{
    [Area("Teachers")]
    [AdminOnlyWrites]  // only ADMIN may add / edit / delete here
    public class TeacherPayrollsController : Controller
    {
        private readonly SchoolDbContext _context;
        private readonly SchoolFunds _funds;

        public TeacherPayrollsController(SchoolDbContext context, SchoolFunds funds)
        {
            _context = context;
            _funds = funds;
        }

        // =========================================================
        // MONTHLY PAYROLL SUMMARY
        // =========================================================

        private class MonthlyPayrollSummary
        {
            public int TotalSchoolDays { get; set; }
            public int WorkingDays { get; set; }
            public int PresentDays { get; set; }
            public int AbsentDays { get; set; }
            public int LeaveDays { get; set; }

            public decimal AttendancePercentage { get; set; }
            public decimal ProratedBaseSalary { get; set; }

            public decimal SuggestedBonus { get; set; }
            public decimal SuggestedPenalty { get; set; }

            public bool NoticeReviewRequired { get; set; }
            public bool InsufficientNotice { get; set; }

            public DateOnly? NoticeGivenDate { get; set; }
            public DateOnly? StatusEffectiveDate { get; set; }
        }

        // =========================================================
        // EMPLOYMENT STATUS ON A PARTICULAR DATE
        // =========================================================

        private string GetStatusOnDate(
            Teacher teacher,
            List<TeacherStatusHistory> histories,
            DateOnly date)
        {
            var latestHistory = histories
                .Where(h => h.EffectiveDate <= date)
                .OrderByDescending(h => h.EffectiveDate)
                .ThenByDescending(h => h.StatusHistoryId)
                .FirstOrDefault();

            if (latestHistory != null)
            {
                return (latestHistory.NewStatus ?? "")
                    .Trim()
                    .ToUpperInvariant();
            }

            var firstHistory = histories
                .OrderBy(h => h.EffectiveDate)
                .ThenBy(h => h.StatusHistoryId)
                .FirstOrDefault();

            if (firstHistory != null)
            {
                return string.IsNullOrWhiteSpace(firstHistory.OldStatus)
                    ? "UNKNOWN"
                    : firstHistory.OldStatus.Trim().ToUpperInvariant();
            }

            return (teacher.CurrentStatus ?? "UNKNOWN")
                .Trim()
                .ToUpperInvariant();
        }

        // =========================================================
        // CALCULATE MONTHLY PAYROLL SUMMARY
        // =========================================================

        private async Task<MonthlyPayrollSummary> GetMonthlyPayrollSummary(
            Teacher teacher,
            DateOnly salaryMonth)
        {
            var monthStart = new DateOnly(
                salaryMonth.Year,
                salaryMonth.Month,
                1);

            var monthEnd = monthStart.AddMonths(1);

            var schoolDates = await _context.TeacherAttendances
                .AsNoTracking()
                .Where(a =>
                    a.AttendanceDate >= monthStart &&
                    a.AttendanceDate < monthEnd)
                .Select(a => a.AttendanceDate)
                .Distinct()
                .OrderBy(d => d)
                .ToListAsync();

            var attendanceRecords = await _context.TeacherAttendances
                .AsNoTracking()
                .Where(a =>
                    a.TeacherId == teacher.TeacherId &&
                    a.AttendanceDate >= monthStart &&
                    a.AttendanceDate < monthEnd)
                .OrderBy(a => a.AttendanceId)
                .ToListAsync();

            var histories = await _context.TeacherStatusHistories
                .AsNoTracking()
                .Where(h => h.TeacherId == teacher.TeacherId)
                .OrderBy(h => h.EffectiveDate)
                .ThenBy(h => h.StatusHistoryId)
                .ToListAsync();

            // Only count dates when the teacher was employed
            // and had ACTIVE status.
            var eligibleDates = schoolDates
                .Where(d =>
                    d >= teacher.JoiningDate &&
                    GetStatusOnDate(teacher, histories, d) == "ACTIVE")
                .ToList();

            int totalSchoolDays = schoolDates.Count;
            int workingDays = eligibleDates.Count;

            var attendanceByDate = attendanceRecords
                .GroupBy(a => a.AttendanceDate)
                .ToDictionary(
                    g => g.Key,
                    g => (g.OrderByDescending(a => a.AttendanceId)
                           .First().Status ?? "")
                        .Trim()
                        .ToUpperInvariant());

            int presentDays = eligibleDates.Count(d =>
                attendanceByDate.TryGetValue(d, out var status) &&
                status == "PRESENT");

            int leaveDays = eligibleDates.Count(d =>
                attendanceByDate.TryGetValue(d, out var status) &&
                status == "LEAVE");

            // Missing attendance is treated as absent.
            int absentDays = workingDays - presentDays - leaveDays;

            // Leave is excluded from attendance percentage.
            int attendanceDays = presentDays + absentDays;

            decimal attendancePercentage = attendanceDays > 0
                ? Math.Round(
                    (decimal)presentDays / attendanceDays * 100m,
                    2,
                    MidpointRounding.AwayFromZero)
                : 0m;

            // IMPORTANT:
            // Full monthly salary is maintained.
            // Ordinary absence does not reduce base salary.
            decimal proratedBaseSalary = teacher.MonthlySalary;

            // Find resignation during this month.
            var resignation = histories
                .Where(h =>
                    (h.NewStatus ?? "").Trim().ToUpperInvariant()
                        == "RESIGNED" &&
                    h.EffectiveDate >= monthStart &&
                    h.EffectiveDate < monthEnd)
                .OrderByDescending(h => h.EffectiveDate)
                .ThenByDescending(h => h.StatusHistoryId)
                .FirstOrDefault();

            bool insufficientNotice = false;

            if (resignation != null &&
                resignation.NoticeGivenDate.HasValue)
            {
                insufficientNotice =
                    resignation.NoticeGivenDate.Value.AddMonths(1)
                    > resignation.EffectiveDate;
            }

            // BONUS:
            // Use the amount configured in Teacher.cs.
            // 99% or above is the automatic suggestion guideline.
            decimal suggestedBonus =
                attendancePercentage >= 99m
                    ? teacher.AttendanceBonus
                    : 0m;

            // PENALTY:
            // Use the amount configured in Teacher.cs.
            // Only suggest when resignation notice is insufficient.
            decimal suggestedPenalty =
                resignation != null && insufficientNotice
                    ? teacher.ResignationPenalty
                    : 0m;

            return new MonthlyPayrollSummary
            {
                TotalSchoolDays = totalSchoolDays,
                WorkingDays = workingDays,
                PresentDays = presentDays,
                AbsentDays = absentDays,
                LeaveDays = leaveDays,

                AttendancePercentage = attendancePercentage,
                ProratedBaseSalary = proratedBaseSalary,

                SuggestedBonus = suggestedBonus,
                SuggestedPenalty = suggestedPenalty,

                NoticeReviewRequired = resignation != null,
                InsufficientNotice = insufficientNotice,

                NoticeGivenDate = resignation?.NoticeGivenDate,
                StatusEffectiveDate = resignation?.EffectiveDate
            };
        }

        // =========================================================
        // INDEX - AUTOMATIC MONTHLY PAYROLL
        // =========================================================

        [HttpGet]
        public async Task<IActionResult> Index(string? salaryMonth)
        {
            var selectedMonth = new DateOnly(
                DateTime.Today.Year,
                DateTime.Today.Month,
                1);

            if (!string.IsNullOrWhiteSpace(salaryMonth) &&
                DateTime.TryParseExact(
                    salaryMonth,
                    "yyyy-MM",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out DateTime parsedMonth))
            {
                selectedMonth = new DateOnly(
                    parsedMonth.Year,
                    parsedMonth.Month,
                    1);
            }

            ViewBag.SelectedSalaryMonth =
                selectedMonth.ToString("yyyy-MM");

            var academicYear = await _context.AcademicYears
                .AsNoTracking()
                .FirstOrDefaultAsync(a =>
                    a.StartDate <= selectedMonth &&
                    a.EndDate >= selectedMonth);

            if (academicYear == null)
            {
                ViewBag.PayrollError =
                    $"No academic year covers {selectedMonth:MMMM yyyy}. " +
                    "Please check the Academic Year start and end dates.";
            }
            else
            {
                var existingPayrolls = await _context.TeacherPayrolls
                    .Where(p => p.SalaryMonth == selectedMonth)
                    .ToListAsync();

                var payrollByTeacher = existingPayrolls
                    .GroupBy(p => p.TeacherId)
                    .ToDictionary(
                        g => g.Key,
                        g => g.OrderByDescending(p => p.PayrollId)
                              .First());

                var teachers = await _context.Teachers
                    .AsNoTracking()
                    .OrderBy(t => t.TeacherName)
                    .ToListAsync();

                var newPayrolls = new List<TeacherPayroll>();

                int updatedCount = 0;

                foreach (var teacher in teachers)
                {
                    var summary = await GetMonthlyPayrollSummary(
                        teacher,
                        selectedMonth);

                    // No eligible working days means no new payroll.
                    if (summary.WorkingDays <= 0)
                    {
                        continue;
                    }

                    // Always use full monthly salary.
                    decimal baseSalary = teacher.MonthlySalary;

                    if (payrollByTeacher.TryGetValue(
                        teacher.TeacherId,
                        out var existingPayroll))
                    {
                        // Never modify paid payroll.
                        if (string.Equals(
                            existingPayroll.Status,
                            "PAID",
                            StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        // Update existing unpaid payroll.
                        existingPayroll.AcademicYearId =
                            academicYear.AcademicYearId;

                        existingPayroll.BaseSalary = baseSalary;

                        existingPayroll.WorkingDays =
                            summary.WorkingDays;

                        existingPayroll.PresentDays =
                            summary.PresentDays;

                        existingPayroll.LeaveDays =
                            summary.LeaveDays;

                        existingPayroll.AttendancePercentage =
                            summary.AttendancePercentage;

                        // Preserve admin-entered bonus and penalty.
                        existingPayroll.NetSalary =
                            baseSalary +
                            existingPayroll.BonusAmount -
                            existingPayroll.PenaltyAmount;

                        updatedCount++;
                    }
                    else
                    {
                        // Create new unpaid payroll.
                        // Bonus and penalty start disabled. The configured amounts
                        // remain saved on the Teacher record and can be enabled
                        // independently from the Index page.
                        decimal bonus = 0m;
                        decimal penalty = 0m;

                        var payroll = new TeacherPayroll
                        {
                            TeacherId = teacher.TeacherId,
                            AcademicYearId = academicYear.AcademicYearId,
                            SalaryMonth = selectedMonth,

                            BaseSalary = baseSalary,

                            WorkingDays = summary.WorkingDays,
                            PresentDays = summary.PresentDays,
                            LeaveDays = summary.LeaveDays,

                            AttendancePercentage =
                                summary.AttendancePercentage,

                            BonusAmount = bonus,
                            PenaltyAmount = penalty,

                            NetSalary =
                                baseSalary + bonus - penalty,

                            Status = "UNPAID",
                            PaidDate = null
                        };

                        newPayrolls.Add(payroll);
                    }
                }

                if (newPayrolls.Count > 0 || updatedCount > 0)
                {
                    await using var transaction =
                        await _context.Database.BeginTransactionAsync();

                    try
                    {
                        if (newPayrolls.Count > 0)
                        {
                            _context.TeacherPayrolls.AddRange(newPayrolls);
                        }

                        await _context.SaveChangesAsync();

                        await transaction.CommitAsync();

                        TempData["Success"] =
                            $"{newPayrolls.Count} new payroll record(s) created and " +
                            $"{updatedCount} unpaid record(s) updated for " +
                            $"{selectedMonth:MMMM yyyy}.";
                    }
                    catch (DbUpdateException)
                    {
                        await transaction.RollbackAsync();

                        TempData["Error"] =
                            "Payroll records could not be saved. " +
                            "Please refresh the page and check for duplicate records.";
                    }
                }
            }

            // Display all payroll history.
            var payrolls = await _context.TeacherPayrolls
                .AsNoTracking()
                .Include(p => p.Teacher)
                .Include(p => p.AcademicYear)
                .OrderByDescending(p => p.SalaryMonth)
                .ThenBy(p => p.Teacher.TeacherName)
                .ToListAsync();

            return View(payrolls);
        }

        // =========================================================
        // CREATE / GENERATE REDIRECTS
        // =========================================================

        public IActionResult Create()
        {
            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public IActionResult Generate()
        {
            return RedirectToAction(nameof(Index));
        }

        // =========================================================
        // DETAILS
        // =========================================================

        public async Task<IActionResult> Details(long? id)
        {
            if (id == null)
                return NotFound();

            var payroll = await _context.TeacherPayrolls
                .AsNoTracking()
                .Include(p => p.Teacher)
                .Include(p => p.AcademicYear)
                .FirstOrDefaultAsync(p => p.PayrollId == id);

            if (payroll == null)
                return NotFound();

            return View(payroll);
        }

        // =========================================================
        // MONTHLY ATTENDANCE - AJAX
        // =========================================================

        [HttpGet]
        public async Task<IActionResult> GetMonthlyAttendance(
            long teacherId,
            int year,
            int month)
        {
            if (teacherId <= 0 ||
                year < 1 ||
                year > 9998 ||
                month < 1 ||
                month > 12)
            {
                return BadRequest("Invalid teacher or month.");
            }

            var teacher = await _context.Teachers
                .AsNoTracking()
                .FirstOrDefaultAsync(t => t.TeacherId == teacherId);

            if (teacher == null)
                return NotFound("Teacher not found.");

            var summary = await GetMonthlyPayrollSummary(
                teacher,
                new DateOnly(year, month, 1));

            return Json(new
            {
                hasRecords = summary.WorkingDays > 0,

                totalSchoolDays = summary.TotalSchoolDays,
                workingDays = summary.WorkingDays,

                presentDays = summary.PresentDays,
                absentDays = summary.AbsentDays,
                leaveDays = summary.LeaveDays,

                attendancePercentage =
                    summary.AttendancePercentage,

                monthlySalary = teacher.MonthlySalary,
                baseSalary = teacher.MonthlySalary,
                proratedBaseSalary = teacher.MonthlySalary,

                suggestedBonus = summary.SuggestedBonus,
                configuredBonus = teacher.AttendanceBonus,

                suggestedPenalty = summary.SuggestedPenalty,

                configuredResignationPenalty =
                    teacher.ResignationPenalty,

                currentStatus = teacher.CurrentStatus,
                joiningDate = teacher.JoiningDate,

                noticeReviewRequired =
                    summary.NoticeReviewRequired,

                insufficientNotice =
                    summary.InsufficientNotice,

                noticeGivenDate = summary.NoticeGivenDate,
                statusEffectiveDate = summary.StatusEffectiveDate
            });
        }

        // =========================================================
        // ENABLE / DISABLE BONUS OR PENALTY FROM INDEX
        // =========================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleAdjustment(
            long id,
            string adjustment,
            bool enabled)
        {
            var payroll = await _context.TeacherPayrolls
                .Include(p => p.Teacher)
                .FirstOrDefaultAsync(p => p.PayrollId == id);

            if (payroll == null)
            {
                return NotFound(new
                {
                    success = false,
                    message = "Payroll record not found."
                });
            }

            if (string.Equals(
                payroll.Status,
                "PAID",
                StringComparison.OrdinalIgnoreCase))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Paid payroll records cannot be changed."
                });
            }

            if (payroll.Teacher == null)
            {
                return NotFound(new
                {
                    success = false,
                    message = "Teacher record not found."
                });
            }

            adjustment = (adjustment ?? string.Empty)
                .Trim()
                .ToLowerInvariant();

            string message;

            if (adjustment == "bonus")
            {
                decimal configuredBonus = payroll.Teacher.AttendanceBonus;

                if (enabled && configuredBonus <= 0m)
                {
                    return BadRequest(new
                    {
                        success = false,
                        message = "No bonus amount is saved in this teacher's record."
                    });
                }

                payroll.BonusAmount = enabled ? configuredBonus : 0m;
                message = enabled
                    ? "Bonus enabled successfully."
                    : "Bonus disabled successfully.";
            }
            else if (adjustment == "penalty")
            {
                decimal configuredPenalty = payroll.Teacher.ResignationPenalty;

                if (enabled && configuredPenalty <= 0m)
                {
                    return BadRequest(new
                    {
                        success = false,
                        message = "No penalty amount is saved in this teacher's record."
                    });
                }

                payroll.PenaltyAmount = enabled ? configuredPenalty : 0m;
                message = enabled
                    ? "Penalty enabled successfully."
                    : "Penalty disabled successfully.";
            }
            else
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Invalid adjustment type."
                });
            }

            payroll.NetSalary =
                payroll.BaseSalary + payroll.BonusAmount - payroll.PenaltyAmount;

            await _context.SaveChangesAsync();

            return Json(new
            {
                success = true,
                adjustment,
                enabled,
                bonusAmount = payroll.BonusAmount,
                penaltyAmount = payroll.PenaltyAmount,
                netSalary = payroll.NetSalary,
                message
            });
        }

        // =========================================================
        // TOGGLE PAYMENT STATUS - AJAX
        // =========================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> TogglePaymentStatus(long id)
        {
            var payroll = await _context.TeacherPayrolls
                .FirstOrDefaultAsync(p => p.PayrollId == id);

            if (payroll == null)
            {
                return NotFound(new
                {
                    success = false,
                    message = "Payroll record not found."
                });
            }

            var currentStatus = (payroll.Status ?? string.Empty)
                .Trim()
                .ToUpperInvariant();

            if (currentStatus == "PAID")
            {
                payroll.Status = "UNPAID";
                payroll.PaidDate = null;
                await _funds.RefundSalaryAsync(payroll.PayrollId);
            }
            else if (currentStatus == "UNPAID")
            {
                // the salary is paid from the school's Total Budget: block it if the money is not there
                payroll.PaidDate = DateOnly.FromDateTime(DateTime.Today);
                var fundsError = await _funds.SpendSalaryAsync(payroll, User.Identity?.Name);
                if (fundsError != null)
                {
                    payroll.PaidDate = null;
                    return Json(new { success = false, insufficient = true, message = fundsError });
                }
                payroll.Status = "PAID";
            }
            else
            {
                return BadRequest(new
                {
                    success = false,
                    message = "This payroll has an invalid payment status."
                });
            }

            await _context.SaveChangesAsync();

            bool isPaid = payroll.Status == "PAID";

            return Json(new
            {
                success = true,
                status = payroll.Status,
                paidDate = payroll.PaidDate?.ToString("dd MMM yyyy"),
                message = $"Payment status changed to {(isPaid ? "Paid" : "Unpaid")}."
            });
        }

        // =========================================================
        // EDIT - GET
        // =========================================================

        public async Task<IActionResult> Edit(long? id)
        {
            if (id == null)
                return NotFound();

            var payroll = await _context.TeacherPayrolls
                .Include(p => p.Teacher)
                .Include(p => p.AcademicYear)
                .FirstOrDefaultAsync(p => p.PayrollId == id);

            if (payroll == null)
                return NotFound();

            if (string.Equals(
                payroll.Status,
                "PAID",
                StringComparison.OrdinalIgnoreCase))
            {
                TempData["Error"] =
                    "Paid payroll records cannot be edited.";

                return RedirectToAction(nameof(Index));
            }

            return View(payroll);
        }

        // =========================================================
        // EDIT - POST
        // =========================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            long id,
            decimal bonusAmount,
            decimal penaltyAmount)
        {
            var payroll = await _context.TeacherPayrolls
                .FirstOrDefaultAsync(p => p.PayrollId == id);

            if (payroll == null)
                return NotFound();

            if (string.Equals(
                payroll.Status,
                "PAID",
                StringComparison.OrdinalIgnoreCase))
            {
                TempData["Error"] =
                    "Paid payroll records cannot be edited.";

                return RedirectToAction(nameof(Index));
            }

            if (bonusAmount < 0 || penaltyAmount < 0)
            {
                ModelState.AddModelError(
                    string.Empty,
                    "Bonus and penalty cannot be negative.");
            }

            decimal netSalary =
                payroll.BaseSalary + bonusAmount - penaltyAmount;

            if (netSalary < 0)
            {
                ModelState.AddModelError(
                    string.Empty,
                    "Net salary cannot be negative.");
            }

            if (!ModelState.IsValid)
            {
                await _context.Entry(payroll)
                    .Reference(p => p.Teacher)
                    .LoadAsync();

                await _context.Entry(payroll)
                    .Reference(p => p.AcademicYear)
                    .LoadAsync();

                return View(payroll);
            }

            payroll.BonusAmount = bonusAmount;
            payroll.PenaltyAmount = penaltyAmount;
            payroll.NetSalary = netSalary;

            await _context.SaveChangesAsync();

            TempData["Success"] =
                "Payroll adjustments saved successfully.";

            return RedirectToAction(
                nameof(Index),
                new
                {
                    salaryMonth = payroll.SalaryMonth.ToString("yyyy-MM")
                });
        }

        // =========================================================
        // RECORD PAYMENT - GET
        // =========================================================

        [HttpGet]
        public async Task<IActionResult> RecordPayment(long? id)
        {
            if (id == null)
                return NotFound();

            var payroll = await _context.TeacherPayrolls
                .AsNoTracking()
                .Include(p => p.Teacher)
                .Include(p => p.AcademicYear)
                .FirstOrDefaultAsync(p => p.PayrollId == id);

            if (payroll == null)
                return NotFound();

            if (string.Equals(
                payroll.Status,
                "PAID",
                StringComparison.OrdinalIgnoreCase))
            {
                TempData["Error"] =
                    "This payroll has already been paid.";

                return RedirectToAction(nameof(Index));
            }

            return View(payroll);
        }

        // =========================================================
        // RECORD PAYMENT - POST
        // =========================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RecordPayment(
            long id,
            DateOnly? paidDate)
        {
            var payroll = await _context.TeacherPayrolls
                .FirstOrDefaultAsync(p => p.PayrollId == id);

            if (payroll == null)
                return NotFound();

            if (string.Equals(
                payroll.Status,
                "PAID",
                StringComparison.OrdinalIgnoreCase))
            {
                TempData["Error"] =
                    "This payroll has already been paid.";

                return RedirectToAction(nameof(Index));
            }

            if (!paidDate.HasValue)
            {
                ModelState.AddModelError(
                    "PaidDate",
                    "Please enter the actual payment date.");
            }
            else if (paidDate.Value < payroll.SalaryMonth)
            {
                ModelState.AddModelError(
                    "PaidDate",
                    "Payment date cannot be before the salary month.");
            }

            if (!ModelState.IsValid)
            {
                await _context.Entry(payroll)
                    .Reference(p => p.Teacher)
                    .LoadAsync();

                await _context.Entry(payroll)
                    .Reference(p => p.AcademicYear)
                    .LoadAsync();

                return View(payroll);
            }

            // the salary is paid from the school's Total Budget: block it if the money is not there
            payroll.PaidDate = paidDate.Value;
            var fundsError = await _funds.SpendSalaryAsync(payroll, User.Identity?.Name);
            if (fundsError != null)
            {
                TempData["Error"] = fundsError;
                return RedirectToAction(nameof(Index), new { salaryMonth = payroll.SalaryMonth.ToString("yyyy-MM") });
            }
            payroll.Status = "PAID";

            await _context.SaveChangesAsync();

            TempData["Success"] =
                "Teacher payroll payment recorded successfully.";

            return RedirectToAction(
                nameof(Details),
                new { id = payroll.PayrollId });
        }

        // =========================================================
        // DELETE - GET
        // =========================================================

        public async Task<IActionResult> Delete(long? id)
        {
            if (id == null)
                return NotFound();

            var payroll = await _context.TeacherPayrolls
                .AsNoTracking()
                .Include(p => p.Teacher)
                .Include(p => p.AcademicYear)
                .FirstOrDefaultAsync(p => p.PayrollId == id);

            if (payroll == null)
                return NotFound();

            if (string.Equals(
                payroll.Status,
                "PAID",
                StringComparison.OrdinalIgnoreCase))
            {
                TempData["Error"] =
                    "Paid payroll records cannot be deleted.";

                return RedirectToAction(nameof(Index));
            }

            return View(payroll);
        }

        // =========================================================
        // DELETE - POST
        // =========================================================

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(long id)
        {
            var payroll = await _context.TeacherPayrolls
                .FirstOrDefaultAsync(p => p.PayrollId == id);

            if (payroll == null)
                return NotFound();

            if (string.Equals(
                payroll.Status,
                "PAID",
                StringComparison.OrdinalIgnoreCase))
            {
                TempData["Error"] =
                    "Paid payroll records cannot be deleted.";

                return RedirectToAction(nameof(Index));
            }

            _context.TeacherPayrolls.Remove(payroll);

            await _context.SaveChangesAsync();

            TempData["Success"] =
                "Unpaid payroll record deleted successfully.";

            return RedirectToAction(nameof(Index));
        }
    }
}
