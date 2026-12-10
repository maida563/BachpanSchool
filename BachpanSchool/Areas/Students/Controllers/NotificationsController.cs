using BachpanSchool.Data;
using BachpanSchool.Models;
using BachpanSchool.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace BachpanSchool.Areas.Students.Controllers;

/// <summary>
/// WhatsApp notifications to each student's WhatsApp number: the day's attendance, any exam / test
/// result uploaded that day, and the monthly fee when it has been generated.
/// Nothing is sent automatically - only when the Admin clicks "Send Notification".
/// </summary>
[Area("Students")]
[Authorize(Roles = "ADMIN")]
public class NotificationsController : Controller
{
    private readonly SchoolDbContext _context;
    private readonly WhatsAppSender _whatsApp;

    public NotificationsController(SchoolDbContext context, WhatsAppSender whatsApp)
    {
        _context = context;
        _whatsApp = whatsApp;
    }

    // GET: Students/Notifications?date=2026-12-02&classId=&sectionId=
    public async Task<IActionResult> Index(DateOnly? date, int? classId, int? sectionId)
    {
        var vm = await BuildAsync(date ?? DateOnly.FromDateTime(DateTime.Today), classId, sectionId);
        return View(vm);
    }

    // POST: Students/Notifications/Send   ("Send Notification" button)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Send(DateOnly date, int? classId, int? sectionId, long[]? studentIds)
    {
        var vm = await BuildAsync(date, classId, sectionId);
        var chosen = (studentIds ?? Array.Empty<long>()).ToHashSet();
        var targets = vm.Rows.Where(r => chosen.Contains(r.StudentId)).ToList();
        if (targets.Count == 0)
        {
            TempData["ErrorMessage"] = "Select at least one student to notify.";
            return RedirectToAction(nameof(Index), new { date = date.ToString("yyyy-MM-dd"), classId, sectionId });
        }

        int sent = 0, failed = 0, noNumber = 0;
        var links = new List<NotificationRow>();
        foreach (var r in targets)
        {
            var log = new NotificationLog
            {
                StudentId = r.StudentId,
                GuardianId = r.GuardianId,
                NotificationType = "DAILY_UPDATE",
                Message = r.Message,
                WhatsappNumber = r.WhatsappNumber,
                Status = "PENDING",
                CreatedAt = DateTime.Now
            };

            if (r.InternationalNumber == null)
            {
                log.Status = "FAILED";
                log.ErrorMessage = "No valid WhatsApp number in the student record.";
                noNumber++;
            }
            else if (_whatsApp.IsConfigured)
            {
                var error = await _whatsApp.SendTextAsync(r.InternationalNumber, r.Message);
                log.Status = error == null ? "SENT" : "FAILED";
                log.SentAt = error == null ? DateTime.Now : null;
                log.ErrorMessage = error;
                if (error == null) sent++; else failed++;
            }
            else
            {
                // no API configured: the admin sends each prepared message with its WhatsApp link
                links.Add(r);
            }
            _context.NotificationLogs.Add(log);
        }
        await _context.SaveChangesAsync();

        if (_whatsApp.IsConfigured)
        {
            TempData[failed + noNumber > 0 ? "ErrorMessage" : "SuccessMessage"] =
                $"WhatsApp notifications: {sent} sent" + (failed > 0 ? $", {failed} failed" : "") + (noNumber > 0 ? $", {noNumber} without a WhatsApp number" : "") + ".";
            return RedirectToAction(nameof(Index), new { date = date.ToString("yyyy-MM-dd"), classId, sectionId });
        }

        // click-to-chat mode
        vm.SentLinks = links;
        vm.Info = $"{links.Count} message(s) are ready. Click \"Open WhatsApp\" for each student to send it" +
                  (noNumber > 0 ? $" ({noNumber} student(s) have no valid WhatsApp number)." : ".");
        return View(nameof(Index), vm);
    }

    // POST: Students/Notifications/MarkSent  (click-to-chat mode: admin confirms a message went out)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkSent(long studentId, DateOnly date)
    {
        var start = date.ToDateTime(TimeOnly.MinValue);
        var log = await _context.NotificationLogs
            .Where(n => n.StudentId == studentId && n.NotificationType == "DAILY_UPDATE" && n.Status == "PENDING")
            .OrderByDescending(n => n.NotificationId)
            .FirstOrDefaultAsync();
        if (log != null)
        {
            log.Status = "SENT";
            log.SentAt = DateTime.Now;
            await _context.SaveChangesAsync();
        }
        return Json(new { ok = log != null });
    }

    // GET: Students/Notifications/Sections?classId=3
    [HttpGet]
    public async Task<IActionResult> Sections(int classId) =>
        Json(await _context.Sections.Where(s => s.ClassId == classId && s.IsActive).OrderBy(s => s.SectionName)
            .Select(s => new { value = s.SectionId, text = s.SectionName }).ToListAsync());

    private async Task<NotificationsViewModel> BuildAsync(DateOnly date, int? classId, int? sectionId)
    {
        var year = await _context.AcademicYears.OrderByDescending(y => y.IsCurrent).ThenByDescending(y => y.StartDate).FirstOrDefaultAsync();
        var vm = new NotificationsViewModel
        {
            Date = date,
            ClassId = classId,
            SectionId = sectionId,
            ApiConfigured = _whatsApp.IsConfigured,
            Classes = new SelectList(await _context.Classes.OrderBy(c => c.DisplayOrder).ToListAsync(), "ClassId", "ClassName", classId),
            Sections = new SelectList(classId.HasValue
                ? await _context.Sections.Where(s => s.ClassId == classId && s.IsActive).OrderBy(s => s.SectionName).ToListAsync()
                : new List<Section>(), "SectionId", "SectionName", sectionId)
        };
        if (year == null) return vm;
        vm.YearName = year.YearName;

        var enrQuery = _context.StudentEnrollments
            .Include(e => e.Student).ThenInclude(s => s.StudentGuardians).ThenInclude(g => g.Guardian)
            .Include(e => e.Class).Include(e => e.Section)
            .Where(e => e.AcademicYearId == year.AcademicYearId && e.Status == "ACTIVE");
        if (classId.HasValue) enrQuery = enrQuery.Where(e => e.ClassId == classId);
        if (sectionId.HasValue) enrQuery = enrQuery.Where(e => e.SectionId == sectionId);
        var enrollments = await enrQuery.OrderBy(e => e.Class.DisplayOrder).ThenBy(e => e.Student.StudentName).ToListAsync();
        var enrollmentIds = enrollments.Select(e => e.EnrollmentId).ToList();
        var studentIds = enrollments.Select(e => e.StudentId).ToList();

        var attendance = await _context.StudentAttendances
            .Where(a => enrollmentIds.Contains(a.EnrollmentId) && a.AttendanceDate == date)
            .ToDictionaryAsync(a => a.EnrollmentId, a => a.Status);

        // results uploaded (entered or changed) on this date
        var dayStart = date.ToDateTime(TimeOnly.MinValue);
        var dayEnd = dayStart.AddDays(1);
        var results = await _context.AssessmentResults
            .Include(r => r.AssessmentSubject).ThenInclude(s => s.Assessment)
            .Include(r => r.AssessmentSubject).ThenInclude(s => s.Subject)
            .Where(r => studentIds.Contains(r.StudentId)
                        && ((r.EnteredAt >= dayStart && r.EnteredAt < dayEnd) || (r.UpdatedAt >= dayStart && r.UpdatedAt < dayEnd)))
            .ToListAsync();
        var resultsByStudent = results.GroupBy(r => r.StudentId).ToDictionary(g => g.Key, g => g.ToList());

        // this month's monthly fee, when it has been generated
        var month = new DateOnly(date.Year, date.Month, 1);
        var fees = await _context.StudentCharges
            .Include(c => c.FeeDiscounts).Include(c => c.PaymentAllocations)
            .Where(c => studentIds.Contains(c.StudentId) && c.ChargeType == "MONTHLY_FEE"
                        && c.ChargeMonth.HasValue && c.ChargeMonth.Value.Year == month.Year && c.ChargeMonth.Value.Month == month.Month)
            .ToListAsync();
        var feeByStudent = fees.GroupBy(c => c.StudentId).ToDictionary(g => g.Key, g => g.First());

        var lastSent = await _context.NotificationLogs
            .Where(n => studentIds.Contains(n.StudentId) && n.NotificationType == "DAILY_UPDATE" && n.CreatedAt >= dayStart && n.CreatedAt < dayEnd)
            .GroupBy(n => n.StudentId)
            .Select(g => new { g.Key, Status = g.OrderByDescending(n => n.NotificationId).First().Status })
            .ToDictionaryAsync(x => x.Key, x => x.Status);

        foreach (var e in enrollments)
        {
            var s = e.Student;
            var guardian = s.StudentGuardians.OrderByDescending(g => g.IsPrimary).FirstOrDefault()?.Guardian;
            // the student's own WhatsApp number (Student module); the guardian's number is used only if it is empty
            var number = !string.IsNullOrWhiteSpace(s.WhatsappNumber) ? s.WhatsappNumber : guardian?.WhatsappNumber;

            var att = attendance.TryGetValue(e.EnrollmentId, out var st) ? Title(st) : "Not marked";

            string result = "null";
            if (resultsByStudent.TryGetValue(s.StudentId, out var rs))
            {
                result = string.Join("; ", rs.GroupBy(r => r.AssessmentSubject.Assessment).Select(g =>
                {
                    var obt = g.Sum(r => r.ObtainedMarks);
                    var tot = g.Sum(r => r.AssessmentSubject.TotalMarks);
                    var pct = tot > 0 ? Math.Round(obt * 100m / tot, 1) : 0m;
                    var subjects = string.Join(", ", g.OrderBy(r => r.AssessmentSubject.Subject.SubjectName)
                        .Select(r => $"{r.AssessmentSubject.Subject.SubjectName} {r.ObtainedMarks:0.##}/{r.AssessmentSubject.TotalMarks:0.##}"));
                    return $"{g.Key.AssessmentName}: {obt:0.##}/{tot:0.##} ({pct}%) [{subjects}]";
                }));
            }

            string fee = "null";
            if (feeByStudent.TryGetValue(s.StudentId, out var c))
            {
                var discount = c.FeeDiscounts.Sum(d => d.DiscountAmount);
                var paid = c.PaymentAllocations.Sum(a => a.AllocatedAmount);
                var balance = Math.Max(0m, c.Amount - discount - paid);
                fee = $"{month:MMMM yyyy} Rs. {c.Amount:N0}" + (discount > 0 ? $" (discount Rs. {discount:N0})" : "") +
                      (balance <= 0 ? " - Paid" : $", balance Rs. {balance:N0}" + (c.DueDate.HasValue ? $", due {c.DueDate.Value:dd MMM yyyy}" : ""));
            }

            var message =
                $"Bachpan School - Daily Update ({date:dd MMM yyyy})\n" +
                $"Student: {s.StudentName} ({e.Class.ClassName}{(e.Section != null ? " - " + e.Section.SectionName : "")}, Roll No {(string.IsNullOrWhiteSpace(e.RollNo) ? s.RollNo : e.RollNo)})\n" +
                $"Attendance: {att}\n" +
                $"Exam / Test Result: {result}\n" +
                $"Monthly Fee: {fee}";

            vm.Rows.Add(new NotificationRow
            {
                StudentId = s.StudentId,
                GuardianId = guardian?.GuardianId,
                StudentName = s.StudentName,
                AdmissionNo = s.AdmissionNo,
                ClassSection = e.Class.ClassName + (e.Section != null ? " / " + e.Section.SectionName : ""),
                WhatsappNumber = number,
                InternationalNumber = WhatsAppSender.ToInternational(number),
                UsesGuardianNumber = string.IsNullOrWhiteSpace(s.WhatsappNumber) && !string.IsNullOrWhiteSpace(guardian?.WhatsappNumber),
                Attendance = att,
                Result = result,
                Fee = fee,
                Message = message,
                LastStatusToday = lastSent.GetValueOrDefault(s.StudentId)
            });
        }
        return vm;
    }

    private static string Title(string s) => s.Length == 0 ? s : char.ToUpper(s[0]) + s[1..].ToLower();
}

public class NotificationsViewModel
{
    public DateOnly Date { get; set; }
    public int? ClassId { get; set; }
    public int? SectionId { get; set; }
    public string? YearName { get; set; }
    public bool ApiConfigured { get; set; }
    public string? Info { get; set; }
    public SelectList? Classes { get; set; }
    public SelectList? Sections { get; set; }
    public List<NotificationRow> Rows { get; set; } = new();
    public List<NotificationRow> SentLinks { get; set; } = new();
}

public class NotificationRow
{
    public long StudentId { get; set; }
    public long? GuardianId { get; set; }
    public string StudentName { get; set; } = "";
    public string AdmissionNo { get; set; } = "";
    public string ClassSection { get; set; } = "";
    public string? WhatsappNumber { get; set; }
    public string? InternationalNumber { get; set; }
    public bool UsesGuardianNumber { get; set; }
    public string Attendance { get; set; } = "";
    public string Result { get; set; } = "";
    public string Fee { get; set; } = "";
    public string Message { get; set; } = "";
    public string? LastStatusToday { get; set; }
}
