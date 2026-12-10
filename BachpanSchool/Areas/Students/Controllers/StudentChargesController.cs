using BachpanSchool.Authorization;
using BachpanSchool.Data;
using BachpanSchool.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace BachpanSchool.Areas.Students.Controllers;

[Area("Students")]
[AdminOnlyWrites]  // only ADMIN may add / edit / delete here

public class StudentChargesController : Controller
{
    private static readonly string[] AllowedChargeTypes =
    [
        "MONTHLY_FEE",
        "ANNUAL_FUND",
        "PURCHASE",
        "ADMISSION",
        "EXAM_FEE",
        "TUITION",
        "OTHER"
    ];

    private static readonly string[] AllowedPaymentMethods = ["CASH", "BANK", "ONLINE", "CARD"];
    private static readonly string[] PurchasePaymentMethods = ["CASH", "BANK", "ONLINE", "CARD", "CREDIT"];

    private readonly SchoolDbContext _context;
    private readonly IWebHostEnvironment _env;

    public StudentChargesController(SchoolDbContext context, IWebHostEnvironment env)
    {
        _context = context;
        _env = env;
    }

    // GET: StudentCharges
    public async Task<IActionResult> Index(
        string? billingMonthInput,
        bool filterByMonth = true,
        DateOnly? specificDate = null,
        long? studentId = null,
        int? academicYearId = null,
        int? classId = null,
        int? sectionId = null,
        string? statusFilter = null,
        string? search = null,
        string? activeSection = "BOTH")
    {
        var billingMonth = ParseBillingMonth(billingMonthInput);
        var effectiveDueDate = new DateOnly(
            billingMonth.Year,
            billingMonth.Month,
            Math.Min(10, DateTime.DaysInMonth(billingMonth.Year, billingMonth.Month)));

        var enrollmentsQuery = _context.StudentEnrollments
            .Include(e => e.Student)
            .Include(e => e.Class)
            .Include(e => e.Section)
            .Include(e => e.AcademicYear)
            .Where(e => e.Status.ToUpper() == "ACTIVE");

        if (studentId.HasValue)
        {
            enrollmentsQuery = enrollmentsQuery.Where(e => e.StudentId == studentId.Value);
        }

        if (academicYearId.HasValue)
        {
            enrollmentsQuery = enrollmentsQuery.Where(e => e.AcademicYearId == academicYearId.Value);
        }

        if (classId.HasValue)
        {
            enrollmentsQuery = enrollmentsQuery.Where(e => e.ClassId == classId.Value);
        }

        if (sectionId.HasValue)
        {
            enrollmentsQuery = enrollmentsQuery.Where(e => e.SectionId == sectionId.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            enrollmentsQuery = enrollmentsQuery.Where(e =>
                e.Student.StudentName.ToLower().Contains(term) ||
                e.Student.AdmissionNo.ToLower().Contains(term) ||
                e.Student.RollNo.ToLower().Contains(term) ||
                (e.Student.CnicBform != null && e.Student.CnicBform.ToLower().Contains(term)) ||
                (e.RollNo != null && e.RollNo.ToLower().Contains(term)));
        }

        var enrollments = await enrollmentsQuery
            .OrderBy(e => e.Class.DisplayOrder)
            .ThenBy(e => e.RollNo)
            .ThenBy(e => e.Student.StudentName)
            .ToListAsync();

        var filteredStudentIds = enrollments.Select(e => e.StudentId).Distinct().ToList();
        var hasScopeFilter = studentId.HasValue || academicYearId.HasValue || classId.HasValue ||
                             sectionId.HasValue || !string.IsNullOrWhiteSpace(search);

        var feeStructures = await _context.FeeStructures
            .AsNoTracking()
            .ToDictionaryAsync(f => (f.AcademicYearId, f.ClassId));

        var chargesQuery = _context.StudentCharges
            .Include(c => c.Student)
            .Include(c => c.AcademicYear)
            .Include(c => c.Enrollment)
                .ThenInclude(e => e!.Class)
            .Include(c => c.Enrollment)
                .ThenInclude(e => e!.Section)
            .Include(c => c.FeeDiscounts)
                .ThenInclude(fd => fd.ApprovedByNavigation)
            .Include(c => c.PaymentAllocations)
                .ThenInclude(pa => pa.Payment)
            .AsQueryable();

        if (hasScopeFilter)
        {
            chargesQuery = chargesQuery.Where(c => filteredStudentIds.Contains(c.StudentId));
        }

        if (academicYearId.HasValue)
        {
            chargesQuery = chargesQuery.Where(c => c.AcademicYearId == academicYearId.Value);
        }

        var allCharges = (await chargesQuery.ToListAsync())
            .OrderByDescending(c => c.ChargeMonth ?? c.DueDate ?? DateOnly.FromDateTime(c.CreatedAt))
            .ThenByDescending(c => c.ChargeId)
            .ToList();

        var today = DateOnly.FromDateTime(DateTime.Today);
        var allChargeRows = allCharges.Select(c => BuildChargeRow(c, today)).ToList();

        var chargesByStudent = allChargeRows
            .GroupBy(r => r.Charge.StudentId)
            .ToDictionary(g => g.Key, g => g.ToList());

        // Load StudentPurchases & items for Purchase Items column + Transaction History
        var purchasesQuery = _context.StudentPurchases
            .Include(p => p.Student)
            .Include(p => p.RecordedByNavigation)
            .Include(p => p.StudentPurchaseItems)
                .ThenInclude(pi => pi.Product)
            .AsQueryable();

        if (hasScopeFilter)
        {
            purchasesQuery = purchasesQuery.Where(p => filteredStudentIds.Contains(p.StudentId));
        }

        AcademicYear? selectedYearEntity = academicYearId.HasValue
            ? await _context.AcademicYears.AsNoTracking().FirstOrDefaultAsync(y => y.AcademicYearId == academicYearId.Value)
            : null;

        var allPurchases = await purchasesQuery
            .OrderByDescending(p => p.PurchaseDate)
            .ToListAsync();

        var purchasesByStudent = allPurchases
            .GroupBy(p => p.StudentId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var enrollmentByStudent = enrollments
            .GroupBy(e => e.StudentId)
            .ToDictionary(
                g => g.Key,
                g => g.OrderByDescending(e => e.AcademicYear.IsCurrent)
                      .ThenByDescending(e => e.EnrollmentDate)
                      .First());

        // Build Section 1: Student Main Charges (Fee Schedule)
        var summaries = enrollments.Select(enrollment =>
        {
            chargesByStudent.TryGetValue(enrollment.StudentId, out var studentCharges);
            studentCharges ??= new List<StudentChargeRowViewModel>();

            purchasesByStudent.TryGetValue(enrollment.StudentId, out var studentPurchases);
            studentPurchases ??= new List<StudentPurchase>();

            var scopedPurchases = studentPurchases.Where(p =>
            {
                var pDate = DateOnly.FromDateTime(p.PurchaseDate);
                if (specificDate.HasValue)
                {
                    return pDate == specificDate.Value;
                }
                if (filterByMonth)
                {
                    return p.PurchaseDate.Year == billingMonth.Year && p.PurchaseDate.Month == billingMonth.Month;
                }
                if (selectedYearEntity != null)
                {
                    return pDate >= selectedYearEntity.StartDate && pDate <= selectedYearEntity.EndDate;
                }
                return pDate >= enrollment.AcademicYear.StartDate && pDate <= enrollment.AcademicYear.EndDate;
            }).ToList();

            feeStructures.TryGetValue((enrollment.AcademicYearId, enrollment.ClassId), out var feeStructure);
            var monthlyFee = feeStructure?.MonthlyFee ?? 0m;
            var annualFund = feeStructure?.AnnualFund ?? 0m;

            var previousUnpaidCharges = studentCharges
                .Where(r => r.BalanceDue > 0 && IsBeforeBillingMonth(r.Charge, billingMonth))
                .ToList();
            var previousUnpaidAmount = previousUnpaidCharges.Sum(r => r.BalanceDue);

            var currentMonthCharge = studentCharges.FirstOrDefault(r =>
                r.Charge.AcademicYearId == enrollment.AcademicYearId &&
                r.Charge.ChargeType == "MONTHLY_FEE" &&
                r.Charge.ChargeMonth.HasValue &&
                r.Charge.ChargeMonth.Value.Year == billingMonth.Year &&
                r.Charge.ChargeMonth.Value.Month == billingMonth.Month);

            var annualCharge = studentCharges.FirstOrDefault(r =>
                r.Charge.AcademicYearId == enrollment.AcademicYearId &&
                r.Charge.ChargeType == "ANNUAL_FUND");

            var purchaseChargeRows = studentCharges
                .Where(r => r.Charge.ChargeType == "PURCHASE" &&
                            (!specificDate.HasValue || r.Charge.DueDate == specificDate.Value || DateOnly.FromDateTime(r.Charge.CreatedAt) == specificDate.Value))
                .ToList();

            var purchaseUnpaidBalance = purchaseChargeRows.Sum(r => r.BalanceDue);
            var purchaseItemsTotal = scopedPurchases.Sum(p => p.TotalAmount);
            // Include manual PURCHASE charges only if they aren't already backed by a StudentPurchases row
            var standalonePurchaseCharges = purchaseChargeRows
                .Where(r => string.IsNullOrWhiteSpace(r.Charge.Description) || !r.Charge.Description.StartsWith("Purchase #", StringComparison.OrdinalIgnoreCase))
                .Sum(r => r.Charge.Amount);
            purchaseItemsTotal += standalonePurchaseCharges;

            var itemDescriptions = scopedPurchases
                .SelectMany(p => p.StudentPurchaseItems)
                .Select(i => $"{i.Product.ProductName} x{i.Quantity}")
                .ToList();
            var purchaseItemsCount = scopedPurchases.SelectMany(p => p.StudentPurchaseItems).Sum(i => i.Quantity);
            var purchaseSummary = itemDescriptions.Count > 0
                ? string.Join(", ", itemDescriptions.Take(2)) + (itemDescriptions.Count > 2 ? $" (+{itemDescriptions.Count - 2} more)" : "")
                : (standalonePurchaseCharges > 0 ? "Purchase charge" : "-");

            var otherCharges = studentCharges
                .Where(r => r.Charge.ChargeType is "EXAM_FEE" or "ADMISSION" or "TUITION" or "OTHER")
                .Where(r =>
                {
                    if (specificDate.HasValue)
                    {
                        var created = DateOnly.FromDateTime(r.Charge.CreatedAt);
                        return r.Charge.DueDate == specificDate.Value || created == specificDate.Value;
                    }
                    if (filterByMonth)
                    {
                        var refDate = r.Charge.ChargeMonth ?? r.Charge.DueDate ?? DateOnly.FromDateTime(r.Charge.CreatedAt);
                        return refDate.Year == billingMonth.Year && refDate.Month == billingMonth.Month;
                    }
                    return true;
                })
                .ToList();

            var currentAdded = currentMonthCharge != null;
            var annualAdded = annualCharge != null;
            var annualPaid = annualAdded && annualCharge!.BalanceDue <= 0m;

            var totalFeePaidAmount = studentCharges.Sum(r => r.PaidAmount);
            var totalRecordedBalanceDue = studentCharges.Sum(r => r.BalanceDue);
            var anyOverdue = studentCharges.Any(r => r.IsOverdue);

            var pendingMonthly = currentAdded ? 0m : monthlyFee;
            var pendingAnnual = annualAdded ? 0m : annualFund;
            var totalPayableWithCurrent = totalRecordedBalanceDue + pendingMonthly + pendingAnnual;

            // Only three statuses: PAID (nothing left to pay), OVERDUE, UNPAID.
            // Status follows what the student actually owes (Total Due). Fees that have not been
            // generated yet are not owed, so a student who paid everything shows PAID.
            string summaryStatus;
            if (totalRecordedBalanceDue <= 0)
            {
                summaryStatus = "PAID";
            }
            else if (anyOverdue)
            {
                summaryStatus = "OVERDUE";
            }
            else
            {
                summaryStatus = "UNPAID";
            }

            return new StudentFeeSummaryItem
            {
                StudentId = enrollment.StudentId,
                EnrollmentId = enrollment.EnrollmentId,
                AcademicYearId = enrollment.AcademicYearId,
                ClassId = enrollment.ClassId,
                AdmissionNo = enrollment.Student.AdmissionNo,
                RollNo = !string.IsNullOrWhiteSpace(enrollment.RollNo) ? enrollment.RollNo : enrollment.Student.RollNo,
                StudentName = enrollment.Student.StudentName,
                FatherName = enrollment.Student.FatherName,
                ClassName = enrollment.Class.ClassName,
                SectionName = enrollment.Section?.SectionName ?? "-",
                YearName = enrollment.AcademicYear.YearName,
                FeeStructureMonthlyFee = monthlyFee,
                PreviousUnpaidAmount = previousUnpaidAmount,
                PreviousUnpaidCount = previousUnpaidCharges.Count,
                CurrentMonthChargeId = currentMonthCharge?.Charge.ChargeId,
                CurrentMonthFeeAdded = currentAdded,
                CurrentMonthChargedAmount = currentAdded ? currentMonthCharge!.Charge.Amount : monthlyFee,
                CurrentMonthDiscountAmount = currentMonthCharge?.DiscountAmount ?? 0m,
                CurrentMonthPaidAmount = currentMonthCharge?.PaidAmount ?? 0m,
                CurrentMonthBalanceDue = currentMonthCharge?.BalanceDue ?? 0m,
                CurrentMonthDueDate = currentAdded ? currentMonthCharge!.Charge.DueDate : effectiveDueDate,
                CurrentMonthIsOverdue = currentMonthCharge?.IsOverdue ?? false,
                FeeStructureAnnualFund = annualFund,
                AnnualFeeChargeId = annualCharge?.Charge.ChargeId,
                AnnualFeeAdded = annualAdded,
                AnnualFeeChargedAmount = annualAdded ? annualCharge!.Charge.Amount : annualFund,
                AnnualFeeDiscountAmount = annualCharge?.DiscountAmount ?? 0m,
                AnnualFeePaidAmount = annualCharge?.PaidAmount ?? 0m,
                AnnualFeeBalanceDue = annualCharge?.BalanceDue ?? 0m,
                AnnualFeeDueDate = annualCharge?.Charge.DueDate,
                AnnualFeeIsOverdue = annualCharge?.IsOverdue ?? false,
                AnnualFeePaid = annualPaid,
                PurchaseItemsTotal = purchaseItemsTotal,
                PurchaseCount = scopedPurchases.Count,
                PurchaseItemsCount = purchaseItemsCount,
                PurchaseItemsSummary = purchaseSummary,
                PurchaseUnpaidBalance = purchaseUnpaidBalance,
                OtherChargesAmount = otherCharges.Sum(o => o.Charge.Amount),
                OtherChargesDiscountAmount = otherCharges.Sum(o => o.DiscountAmount),
                OtherChargesBalanceDue = otherCharges.Sum(o => o.BalanceDue),
                TotalFeePaidAmount = totalFeePaidAmount,
                TotalRecordedBalanceDue = totalRecordedBalanceDue,
                TotalPayableWithCurrent = totalPayableWithCurrent,
                Status = summaryStatus
            };
        }).ToList();

        // Filter ChargeRows for specific date / month / status
        var filteredChargeRows = allChargeRows.Where(r =>
        {
            if (specificDate.HasValue)
            {
                var createdDate = DateOnly.FromDateTime(r.Charge.CreatedAt);
                if (r.Charge.DueDate != specificDate.Value && createdDate != specificDate.Value)
                {
                    return false;
                }
            }
            else if (filterByMonth && r.Charge.ChargeMonth.HasValue)
            {
                if (r.Charge.ChargeMonth.Value.Year != billingMonth.Year || r.Charge.ChargeMonth.Value.Month != billingMonth.Month)
                {
                    return false;
                }
            }

            if (!string.IsNullOrWhiteSpace(statusFilter) && r.Status != statusFilter)
            {
                return false;
            }

            return true;
        }).ToList();

        if (!string.IsNullOrWhiteSpace(statusFilter))
        {
            summaries = summaries.Where(s => s.Status == statusFilter).ToList();
        }

        // Build Section 2: Separated Transaction History (Payments, Charges, Purchase Items, Discounts)
        var history = await BuildTransactionHistoryAsync(
            filteredStudentIds,
            hasScopeFilter,
            academicYearId,
            billingMonth,
            filterByMonth,
            specificDate,
            statusFilter,
            allChargeRows,
            allPurchases,
            enrollmentByStudent);

        // Purchase Items with Paid / Unpaid status (from the Purchase Items section)
        var purchaseChargeMap = MapPurchaseCharges(allChargeRows);
        var purchaseRows = allPurchases
            .Where(p =>
            {
                var pDate = DateOnly.FromDateTime(p.PurchaseDate);
                if (specificDate.HasValue) return pDate == specificDate.Value;
                if (filterByMonth) return p.PurchaseDate.Year == billingMonth.Year && p.PurchaseDate.Month == billingMonth.Month;
                if (selectedYearEntity != null) return pDate >= selectedYearEntity.StartDate && pDate <= selectedYearEntity.EndDate;
                return true;
            })
            .Select(p =>
            {
                purchaseChargeMap.TryGetValue(p.PurchaseId, out var chargeRow);
                enrollmentByStudent.TryGetValue(p.StudentId, out var enr);
                var balance = chargeRow?.BalanceDue ?? 0m;
                return new PurchaseStatusRow
                {
                    PurchaseId = p.PurchaseId,
                    StudentId = p.StudentId,
                    PurchaseDate = p.PurchaseDate,
                    StudentName = p.Student.StudentName,
                    AdmissionNo = p.Student.AdmissionNo,
                    ClassName = enr != null ? $"{enr.Class.ClassName} / {enr.Section?.SectionName ?? "-"}" : "-",
                    Items = string.Join(", ", p.StudentPurchaseItems.Select(i => $"{i.Product.ProductName} x{i.Quantity}")),
                    TotalAmount = p.TotalAmount,
                    BalanceDue = balance,
                    PaidAmount = p.TotalAmount - balance,
                    ChargeId = chargeRow?.Charge.ChargeId,
                    Status = balance > 0 ? (chargeRow!.IsOverdue ? "OVERDUE" : "UNPAID") : "PAID"
                };
            })
            .Where(r => string.IsNullOrWhiteSpace(statusFilter) || r.Status == statusFilter)
            .OrderByDescending(r => r.PurchaseDate)
            .ToList();

        var model = new StudentChargesIndexViewModel
        {
            PurchaseRows = purchaseRows,
            BillingMonthInput = billingMonth.ToString("yyyy-MM"),
            BillingMonth = billingMonth,
            FilterByMonth = filterByMonth,
            DefaultDueDate = effectiveDueDate,
            SpecificDate = specificDate,
            StudentId = studentId,
            AcademicYearId = academicYearId,
            ClassId = classId,
            SectionId = sectionId,
            StatusFilter = statusFilter,
            Search = search,
            ActiveSection = activeSection is "MAIN" or "HISTORY" ? activeSection : "BOTH",
            StudentSummaries = summaries,
            Charges = filteredChargeRows,
            TransactionHistory = history
        };

        await PopulateFilterDropdownsAsync(model, classId);
        return View(model);
    }


    // GET: StudentCharges/PayFees
    // Dedicated collection screen. Students with previous arrears remain visible
    // even when their current student status is DROPPED, LEFT, or GRADUATED.
    [HttpGet]
    public async Task<IActionResult> PayFees(
        string? search,
        int? academicYearId,
        int? classId,
        int? sectionId)
    {
        var students = await _context.Students
            .AsNoTracking()
            .Include(s => s.StudentEnrollments).ThenInclude(e => e.Class)
            .Include(s => s.StudentEnrollments).ThenInclude(e => e.Section)
            .Include(s => s.StudentEnrollments).ThenInclude(e => e.AcademicYear)
            .ToListAsync();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            students = students.Where(s =>
                s.StudentName.ToLower().Contains(term) ||
                s.FatherName.ToLower().Contains(term) ||
                s.AdmissionNo.ToLower().Contains(term) ||
                s.RollNo.ToLower().Contains(term) ||
                (!string.IsNullOrWhiteSpace(s.CnicBform) && s.CnicBform.ToLower().Contains(term)) ||
                s.StudentEnrollments.Any(e => e.RollNo.ToLower().Contains(term)))
                .ToList();
        }

        if (academicYearId.HasValue)
            students = students.Where(s => s.StudentEnrollments.Any(e => e.AcademicYearId == academicYearId.Value)).ToList();
        if (classId.HasValue)
            students = students.Where(s => s.StudentEnrollments.Any(e => e.ClassId == classId.Value)).ToList();
        if (sectionId.HasValue)
            students = students.Where(s => s.StudentEnrollments.Any(e => e.SectionId == sectionId.Value)).ToList();

        var studentIds = students.Select(s => s.StudentId).ToList();
        var allCharges = await _context.StudentCharges
            .AsNoTracking()
            .Include(c => c.AcademicYear)
            .Include(c => c.Enrollment).ThenInclude(e => e!.Class)
            .Include(c => c.Enrollment).ThenInclude(e => e!.Section)
            .Include(c => c.FeeDiscounts)
            .Include(c => c.PaymentAllocations)
            .Where(c => studentIds.Contains(c.StudentId))
            .ToListAsync();

        var today = DateOnly.FromDateTime(DateTime.Today);
        var chargesByStudent = allCharges
            .Select(c => BuildChargeRow(c, today))
            .Where(r => r.BalanceDue > 0m)
            .GroupBy(r => r.Charge.StudentId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var rows = new List<PayFeesStudentRow>();
        foreach (var student in students)
        {
            if (!chargesByStudent.TryGetValue(student.StudentId, out var unpaid) || unpaid.Count == 0)
                continue;

            var latest = student.StudentEnrollments
                .OrderByDescending(e => e.AcademicYear.IsCurrent)
                .ThenByDescending(e => e.EnrollmentDate)
                .FirstOrDefault();

            rows.Add(new PayFeesStudentRow
            {
                StudentId = student.StudentId,
                StudentName = student.StudentName,
                FatherName = student.FatherName,
                AdmissionNo = student.AdmissionNo,
                CnicBform = student.CnicBform,
                RollNo = latest?.RollNo ?? student.RollNo,
                CurrentStatus = student.CurrentStatus,
                ClassName = latest?.Class.ClassName ?? "-",
                SectionName = latest?.Section?.SectionName ?? "-",
                YearName = latest?.AcademicYear.YearName ?? "-",
                TotalBalanceDue = unpaid.Sum(r => r.BalanceDue),
                UnpaidChargeCount = unpaid.Count
            });
        }

        var model = new PayFeesViewModel
        {
            Search = search,
            AcademicYearId = academicYearId,
            ClassId = classId,
            SectionId = sectionId,
            Students = rows.OrderBy(r => r.StudentName).ToList(),
            AcademicYears = await _context.AcademicYears.AsNoTracking()
                .OrderByDescending(y => y.IsCurrent).ThenByDescending(y => y.StartDate)
                .Select(y => new SelectListItem { Value = y.AcademicYearId.ToString(), Text = y.YearName })
                .ToListAsync(),
            Classes = await _context.Classes.AsNoTracking()
                .OrderBy(c => c.DisplayOrder).ThenBy(c => c.ClassName)
                .Select(c => new SelectListItem { Value = c.ClassId.ToString(), Text = c.ClassName })
                .ToListAsync()
        };

        if (classId.HasValue)
        {
            model.Sections = await _context.Sections.AsNoTracking()
                .Where(s => s.ClassId == classId.Value && s.IsActive)
                .OrderBy(s => s.SectionName)
                .Select(s => new SelectListItem { Value = s.SectionId.ToString(), Text = s.SectionName })
                .ToListAsync();
        }

        return View(model);
    }

    // GET: StudentCharges/StudentFeeOverview/5
    [HttpGet]
    public async Task<IActionResult> StudentFeeOverview(long studentId)
    {
        var student = await _context.Students
            .AsNoTracking()
            .Include(s => s.StudentEnrollments).ThenInclude(e => e.Class)
            .Include(s => s.StudentEnrollments).ThenInclude(e => e.Section)
            .Include(s => s.StudentEnrollments).ThenInclude(e => e.AcademicYear)
            .FirstOrDefaultAsync(s => s.StudentId == studentId);

        if (student == null) return NotFound();

        var latest = student.StudentEnrollments
            .OrderByDescending(e => e.AcademicYear.IsCurrent)
            .ThenByDescending(e => e.EnrollmentDate)
            .FirstOrDefault();

        var charges = await _context.StudentCharges
            .AsNoTracking()
            .Include(c => c.AcademicYear)
            .Include(c => c.Enrollment).ThenInclude(e => e!.Class)
            .Include(c => c.Enrollment).ThenInclude(e => e!.Section)
            .Include(c => c.FeeDiscounts)
            .Include(c => c.PaymentAllocations).ThenInclude(a => a.Payment)
            .Where(c => c.StudentId == studentId)
            .OrderBy(c => c.ChargeMonth ?? c.DueDate ?? DateOnly.FromDateTime(c.CreatedAt))
            .ThenBy(c => c.ChargeId)
            .ToListAsync();

        var today = DateOnly.FromDateTime(DateTime.Today);
        var model = new StudentFeeOverviewViewModel
        {
            Student = student,
            ClassName = latest?.Class.ClassName ?? "-",
            SectionName = latest?.Section?.SectionName ?? "-",
            YearName = latest?.AcademicYear.YearName ?? "-",
            Charges = charges.Select(c => BuildChargeRow(c, today)).ToList()
        };

        return View(model);
    }

    // GET: StudentCharges/GenerateFees
    [HttpGet]
    public async Task<IActionResult> GenerateFees(
        int? academicYearId,
        int? classId,
        int? sectionId,
        long? studentId,
        string? billingMonthInput,
        string? feeType,
        string? targetScope,
        decimal? lateFeeExtraCharge)
    {
        var currentYearId = academicYearId ?? await _context.AcademicYears
            .OrderByDescending(y => y.IsCurrent)
            .ThenByDescending(y => y.StartDate)
            .Select(y => y.AcademicYearId)
            .FirstOrDefaultAsync();

        var billingMonth = ParseBillingMonth(billingMonthInput);
        var defaultDue = new DateOnly(
            billingMonth.Year,
            billingMonth.Month,
            Math.Min(10, DateTime.DaysInMonth(billingMonth.Year, billingMonth.Month)));

        var model = new GenerateFeesViewModel
        {
            FeeType = feeType is "ANNUAL_FUND" or "BOTH" ? feeType : "MONTHLY_FEE",
            TargetScope = targetScope is "CLASS" or "SECTION" or "STUDENT" ? targetScope : "ALL_CLASSES",
            AcademicYearId = currentYearId,
            ClassId = classId,
            SectionId = sectionId,
            StudentId = studentId,
            BillingMonthInput = billingMonth.ToString("yyyy-MM"),
            DueDate = defaultDue,
            LateFeeExtraCharge = lateFeeExtraCharge
        };

        await PopulateGenerateFeesDropdownsAndRecordsAsync(model);
        return View(model);
    }

    // POST: StudentCharges/GenerateFees
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> GenerateFees(GenerateFeesViewModel model)
    {
        model.FeeType = model.FeeType is "ANNUAL_FUND" or "BOTH" ? model.FeeType : "MONTHLY_FEE";
        model.TargetScope = model.TargetScope is "CLASS" or "SECTION" or "STUDENT" ? model.TargetScope : "ALL_CLASSES";

        if (model.AcademicYearId <= 0 || !await _context.AcademicYears.AnyAsync(y => y.AcademicYearId == model.AcademicYearId))
        {
            ModelState.AddModelError(nameof(model.AcademicYearId), "Please select a valid academic year.");
        }

        if (model.TargetScope is "CLASS" or "SECTION" && (!model.ClassId.HasValue || model.ClassId.Value <= 0))
        {
            ModelState.AddModelError(nameof(model.ClassId), "Please select a class.");
        }

        if (model.TargetScope == "SECTION" && model.ClassId.HasValue && model.ClassId.Value > 0)
        {
            var hasSections = await _context.Sections.AnyAsync(s => s.ClassId == model.ClassId.Value && s.IsActive);
            if (hasSections && (!model.SectionId.HasValue || model.SectionId.Value <= 0))
            {
                ModelState.AddModelError(nameof(model.SectionId), "Please select a section for the chosen class.");
            }
        }

        if (model.TargetScope == "STUDENT" && (!model.StudentId.HasValue || model.StudentId.Value <= 0))
        {
            ModelState.AddModelError(nameof(model.StudentId), "Please select a student.");
        }

        if (model.LateFeeExtraCharge.HasValue && model.LateFeeExtraCharge.Value < 0)
        {
            ModelState.AddModelError(nameof(model.LateFeeExtraCharge), "Late fee extra charge cannot be negative.");
        }

        var billingMonth = ParseBillingMonth(model.BillingMonthInput);

        if (!ModelState.IsValid)
        {
            await PopulateGenerateFeesDropdownsAndRecordsAsync(model);
            return View(model);
        }

        var enrollmentsQuery = _context.StudentEnrollments
            .Include(e => e.AcademicYear)
            .Where(e => e.AcademicYearId == model.AcademicYearId && e.Status.ToUpper() == "ACTIVE");

        if (model.TargetScope == "CLASS" && model.ClassId.HasValue)
        {
            enrollmentsQuery = enrollmentsQuery.Where(e => e.ClassId == model.ClassId.Value);
        }
        else if (model.TargetScope == "SECTION" && model.ClassId.HasValue)
        {
            enrollmentsQuery = enrollmentsQuery.Where(e => e.ClassId == model.ClassId.Value);
            if (model.SectionId.HasValue)
            {
                enrollmentsQuery = enrollmentsQuery.Where(e => e.SectionId == model.SectionId.Value);
            }
        }
        else if (model.TargetScope == "STUDENT" && model.StudentId.HasValue)
        {
            enrollmentsQuery = enrollmentsQuery.Where(e => e.StudentId == model.StudentId.Value);
        }

        var enrollments = await enrollmentsQuery.ToListAsync();
        if (enrollments.Count == 0)
        {
            TempData["ErrorMessage"] = "No active enrolled students matched the selected Academic Year and scope.";
            await PopulateGenerateFeesDropdownsAndRecordsAsync(model);
            return View(model);
        }

        var feeStructures = await _context.FeeStructures
            .AsNoTracking()
            .Where(f => f.AcademicYearId == model.AcademicYearId)
            .ToDictionaryAsync(f => f.ClassId);

        bool generateMonthly = model.FeeType is "MONTHLY_FEE" or "BOTH";
        bool generateAnnual = model.FeeType is "ANNUAL_FUND" or "BOTH";

        var existingMonthlySet = generateMonthly
            ? (await _context.StudentCharges
                .Where(c => c.AcademicYearId == model.AcademicYearId
                            && c.ChargeType == "MONTHLY_FEE"
                            && c.ChargeMonth.HasValue
                            && c.ChargeMonth.Value.Year == billingMonth.Year
                            && c.ChargeMonth.Value.Month == billingMonth.Month)
                .Select(c => c.StudentId)
                .ToListAsync())
                .ToHashSet()
            : new HashSet<long>();

        var existingAnnualSet = generateAnnual
            ? (await _context.StudentCharges
                .Where(c => c.AcademicYearId == model.AcademicYearId && c.ChargeType == "ANNUAL_FUND")
                .Select(c => c.StudentId)
                .ToListAsync())
                .ToHashSet()
            : new HashSet<long>();

        var createdCharges = new List<StudentCharge>();
        int monthlyAdded = 0;
        int annualAdded = 0;
        int skippedNoFee = 0;

        await using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            foreach (var enrollment in enrollments)
            {
                feeStructures.TryGetValue(enrollment.ClassId, out var fee);

                if (generateMonthly && !existingMonthlySet.Contains(enrollment.StudentId))
                {
                    if (fee != null && fee.MonthlyFee > 0)
                    {
                        var charge = new StudentCharge
                        {
                            StudentId = enrollment.StudentId,
                            EnrollmentId = enrollment.EnrollmentId,
                            AcademicYearId = enrollment.AcademicYearId,
                            ChargeType = "MONTHLY_FEE",
                            ChargeMonth = billingMonth,
                            Description = $"Monthly Fee - {billingMonth:MMM yyyy}",
                            Amount = fee.MonthlyFee,
                            DueDate = model.DueDate,
                            CreatedAt = DateTime.Now
                        };
                        _context.StudentCharges.Add(charge);
                        createdCharges.Add(charge);
                        existingMonthlySet.Add(enrollment.StudentId);
                        monthlyAdded++;
                    }
                    else
                    {
                        skippedNoFee++;
                    }
                }

                if (generateAnnual && !existingAnnualSet.Contains(enrollment.StudentId))
                {
                    if (fee != null && fee.AnnualFund > 0)
                    {
                        var charge = new StudentCharge
                        {
                            StudentId = enrollment.StudentId,
                            EnrollmentId = enrollment.EnrollmentId,
                            AcademicYearId = enrollment.AcademicYearId,
                            ChargeType = "ANNUAL_FUND",
                            ChargeMonth = null,
                            Description = $"Annual Fund - {enrollment.AcademicYear.YearName}",
                            Amount = fee.AnnualFund,
                            DueDate = model.DueDate,
                            CreatedAt = DateTime.Now
                        };
                        _context.StudentCharges.Add(charge);
                        createdCharges.Add(charge);
                        existingAnnualSet.Add(enrollment.StudentId);
                        annualAdded++;
                    }
                    else
                    {
                        skippedNoFee++;
                    }
                }
            }

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            if (model.LateFeeExtraCharge.HasValue && model.LateFeeExtraCharge.Value > 0 && createdCharges.Count > 0)
            {
                LateFeeSettingsStore.SaveChargeLateFees(
                    _env.ContentRootPath,
                    createdCharges.Select(c => (c.ChargeId, model.LateFeeExtraCharge.Value)));
            }

            if (monthlyAdded > 0 || annualAdded > 0)
            {
                var lateNote = model.LateFeeExtraCharge.HasValue && model.LateFeeExtraCharge.Value > 0
                    ? $" Optional after-due-date extra charge set to Rs. {model.LateFeeExtraCharge.Value:N2}."
                    : string.Empty;
                TempData["SuccessMessage"] = $"Generated {monthlyAdded} Monthly Fee(s) and {annualAdded} Annual Fund(s).{lateNote}";
            }
            else if (skippedNoFee > 0)
            {
                TempData["ErrorMessage"] = "No fees generated because the selected class(es) have no Fee Structure amounts defined.";
            }
            else
            {
                TempData["SuccessMessage"] = "All matching students already have the selected fee(s) generated.";
            }

            return RedirectToAction(nameof(GenerateFees), new
            {
                academicYearId = model.AcademicYearId,
                classId = model.ClassId,
                sectionId = model.SectionId,
                studentId = model.StudentId,
                billingMonthInput = billingMonth.ToString("yyyy-MM"),
                feeType = model.FeeType,
                targetScope = model.TargetScope,
                lateFeeExtraCharge = model.LateFeeExtraCharge
            });
        }
        catch (DbUpdateException ex)
        {
            await transaction.RollbackAsync();
            ModelState.AddModelError(string.Empty, $"Unable to generate fees: {ex.InnerException?.Message ?? ex.Message}");
            await PopulateGenerateFeesDropdownsAndRecordsAsync(model);
            return View(model);
        }
    }

    // GET: StudentCharges/Challan
    [HttpGet]
    public async Task<IActionResult> Challan(long studentId, long? chargeId, string? billingMonthInput, decimal? extraCharge)
    {
        var student = await _context.Students
            .AsNoTracking()
            .Include(s => s.StudentEnrollments)
                .ThenInclude(e => e.Class)
            .Include(s => s.StudentEnrollments)
                .ThenInclude(e => e.Section)
            .Include(s => s.StudentEnrollments)
                .ThenInclude(e => e.AcademicYear)
            .FirstOrDefaultAsync(s => s.StudentId == studentId);

        if (student == null) return NotFound();

        var latestEnrollment = student.StudentEnrollments
            .OrderByDescending(e => e.AcademicYear.IsCurrent)
            .ThenByDescending(e => e.EnrollmentDate)
            .FirstOrDefault();

        var chargesQuery = _context.StudentCharges
            .AsNoTracking()
            .Include(c => c.AcademicYear)
            .Include(c => c.Enrollment)
                .ThenInclude(e => e!.Class)
            .Include(c => c.Enrollment)
                .ThenInclude(e => e!.Section)
            .Include(c => c.FeeDiscounts)
            .Include(c => c.PaymentAllocations)
            .Where(c => c.StudentId == studentId);

        if (chargeId.HasValue)
        {
            chargesQuery = chargesQuery.Where(c => c.ChargeId == chargeId.Value);
        }

        var today = DateOnly.FromDateTime(DateTime.Today);
        var chargeRows = (await chargesQuery
                .OrderBy(c => c.ChargeMonth ?? c.DueDate ?? DateOnly.FromDateTime(c.CreatedAt))
                .ThenBy(c => c.ChargeId)
                .ToListAsync())
            .Select(c => BuildChargeRow(c, today))
            .ToList();

        if (!chargeId.HasValue)
        {
            var unpaidOnly = chargeRows.Where(r => r.BalanceDue > 0).ToList();
            if (unpaidOnly.Count > 0)
            {
                chargeRows = unpaidOnly;
            }
        }

        if (chargeId.HasValue && chargeRows.Count == 0)
        {
            return NotFound();
        }

        var billingMonth = ParseBillingMonth(billingMonthInput);
        var firstCharge = chargeRows.FirstOrDefault()?.Charge;
        var dueDate = firstCharge?.DueDate ?? chargeRows.Select(r => r.Charge.DueDate).FirstOrDefault(d => d.HasValue);

        var chargeLateFees = LateFeeSettingsStore.LoadChargeLateFees(_env.ContentRootPath);

        bool anyAlreadyHasLateFee = chargeRows.Any(r => HasLateFeeApplied(r.Charge));
        var eligibleWithoutLateFee = chargeRows
            .Where(r => r.BalanceDue > 0 && (r.Charge.ChargeType is "MONTHLY_FEE" or "ANNUAL_FUND") && !HasLateFeeApplied(r.Charge))
            .ToList();

        bool lateFeeAlreadyIncluded = anyAlreadyHasLateFee && eligibleWithoutLateFee.Count == 0;

        decimal resolvedExtraCharge = 0m;
        if (!lateFeeAlreadyIncluded)
        {
            if (extraCharge.HasValue)
            {
                resolvedExtraCharge = Math.Max(0m, decimal.Round(extraCharge.Value, 2, MidpointRounding.AwayFromZero));
            }
            else
            {
                resolvedExtraCharge = eligibleWithoutLateFee
                    .Where(r => chargeLateFees.ContainsKey(r.Charge.ChargeId))
                    .Select(r => chargeLateFees[r.Charge.ChargeId])
                    .FirstOrDefault();
            }
        }

        var items = chargeRows.Select(r => new FeeChallanLineItem
        {
            ChargeId = r.Charge.ChargeId,
            Description = !string.IsNullOrWhiteSpace(r.Charge.Description)
                ? r.Charge.Description
                : r.Charge.ChargeType.Replace('_', ' '),
            ChargeType = r.Charge.ChargeType,
            GrossAmount = r.Charge.Amount,
            DiscountAmount = r.DiscountAmount,
            PaidAmount = r.PaidAmount,
            BalanceDue = r.BalanceDue
        }).ToList();

        var monthLabel = firstCharge?.ChargeMonth?.ToString("MMMM yyyy")
            ?? (!string.IsNullOrWhiteSpace(billingMonthInput) ? billingMonth.ToString("MMMM yyyy") : DateTime.Today.ToString("MMMM yyyy"));

        var challan = new FeeChallanViewModel
        {
            ChallanNo = chargeId.HasValue ? $"CH-{chargeId.Value:D5}" : $"CH-{DateTime.Today:yyyyMM}-{student.StudentId:D4}",
            IssueDate = today,
            DueDate = dueDate,
            BillingMonthLabel = monthLabel,
            StudentId = student.StudentId,
            FocusChargeId = chargeId,
            AdmissionNo = student.AdmissionNo,
            RollNo = !string.IsNullOrWhiteSpace(latestEnrollment?.RollNo) ? latestEnrollment.RollNo : student.RollNo,
            StudentName = student.StudentName,
            FatherName = student.FatherName,
            ClassName = firstCharge?.Enrollment?.Class?.ClassName ?? latestEnrollment?.Class.ClassName ?? "-",
            SectionName = firstCharge?.Enrollment?.Section?.SectionName ?? latestEnrollment?.Section?.SectionName ?? "-",
            YearName = firstCharge?.AcademicYear?.YearName ?? latestEnrollment?.AcademicYear.YearName ?? "-",
            Items = items,
            LateFeeAlreadyIncluded = lateFeeAlreadyIncluded,
            OptionalExtraCharge = resolvedExtraCharge
        };

        return View(challan);
    }

    // POST: StudentCharges/GenerateCurrentMonthFees
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> GenerateCurrentMonthFees(
        string? billingMonthInput,
        DateOnly? defaultDueDate,
        int? academicYearId,
        int? classId,
        int? sectionId,
        long? singleStudentId)
    {
        var billingMonth = ParseBillingMonth(billingMonthInput);
        var dueDate = defaultDueDate ?? new DateOnly(
            billingMonth.Year,
            billingMonth.Month,
            Math.Min(10, DateTime.DaysInMonth(billingMonth.Year, billingMonth.Month)));

        var enrollmentsQuery = _context.StudentEnrollments
            .Where(e => e.Status.ToUpper() == "ACTIVE");

        if (singleStudentId.HasValue)
        {
            enrollmentsQuery = enrollmentsQuery.Where(e => e.StudentId == singleStudentId.Value);
        }
        else
        {
            if (academicYearId.HasValue) enrollmentsQuery = enrollmentsQuery.Where(e => e.AcademicYearId == academicYearId.Value);
            if (classId.HasValue) enrollmentsQuery = enrollmentsQuery.Where(e => e.ClassId == classId.Value);
            if (sectionId.HasValue) enrollmentsQuery = enrollmentsQuery.Where(e => e.SectionId == sectionId.Value);
        }

        var enrollments = await enrollmentsQuery.ToListAsync();
        var feeStructures = await _context.FeeStructures
            .AsNoTracking()
            .ToDictionaryAsync(f => (f.AcademicYearId, f.ClassId));

        var existingSet = (await _context.StudentCharges
            .Where(c => c.ChargeType == "MONTHLY_FEE"
                        && c.ChargeMonth.HasValue
                        && c.ChargeMonth.Value.Year == billingMonth.Year
                        && c.ChargeMonth.Value.Month == billingMonth.Month)
            .Select(c => new { c.StudentId, c.AcademicYearId })
            .ToListAsync())
            .Select(x => (x.StudentId, x.AcademicYearId))
            .ToHashSet();

        int addedCount = 0;
        int skippedNoFee = 0;

        await using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            foreach (var enrollment in enrollments)
            {
                if (existingSet.Contains((enrollment.StudentId, enrollment.AcademicYearId)))
                {
                    continue;
                }

                if (!feeStructures.TryGetValue((enrollment.AcademicYearId, enrollment.ClassId), out var fee) || fee.MonthlyFee <= 0)
                {
                    skippedNoFee++;
                    continue;
                }

                _context.StudentCharges.Add(new StudentCharge
                {
                    StudentId = enrollment.StudentId,
                    EnrollmentId = enrollment.EnrollmentId,
                    AcademicYearId = enrollment.AcademicYearId,
                    ChargeType = "MONTHLY_FEE",
                    ChargeMonth = billingMonth,
                    Description = $"Monthly Fee - {billingMonth:MMM yyyy}",
                    Amount = fee.MonthlyFee,
                    DueDate = dueDate,
                    CreatedAt = DateTime.Now
                });

                existingSet.Add((enrollment.StudentId, enrollment.AcademicYearId));
                addedCount++;
            }

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            TempData["SuccessMessage"] = addedCount > 0
                ? $"Added monthly fee ({billingMonth:MMM yyyy}) for {addedCount} student(s)."
                : skippedNoFee > 0
                    ? "No charges added because selected student(s) have no Monthly Fee configured in Fee Structure."
                    : $"Monthly fee ({billingMonth:MMM yyyy}) was already added for all matching students.";
        }
        catch (DbUpdateException ex)
        {
            await transaction.RollbackAsync();
            TempData["ErrorMessage"] = $"Unable to generate monthly fees: {ex.InnerException?.Message ?? ex.Message}";
        }

        return RedirectToAction(nameof(Index), new
        {
            billingMonthInput = billingMonth.ToString("yyyy-MM"),
            defaultDueDate = dueDate.ToString("yyyy-MM-dd"),
            academicYearId,
            classId,
            sectionId,
            studentId = singleStudentId
        });
    }

    // POST: StudentCharges/GenerateAnnualFees
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> GenerateAnnualFees(
        string? billingMonthInput,
        DateOnly? defaultDueDate,
        int? academicYearId,
        int? classId,
        int? sectionId,
        long? singleStudentId)
    {
        var dueDate = defaultDueDate ?? DateOnly.FromDateTime(DateTime.Today.AddDays(10));

        var enrollmentsQuery = _context.StudentEnrollments
            .Include(e => e.AcademicYear)
            .Where(e => e.Status.ToUpper() == "ACTIVE");

        if (singleStudentId.HasValue)
        {
            enrollmentsQuery = enrollmentsQuery.Where(e => e.StudentId == singleStudentId.Value);
        }
        else
        {
            if (academicYearId.HasValue) enrollmentsQuery = enrollmentsQuery.Where(e => e.AcademicYearId == academicYearId.Value);
            if (classId.HasValue) enrollmentsQuery = enrollmentsQuery.Where(e => e.ClassId == classId.Value);
            if (sectionId.HasValue) enrollmentsQuery = enrollmentsQuery.Where(e => e.SectionId == sectionId.Value);
        }

        var enrollments = await enrollmentsQuery.ToListAsync();
        var feeStructures = await _context.FeeStructures
            .AsNoTracking()
            .ToDictionaryAsync(f => (f.AcademicYearId, f.ClassId));

        var existingAnnualSet = (await _context.StudentCharges
            .Where(c => c.ChargeType == "ANNUAL_FUND")
            .Select(c => new { c.StudentId, c.AcademicYearId })
            .ToListAsync())
            .Select(x => (x.StudentId, x.AcademicYearId))
            .ToHashSet();

        int addedCount = 0;
        int skippedNoFee = 0;

        await using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            foreach (var enrollment in enrollments)
            {
                if (existingAnnualSet.Contains((enrollment.StudentId, enrollment.AcademicYearId)))
                {
                    continue;
                }

                if (!feeStructures.TryGetValue((enrollment.AcademicYearId, enrollment.ClassId), out var fee) || fee.AnnualFund <= 0)
                {
                    skippedNoFee++;
                    continue;
                }

                _context.StudentCharges.Add(new StudentCharge
                {
                    StudentId = enrollment.StudentId,
                    EnrollmentId = enrollment.EnrollmentId,
                    AcademicYearId = enrollment.AcademicYearId,
                    ChargeType = "ANNUAL_FUND",
                    ChargeMonth = null,
                    Description = $"Annual Fund - {enrollment.AcademicYear.YearName}",
                    Amount = fee.AnnualFund,
                    DueDate = dueDate,
                    CreatedAt = DateTime.Now
                });

                existingAnnualSet.Add((enrollment.StudentId, enrollment.AcademicYearId));
                addedCount++;
            }

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            TempData["SuccessMessage"] = addedCount > 0
                ? $"Generated Annual Fee for {addedCount} student(s). Existing/paid annual fees were skipped."
                : skippedNoFee > 0
                    ? "No annual fees added because selected student(s) have Annual Fund = 0 in Fee Structure."
                    : "Annual Fee was already generated/paid for all matching students.";
        }
        catch (DbUpdateException ex)
        {
            await transaction.RollbackAsync();
            TempData["ErrorMessage"] = $"Unable to generate annual fees: {ex.InnerException?.Message ?? ex.Message}";
        }

        return RedirectToAction(nameof(Index), new
        {
            billingMonthInput,
            defaultDueDate = dueDate.ToString("yyyy-MM-dd"),
            academicYearId,
            classId,
            sectionId,
            studentId = singleStudentId
        });
    }

    // GET: StudentCharges/NextSession
    [HttpGet]
    public async Task<IActionResult> NextSession(int? sourceAcademicYearId, int? targetAcademicYearId, int? classId)
    {
        var years = await _context.AcademicYears
            .OrderByDescending(y => y.IsCurrent)
            .ThenByDescending(y => y.StartDate)
            .ToListAsync();

        var currentYear = years.FirstOrDefault(y => y.IsCurrent) ?? years.FirstOrDefault();
        var resolvedSourceId = sourceAcademicYearId ?? currentYear?.AcademicYearId ?? 0;

        var model = new NextSessionSetupViewModel
        {
            SourceAcademicYearId = resolvedSourceId,
            TargetAcademicYearId = targetAcademicYearId ?? (resolvedSourceId > 0 ? resolvedSourceId : null),
            ClassId = classId,
            ClassScope = classId.HasValue ? "SPECIFIC" : "ALL",
            SelectedClassIds = classId.HasValue ? [classId.Value] : new List<int>(),
            CreateNewYear = false,
            NewStartDate = currentYear != null ? currentYear.EndDate.AddDays(1) : DateOnly.FromDateTime(DateTime.Today),
            NewEndDate = currentYear != null ? currentYear.EndDate.AddYears(1) : DateOnly.FromDateTime(DateTime.Today.AddYears(1)),
            AnnualFeeDueDate = DateOnly.FromDateTime(DateTime.Today.AddDays(15))
        };

        await PopulateNextSessionDropdownsAndPreviewsAsync(model);
        return View(model);
    }

    // POST: StudentCharges/NextSession
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> NextSession(NextSessionSetupViewModel model)
    {
        model.ClassScope = model.ClassScope == "SPECIFIC" ? "SPECIFIC" : "ALL";
        model.SelectedClassIds = (model.SelectedClassIds ?? new List<int>()).Where(id => id > 0).Distinct().ToList();

        if (model.SourceAcademicYearId <= 0 || !await _context.AcademicYears.AnyAsync(y => y.AcademicYearId == model.SourceAcademicYearId))
        {
            ModelState.AddModelError(nameof(model.SourceAcademicYearId), "Select a valid source academic year.");
        }

        if (model.ClassScope == "SPECIFIC" && model.SelectedClassIds.Count == 0)
        {
            ModelState.AddModelError(nameof(model.SelectedClassIds), "Select at least one specific class, or choose 'All Classes'.");
        }

        if (model.CreateNewYear)
        {
            if (string.IsNullOrWhiteSpace(model.NewYearName))
            {
                ModelState.AddModelError(nameof(model.NewYearName), "Enter a name for the new session (e.g. 2027-2028).");
            }
            else if (await _context.AcademicYears.AnyAsync(y => y.YearName == model.NewYearName.Trim()))
            {
                ModelState.AddModelError(nameof(model.NewYearName), "An academic year with this name already exists.");
            }

            if (model.NewEndDate <= model.NewStartDate)
            {
                ModelState.AddModelError(nameof(model.NewEndDate), "End date must be after start date.");
            }
        }
        else
        {
            if (!model.TargetAcademicYearId.HasValue || model.TargetAcademicYearId.Value <= 0)
            {
                ModelState.AddModelError(nameof(model.TargetAcademicYearId), "Select a target academic year or choose 'Create New Session'.");
            }
        }

        if (model.ApplyFeeIncrease)
        {
            if (!model.IncreaseMonthlyFee && !model.IncreaseAnnualFund)
            {
                ModelState.AddModelError(nameof(model.IncreaseMonthlyFee), "Select at least Monthly Fee or Annual Fund to apply an increase.");
            }
            if (model.IncreaseMode is not ("PERCENT" or "FIXED"))
            {
                ModelState.AddModelError(nameof(model.IncreaseMode), "Select Percentage or Fixed Amount increase.");
            }
            if (model.IncreaseValue <= 0)
            {
                ModelState.AddModelError(nameof(model.IncreaseValue), "Increase value must be greater than zero when fee increase is enabled.");
            }
            if (model.IncreaseMode == "PERCENT" && model.IncreaseValue > 1000)
            {
                ModelState.AddModelError(nameof(model.IncreaseValue), "Percentage increase cannot exceed 1000%.");
            }
        }

        if (!ModelState.IsValid)
        {
            await PopulateNextSessionDropdownsAndPreviewsAsync(model);
            return View(model);
        }

        await using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            AcademicYear targetYear;
            if (model.CreateNewYear)
            {
                targetYear = new AcademicYear
                {
                    YearName = model.NewYearName!.Trim(),
                    StartDate = model.NewStartDate,
                    EndDate = model.NewEndDate,
                    IsCurrent = model.MarkTargetAsCurrent
                };
                _context.AcademicYears.Add(targetYear);
                await _context.SaveChangesAsync();
            }
            else
            {
                targetYear = await _context.AcademicYears.FirstAsync(y => y.AcademicYearId == model.TargetAcademicYearId!.Value);
            }

            if (model.MarkTargetAsCurrent)
            {
                var otherYears = await _context.AcademicYears
                    .Where(y => y.AcademicYearId != targetYear.AcademicYearId && y.IsCurrent)
                    .ToListAsync();
                foreach (var y in otherYears)
                {
                    y.IsCurrent = false;
                }
                targetYear.IsCurrent = true;
                await _context.SaveChangesAsync();
            }

            var allClassIds = await _context.Classes
                .OrderBy(c => c.DisplayOrder)
                .Select(c => c.ClassId)
                .ToListAsync();

            var scopedClassIds = model.ClassScope == "SPECIFIC"
                ? allClassIds.Where(id => model.SelectedClassIds.Contains(id)).ToList()
                : allClassIds;

            // 1. Copy / update FeeStructures for all scoped classes in targetYear (with optional fee increase)
            var sourceFees = await _context.FeeStructures
                .Where(f => f.AcademicYearId == model.SourceAcademicYearId)
                .AsNoTracking()
                .ToDictionaryAsync(f => f.ClassId);

            var targetFees = await _context.FeeStructures
                .Where(f => f.AcademicYearId == targetYear.AcademicYearId)
                .ToDictionaryAsync(f => f.ClassId);

            int updatedStructures = 0;
            foreach (var cid in scopedClassIds)
            {
                sourceFees.TryGetValue(cid, out var src);

                if (targetFees.TryGetValue(cid, out var existingTarget))
                {
                    if (model.ApplyFeeIncrease)
                    {
                        if (model.IncreaseMonthlyFee)
                        {
                            existingTarget.MonthlyFee = CalculateRevisedFee(existingTarget.MonthlyFee, model.IncreaseMode, model.IncreaseValue);
                        }
                        if (model.IncreaseAnnualFund)
                        {
                            existingTarget.AnnualFund = CalculateRevisedFee(existingTarget.AnnualFund, model.IncreaseMode, model.IncreaseValue);
                        }
                    }
                    existingTarget.EffectiveFrom = targetYear.StartDate;
                    existingTarget.EffectiveTo = null;
                    updatedStructures++;
                }
                else
                {
                    var baseMonthly = src?.MonthlyFee ?? 0m;
                    var baseAnnual = src?.AnnualFund ?? 0m;

                    var newMonthly = model.ApplyFeeIncrease && model.IncreaseMonthlyFee
                        ? CalculateRevisedFee(baseMonthly, model.IncreaseMode, model.IncreaseValue)
                        : baseMonthly;
                    var newAnnual = model.ApplyFeeIncrease && model.IncreaseAnnualFund
                        ? CalculateRevisedFee(baseAnnual, model.IncreaseMode, model.IncreaseValue)
                        : baseAnnual;

                    if (src != null || newMonthly > 0 || newAnnual > 0)
                    {
                        var createdFee = new FeeStructure
                        {
                            AcademicYearId = targetYear.AcademicYearId,
                            ClassId = cid,
                            MonthlyFee = newMonthly,
                            AnnualFund = newAnnual,
                            EffectiveFrom = targetYear.StartDate,
                            EffectiveTo = null
                        };
                        _context.FeeStructures.Add(createdFee);
                        targetFees[cid] = createdFee;
                        updatedStructures++;
                    }
                }
            }
            await _context.SaveChangesAsync();

            // 2. Optionally carry forward active enrollments to target session
            int promotedCount = 0;
            if (model.PromoteActiveEnrollments && targetYear.AcademicYearId != model.SourceAcademicYearId)
            {
                var sourceEnrollmentsQuery = _context.StudentEnrollments
                    .Include(e => e.Student)
                    .Where(e => e.AcademicYearId == model.SourceAcademicYearId && e.Status.ToUpper() == "ACTIVE");

                if (model.ClassScope == "SPECIFIC")
                {
                    sourceEnrollmentsQuery = sourceEnrollmentsQuery.Where(e => scopedClassIds.Contains(e.ClassId));
                }

                var sourceEnrollments = await sourceEnrollmentsQuery.ToListAsync();
                var alreadyEnrolledStudents = await _context.StudentEnrollments
                    .Where(e => e.AcademicYearId == targetYear.AcademicYearId)
                    .Select(e => e.StudentId)
                    .ToHashSetAsync();

                foreach (var srcEnr in sourceEnrollments)
                {
                    if (alreadyEnrolledStudents.Contains(srcEnr.StudentId))
                    {
                        continue;
                    }

                    _context.StudentEnrollments.Add(new StudentEnrollment
                    {
                        StudentId = srcEnr.StudentId,
                        AcademicYearId = targetYear.AcademicYearId,
                        ClassId = srcEnr.ClassId,
                        SectionId = srcEnr.SectionId,
                        RollNo = !string.IsNullOrWhiteSpace(srcEnr.RollNo) ? srcEnr.RollNo : srcEnr.Student.RollNo,
                        EnrollmentDate = targetYear.StartDate,
                        Status = "ACTIVE"
                    });
                    alreadyEnrolledStudents.Add(srcEnr.StudentId);
                    promotedCount++;
                }

                await _context.SaveChangesAsync();
            }

            // 3. Automatically include Annual Fees in StudentCharges for the next session
            int annualFeesCreated = 0;
            if (model.AutoIncludeAnnualFees)
            {
                var targetEnrollmentsQuery = _context.StudentEnrollments
                    .Where(e => e.AcademicYearId == targetYear.AcademicYearId && e.Status.ToUpper() == "ACTIVE");
                if (model.ClassScope == "SPECIFIC")
                {
                    targetEnrollmentsQuery = targetEnrollmentsQuery.Where(e => scopedClassIds.Contains(e.ClassId));
                }

                var targetEnrollments = await targetEnrollmentsQuery.ToListAsync();
                var existingAnnualStudents = await _context.StudentCharges
                    .Where(c => c.AcademicYearId == targetYear.AcademicYearId && c.ChargeType == "ANNUAL_FUND")
                    .Select(c => c.StudentId)
                    .ToHashSetAsync();

                foreach (var enr in targetEnrollments)
                {
                    if (existingAnnualStudents.Contains(enr.StudentId))
                    {
                        continue;
                    }

                    if (!targetFees.TryGetValue(enr.ClassId, out var fee) || fee.AnnualFund <= 0)
                    {
                        continue;
                    }

                    _context.StudentCharges.Add(new StudentCharge
                    {
                        StudentId = enr.StudentId,
                        EnrollmentId = enr.EnrollmentId,
                        AcademicYearId = targetYear.AcademicYearId,
                        ChargeType = "ANNUAL_FUND",
                        ChargeMonth = null,
                        Description = $"Annual Fund - {targetYear.YearName}",
                        Amount = fee.AnnualFund,
                        DueDate = model.AnnualFeeDueDate,
                        CreatedAt = DateTime.Now
                    });
                    existingAnnualStudents.Add(enr.StudentId);
                    annualFeesCreated++;
                }

                await _context.SaveChangesAsync();
            }

            await transaction.CommitAsync();

            var scopeMsg = model.ClassScope == "SPECIFIC"
                ? $"across {scopedClassIds.Count} selected class(es)"
                : "across all classes";

            var increaseMsg = model.ApplyFeeIncrease
                ? $" Applied {(model.IncreaseMode == "PERCENT" ? $"{model.IncreaseValue}% increase" : $"Rs. {model.IncreaseValue:N2} fixed increase")} {scopeMsg}."
                : " Fee amounts kept unchanged.";

            TempData["SuccessMessage"] =
                $"Session '{targetYear.YearName}' updated: {updatedStructures} class fee structure(s) saved.{increaseMsg} " +
                $"{promotedCount} enrollment(s) carried forward, {annualFeesCreated} Annual Fee charge(s) added.";

            return RedirectToAction(nameof(Index), new
            {
                academicYearId = targetYear.AcademicYearId,
                classId = model.ClassScope == "SPECIFIC" && scopedClassIds.Count == 1 ? scopedClassIds[0] : (int?)null,
                filterByMonth = false
            });
        }
        catch (DbUpdateException ex)
        {
            await transaction.RollbackAsync();
            ModelState.AddModelError(string.Empty, $"Unable to complete session setup: {ex.InnerException?.Message ?? ex.Message}");
            await PopulateNextSessionDropdownsAndPreviewsAsync(model);
            return View(model);
        }
    }

    // GET: StudentCharges/CreatePurchase
    [HttpGet]
    public async Task<IActionResult> CreatePurchase(long? studentId, int? academicYearId)
    {
        var currentYearId = academicYearId ?? await _context.AcademicYears
            .OrderByDescending(y => y.IsCurrent)
            .Select(y => (int?)y.AcademicYearId)
            .FirstOrDefaultAsync();

        var model = new StudentPurchaseCreateViewModel
        {
            StudentId = studentId ?? 0,
            AcademicYearId = currentYearId
        };

        await PopulatePurchaseDropdownsAsync(model);
        if (model.RecordedBy == 0 && int.TryParse(model.Users.FirstOrDefault()?.Value, out var uid))
        {
            model.RecordedBy = uid;
        }

        return View(model);
    }

    // POST: StudentCharges/CreatePurchase
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreatePurchase(StudentPurchaseCreateViewModel model)
    {
        model.Lines = (model.Lines ?? new List<StudentPurchaseLineViewModel>())
            .Where(x => x.ProductId > 0 && x.Quantity > 0)
            .ToList();

        if (model.Lines.Count == 0)
        {
            ModelState.AddModelError(nameof(model.Lines), "Add at least one product with quantity.");
        }

        if (!PurchasePaymentMethods.Contains((model.PaymentMethod ?? string.Empty).ToUpperInvariant()))
        {
            ModelState.AddModelError(nameof(model.PaymentMethod), "Select a valid payment method.");
        }

        if (!await _context.Students.AnyAsync(s => s.StudentId == model.StudentId))
        {
            ModelState.AddModelError(nameof(model.StudentId), "Select a valid student.");
        }

        if (!await _context.Users.AnyAsync(u => u.UserId == model.RecordedBy))
        {
            ModelState.AddModelError(nameof(model.RecordedBy), "Select a valid user recording the purchase.");
        }

        var productIds = model.Lines.Select(x => x.ProductId).Distinct().ToList();
        var products = await _context.Products
            .Where(x => productIds.Contains(x.ProductId) && x.IsActive)
            .ToDictionaryAsync(x => x.ProductId);

        if (products.Count != productIds.Count)
        {
            ModelState.AddModelError(nameof(model.Lines), "One or more selected products are inactive or unavailable.");
        }

        var stocks = await _context.VInventoryStocks
            .Where(x => x.ProductId.HasValue && productIds.Contains(x.ProductId.Value))
            .ToDictionaryAsync(x => x.ProductId!.Value, x => x.AvailableStock ?? 0);

        var requestedByProduct = model.Lines
            .GroupBy(l => l.ProductId)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Quantity));

        foreach (var kv in requestedByProduct)
        {
            if (!products.TryGetValue(kv.Key, out var product)) continue;
            var available = stocks.GetValueOrDefault(kv.Key, 0);
            if (kv.Value > available)
            {
                ModelState.AddModelError(nameof(model.Lines), $"Insufficient stock for {product.ProductName}. Available: {available}.");
            }
        }

        // Payment at the counter: paid in full, not paid, or partly paid
        model.PaymentStatus = (model.PaymentStatus ?? "FULL").Trim().ToUpperInvariant();
        if (model.PaymentStatus is not ("FULL" or "NONE" or "PARTIAL")) model.PaymentStatus = "FULL";
        if ((model.PaymentMethod ?? "").ToUpperInvariant() == "CREDIT" || model.AddAsStudentCharge)
        {
            if (model.PaymentStatus == "FULL") model.PaymentStatus = "NONE";
        }
        var expectedTotal = model.Lines
            .Where(l => products.ContainsKey(l.ProductId))
            .Sum(l => decimal.Round(products[l.ProductId].SalePrice * l.Quantity, 2, MidpointRounding.AwayFromZero));
        if (model.PaymentStatus == "PARTIAL")
        {
            if (!model.AmountPaidNow.HasValue || model.AmountPaidNow <= 0)
            {
                ModelState.AddModelError(nameof(model.AmountPaidNow), "Enter the amount the student paid now (greater than zero).");
            }
            else if (expectedTotal > 0 && model.AmountPaidNow > expectedTotal)
            {
                ModelState.AddModelError(nameof(model.AmountPaidNow),
                    $"Partial payment amount (Rs. {model.AmountPaidNow.Value:N2}) cannot be greater than the actual purchase value (Rs. {expectedTotal:N2}).");
            }
            else if (model.AmountPaidNow == expectedTotal && expectedTotal > 0)
            {
                model.PaymentStatus = "FULL";
            }
        }

        if (!ModelState.IsValid)
        {
            await PopulatePurchaseDropdownsAsync(model);
            return View(model);
        }

        await using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            var method = (model.PaymentMethod ?? "CASH").ToUpperInvariant();
            var purchase = new StudentPurchase
            {
                StudentId = model.StudentId,
                PurchaseDate = DateTime.Now,
                PaymentMethod = method,
                ReferenceNo = string.IsNullOrWhiteSpace(model.ReferenceNo) ? null : model.ReferenceNo.Trim(),
                RecordedBy = model.RecordedBy,
                TotalAmount = 0m
            };

            var itemDescriptions = new List<string>();
            foreach (var line in model.Lines)
            {
                var product = products[line.ProductId];
                var lineTotal = decimal.Round(product.SalePrice * line.Quantity, 2, MidpointRounding.AwayFromZero);
                purchase.TotalAmount += lineTotal;
                itemDescriptions.Add($"{product.ProductName} x{line.Quantity}");

                purchase.StudentPurchaseItems.Add(new StudentPurchaseItem
                {
                    ProductId = product.ProductId,
                    Quantity = line.Quantity,
                    UnitPrice = product.SalePrice
                });

                _context.InventoryTransactions.Add(new InventoryTransaction
                {
                    ProductId = product.ProductId,
                    StudentId = model.StudentId,
                    TransactionType = "SOLD",
                    Quantity = line.Quantity,
                    UnitCost = product.SalePrice,
                    Description = "Student purchase",
                    RecordedBy = model.RecordedBy,
                    TransactionDate = DateTime.Now
                });
            }

            _context.StudentPurchases.Add(purchase);
            await _context.SaveChangesAsync();

            // Anything not paid at the counter is saved as a remaining due (a PURCHASE charge)
            var paidNow = model.PaymentStatus switch
            {
                "FULL" => purchase.TotalAmount,
                "PARTIAL" => Math.Min(purchase.TotalAmount, Math.Max(0m, model.AmountPaidNow ?? 0m)),
                _ => 0m
            };
            var remainingDue = purchase.TotalAmount - paidNow;

            if (remainingDue > 0)
            {
                if (paidNow == 0m)
                {
                    purchase.PaymentMethod = "CREDIT";
                }

                var targetYearId = model.AcademicYearId ?? await _context.AcademicYears
                    .OrderByDescending(y => y.IsCurrent)
                    .Select(y => y.AcademicYearId)
                    .FirstOrDefaultAsync();

                var enrollment = await _context.StudentEnrollments
                    .Where(e => e.StudentId == model.StudentId && e.AcademicYearId == targetYearId)
                    .OrderByDescending(e => e.EnrollmentDate)
                    .FirstOrDefaultAsync();

                var summary = string.Join(", ", itemDescriptions);
                var desc = $"Purchase #{purchase.PurchaseId}: {summary}";
                if (desc.Length > 255) desc = desc[..252] + "...";

                var charge = new StudentCharge
                {
                    StudentId = model.StudentId,
                    EnrollmentId = enrollment?.EnrollmentId,
                    AcademicYearId = targetYearId,
                    ChargeType = "PURCHASE",
                    ChargeMonth = new DateOnly(DateTime.Today.Year, DateTime.Today.Month, 1),
                    Description = desc,
                    Amount = purchase.TotalAmount,
                    DueDate = model.DueDate ?? DateOnly.FromDateTime(DateTime.Today.AddDays(10)),
                    CreatedAt = DateTime.Now
                };
                _context.StudentCharges.Add(charge);
                await _context.SaveChangesAsync();

                if (paidNow > 0)
                {
                    // the part paid at the counter is recorded as a fee payment against this purchase
                    var counterPayment = new FeePayment
                    {
                        StudentId = model.StudentId,
                        PaymentDate = DateOnly.FromDateTime(DateTime.Today),
                        Amount = paidNow,
                        PaymentMethod = NormalizePaymentMethod(method),
                        ReferenceNo = PurchaseCounterRef(purchase.PurchaseId),
                        ReceivedBy = model.RecordedBy,
                        Remarks = $"Paid at counter for Purchase #{purchase.PurchaseId}"
                    };
                    _context.FeePayments.Add(counterPayment);
                    await _context.SaveChangesAsync();
                    _context.PaymentAllocations.Add(new PaymentAllocation
                    {
                        PaymentId = counterPayment.PaymentId,
                        ChargeId = charge.ChargeId,
                        AllocatedAmount = paidNow
                    });
                }
                await _context.SaveChangesAsync();
            }

            await transaction.CommitAsync();
            TempData["SuccessMessage"] = remainingDue > 0
                ? $"Purchase #{purchase.PurchaseId} recorded (Rs. {purchase.TotalAmount:N2}). Paid now: Rs. {paidNow:N2}. Rs. {remainingDue:N2} saved as remaining due."
                : $"Purchase #{purchase.PurchaseId} recorded and paid (Rs. {purchase.TotalAmount:N2}). Inventory updated.";
            return RedirectToAction(nameof(PurchaseHistory), new { studentId = model.StudentId });
        }
        catch (DbUpdateException ex)
        {
            await transaction.RollbackAsync();
            ModelState.AddModelError(string.Empty, $"Unable to record purchase: {ex.InnerException?.Message ?? ex.Message}");
            await PopulatePurchaseDropdownsAsync(model);
            return View(model);
        }
    }

    // GET: StudentCharges/PurchaseHistory – standalone purchase items page
    [HttpGet]
    public async Task<IActionResult> PurchaseHistory(
        long? studentId = null,
        int? academicYearId = null,
        int? classId = null,
        int? sectionId = null,
        string? search = null,
        string? statusFilter = null,
        string? dateRange = null,
        string? monthInput = null,
        DateOnly? specificDate = null,
        DateOnly? dateFrom = null,
        DateOnly? dateTo = null)
    {
        var (filteredStudentIds, hasScopeFilter, enrollmentByStudent) =
            await ResolveScopedStudentsAsync(studentId, academicYearId, classId, sectionId, search);

        var (resolvedFrom, resolvedTo) = ResolveDateWindow(dateRange, monthInput, specificDate, dateFrom, dateTo);

        var purchasesQuery = _context.StudentPurchases
            .Include(p => p.Student)
            .Include(p => p.RecordedByNavigation)
            .Include(p => p.StudentPurchaseItems)
                .ThenInclude(pi => pi.Product)
            .AsQueryable();

        if (hasScopeFilter) purchasesQuery = purchasesQuery.Where(p => filteredStudentIds.Contains(p.StudentId));
        if (resolvedFrom.HasValue) purchasesQuery = purchasesQuery.Where(p => DateOnly.FromDateTime(p.PurchaseDate) >= resolvedFrom.Value);
        if (resolvedTo.HasValue) purchasesQuery = purchasesQuery.Where(p => DateOnly.FromDateTime(p.PurchaseDate) <= resolvedTo.Value);

        var purchases = await purchasesQuery
            .OrderByDescending(p => p.PurchaseDate)
            .ThenByDescending(p => p.PurchaseId)
            .ToListAsync();

        var purchaseCharges = await _context.StudentCharges
            .Include(c => c.PaymentAllocations)
            .Include(c => c.FeeDiscounts)
            .Where(c => c.ChargeType == "PURCHASE" && (!hasScopeFilter || filteredStudentIds.Contains(c.StudentId)))
            .ToListAsync();

        var chargeByPurchaseId = new Dictionary<long, StudentCharge>();
        foreach (var c in purchaseCharges.Where(c => !string.IsNullOrWhiteSpace(c.Description)))
        {
            var m = System.Text.RegularExpressions.Regex.Match(c.Description!, @"^Purchase #(\d+)");
            if (m.Success && long.TryParse(m.Groups[1].Value, out var pid) && !chargeByPurchaseId.ContainsKey(pid))
            {
                chargeByPurchaseId[pid] = c;
            }
        }

        var rows = purchases.Select(p =>
        {
            enrollmentByStudent.TryGetValue(p.StudentId, out var enr);
            chargeByPurchaseId.TryGetValue(p.PurchaseId, out var matchedCharge);

            string payStatus;
            decimal paidAmt;
            decimal balanceDue;

            if (matchedCharge != null)
            {
                var disc = matchedCharge.FeeDiscounts.Sum(d => d.DiscountAmount);
                var paid = matchedCharge.PaymentAllocations.Sum(a => a.AllocatedAmount);
                var net = Math.Max(0m, matchedCharge.Amount - disc);
                balanceDue = Math.Max(0m, net - paid);
                paidAmt = Math.Min(net, paid);
                payStatus = balanceDue <= 0m ? "PAID" : (paid > 0m ? "PARTIAL" : "UNPAID");
            }
            else if (p.PaymentMethod != "CREDIT")
            {
                payStatus = "PAID";
                paidAmt = p.TotalAmount;
                balanceDue = 0m;
            }
            else
            {
                payStatus = "UNPAID";
                paidAmt = 0m;
                balanceDue = p.TotalAmount;
            }

            return new PurchaseHistoryRowViewModel
            {
                Purchase = p,
                ClassName = enr?.Class.ClassName ?? "-",
                SectionName = enr?.Section?.SectionName ?? "-",
                YearName = enr?.AcademicYear.YearName ?? "-",
                PayStatus = payStatus,
                PaidAmount = paidAmt,
                BalanceDue = balanceDue,
                RelatedChargeId = matchedCharge?.ChargeId
            };
        }).ToList();

        if (!string.IsNullOrWhiteSpace(statusFilter))
        {
            var normalized = statusFilter.Trim().ToUpperInvariant();
            rows = rows.Where(r => r.PayStatus == normalized).ToList();
        }

        var vm = new PurchaseHistoryViewModel
        {
            StudentId = studentId,
            AcademicYearId = academicYearId,
            ClassId = classId,
            SectionId = sectionId,
            Search = search,
            StatusFilter = statusFilter,
            DateRange = dateRange,
            MonthInput = string.IsNullOrWhiteSpace(monthInput) && dateRange == "month"
                ? DateTime.Today.ToString("yyyy-MM")
                : monthInput,
            SpecificDate = specificDate ?? (dateRange == "day" ? DateOnly.FromDateTime(DateTime.Today) : null),
            DateFrom = dateFrom,
            DateTo = dateTo,
            Rows = rows
        };

        await PopulatePurchaseHistoryDropdownsAsync(vm, classId);
        return View(vm);
    }

    // POST: StudentCharges/PayPurchase
    // Partial or full payment for a purchase item charge, strictly capped at remaining balance / actual value.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> PayPurchase(
        long purchaseId,
        decimal amount,
        string? paymentMethod,
        string? referenceNo,
        string? returnUrl)
    {
        var purchase = await _context.StudentPurchases.FirstOrDefaultAsync(p => p.PurchaseId == purchaseId);
        if (purchase == null) return NotFound();

        var charge = await FindPurchaseChargeAsync(purchaseId);
        if (charge == null)
        {
            TempData["ErrorMessage"] = $"Purchase #{purchaseId} is already paid.";
            return RedirectBack(returnUrl);
        }

        var remaining = ChargeBalance(charge);
        if (remaining <= 0m)
        {
            TempData["ErrorMessage"] = $"Purchase #{purchaseId} is already fully paid.";
            return RedirectBack(returnUrl);
        }

        var roundedAmount = decimal.Round(amount, 2, MidpointRounding.AwayFromZero);
        if (roundedAmount <= 0m)
        {
            TempData["ErrorMessage"] = "Payment amount must be greater than zero.";
            return RedirectBack(returnUrl);
        }

        var maxAllowed = Math.Min(remaining, purchase.TotalAmount);
        if (roundedAmount > maxAllowed)
        {
            TempData["ErrorMessage"] =
                $"Payment amount (Rs. {roundedAmount:N2}) cannot be greater than the remaining balance / actual value (Rs. {maxAllowed:N2}).";
            return RedirectBack(returnUrl);
        }

        var receivedBy = await CurrentUserIdAsync() ?? purchase.RecordedBy;
        await using var tx = await _context.Database.BeginTransactionAsync();
        var payment = new FeePayment
        {
            StudentId = purchase.StudentId,
            PaymentDate = DateOnly.FromDateTime(DateTime.Today),
            Amount = roundedAmount,
            PaymentMethod = NormalizePaymentMethod(paymentMethod),
            ReferenceNo = string.IsNullOrWhiteSpace(referenceNo) ? $"PUR-{purchaseId}-PAY" : referenceNo.Trim(),
            ReceivedBy = receivedBy,
            Remarks = roundedAmount < remaining
                ? $"Partial payment for Purchase #{purchaseId}"
                : $"Full payment for Purchase #{purchaseId}"
        };
        _context.FeePayments.Add(payment);
        await _context.SaveChangesAsync();

        _context.PaymentAllocations.Add(new PaymentAllocation
        {
            PaymentId = payment.PaymentId,
            ChargeId = charge.ChargeId,
            AllocatedAmount = roundedAmount
        });
        await _context.SaveChangesAsync();
        await tx.CommitAsync();

        var newRemaining = remaining - roundedAmount;
        TempData["SuccessMessage"] = newRemaining <= 0m
            ? $"Paid Rs. {roundedAmount:N2} for Purchase #{purchaseId}. Purchase is now PAID."
            : $"Recorded partial payment of Rs. {roundedAmount:N2} for Purchase #{purchaseId}. Remaining due: Rs. {newRemaining:N2}.";
        return RedirectBack(returnUrl);
    }

    // GET: StudentCharges/TransactionHistory – standalone transaction history page
    [HttpGet]
    public async Task<IActionResult> TransactionHistory(
        long? studentId = null,
        int? academicYearId = null,
        int? classId = null,
        int? sectionId = null,
        string? search = null,
        string? category = null,
        string? dateRange = null,
        string? monthInput = null,
        DateOnly? specificDate = null,
        DateOnly? dateFrom = null,
        DateOnly? dateTo = null)
    {
        var (filteredStudentIds, hasScopeFilter, enrollmentByStudent) =
            await ResolveScopedStudentsAsync(studentId, academicYearId, classId, sectionId, search);

        var (resolvedFrom, resolvedTo) = ResolveDateWindow(dateRange, monthInput, specificDate, dateFrom, dateTo);

        var allCharges = await _context.StudentCharges
            .Include(c => c.Student)
            .Include(c => c.AcademicYear)
            .Include(c => c.Enrollment).ThenInclude(e => e!.Class)
            .Include(c => c.Enrollment).ThenInclude(e => e!.Section)
            .Include(c => c.FeeDiscounts)
            .Include(c => c.PaymentAllocations).ThenInclude(pa => pa.Payment)
            .Where(c => !hasScopeFilter || filteredStudentIds.Contains(c.StudentId))
            .ToListAsync();

        if (academicYearId.HasValue)
            allCharges = allCharges.Where(c => c.AcademicYearId == academicYearId.Value).ToList();

        var todayDate = DateOnly.FromDateTime(DateTime.Today);
        var allChargeRows = allCharges.Select(c => BuildChargeRow(c, todayDate)).ToList();

        var allPurchases = await _context.StudentPurchases
            .Include(p => p.Student)
            .Include(p => p.RecordedByNavigation)
            .Include(p => p.StudentPurchaseItems).ThenInclude(pi => pi.Product)
            .Where(p => !hasScopeFilter || filteredStudentIds.Contains(p.StudentId))
            .ToListAsync();

        var history = await BuildTransactionHistoryAsync(
            filteredStudentIds, hasScopeFilter, academicYearId,
            new DateOnly(todayDate.Year, todayDate.Month, 1),
            filterByMonth: false, specificDate: null,
            statusFilter: null, allChargeRows, allPurchases, enrollmentByStudent);

        if (resolvedFrom.HasValue)
            history = history.Where(h => h.TransactionDate >= resolvedFrom.Value).ToList();
        if (resolvedTo.HasValue)
            history = history.Where(h => h.TransactionDate <= resolvedTo.Value).ToList();

        if (!string.IsNullOrWhiteSpace(category) && category != "ALL")
            history = history.Where(h => h.Category == category).ToList();

        var vm = new TransactionHistoryViewModel
        {
            StudentId = studentId,
            AcademicYearId = academicYearId,
            ClassId = classId,
            SectionId = sectionId,
            Search = search,
            Category = category,
            DateRange = dateRange,
            MonthInput = string.IsNullOrWhiteSpace(monthInput) && dateRange == "month"
                ? DateTime.Today.ToString("yyyy-MM")
                : monthInput,
            SpecificDate = specificDate ?? (dateRange == "day" ? todayDate : null),
            DateFrom = dateFrom,
            DateTo = dateTo,
            History = history
        };

        await PopulateTransactionHistoryDropdownsAsync(vm, classId);
        return View(vm);
    }

    // POST: StudentCharges/MarkPurchasePaid/5
    // Admin confirms the student paid for this purchase: the remaining due is
    // received as a fee payment, so it no longer counts in the total due.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkPurchasePaid(long id, string? returnUrl)
    {
        var purchase = await _context.StudentPurchases.FirstOrDefaultAsync(p => p.PurchaseId == id);
        if (purchase == null) return NotFound();

        var charge = await FindPurchaseChargeAsync(id);
        var balance = charge == null ? 0m : ChargeBalance(charge);
        if (charge == null || balance <= 0)
        {
            TempData["SuccessMessage"] = $"Purchase #{id} is already paid.";
            return RedirectBack(returnUrl);
        }

        var receivedBy = await CurrentUserIdAsync() ?? purchase.RecordedBy;
        await using var tx = await _context.Database.BeginTransactionAsync();
        var payment = new FeePayment
        {
            StudentId = purchase.StudentId,
            PaymentDate = DateOnly.FromDateTime(DateTime.Today),
            Amount = balance,
            PaymentMethod = "CASH",
            ReferenceNo = PurchasePaidRef(id),
            ReceivedBy = receivedBy,
            Remarks = $"Purchase #{id} marked as paid"
        };
        _context.FeePayments.Add(payment);
        await _context.SaveChangesAsync();
        _context.PaymentAllocations.Add(new PaymentAllocation { PaymentId = payment.PaymentId, ChargeId = charge.ChargeId, AllocatedAmount = balance });
        await _context.SaveChangesAsync();
        await tx.CommitAsync();

        TempData["SuccessMessage"] = $"Purchase #{id} marked as PAID (Rs. {balance:N2} received). It is no longer in the total due.";
        return RedirectBack(returnUrl);
    }

    // POST: StudentCharges/MarkPurchaseUnpaid/5
    // Once a purchase is paid, marking it back to unpaid is disabled.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkPurchaseUnpaid(long id, string? returnUrl)
    {
        var purchase = await _context.StudentPurchases
            .Include(p => p.StudentPurchaseItems).ThenInclude(i => i.Product)
            .FirstOrDefaultAsync(p => p.PurchaseId == id);
        if (purchase == null) return NotFound();

        var charge = await FindPurchaseChargeAsync(id);
        var isAlreadyPaid = charge == null
            ? purchase.PaymentMethod != "CREDIT"
            : ChargeBalance(charge) <= 0m;

        if (isAlreadyPaid)
        {
            TempData["ErrorMessage"] = $"Purchase #{id} is already PAID. Unpaid option is disabled once paid.";
            return RedirectBack(returnUrl);
        }

        TempData["SuccessMessage"] = $"Purchase #{id} is already unpaid.";
        return RedirectBack(returnUrl);
    }

    private static string PurchaseCounterRef(long purchaseId) => $"PUR-{purchaseId}-COUNTER";
    private static string PurchasePaidRef(long purchaseId) => $"PUR-{purchaseId}-PAID";

    /// <summary>Purchase id -> its PURCHASE charge row ("Purchase #id: ..." description).</summary>
    private static Dictionary<long, StudentChargeRowViewModel> MapPurchaseCharges(IEnumerable<StudentChargeRowViewModel> rows)
    {
        var map = new Dictionary<long, StudentChargeRowViewModel>();
        foreach (var r in rows.Where(r => r.Charge.ChargeType == "PURCHASE" && r.Charge.Description != null))
        {
            var m = System.Text.RegularExpressions.Regex.Match(r.Charge.Description!, @"^Purchase #(\d+):");
            if (m.Success && long.TryParse(m.Groups[1].Value, out var pid)) map[pid] = r;
        }
        return map;
    }

    private async Task<StudentCharge?> FindPurchaseChargeAsync(long purchaseId)
    {
        var prefix = $"Purchase #{purchaseId}:";
        return await _context.StudentCharges
            .Include(c => c.PaymentAllocations).ThenInclude(a => a.Payment)
            .Include(c => c.FeeDiscounts)
            .FirstOrDefaultAsync(c => c.ChargeType == "PURCHASE" && c.Description != null && c.Description.StartsWith(prefix));
    }

    private static decimal ChargeBalance(StudentCharge c) =>
        Math.Max(0m, Math.Max(0m, c.Amount - c.FeeDiscounts.Sum(d => d.DiscountAmount)) - c.PaymentAllocations.Sum(a => a.AllocatedAmount));

    private async Task<int?> CurrentUserIdAsync()
    {
        var name = User.Identity?.Name;
        if (string.IsNullOrEmpty(name)) return null;
        return await _context.Users.Where(u => u.Username == name).Select(u => (int?)u.UserId).FirstOrDefaultAsync();
    }

    private IActionResult RedirectBack(string? returnUrl) =>
        !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)
            ? LocalRedirect(returnUrl)
            : RedirectToAction(nameof(Index), new { filterByMonth = false });

    // GET: StudentCharges/PurchaseDetails/5
    [HttpGet]
    public async Task<IActionResult> PurchaseDetails(long id)
    {
        var purchase = await _context.StudentPurchases
            .AsNoTracking()
            .Include(p => p.Student)
            .Include(p => p.RecordedByNavigation)
            .Include(p => p.StudentPurchaseItems)
                .ThenInclude(pi => pi.Product)
            .FirstOrDefaultAsync(p => p.PurchaseId == id);

        if (purchase == null)
        {
            return NotFound();
        }

        return View(new StudentPurchaseDetailsViewModel
        {
            Purchase = purchase,
            Items = purchase.StudentPurchaseItems.ToList()
        });
    }

    // GET: StudentCharges/ExtraCharges
    [HttpGet]
    public async Task<IActionResult> ExtraCharges()
    {
        var settings = LateFeeSettingsStore.Load(_env.ContentRootPath);
        var today = DateOnly.FromDateTime(DateTime.Today);

        var allCharges = await _context.StudentCharges
            .Include(c => c.Student)
            .Include(c => c.AcademicYear)
            .Include(c => c.Enrollment)
                .ThenInclude(e => e!.Class)
            .Include(c => c.Enrollment)
                .ThenInclude(e => e!.Section)
            .Include(c => c.FeeDiscounts)
            .Include(c => c.PaymentAllocations)
            .OrderByDescending(c => c.ChargeId)
            .ToListAsync();

        var rows = allCharges.Select(c => BuildChargeRow(c, today)).ToList();

        var overdueMonthly = rows
            .Where(r => r.BalanceDue > 0
                        && r.Charge.ChargeType == "MONTHLY_FEE"
                        && r.Charge.DueDate.HasValue
                        && today > r.Charge.DueDate.Value.AddDays(settings.GraceDays)
                        && !HasLateFeeApplied(r.Charge))
            .OrderBy(r => r.Charge.DueDate)
            .ToList();

        var extraRecords = rows
            .Select(r => new ExtraChargeDisplayItem
            {
                Row = r,
                ExtraChargeOnlyAmount = ExtractExtraChargeOnlyAmount(r.Charge),
                ExtraChargeSource = r.Charge.ChargeType is "MONTHLY_FEE" or "ANNUAL_FUND"
                    ? "Late / Extra Fee Component"
                    : r.Charge.ChargeType.Replace('_', ' ')
            })
            .Where(x => x.ExtraChargeOnlyAmount > 0m)
            .ToList();

        return View(new ExtraChargesManagementViewModel
        {
            Settings = settings,
            OverdueMonthlyCharges = overdueMonthly,
            ExtraChargeRecords = extraRecords
        });
    }

    // POST: StudentCharges/SaveLateFeeSettings
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult SaveLateFeeSettings([Bind(Prefix = "Settings")] LateFeeSettings settings)
    {
        if (settings.DefaultLateFeeAmount < 0)
        {
            TempData["ErrorMessage"] = "Default late fee extra charge cannot be negative.";
            return RedirectToAction(nameof(ExtraCharges));
        }

        settings.Label = string.IsNullOrWhiteSpace(settings.Label) ? "Late Fee Extra Charge" : settings.Label.Trim();
        LateFeeSettingsStore.Save(_env.ContentRootPath, settings);

        TempData["SuccessMessage"] = $"Extra charge policy saved: Rs. {settings.DefaultLateFeeAmount:N2} after due date ({(settings.IsEnabled ? "Enabled" : "Disabled")}).";
        return RedirectToAction(nameof(ExtraCharges));
    }

    // POST: StudentCharges/ApplyLateFeeToOverdue
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ApplyLateFeeToOverdue(long? chargeId)
    {
        var settings = LateFeeSettingsStore.Load(_env.ContentRootPath);
        if (settings.DefaultLateFeeAmount <= 0)
        {
            TempData["ErrorMessage"] = "Set a Default Late Fee Amount greater than 0 before applying.";
            return RedirectToAction(nameof(ExtraCharges));
        }

        var today = DateOnly.FromDateTime(DateTime.Today);
        var query = _context.StudentCharges
            .Include(c => c.FeeDiscounts)
            .Include(c => c.PaymentAllocations)
            .Where(c => c.ChargeType == "MONTHLY_FEE" && c.DueDate.HasValue);

        if (chargeId.HasValue)
        {
            query = query.Where(c => c.ChargeId == chargeId.Value);
        }

        var candidates = await query.ToListAsync();
        int updated = 0;

        foreach (var c in candidates)
        {
            var row = BuildChargeRow(c, today);
            if (row.BalanceDue <= 0 || HasLateFeeApplied(c)) continue;
            if (!c.DueDate.HasValue || today <= c.DueDate.Value.AddDays(settings.GraceDays)) continue;

            AppendLateFeeToMonthlyCharge(c, settings.DefaultLateFeeAmount, settings.Label);
            updated++;
        }

        if (updated > 0)
        {
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = $"Added Rs. {settings.DefaultLateFeeAmount:N2} late extra charge to {updated} overdue monthly fee(s).";
        }
        else
        {
            TempData["ErrorMessage"] = "No eligible overdue monthly fees found without late fee already applied.";
        }

        return RedirectToAction(nameof(ExtraCharges));
    }

    // GET: StudentCharges/Pay?studentId=5
    [HttpGet]
    public async Task<IActionResult> Pay(long studentId, long? chargeId, string? returnMonth)
    {
        var model = await BuildRecordPaymentViewModelAsync(studentId, chargeId, returnMonth);
        if (model == null)
        {
            return NotFound();
        }

        return View(model);
    }

    // POST: StudentCharges/Pay
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Pay(RecordPaymentViewModel model)
    {
        ModelState.Remove("Payment.ReceivedByNavigation");
        ModelState.Remove("Payment.Student");

        if (model.Payment.Amount <= 0)
        {
            ModelState.AddModelError("Payment.Amount", "Payment amount must be greater than zero.");
        }

        if (model.LateFeePerOverdueMonth < 0)
        {
            ModelState.AddModelError(nameof(model.LateFeePerOverdueMonth), "Late extra charge cannot be negative.");
        }

        var userExists = await _context.Users.AnyAsync(u => u.UserId == model.Payment.ReceivedBy);
        if (!userExists)
        {
            ModelState.AddModelError("Payment.ReceivedBy", "Please select a valid user receiving the payment.");
        }

        if (ModelState.IsValid)
        {
            await using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                var settings = LateFeeSettingsStore.Load(_env.ContentRootPath);

                var studentCharges = (await _context.StudentCharges
                    .Include(c => c.Student)
                    .Include(c => c.AcademicYear)
                    .Include(c => c.Enrollment)
                        .ThenInclude(e => e!.Class)
                    .Include(c => c.Enrollment)
                        .ThenInclude(e => e!.Section)
                    .Include(c => c.FeeDiscounts)
                    .Include(c => c.PaymentAllocations)
                    .Where(c => c.StudentId == model.StudentId)
                    .ToListAsync())
                    .OrderBy(c => c.ChargeMonth ?? c.DueDate ?? DateOnly.FromDateTime(c.CreatedAt))
                    .ThenBy(c => c.ChargeId)
                    .ToList();

                var today = DateOnly.FromDateTime(DateTime.Today);
                var unpaidRows = studentCharges
                    .Select(c => BuildChargeRow(c, today))
                    .Where(r => r.BalanceDue > 0)
                    .ToList();

                if (model.FocusChargeId.HasValue)
                {
                    unpaidRows = unpaidRows
                        .OrderByDescending(r => r.Charge.ChargeId == model.FocusChargeId.Value)
                        .ThenBy(r => r.Charge.ChargeMonth ?? r.Charge.DueDate ?? DateOnly.FromDateTime(r.Charge.CreatedAt))
                        .ThenBy(r => r.Charge.ChargeId)
                        .ToList();
                }

                if (unpaidRows.Count == 0)
                {
                    ModelState.AddModelError(string.Empty, "This student has no unpaid charges to allocate this payment to.");
                }
                else
                {
                    int lateFeesAddedCount = 0;
                    decimal lateFeeAddedTotal = 0m;

                    if (model.ApplyLateFeeOnOverdueMonths && model.LateFeePerOverdueMonth > 0)
                    {
                        foreach (var row in unpaidRows)
                        {
                            var charge = row.Charge;
                            if (charge.ChargeType == "MONTHLY_FEE"
                                && charge.DueDate.HasValue
                                && model.Payment.PaymentDate > charge.DueDate.Value.AddDays(settings.GraceDays)
                                && !HasLateFeeApplied(charge))
                            {
                                AppendLateFeeToMonthlyCharge(charge, model.LateFeePerOverdueMonth, settings.Label);
                                lateFeesAddedCount++;
                                lateFeeAddedTotal += model.LateFeePerOverdueMonth;
                            }
                        }

                        if (lateFeesAddedCount > 0)
                        {
                            await _context.SaveChangesAsync();
                            unpaidRows = unpaidRows
                                .Select(r => BuildChargeRow(r.Charge, today))
                                .Where(r => r.BalanceDue > 0)
                                .ToList();
                        }
                    }

                    var totalBalance = unpaidRows.Sum(r => r.BalanceDue);
                    if (model.Payment.Amount > totalBalance)
                    {
                        if (lateFeesAddedCount > 0)
                        {
                            await transaction.RollbackAsync();
                        }
                        ModelState.AddModelError("Payment.Amount",
                            $"Payment amount cannot exceed total unpaid balance ({totalBalance:N2}).");
                    }
                    else
                    {
                        var payment = new FeePayment
                        {
                            StudentId = model.StudentId,
                            PaymentDate = model.Payment.PaymentDate,
                            Amount = model.Payment.Amount,
                            PaymentMethod = NormalizePaymentMethod(model.Payment.PaymentMethod),
                            ReferenceNo = string.IsNullOrWhiteSpace(model.Payment.ReferenceNo) ? null : model.Payment.ReferenceNo.Trim(),
                            ReceivedBy = model.Payment.ReceivedBy,
                            Remarks = string.IsNullOrWhiteSpace(model.Payment.Remarks) ? null : model.Payment.Remarks.Trim()
                        };

                        _context.FeePayments.Add(payment);
                        await _context.SaveChangesAsync();

                        var remaining = model.Payment.Amount;
                        foreach (var row in unpaidRows)
                        {
                            if (remaining <= 0) break;

                            var allocate = Math.Min(remaining, row.BalanceDue);
                            _context.PaymentAllocations.Add(new PaymentAllocation
                            {
                                PaymentId = payment.PaymentId,
                                ChargeId = row.Charge.ChargeId,
                                AllocatedAmount = allocate
                            });
                            remaining -= allocate;
                        }

                        await _context.SaveChangesAsync();
                        await transaction.CommitAsync();

                        var lateNote = lateFeesAddedCount > 0
                            ? $" (Included Rs. {lateFeeAddedTotal:N2} after-due-date extra charge across {lateFeesAddedCount} monthly fee(s).)"
                            : string.Empty;
                        TempData["SuccessMessage"] = $"Recorded payment of Rs. {model.Payment.Amount:N2} successfully.{lateNote}";
                        return RedirectToAction(nameof(PayFees));
                    }
                }
            }
            catch (DbUpdateException ex)
            {
                await transaction.RollbackAsync();
                ModelState.AddModelError(string.Empty, $"Unable to record payment: {ex.InnerException?.Message ?? ex.Message}");
            }
        }

        var reloaded = await BuildRecordPaymentViewModelAsync(model.StudentId, model.FocusChargeId, model.ReturnMonth);
        if (reloaded != null)
        {
            reloaded.Payment = model.Payment;
            reloaded.ApplyLateFeeOnOverdueMonths = model.ApplyLateFeeOnOverdueMonths;
            reloaded.LateFeePerOverdueMonth = model.LateFeePerOverdueMonth;
            return View(reloaded);
        }

        return NotFound();
    }

    // GET: StudentCharges/Create
    [HttpGet]
    public async Task<IActionResult> Create(
        long? studentId,
        string? billingMonthInput,
        string? chargeType,
        string? mode,
        long? chargeId,
        int? academicYearId)
    {
        var billingMonth = ParseBillingMonth(billingMonthInput);
        var defaultDueDate = new DateOnly(
            billingMonth.Year,
            billingMonth.Month,
            Math.Min(10, DateTime.DaysInMonth(billingMonth.Year, billingMonth.Month)));

        var currentYearId = academicYearId ?? await _context.AcademicYears
            .OrderByDescending(y => y.IsCurrent)
            .Select(y => y.AcademicYearId)
            .FirstOrDefaultAsync();

        var resolvedChargeType = string.IsNullOrWhiteSpace(chargeType) ? "MONTHLY_FEE" : NormalizeChargeType(chargeType);
        var resolvedMode = string.Equals(mode, "DISCOUNT_ONLY", StringComparison.OrdinalIgnoreCase)
            ? "DISCOUNT_ONLY"
            : "NEW_CHARGE";

        if (chargeId.HasValue)
        {
            var focusCharge = await _context.StudentCharges
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.ChargeId == chargeId.Value);
            if (focusCharge != null)
            {
                studentId = focusCharge.StudentId;
                currentYearId = focusCharge.AcademicYearId;
                resolvedMode = "DISCOUNT_ONLY";
            }
        }

        var model = new StudentChargeFormViewModel
        {
            BillingMonthInput = billingMonth.ToString("yyyy-MM"),
            ActionMode = resolvedMode,
            TargetChargeId = chargeId,
            Charge = new StudentCharge
            {
                StudentId = studentId ?? 0,
                AcademicYearId = currentYearId,
                ChargeType = resolvedChargeType,
                ChargeMonth = billingMonth,
                DueDate = defaultDueDate
            }
        };

        await PopulateChargeFormDropdownsAsync(model);

        if (model.DiscountApprovedBy == null && int.TryParse(model.Users.FirstOrDefault()?.Value, out var defaultUid))
        {
            model.DiscountApprovedBy = defaultUid;
        }

        if (model.Charge.StudentId > 0 && model.Charge.AcademicYearId > 0)
        {
            var enrollment = await _context.StudentEnrollments
                .AsNoTracking()
                .Include(e => e.Class)
                .Include(e => e.Section)
                .Where(e => e.StudentId == model.Charge.StudentId && e.AcademicYearId == model.Charge.AcademicYearId)
                .OrderByDescending(e => e.EnrollmentDate)
                .FirstOrDefaultAsync();

            if (enrollment != null)
            {
                model.ClassName = enrollment.Class.ClassName;
                model.SectionName = enrollment.Section?.SectionName ?? "-";
                var fee = await _context.FeeStructures
                    .AsNoTracking()
                    .FirstOrDefaultAsync(f => f.AcademicYearId == enrollment.AcademicYearId && f.ClassId == enrollment.ClassId);
                if (fee != null)
                {
                    model.ClassMonthlyFee = fee.MonthlyFee;
                    model.ClassAnnualFund = fee.AnnualFund;
                    model.BaseAmount = resolvedChargeType switch
                    {
                        "MONTHLY_FEE" => fee.MonthlyFee,
                        "ANNUAL_FUND" => fee.AnnualFund,
                        _ => 0m
                    };
                }
            }
        }

        return View(model);
    }

    // GET: StudentCharges/GetStudentFeeInfo?studentId=1&academicYearId=2
    [HttpGet]
    public async Task<IActionResult> GetStudentFeeInfo(long studentId, int? academicYearId)
    {
        if (studentId <= 0)
        {
            return Json(new { found = false, monthlyFee = 0m, annualFund = 0m, unpaidCharges = Array.Empty<object>() });
        }

        var enrollmentQuery = _context.StudentEnrollments
            .AsNoTracking()
            .Include(e => e.Class)
            .Include(e => e.Section)
            .Include(e => e.AcademicYear)
            .Where(e => e.StudentId == studentId);

        StudentEnrollment? enrollment = null;
        if (academicYearId.HasValue && academicYearId.Value > 0)
        {
            enrollment = await enrollmentQuery
                .Where(e => e.AcademicYearId == academicYearId.Value)
                .OrderByDescending(e => e.EnrollmentDate)
                .FirstOrDefaultAsync();
        }

        enrollment ??= await enrollmentQuery
            .OrderByDescending(e => e.AcademicYear.IsCurrent)
            .ThenByDescending(e => e.EnrollmentDate)
            .FirstOrDefaultAsync();

        var resolvedYearId = academicYearId.HasValue && academicYearId.Value > 0
            ? academicYearId.Value
            : enrollment?.AcademicYearId ?? 0;

        FeeStructure? fee = null;
        if (enrollment != null && resolvedYearId > 0)
        {
            fee = await _context.FeeStructures
                .AsNoTracking()
                .FirstOrDefaultAsync(f => f.AcademicYearId == resolvedYearId && f.ClassId == enrollment.ClassId);
        }

        var today = DateOnly.FromDateTime(DateTime.Today);
        var unpaidCharges = (await _context.StudentCharges
            .AsNoTracking()
            .Include(c => c.FeeDiscounts)
            .Include(c => c.PaymentAllocations)
            .Where(c => c.StudentId == studentId && (resolvedYearId <= 0 || c.AcademicYearId == resolvedYearId))
            .OrderByDescending(c => c.ChargeId)
            .ToListAsync())
            .Select(c => BuildChargeRow(c, today))
            .Where(r => r.BalanceDue > 0)
            .Select(r => new
            {
                chargeId = r.Charge.ChargeId,
                label = $"{r.Charge.ChargeType.Replace('_', ' ')} {(r.Charge.ChargeMonth.HasValue ? $"({r.Charge.ChargeMonth.Value:MMM yyyy}) " : "")}- Due: Rs. {r.BalanceDue:N2}",
                balanceDue = r.BalanceDue,
                amount = r.Charge.Amount,
                discountAmount = r.DiscountAmount,
                paidAmount = r.PaidAmount
            })
            .ToList();

        return Json(new
        {
            found = enrollment != null,
            academicYearId = resolvedYearId,
            className = enrollment?.Class.ClassName ?? "-",
            sectionName = enrollment?.Section?.SectionName ?? "-",
            monthlyFee = fee?.MonthlyFee ?? 0m,
            annualFund = fee?.AnnualFund ?? 0m,
            unpaidCharges
        });
    }

    // POST: StudentCharges/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(StudentChargeFormViewModel model)
    {
        PrepareChargeFormModelState();
        model.ActionMode = model.ActionMode == "DISCOUNT_ONLY" ? "DISCOUNT_ONLY" : "NEW_CHARGE";

        long? lockedStudentId = model.Charge.StudentId > 0 ? model.Charge.StudentId : null;
        if (model.ActionMode == "DISCOUNT_ONLY" && model.TargetChargeId.HasValue)
        {
            lockedStudentId = await _context.StudentCharges
                .Where(c => c.ChargeId == model.TargetChargeId.Value)
                .Select(c => (long?)c.StudentId)
                .FirstOrDefaultAsync();
        }

        if (lockedStudentId.HasValue && await IsFormerStudentWithNoOutstandingBalanceAsync(lockedStudentId.Value))
        {
            TempData["ErrorMessage"] = "This former student's dues are fully cleared. Its fee records are locked against further changes.";
            return RedirectToAction(nameof(StudentFeeOverview), new { studentId = lockedStudentId.Value });
        }

        if (model.Charge.StudentId <= 0 || !await _context.Students.AnyAsync(s => s.StudentId == model.Charge.StudentId))
        {
            ModelState.AddModelError("Charge.StudentId", "Please select a valid student.");
        }

        if (model.Charge.AcademicYearId <= 0 || !await _context.AcademicYears.AnyAsync(y => y.AcademicYearId == model.Charge.AcademicYearId))
        {
            ModelState.AddModelError("Charge.AcademicYearId", "Please select a valid academic year.");
        }

        if (model.ActionMode == "DISCOUNT_ONLY")
        {
            ModelState.Remove("Charge.ChargeType");
            ModelState.Remove("Charge.Amount");
            ModelState.Remove(nameof(model.BillingMonthInput));

            if (!model.TargetChargeId.HasValue || model.TargetChargeId.Value <= 0)
            {
                ModelState.AddModelError(nameof(model.TargetChargeId), "Select an existing unpaid charge to apply the fee discount to.");
            }

            if (model.NewDiscountAmount <= 0)
            {
                ModelState.AddModelError(nameof(model.NewDiscountAmount), "Discount amount must be greater than zero.");
            }

            if (!model.DiscountApprovedBy.HasValue || !await _context.Users.AnyAsync(u => u.UserId == model.DiscountApprovedBy.Value))
            {
                ModelState.AddModelError(nameof(model.DiscountApprovedBy), "Select the user approving this fee discount.");
            }

            StudentCharge? targetCharge = null;
            if (model.TargetChargeId.HasValue && model.TargetChargeId.Value > 0)
            {
                targetCharge = await _context.StudentCharges
                    .Include(c => c.FeeDiscounts)
                    .Include(c => c.PaymentAllocations)
                    .FirstOrDefaultAsync(c => c.ChargeId == model.TargetChargeId.Value && c.StudentId == model.Charge.StudentId);

                if (targetCharge == null)
                {
                    ModelState.AddModelError(nameof(model.TargetChargeId), "Selected charge was not found for this student.");
                }
                else
                {
                    var currentBalance = BuildChargeRow(targetCharge, DateOnly.FromDateTime(DateTime.Today)).BalanceDue;
                    if (model.NewDiscountAmount > currentBalance)
                    {
                        ModelState.AddModelError(nameof(model.NewDiscountAmount), $"Discount cannot exceed remaining charge balance ({currentBalance:N2}).");
                    }
                }
            }

            if (ModelState.IsValid && targetCharge != null)
            {
                _context.FeeDiscounts.Add(new FeeDiscount
                {
                    ChargeId = targetCharge.ChargeId,
                    DiscountAmount = decimal.Round(model.NewDiscountAmount, 2, MidpointRounding.AwayFromZero),
                    Reason = string.IsNullOrWhiteSpace(model.NewDiscountReason) ? "Fee Discount" : model.NewDiscountReason.Trim(),
                    ApprovedBy = model.DiscountApprovedBy!.Value,
                    ApprovedAt = DateTime.Now
                });
                await _context.SaveChangesAsync();

                TempData["SuccessMessage"] = $"Fee discount of Rs. {model.NewDiscountAmount:N2} applied successfully to Charge #{targetCharge.ChargeId}.";
                return RedirectToAction(nameof(Index), new
                {
                    studentId = targetCharge.StudentId,
                    academicYearId = targetCharge.AcademicYearId,
                    filterByMonth = false
                });
            }

            await PopulateChargeFormDropdownsAsync(model);
            return View(model);
        }

        var normalizedType = NormalizeChargeType(model.Charge.ChargeType);

        if (normalizedType == "MONTHLY_FEE")
        {
            if (string.IsNullOrWhiteSpace(model.BillingMonthInput))
            {
                ModelState.AddModelError(nameof(model.BillingMonthInput), "Billing month is required for monthly fee charges.");
            }
            else
            {
                model.Charge.ChargeMonth = ParseBillingMonth(model.BillingMonthInput);
            }
        }
        else
        {
            model.Charge.ChargeMonth = !string.IsNullOrWhiteSpace(model.BillingMonthInput)
                ? ParseBillingMonth(model.BillingMonthInput)
                : null;
        }

        if (model.BaseAmount < 0)
        {
            ModelState.AddModelError(nameof(model.BaseAmount), "Actual fee amount cannot be negative.");
        }

        if (model.ExtraChargeAmount < 0)
        {
            ModelState.AddModelError(nameof(model.ExtraChargeAmount), "Extra charge cannot be negative.");
        }

        var totalAmount = decimal.Round(model.BaseAmount + model.ExtraChargeAmount, 2, MidpointRounding.AwayFromZero);
        if (totalAmount <= 0 && model.Charge.Amount > 0)
        {
            totalAmount = decimal.Round(model.Charge.Amount, 2, MidpointRounding.AwayFromZero);
            model.BaseAmount = totalAmount;
        }

        if (totalAmount <= 0)
        {
            ModelState.AddModelError(nameof(model.BaseAmount), "Total charge amount (Actual Fee + Extra Charge) must be greater than zero.");
        }

        if (model.NewDiscountAmount < 0)
        {
            ModelState.AddModelError(nameof(model.NewDiscountAmount), "Fee discount cannot be negative.");
        }
        else if (totalAmount > 0 && model.NewDiscountAmount > totalAmount)
        {
            ModelState.AddModelError(nameof(model.NewDiscountAmount), $"Fee discount cannot exceed total charge amount ({totalAmount:N2}).");
        }

        if (model.NewDiscountAmount > 0 && (!model.DiscountApprovedBy.HasValue || !await _context.Users.AnyAsync(u => u.UserId == model.DiscountApprovedBy.Value)))
        {
            ModelState.AddModelError(nameof(model.DiscountApprovedBy), "Select the user approving the fee discount.");
        }

        if (normalizedType == "MONTHLY_FEE" && model.Charge.ChargeMonth.HasValue)
        {
            var duplicateMonthly = await _context.StudentCharges.AnyAsync(c =>
                c.StudentId == model.Charge.StudentId &&
                c.AcademicYearId == model.Charge.AcademicYearId &&
                c.ChargeType == "MONTHLY_FEE" &&
                c.ChargeMonth.HasValue &&
                c.ChargeMonth.Value.Year == model.Charge.ChargeMonth.Value.Year &&
                c.ChargeMonth.Value.Month == model.Charge.ChargeMonth.Value.Month);

            if (duplicateMonthly)
            {
                ModelState.AddModelError(string.Empty,
                    $"A monthly fee charge already exists for {model.Charge.ChargeMonth.Value:MMM yyyy}. Switch to 'Apply Discount to Existing Charge' mode above to discount it, or edit the existing charge.");
            }
        }

        if (normalizedType == "ANNUAL_FUND")
        {
            var duplicateAnnual = await _context.StudentCharges.AnyAsync(c =>
                c.StudentId == model.Charge.StudentId &&
                c.AcademicYearId == model.Charge.AcademicYearId &&
                c.ChargeType == "ANNUAL_FUND");

            if (duplicateAnnual)
            {
                ModelState.AddModelError(string.Empty,
                    "An Annual Fund charge already exists for this student in the selected academic year. Switch to 'Apply Discount to Existing Charge' mode above to discount it.");
            }
        }

        ModelState.Remove("Charge.Amount");

        if (ModelState.IsValid)
        {
            await using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                var enrollment = await _context.StudentEnrollments
                    .Where(e => e.StudentId == model.Charge.StudentId && e.AcademicYearId == model.Charge.AcademicYearId)
                    .OrderByDescending(e => e.EnrollmentDate)
                    .FirstOrDefaultAsync();

                var desc = string.IsNullOrWhiteSpace(model.Charge.Description) ? null : model.Charge.Description.Trim();
                if (model.ExtraChargeAmount > 0)
                {
                    var breakdown = $"Base: {model.BaseAmount:N2} + Extra: {model.ExtraChargeAmount:N2}";
                    desc = string.IsNullOrWhiteSpace(desc)
                        ? $"{normalizedType.Replace('_', ' ')} ({breakdown})"
                        : $"{desc} ({breakdown})";
                    if (desc.Length > 255)
                    {
                        desc = desc[..252] + "...";
                    }
                }

                model.Charge.EnrollmentId = enrollment?.EnrollmentId;
                model.Charge.ChargeType = normalizedType;
                model.Charge.Amount = totalAmount;
                model.Charge.Description = desc;
                model.Charge.CreatedAt = DateTime.Now;

                _context.StudentCharges.Add(model.Charge);
                await _context.SaveChangesAsync();

                if (model.NewDiscountAmount > 0 && model.DiscountApprovedBy.HasValue)
                {
                    _context.FeeDiscounts.Add(new FeeDiscount
                    {
                        ChargeId = model.Charge.ChargeId,
                        DiscountAmount = decimal.Round(model.NewDiscountAmount, 2, MidpointRounding.AwayFromZero),
                        Reason = string.IsNullOrWhiteSpace(model.NewDiscountReason) ? "Fee Discount" : model.NewDiscountReason.Trim(),
                        ApprovedBy = model.DiscountApprovedBy.Value,
                        ApprovedAt = DateTime.Now
                    });
                    await _context.SaveChangesAsync();
                }

                await transaction.CommitAsync();

                var discountNote = model.NewDiscountAmount > 0
                    ? $" with Rs. {model.NewDiscountAmount:N2} discount"
                    : string.Empty;
                TempData["SuccessMessage"] = $"Charge of Rs. {totalAmount:N2}{discountNote} created successfully.";

                return RedirectToAction(nameof(Index), new
                {
                    billingMonthInput = model.Charge.ChargeMonth?.ToString("yyyy-MM"),
                    studentId = model.Charge.StudentId,
                    filterByMonth = false
                });
            }
            catch (DbUpdateException ex)
            {
                await transaction.RollbackAsync();
                ModelState.AddModelError(string.Empty, $"Unable to save charge: {ex.InnerException?.Message ?? ex.Message}");
            }
        }

        await PopulateChargeFormDropdownsAsync(model);
        return View(model);
    }

    // GET: StudentCharges/Details/5
    [HttpGet]
    public async Task<IActionResult> Details(long? id)
    {
        if (id == null) return NotFound();

        var model = await BuildChargeFormViewModelAsync(id.Value);
        return model == null ? NotFound() : View(model);
    }

    // GET: StudentCharges/Edit/5
    [HttpGet]
    public async Task<IActionResult> Edit(long? id)
    {
        if (id == null) return NotFound();

        var model = await BuildChargeFormViewModelAsync(id.Value);
        if (model == null) return NotFound();

        if (await IsFormerStudentWithNoOutstandingBalanceAsync(model.Charge.StudentId))
        {
            TempData["ErrorMessage"] = "This former student's dues are fully cleared. Its fee records are locked against editing.";
            return RedirectToAction(nameof(StudentFeeOverview), new { studentId = model.Charge.StudentId });
        }

        await PopulateChargeFormDropdownsAsync(model);
        return View(model);
    }

    // POST: StudentCharges/Edit/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(long id, StudentChargeFormViewModel model)
    {
        if (id != model.Charge.ChargeId) return NotFound();

        PrepareChargeFormModelState();

        var existing = await _context.StudentCharges
            .Include(c => c.PaymentAllocations)
            .Include(c => c.FeeDiscounts)
            .FirstOrDefaultAsync(c => c.ChargeId == id);

        if (existing == null) return NotFound();

        if (await IsFormerStudentWithNoOutstandingBalanceAsync(existing.StudentId))
        {
            TempData["ErrorMessage"] = "This former student's dues are fully cleared. Its fee records are locked against editing.";
            return RedirectToAction(nameof(StudentFeeOverview), new { studentId = existing.StudentId });
        }

        var normalizedType = NormalizeChargeType(model.Charge.ChargeType);
        model.Charge.ChargeMonth = !string.IsNullOrWhiteSpace(model.BillingMonthInput)
            ? ParseBillingMonth(model.BillingMonthInput)
            : null;

        if (normalizedType == "MONTHLY_FEE" && !model.Charge.ChargeMonth.HasValue)
        {
            ModelState.AddModelError(nameof(model.BillingMonthInput), "Billing month is required for monthly fee charges.");
        }

        if (model.Charge.Amount <= 0)
        {
            ModelState.AddModelError("Charge.Amount", "Amount must be greater than zero.");
        }

        var hasHistory = existing.PaymentAllocations.Any() || existing.FeeDiscounts.Any();
        var identityChanged =
            existing.StudentId != model.Charge.StudentId ||
            existing.AcademicYearId != model.Charge.AcademicYearId ||
            existing.ChargeType != normalizedType ||
            existing.ChargeMonth != model.Charge.ChargeMonth;

        if (hasHistory && identityChanged)
        {
            ModelState.AddModelError(string.Empty,
                "Student, academic year, charge type, and billing month cannot be changed after a payment or discount has been recorded.");
        }

        var paidAmount = existing.PaymentAllocations.Sum(a => a.AllocatedAmount);
        var discountAmount = existing.FeeDiscounts.Sum(d => d.DiscountAmount);

        if (model.Charge.Amount < paidAmount + discountAmount)
        {
            ModelState.AddModelError("Charge.Amount",
                $"Amount cannot be less than paid amount plus discounts ({paidAmount + discountAmount:N2}).");
        }

        if (ModelState.IsValid)
        {
            if (!hasHistory)
            {
                existing.StudentId = model.Charge.StudentId;
                existing.AcademicYearId = model.Charge.AcademicYearId;
            }

            var enrollment = await _context.StudentEnrollments
                .Where(e => e.StudentId == existing.StudentId && e.AcademicYearId == existing.AcademicYearId)
                .OrderByDescending(e => e.EnrollmentDate)
                .FirstOrDefaultAsync();

            existing.EnrollmentId = enrollment?.EnrollmentId;
            existing.ChargeType = normalizedType;
            existing.ChargeMonth = model.Charge.ChargeMonth;
            existing.Description = string.IsNullOrWhiteSpace(model.Charge.Description) ? null : model.Charge.Description.Trim();
            existing.Amount = model.Charge.Amount;
            existing.DueDate = model.Charge.DueDate;

            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Student charge updated successfully.";
            return RedirectToAction(nameof(Details), new { id });
        }

        model.Charge = existing;
        await PopulateChargeFormDropdownsAsync(model);
        return View(model);
    }

    // GET: StudentCharges/Delete/5
    [HttpGet]
    public async Task<IActionResult> Delete(long? id)
    {
        if (id == null) return NotFound();

        var model = await BuildChargeFormViewModelAsync(id.Value);
        if (model == null) return NotFound();

        if (await IsFormerStudentWithNoOutstandingBalanceAsync(model.Charge.StudentId))
        {
            TempData["ErrorMessage"] = "This former student's dues are fully cleared. Its fee records are locked against deletion.";
            return RedirectToAction(nameof(StudentFeeOverview), new { studentId = model.Charge.StudentId });
        }

        return View(model);
    }

    // POST: StudentCharges/Delete/5
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(long id)
    {
        var charge = await _context.StudentCharges
            .Include(c => c.PaymentAllocations)
            .Include(c => c.FeeDiscounts)
            .FirstOrDefaultAsync(c => c.ChargeId == id);

        if (charge == null) return RedirectToAction(nameof(Index));

        if (await IsFormerStudentWithNoOutstandingBalanceAsync(charge.StudentId))
        {
            TempData["ErrorMessage"] = "This former student's dues are fully cleared. Its fee records are locked against deletion.";
            return RedirectToAction(nameof(StudentFeeOverview), new { studentId = charge.StudentId });
        }

        if (charge.PaymentAllocations.Any() || charge.FeeDiscounts.Any())
        {
            TempData["ErrorMessage"] =
                "This charge cannot be deleted because it has payment or discount history.";
            return RedirectToAction(nameof(Details), new { id });
        }

        _context.StudentCharges.Remove(charge);
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = "Student charge deleted successfully.";
        return RedirectToAction(nameof(Index));
    }

    // GET: StudentCharges/GetSections?classId=1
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

    private async Task<List<TransactionHistoryItem>> BuildTransactionHistoryAsync(
        List<long> filteredStudentIds,
        bool hasScopeFilter,
        int? academicYearId,
        DateOnly billingMonth,
        bool filterByMonth,
        DateOnly? specificDate,
        string? statusFilter,
        List<StudentChargeRowViewModel> allChargeRows,
        List<StudentPurchase> allPurchases,
        Dictionary<long, StudentEnrollment> enrollmentByStudent)
    {
        var history = new List<TransactionHistoryItem>();

        // 1. Fee Payments
        var paymentsQuery = _context.FeePayments
            .Include(p => p.Student)
            .Include(p => p.ReceivedByNavigation)
            .Include(p => p.PaymentAllocations)
                .ThenInclude(pa => pa.Charge)
            .AsQueryable();

        if (hasScopeFilter)
        {
            paymentsQuery = paymentsQuery.Where(p => filteredStudentIds.Contains(p.StudentId));
        }

        if (specificDate.HasValue)
        {
            paymentsQuery = paymentsQuery.Where(p => p.PaymentDate == specificDate.Value);
        }
        else if (filterByMonth)
        {
            paymentsQuery = paymentsQuery.Where(p =>
                p.PaymentDate.Year == billingMonth.Year &&
                p.PaymentDate.Month == billingMonth.Month);
        }

        var payments = await paymentsQuery.OrderByDescending(p => p.PaymentDate).ThenByDescending(p => p.PaymentId).ToListAsync();
        foreach (var p in payments)
        {
            if (academicYearId.HasValue && p.PaymentAllocations.Any() &&
                !p.PaymentAllocations.Any(a => a.Charge.AcademicYearId == academicYearId.Value))
            {
                continue;
            }

            enrollmentByStudent.TryGetValue(p.StudentId, out var enr);
            var allocatedChargeTypes = p.PaymentAllocations
                .Select(a => a.Charge.ChargeType.Replace('_', ' '))
                .Distinct()
                .ToList();

            history.Add(new TransactionHistoryItem
            {
                TransactionDate = p.PaymentDate,
                SortTimestamp = p.PaymentDate.ToDateTime(TimeOnly.MaxValue),
                Category = "PAYMENT",
                ReferenceId = p.PaymentId,
                StudentId = p.StudentId,
                AdmissionNo = p.Student.AdmissionNo,
                StudentName = p.Student.StudentName,
                ClassName = enr?.Class.ClassName ?? "-",
                SectionName = enr?.Section?.SectionName ?? "-",
                YearName = enr?.AcademicYear.YearName ?? "-",
                Title = allocatedChargeTypes.Any()
                    ? $"Fee Payment ({string.Join(", ", allocatedChargeTypes)})"
                    : "Fee Payment",
                MethodOrType = p.PaymentMethod,
                ReferenceNo = p.ReferenceNo,
                Amount = p.Amount,
                BalanceDue = null,
                Status = "PAID",
                RecordedBy = p.ReceivedByNavigation?.Username ?? "-",
                Notes = p.Remarks
            });
        }

        // 2. Charges (Monthly Fee, Annual Fee, Purchase Charge, Manual Charges)
        foreach (var row in allChargeRows)
        {
            var chargeDate = row.Charge.DueDate ?? DateOnly.FromDateTime(row.Charge.CreatedAt);
            if (specificDate.HasValue)
            {
                var createdDate = DateOnly.FromDateTime(row.Charge.CreatedAt);
                if (row.Charge.DueDate != specificDate.Value && createdDate != specificDate.Value)
                {
                    continue;
                }
            }
            else if (filterByMonth)
            {
                var matchesMonth = row.Charge.ChargeMonth.HasValue
                    ? (row.Charge.ChargeMonth.Value.Year == billingMonth.Year && row.Charge.ChargeMonth.Value.Month == billingMonth.Month)
                    : (chargeDate.Year == billingMonth.Year && chargeDate.Month == billingMonth.Month);
                if (!matchesMonth) continue;
            }

            if (!string.IsNullOrWhiteSpace(statusFilter) && statusFilter != "NOT ADDED" && row.Status != statusFilter)
            {
                continue;
            }

            history.Add(new TransactionHistoryItem
            {
                TransactionDate = chargeDate,
                SortTimestamp = row.Charge.CreatedAt,
                Category = "CHARGE",
                ReferenceId = row.Charge.ChargeId,
                StudentId = row.Student.StudentId,
                AdmissionNo = row.Student.AdmissionNo,
                StudentName = row.Student.StudentName,
                ClassName = row.ClassName,
                SectionName = row.SectionName,
                YearName = row.YearName,
                Title = !string.IsNullOrWhiteSpace(row.Charge.Description)
                    ? row.Charge.Description
                    : row.Charge.ChargeType.Replace('_', ' '),
                MethodOrType = row.Charge.ChargeType,
                Amount = row.Charge.Amount,
                BalanceDue = row.BalanceDue,
                DueDate = row.Charge.DueDate,
                IsOverdue = row.IsOverdue,
                Status = row.Status,
                RecordedBy = "-",
                Notes = row.Charge.ChargeMonth.HasValue ? $"Month: {row.Charge.ChargeMonth.Value:MMM yyyy}" : null
            });
        }

        // 3. Purchase Items
        var purchaseCharges = MapPurchaseCharges(allChargeRows);
        foreach (var p in allPurchases)
        {
            var pDate = DateOnly.FromDateTime(p.PurchaseDate);
            if (specificDate.HasValue)
            {
                if (pDate != specificDate.Value) continue;
            }
            else if (filterByMonth)
            {
                if (p.PurchaseDate.Year != billingMonth.Year || p.PurchaseDate.Month != billingMonth.Month) continue;
            }

            enrollmentByStudent.TryGetValue(p.StudentId, out var enr);
            var itemsText = string.Join(", ", p.StudentPurchaseItems.Select(i => $"{i.Product.ProductName} x{i.Quantity} ({i.UnitPrice:N2})"));

            history.Add(new TransactionHistoryItem
            {
                TransactionDate = pDate,
                SortTimestamp = p.PurchaseDate,
                Category = "PURCHASE",
                ReferenceId = p.PurchaseId,
                StudentId = p.StudentId,
                AdmissionNo = p.Student.AdmissionNo,
                StudentName = p.Student.StudentName,
                ClassName = enr?.Class.ClassName ?? "-",
                SectionName = enr?.Section?.SectionName ?? "-",
                YearName = enr?.AcademicYear.YearName ?? "-",
                Title = string.IsNullOrWhiteSpace(itemsText) ? $"Purchase #{p.PurchaseId}" : itemsText,
                MethodOrType = p.PaymentMethod,
                ReferenceNo = p.ReferenceNo,
                Amount = p.TotalAmount,
                BalanceDue = purchaseCharges.TryGetValue(p.PurchaseId, out var pc) ? pc.BalanceDue : (p.PaymentMethod == "CREDIT" ? p.TotalAmount : 0m),
                Status = purchaseCharges.TryGetValue(p.PurchaseId, out var pc2)
                    ? (pc2.BalanceDue <= 0m ? "PAID" : (pc2.IsOverdue ? "OVERDUE" : (pc2.PaidAmount > 0m ? "PARTIAL" : "UNPAID")))
                    : (p.PaymentMethod == "CREDIT" ? "UNPAID" : "PAID"),
                RecordedBy = p.RecordedByNavigation?.Username ?? "-",
                Notes = $"{p.StudentPurchaseItems.Sum(i => i.Quantity)} item(s)"
            });
        }

        // 4. Fee Discounts
        var discountsQuery = _context.FeeDiscounts
            .Include(d => d.ApprovedByNavigation)
            .Include(d => d.Charge)
                .ThenInclude(c => c.Student)
            .Include(d => d.Charge)
                .ThenInclude(c => c.AcademicYear)
            .AsQueryable();

        if (hasScopeFilter)
        {
            discountsQuery = discountsQuery.Where(d => filteredStudentIds.Contains(d.Charge.StudentId));
        }

        if (academicYearId.HasValue)
        {
            discountsQuery = discountsQuery.Where(d => d.Charge.AcademicYearId == academicYearId.Value);
        }

        var discounts = await discountsQuery.OrderByDescending(d => d.ApprovedAt).ToListAsync();
        foreach (var d in discounts)
        {
            var dDate = DateOnly.FromDateTime(d.ApprovedAt);
            if (specificDate.HasValue)
            {
                if (dDate != specificDate.Value) continue;
            }
            else if (filterByMonth)
            {
                if (d.ApprovedAt.Year != billingMonth.Year || d.ApprovedAt.Month != billingMonth.Month) continue;
            }

            enrollmentByStudent.TryGetValue(d.Charge.StudentId, out var enr);
            history.Add(new TransactionHistoryItem
            {
                TransactionDate = dDate,
                SortTimestamp = d.ApprovedAt,
                Category = "DISCOUNT",
                ReferenceId = d.ChargeId,
                StudentId = d.Charge.StudentId,
                AdmissionNo = d.Charge.Student.AdmissionNo,
                StudentName = d.Charge.Student.StudentName,
                ClassName = enr?.Class.ClassName ?? "-",
                SectionName = enr?.Section?.SectionName ?? "-",
                YearName = d.Charge.AcademicYear?.YearName ?? enr?.AcademicYear.YearName ?? "-",
                Title = string.IsNullOrWhiteSpace(d.Reason) ? $"Fee Discount (Charge #{d.ChargeId})" : d.Reason,
                MethodOrType = d.Charge.ChargeType,
                ReferenceNo = $"DISC-{d.DiscountId}",
                Amount = d.DiscountAmount,
                Status = "APPROVED",
                RecordedBy = d.ApprovedByNavigation?.Username ?? "-",
                Notes = $"Applied to Charge #{d.ChargeId}"
            });
        }

        // 5. A fee the student has paid in full is shown as a PAYMENT (not a CHARGE).
        //    The paid charge row takes the payment's date / method / receipt, and the separate
        //    payment row is folded into it, so the payment is never counted twice.
        var paymentsById = payments.ToDictionary(p => p.PaymentId);
        var shownChargeIds = history.Where(h => h.Category == "CHARGE").Select(h => h.ReferenceId).ToHashSet();
        var paidChargeIds = allChargeRows
            .Where(r => r.BalanceDue <= 0m && r.Charge.PaymentAllocations.Any() && shownChargeIds.Contains(r.Charge.ChargeId))
            .Select(r => r.Charge.ChargeId)
            .ToHashSet();
        var chargePayments = allChargeRows
            .Where(r => paidChargeIds.Contains(r.Charge.ChargeId))
            .ToDictionary(r => r.Charge.ChargeId, r => r.Charge.PaymentAllocations.Select(a => a.PaymentId).Distinct().ToList());
        var foldable = payments
            .Where(p => p.PaymentAllocations.Any()
                        && p.PaymentAllocations.Sum(a => a.AllocatedAmount) == p.Amount
                        && p.PaymentAllocations.All(a => paidChargeIds.Contains(a.ChargeId)))
            .Select(p => p.PaymentId)
            .ToHashSet();
        bool changedSet;
        do
        {
            // a charge folds only if every payment on it folds; a payment folds only if all its charges fold
            changedSet = false;
            var foldCharges = chargePayments.Where(kv => kv.Value.All(foldable.Contains)).Select(kv => kv.Key).ToHashSet();
            foreach (var pid in foldable.ToList())
            {
                if (!paymentsById[pid].PaymentAllocations.All(a => foldCharges.Contains(a.ChargeId)))
                {
                    foldable.Remove(pid);
                    changedSet = true;
                }
            }
        } while (changedSet);
        var foldedCharges = chargePayments.Where(kv => kv.Value.Count > 0 && kv.Value.All(foldable.Contains)).Select(kv => kv.Key).ToHashSet();

        if (foldedCharges.Count > 0)
        {
            history.RemoveAll(h => h.Category == "PAYMENT" && foldable.Contains(h.ReferenceId));
            foreach (var h in history.Where(h => h.Category == "CHARGE" && foldedCharges.Contains(h.ReferenceId)))
            {
                var allocs = allChargeRows.First(r => r.Charge.ChargeId == h.ReferenceId).Charge.PaymentAllocations
                    .Where(a => paymentsById.ContainsKey(a.PaymentId)).ToList();
                var lastPayment = allocs.Select(a => paymentsById[a.PaymentId]).OrderByDescending(p => p.PaymentDate).ThenByDescending(p => p.PaymentId).First();
                h.Category = "PAYMENT";
                h.Notes = string.Join(" · ", new[] { h.Notes, $"Charge #{h.ReferenceId} paid in full" }.Where(n => !string.IsNullOrWhiteSpace(n)));
                h.Title = $"Fee Payment - {h.Title}";
                h.Amount = allocs.Sum(a => a.AllocatedAmount);
                h.TransactionDate = lastPayment.PaymentDate;
                h.SortTimestamp = lastPayment.PaymentDate.ToDateTime(TimeOnly.MaxValue);
                h.MethodOrType = string.Join(", ", allocs.Select(a => paymentsById[a.PaymentId].PaymentMethod).Distinct());
                h.ReferenceNo = lastPayment.ReferenceNo ?? $"PAY-{lastPayment.PaymentId}";
                h.BalanceDue = null;
                h.Status = "PAID";
                h.RecordedBy = lastPayment.ReceivedByNavigation?.Username ?? "-";
            }
        }

        return history
            .OrderByDescending(h => h.TransactionDate)
            .ThenByDescending(h => h.SortTimestamp)
            .ToList();
    }

    private async Task PopulateNextSessionDropdownsAndPreviewsAsync(NextSessionSetupViewModel model)
    {
        var years = await _context.AcademicYears
            .OrderByDescending(y => y.IsCurrent)
            .ThenByDescending(y => y.StartDate)
            .ToListAsync();

        model.AcademicYears = years
            .Select(y => new SelectListItem
            {
                Value = y.AcademicYearId.ToString(),
                Text = y.IsCurrent ? $"{y.YearName} (Current)" : y.YearName
            })
            .ToList();

        var classes = await _context.Classes
            .OrderBy(c => c.DisplayOrder)
            .ThenBy(c => c.ClassName)
            .ToListAsync();

        model.Classes = classes
            .Select(c => new SelectListItem { Value = c.ClassId.ToString(), Text = c.ClassName })
            .ToList();

        if (model.SourceAcademicYearId > 0)
        {
            var sourceFees = await _context.FeeStructures
                .Where(f => f.AcademicYearId == model.SourceAcademicYearId)
                .ToDictionaryAsync(f => f.ClassId);

            var activeCounts = await _context.StudentEnrollments
                .Where(e => e.AcademicYearId == model.SourceAcademicYearId && e.Status.ToUpper() == "ACTIVE")
                .GroupBy(e => e.ClassId)
                .Select(g => new { ClassId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.ClassId, x => x.Count);

            model.Previews = classes
                .Select(c =>
                {
                    var hasFee = sourceFees.TryGetValue(c.ClassId, out var fee);
                    var currentMonthly = fee?.MonthlyFee ?? 0m;
                    var currentAnnual = fee?.AnnualFund ?? 0m;

                    var isSelected = model.ClassScope != "SPECIFIC" || model.SelectedClassIds.Contains(c.ClassId);

                    var revisedMonthly = isSelected && model.ApplyFeeIncrease && model.IncreaseMonthlyFee
                        ? CalculateRevisedFee(currentMonthly, model.IncreaseMode, model.IncreaseValue)
                        : currentMonthly;
                    var revisedAnnual = isSelected && model.ApplyFeeIncrease && model.IncreaseAnnualFund
                        ? CalculateRevisedFee(currentAnnual, model.IncreaseMode, model.IncreaseValue)
                        : currentAnnual;

                    return new NextSessionFeePreviewRow
                    {
                        ClassId = c.ClassId,
                        ClassName = c.ClassName,
                        HasDefinedFeeStructure = hasFee,
                        CurrentMonthlyFee = currentMonthly,
                        RevisedMonthlyFee = revisedMonthly,
                        CurrentAnnualFund = currentAnnual,
                        RevisedAnnualFund = revisedAnnual,
                        ActiveStudentCount = activeCounts.GetValueOrDefault(c.ClassId, 0)
                    };
                })
                .ToList();
        }
    }

    private static decimal CalculateRevisedFee(decimal current, string mode, decimal value)
    {
        var revised = mode == "PERCENT"
            ? current + (current * value / 100m)
            : current + value;
        return decimal.Round(revised, 2, MidpointRounding.AwayFromZero);
    }

    private async Task PopulatePurchaseDropdownsAsync(StudentPurchaseCreateViewModel model)
    {
        model.Students = await _context.Students
            .Where(s => s.CurrentStatus.ToUpper() == "ACTIVE")
            .OrderBy(s => s.StudentName)
            .Select(s => new SelectListItem
            {
                Value = s.StudentId.ToString(),
                Text = $"{s.AdmissionNo} - {s.StudentName} (Roll: {s.RollNo})"
            })
            .ToListAsync();

        model.AcademicYears = await _context.AcademicYears
            .OrderByDescending(y => y.IsCurrent)
            .ThenBy(y => y.YearName)
            .Select(y => new SelectListItem { Value = y.AcademicYearId.ToString(), Text = y.YearName })
            .ToListAsync();

        var stocks = await _context.VInventoryStocks
            .Where(v => v.ProductId.HasValue)
            .ToDictionaryAsync(v => v.ProductId!.Value, v => v.AvailableStock ?? 0);

        var activeProducts = await _context.Products
            .Where(p => p.IsActive)
            .OrderBy(p => p.ProductName)
            .ToListAsync();

        model.ProductPrices = activeProducts.ToDictionary(p => p.ProductId, p => p.SalePrice);
        model.Products = activeProducts
            .Select(p => new SelectListItem
            {
                Value = p.ProductId.ToString(),
                Text = $"{p.ProductName} - Rs. {p.SalePrice:N2} (Stock: {stocks.GetValueOrDefault(p.ProductId, 0)})"
            })
            .ToList();

        model.Users = await _context.Users
            .Where(u => u.IsActive)
            .OrderBy(u => u.Username)
            .Select(u => new SelectListItem { Value = u.UserId.ToString(), Text = u.Username })
            .ToListAsync();
    }

    private async Task<StudentChargeFormViewModel?> BuildChargeFormViewModelAsync(long chargeId)
    {
        var charge = await _context.StudentCharges
            .Include(c => c.Student)
            .Include(c => c.AcademicYear)
            .Include(c => c.Enrollment)
                .ThenInclude(e => e!.Class)
            .Include(c => c.Enrollment)
                .ThenInclude(e => e!.Section)
            .Include(c => c.FeeDiscounts)
                .ThenInclude(fd => fd.ApprovedByNavigation)
            .Include(c => c.PaymentAllocations)
                .ThenInclude(pa => pa.Payment)
                    .ThenInclude(p => p.ReceivedByNavigation)
            .FirstOrDefaultAsync(c => c.ChargeId == chargeId);

        if (charge == null) return null;

        var row = BuildChargeRow(charge, DateOnly.FromDateTime(DateTime.Today));

        return new StudentChargeFormViewModel
        {
            Charge = charge,
            Student = charge.Student,
            Enrollment = charge.Enrollment,
            ClassName = row.ClassName,
            SectionName = row.SectionName,
            YearName = row.YearName,
            BillingMonthInput = charge.ChargeMonth?.ToString("yyyy-MM"),
            DiscountAmount = row.DiscountAmount,
            PaidAmount = row.PaidAmount,
            BalanceDue = row.BalanceDue,
            IsOverdue = row.IsOverdue,
            Status = row.Status,
            Allocations = charge.PaymentAllocations.OrderByDescending(a => a.Payment.PaymentDate).ToList(),
            Discounts = charge.FeeDiscounts.OrderByDescending(d => d.ApprovedAt).ToList()
        };
    }


    private async Task<bool> IsFormerStudentWithNoOutstandingBalanceAsync(long studentId)
    {
        var status = await _context.Students
            .Where(s => s.StudentId == studentId)
            .Select(s => s.CurrentStatus)
            .FirstOrDefaultAsync();

        if (status == null) return false;

        var isFormer = status.Equals("DROPPED", StringComparison.OrdinalIgnoreCase)
            || status.Equals("LEFT", StringComparison.OrdinalIgnoreCase)
            || status.Equals("GRADUATED", StringComparison.OrdinalIgnoreCase)
            || status.Equals("PASSED_OUT", StringComparison.OrdinalIgnoreCase)
            || status.Equals("TRANSFERRED", StringComparison.OrdinalIgnoreCase);

        if (!isFormer) return false;

        var charges = await _context.StudentCharges
            .AsNoTracking()
            .Include(c => c.FeeDiscounts)
            .Include(c => c.PaymentAllocations)
            .Where(c => c.StudentId == studentId)
            .ToListAsync();

        var remaining = charges.Sum(c => Math.Max(
            0m,
            c.Amount - c.FeeDiscounts.Sum(d => d.DiscountAmount)
                    - c.PaymentAllocations.Sum(a => a.AllocatedAmount)));

        return remaining <= 0m;
    }

    private async Task<RecordPaymentViewModel?> BuildRecordPaymentViewModelAsync(long studentId, long? focusChargeId, string? returnMonth)
    {
        var student = await _context.Students
            .Include(s => s.StudentEnrollments)
                .ThenInclude(e => e.Class)
            .Include(s => s.StudentEnrollments)
                .ThenInclude(e => e.Section)
            .Include(s => s.StudentEnrollments)
                .ThenInclude(e => e.AcademicYear)
            .FirstOrDefaultAsync(s => s.StudentId == studentId);

        if (student == null) return null;

        var latestEnrollment = student.StudentEnrollments
            .OrderByDescending(e => e.AcademicYear.IsCurrent)
            .ThenByDescending(e => e.EnrollmentDate)
            .FirstOrDefault();

        var charges = (await _context.StudentCharges
            .Include(c => c.Student)
            .Include(c => c.AcademicYear)
            .Include(c => c.Enrollment)
                .ThenInclude(e => e!.Class)
            .Include(c => c.Enrollment)
                .ThenInclude(e => e!.Section)
            .Include(c => c.FeeDiscounts)
            .Include(c => c.PaymentAllocations)
            .Where(c => c.StudentId == studentId)
            .ToListAsync())
            .OrderBy(c => c.ChargeMonth ?? c.DueDate ?? DateOnly.FromDateTime(c.CreatedAt))
            .ThenBy(c => c.ChargeId)
            .ToList();

        var today = DateOnly.FromDateTime(DateTime.Today);
        var currentMonth = ParseBillingMonth(returnMonth);
        var settings = LateFeeSettingsStore.Load(_env.ContentRootPath);
        var chargeLateFees = LateFeeSettingsStore.LoadChargeLateFees(_env.ContentRootPath);
        var unpaidCharges = charges
            .Select(c => BuildChargeRow(c, today))
            .Where(r => r.BalanceDue > 0)
            .ToList();

        foreach (var row in unpaidCharges)
        {
            row.IsLateFeeApplied = HasLateFeeApplied(row.Charge);
            if (row.Charge.ChargeType == "MONTHLY_FEE"
                && row.Charge.DueDate.HasValue
                && today > row.Charge.DueDate.Value.AddDays(settings.GraceDays)
                && !row.IsLateFeeApplied)
            {
                row.IsLateFeeApplicableForPaymentDate = true;
                if (chargeLateFees.TryGetValue(row.Charge.ChargeId, out var perChargeFee) && perChargeFee > 0m)
                {
                    row.SuggestedLateFee = perChargeFee;
                }
            }
        }

        var defaultLateFeeInput = unpaidCharges
            .Where(r => r.IsLateFeeApplicableForPaymentDate && r.SuggestedLateFee > 0m)
            .Select(r => r.SuggestedLateFee)
            .FirstOrDefault();

        var previousUnpaid = unpaidCharges
            .Where(r => IsBeforeBillingMonth(r.Charge, currentMonth))
            .Sum(r => r.BalanceDue);

        var totalDue = unpaidCharges.Sum(r => r.BalanceDue);
        var totalSuggestedLateFee = unpaidCharges
            .Where(r => r.IsLateFeeApplicableForPaymentDate)
            .Sum(r => r.SuggestedLateFee);
        var currentUnpaid = totalDue - previousUnpaid;

        var focusRow = focusChargeId.HasValue
            ? unpaidCharges.FirstOrDefault(r => r.Charge.ChargeId == focusChargeId.Value)
            : null;
        var defaultPayAmount = focusRow != null
            ? focusRow.BalanceDue + (focusRow.IsLateFeeApplicableForPaymentDate ? focusRow.SuggestedLateFee : 0m)
            : totalDue + totalSuggestedLateFee;

        var users = await _context.Users
            .Where(u => u.IsActive)
            .OrderBy(u => u.Username)
            .Select(u => new SelectListItem { Value = u.UserId.ToString(), Text = u.Username })
            .ToListAsync();

        var defaultUserId = int.TryParse(users.FirstOrDefault()?.Value, out var uid) ? uid : 0;

        return new RecordPaymentViewModel
        {
            StudentId = student.StudentId,
            AdmissionNo = student.AdmissionNo,
            StudentName = student.StudentName,
            ClassName = latestEnrollment?.Class.ClassName ?? "-",
            SectionName = latestEnrollment?.Section?.SectionName ?? "-",
            YearName = latestEnrollment?.AcademicYear.YearName ?? "-",
            FocusChargeId = focusChargeId,
            ReturnMonth = currentMonth.ToString("yyyy-MM"),
            UnpaidCharges = unpaidCharges,
            TotalPreviousUnpaid = previousUnpaid,
            TotalCurrentUnpaid = currentUnpaid,
            TotalBalanceDue = totalDue,
            ApplyLateFeeOnOverdueMonths = defaultLateFeeInput > 0 && (settings.IsEnabled || unpaidCharges.Any(r => r.SuggestedLateFee > 0)),
            LateFeePerOverdueMonth = defaultLateFeeInput,
            LateFeeGraceDays = settings.GraceDays,
            OverdueMonthlyEligibleCount = unpaidCharges.Count(r => r.IsLateFeeApplicableForPaymentDate),
            Users = users,
            PaymentMethods = AllowedPaymentMethods.Select(m => new SelectListItem { Value = m, Text = m }).ToList(),
            Payment = new FeePayment
            {
                StudentId = student.StudentId,
                PaymentDate = today,
                Amount = defaultPayAmount,
                PaymentMethod = "CASH",
                ReceivedBy = defaultUserId
            }
        };
    }

    private async Task PopulateFilterDropdownsAsync(StudentChargesIndexViewModel model, int? classId)
    {
        model.Students = await _context.Students
            .OrderBy(s => s.StudentName)
            .Select(s => new SelectListItem
            {
                Value = s.StudentId.ToString(),
                Text = $"{s.AdmissionNo} - {s.StudentName}"
            })
            .ToListAsync();

        model.AcademicYears = await _context.AcademicYears
            .OrderByDescending(y => y.IsCurrent)
            .ThenBy(y => y.YearName)
            .Select(y => new SelectListItem { Value = y.AcademicYearId.ToString(), Text = y.YearName })
            .ToListAsync();

        model.Classes = await _context.Classes
            .OrderBy(c => c.DisplayOrder)
            .ThenBy(c => c.ClassName)
            .Select(c => new SelectListItem { Value = c.ClassId.ToString(), Text = c.ClassName })
            .ToListAsync();

        if (classId.HasValue && classId.Value > 0)
        {
            model.Sections = await _context.Sections
                .Where(s => s.ClassId == classId.Value && s.IsActive)
                .OrderBy(s => s.SectionName)
                .Select(s => new SelectListItem { Value = s.SectionId.ToString(), Text = s.SectionName })
                .ToListAsync();
        }

        model.Statuses = new List<SelectListItem>
        {
            new() { Value = "PAID", Text = "Paid" },
            new() { Value = "UNPAID", Text = "Unpaid" },
            new() { Value = "OVERDUE", Text = "Overdue" }
        };
    }

    private async Task PopulateChargeFormDropdownsAsync(StudentChargeFormViewModel model)
    {
        model.Students = await _context.Students
            .OrderBy(s => s.StudentName)
            .Select(s => new SelectListItem
            {
                Value = s.StudentId.ToString(),
                Text = $"{s.AdmissionNo} - {s.StudentName} (Roll: {s.RollNo})"
            })
            .ToListAsync();

        model.AcademicYears = await _context.AcademicYears
            .OrderByDescending(y => y.IsCurrent)
            .ThenBy(y => y.YearName)
            .Select(y => new SelectListItem
            {
                Value = y.AcademicYearId.ToString(),
                Text = y.IsCurrent ? $"{y.YearName} (Current)" : y.YearName
            })
            .ToListAsync();

        model.ChargeTypes = AllowedChargeTypes
            .Select(t => new SelectListItem { Value = t, Text = t.Replace('_', ' ') })
            .ToList();

        model.Users = await _context.Users
            .Where(u => u.IsActive)
            .OrderBy(u => u.Username)
            .Select(u => new SelectListItem { Value = u.UserId.ToString(), Text = u.Username })
            .ToListAsync();

        if (model.Charge.StudentId > 0)
        {
            var today = DateOnly.FromDateTime(DateTime.Today);
            var charges = await _context.StudentCharges
                .AsNoTracking()
                .Include(c => c.FeeDiscounts)
                .Include(c => c.PaymentAllocations)
                .Where(c => c.StudentId == model.Charge.StudentId &&
                            (model.Charge.AcademicYearId <= 0 || c.AcademicYearId == model.Charge.AcademicYearId))
                .OrderByDescending(c => c.ChargeId)
                .ToListAsync();

            model.ExistingUnpaidCharges = charges
                .Select(c => BuildChargeRow(c, today))
                .Where(r => r.BalanceDue > 0)
                .Select(r => new SelectListItem
                {
                    Value = r.Charge.ChargeId.ToString(),
                    Text = $"{r.Charge.ChargeType.Replace('_', ' ')} {(r.Charge.ChargeMonth.HasValue ? $"({r.Charge.ChargeMonth.Value:MMM yyyy}) " : "")}- Due: Rs. {r.BalanceDue:N2}",
                    Selected = model.TargetChargeId == r.Charge.ChargeId
                })
                .ToList();
        }
    }

    private void PrepareChargeFormModelState()
    {
        string[] nonFormKeys =
        [
            "Charge.AcademicYear",
            "Charge.Student",
            "Student.AdmissionNo",
            "Student.StudentName",
            "Student.FatherName",
            "Student.RollNo",
            "Student.Gender",
            "Student.Phone",
            "Student.CurrentStatus"
        ];

        foreach (var key in nonFormKeys)
        {
            ModelState.Remove(key);
        }
    }

    private static StudentChargeRowViewModel BuildChargeRow(StudentCharge charge, DateOnly today)
    {
        var discount = charge.FeeDiscounts.Sum(d => d.DiscountAmount);
        var paid = charge.PaymentAllocations.Sum(a => a.AllocatedAmount);
        var net = Math.Max(0m, charge.Amount - discount);
        var balance = Math.Max(0m, net - paid);
        var isOverdue = balance > 0 && charge.DueDate.HasValue && charge.DueDate.Value < today;

        // Only three statuses: PAID, UNPAID (incl. part-paid), OVERDUE
        var status = balance <= 0
            ? "PAID"
            : isOverdue
                ? "OVERDUE"
                : "UNPAID";

        return new StudentChargeRowViewModel
        {
            Charge = charge,
            Student = charge.Student ?? new Student(),
            ClassName = charge.Enrollment?.Class?.ClassName ?? "-",
            SectionName = charge.Enrollment?.Section?.SectionName ?? "-",
            YearName = charge.AcademicYear?.YearName ?? "-",
            DiscountAmount = discount,
            PaidAmount = paid,
            NetAmount = net,
            BalanceDue = balance,
            IsOverdue = isOverdue,
            Status = status
        };
    }

    private static bool IsBeforeBillingMonth(StudentCharge charge, DateOnly billingMonth)
    {
        if (charge.ChargeMonth.HasValue)
        {
            var cm = new DateOnly(charge.ChargeMonth.Value.Year, charge.ChargeMonth.Value.Month, 1);
            return cm < billingMonth;
        }

        if (charge.DueDate.HasValue)
        {
            return charge.DueDate.Value < billingMonth;
        }

        return DateOnly.FromDateTime(charge.CreatedAt) < billingMonth;
    }

    private static DateOnly ParseBillingMonth(string? billingMonthInput)
    {
        if (!string.IsNullOrWhiteSpace(billingMonthInput))
        {
            var parts = billingMonthInput.Split('-');
            if (parts.Length >= 2 &&
                int.TryParse(parts[0], out var year) &&
                int.TryParse(parts[1], out var month) &&
                year >= 2000 && year <= 2100 &&
                month >= 1 && month <= 12)
            {
                return new DateOnly(year, month, 1);
            }
        }

        var today = DateTime.Today;
        return new DateOnly(today.Year, today.Month, 1);
    }

    private static string NormalizeChargeType(string? chargeType)
    {
        var upper = (chargeType ?? "OTHER").Trim().ToUpperInvariant();
        return AllowedChargeTypes.Contains(upper) ? upper : "OTHER";
    }

    private static string NormalizePaymentMethod(string? method)
    {
        var upper = (method ?? "CASH").Trim().ToUpperInvariant();
        return AllowedPaymentMethods.Contains(upper) ? upper : "CASH";
    }

    private static bool HasLateFeeApplied(StudentCharge charge)
    {
        return !string.IsNullOrWhiteSpace(charge.Description) &&
               (charge.Description.Contains("[Late Extra Charge:", StringComparison.OrdinalIgnoreCase) ||
                charge.Description.Contains("[Late Fee", StringComparison.OrdinalIgnoreCase) ||
                charge.Description.Contains("Extra:", StringComparison.OrdinalIgnoreCase));
    }

    private async Task PopulateGenerateFeesDropdownsAndRecordsAsync(GenerateFeesViewModel model)
    {
        model.AcademicYears = await _context.AcademicYears
            .OrderByDescending(y => y.IsCurrent)
            .ThenByDescending(y => y.StartDate)
            .Select(y => new SelectListItem
            {
                Value = y.AcademicYearId.ToString(),
                Text = y.IsCurrent ? $"{y.YearName} (Current)" : y.YearName
            })
            .ToListAsync();

        model.Classes = await _context.Classes
            .OrderBy(c => c.DisplayOrder)
            .ThenBy(c => c.ClassName)
            .Select(c => new SelectListItem { Value = c.ClassId.ToString(), Text = c.ClassName })
            .ToListAsync();

        if (model.ClassId.HasValue && model.ClassId.Value > 0)
        {
            model.Sections = await _context.Sections
                .Where(s => s.ClassId == model.ClassId.Value && s.IsActive)
                .OrderBy(s => s.SectionName)
                .Select(s => new SelectListItem { Value = s.SectionId.ToString(), Text = s.SectionName })
                .ToListAsync();
        }

        model.Students = await _context.Students
            .Where(s => s.CurrentStatus.ToUpper() == "ACTIVE")
            .OrderBy(s => s.StudentName)
            .Select(s => new SelectListItem
            {
                Value = s.StudentId.ToString(),
                Text = $"{s.AdmissionNo} - {s.StudentName} (Roll: {s.RollNo})"
            })
            .ToListAsync();

        var billingMonth = ParseBillingMonth(model.BillingMonthInput);
        var chargesQuery = _context.StudentCharges
            .AsNoTracking()
            .Include(c => c.Student)
            .Include(c => c.AcademicYear)
            .Include(c => c.Enrollment)
                .ThenInclude(e => e!.Class)
            .Include(c => c.Enrollment)
                .ThenInclude(e => e!.Section)
            .Include(c => c.FeeDiscounts)
            .Include(c => c.PaymentAllocations)
            .Where(c => c.ChargeType == "MONTHLY_FEE" || c.ChargeType == "ANNUAL_FUND");

        if (model.AcademicYearId > 0)
        {
            chargesQuery = chargesQuery.Where(c => c.AcademicYearId == model.AcademicYearId);
        }

        if (model.FeeType is "MONTHLY_FEE")
        {
            chargesQuery = chargesQuery.Where(c =>
                c.ChargeType == "MONTHLY_FEE" &&
                c.ChargeMonth.HasValue &&
                c.ChargeMonth.Value.Year == billingMonth.Year &&
                c.ChargeMonth.Value.Month == billingMonth.Month);
        }
        else if (model.FeeType is "ANNUAL_FUND")
        {
            chargesQuery = chargesQuery.Where(c => c.ChargeType == "ANNUAL_FUND");
        }

        if (model.TargetScope == "CLASS" && model.ClassId.HasValue)
        {
            chargesQuery = chargesQuery.Where(c => c.Enrollment != null && c.Enrollment.ClassId == model.ClassId.Value);
        }
        else if (model.TargetScope == "SECTION" && model.ClassId.HasValue)
        {
            chargesQuery = chargesQuery.Where(c => c.Enrollment != null && c.Enrollment.ClassId == model.ClassId.Value);
            if (model.SectionId.HasValue)
            {
                chargesQuery = chargesQuery.Where(c => c.Enrollment != null && c.Enrollment.SectionId == model.SectionId.Value);
            }
        }
        else if (model.TargetScope == "STUDENT" && model.StudentId.HasValue)
        {
            chargesQuery = chargesQuery.Where(c => c.StudentId == model.StudentId.Value);
        }

        var today = DateOnly.FromDateTime(DateTime.Today);
        var records = await chargesQuery
            .OrderByDescending(c => c.ChargeId)
            .Take(100)
            .ToListAsync();

        model.GeneratedRecords = records.Select(c => BuildChargeRow(c, today)).ToList();
    }

    private static decimal ExtractExtraChargeOnlyAmount(StudentCharge charge)
    {
        if (charge.ChargeType is "EXAM_FEE" or "ADMISSION" or "TUITION" or "OTHER")
        {
            return charge.Amount;
        }

        if (string.IsNullOrWhiteSpace(charge.Description))
        {
            return 0m;
        }

        decimal extracted = 0m;
        var lateMatch = System.Text.RegularExpressions.Regex.Match(
            charge.Description,
            @"\[Late Extra Charge:\s*\+?([0-9,]+(?:\.[0-9]+)?)\]",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if (lateMatch.Success && decimal.TryParse(lateMatch.Groups[1].Value.Replace(",", ""), out var lateVal))
        {
            extracted += lateVal;
        }

        var extraMatch = System.Text.RegularExpressions.Regex.Match(
            charge.Description,
            @"Extra:\s*([0-9,]+(?:\.[0-9]+)?)",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if (extraMatch.Success && decimal.TryParse(extraMatch.Groups[1].Value.Replace(",", ""), out var extraVal))
        {
            extracted += extraVal;
        }

        return extracted;
    }

    private static void AppendLateFeeToMonthlyCharge(StudentCharge charge, decimal lateFeeAmount, string label)
    {
        var rounded = decimal.Round(lateFeeAmount, 2, MidpointRounding.AwayFromZero);
        charge.Amount = decimal.Round(charge.Amount + rounded, 2, MidpointRounding.AwayFromZero);

        var tag = $"[Late Extra Charge: +{rounded:N2}]";
        if (string.IsNullOrWhiteSpace(charge.Description))
        {
            charge.Description = $"{label} {tag}";
        }
        else
        {
            var combined = $"{charge.Description.Trim()} {tag}";
            if (combined.Length > 255)
            {
                var maxPrefixLen = Math.Max(0, 255 - tag.Length - 1);
                combined = $"{charge.Description.Trim()[..maxPrefixLen]} {tag}";
            }
            charge.Description = combined;
        }
    }

    private async Task<(List<long> StudentIds, bool HasScopeFilter, Dictionary<long, StudentEnrollment> EnrollmentByStudent)> ResolveScopedStudentsAsync(
        long? studentId, int? academicYearId, int? classId, int? sectionId, string? search)
    {
        var allEnrollments = await _context.StudentEnrollments
            .Include(e => e.Student)
            .Include(e => e.Class)
            .Include(e => e.Section)
            .Include(e => e.AcademicYear)
            .ToListAsync();

        var enrollmentByStudent = allEnrollments
            .GroupBy(e => e.StudentId)
            .ToDictionary(
                g => g.Key,
                g => g.OrderByDescending(e => e.Status.Equals("ACTIVE", StringComparison.OrdinalIgnoreCase))
                      .ThenByDescending(e => e.AcademicYear.IsCurrent)
                      .ThenByDescending(e => e.EnrollmentDate)
                      .First());

        var hasScopeFilter = studentId.HasValue || academicYearId.HasValue || classId.HasValue ||
                             sectionId.HasValue || !string.IsNullOrWhiteSpace(search);

        if (!hasScopeFilter)
            return (new List<long>(), false, enrollmentByStudent);

        var studentsQuery = _context.Students.AsNoTracking().AsQueryable();
        if (studentId.HasValue)
            studentsQuery = studentsQuery.Where(s => s.StudentId == studentId.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            studentsQuery = studentsQuery.Where(s =>
                s.StudentName.ToLower().Contains(term) ||
                s.CnicBform.ToLower().Contains(term) ||
                s.AdmissionNo.ToLower().Contains(term) ||
                s.RollNo.ToLower().Contains(term));
        }

        var candidateIds = await studentsQuery.Select(s => s.StudentId).ToHashSetAsync();

        if (academicYearId.HasValue || classId.HasValue || sectionId.HasValue)
        {
            var enrolledMatch = allEnrollments.AsEnumerable();
            if (academicYearId.HasValue) enrolledMatch = enrolledMatch.Where(e => e.AcademicYearId == academicYearId.Value);
            if (classId.HasValue) enrolledMatch = enrolledMatch.Where(e => e.ClassId == classId.Value);
            if (sectionId.HasValue) enrolledMatch = enrolledMatch.Where(e => e.SectionId == sectionId.Value);
            candidateIds.IntersectWith(enrolledMatch.Select(e => e.StudentId).ToHashSet());
        }

        return (candidateIds.ToList(), true, enrollmentByStudent);
    }

    private static (DateOnly? From, DateOnly? To) ResolveDateWindow(
        string? dateRange, string? monthInput, DateOnly? specificDate, DateOnly? dateFrom, DateOnly? dateTo)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        return dateRange switch
        {
            "today" => (today, today),
            "day" => specificDate.HasValue ? (specificDate.Value, specificDate.Value) : (today, today),
            "month" => ResolveMonthRange(monthInput, today),
            "year" => (new DateOnly(today.Year, 1, 1), new DateOnly(today.Year, 12, 31)),
            "custom" => (dateFrom, dateTo),
            _ => (dateFrom, dateTo)
        };
    }

    private static (DateOnly From, DateOnly To) ResolveMonthRange(string? monthInput, DateOnly fallback)
    {
        var monthStart = !string.IsNullOrWhiteSpace(monthInput)
            ? ParseBillingMonth(monthInput)
            : new DateOnly(fallback.Year, fallback.Month, 1);
        var monthEnd = new DateOnly(monthStart.Year, monthStart.Month,
            DateTime.DaysInMonth(monthStart.Year, monthStart.Month));
        return (monthStart, monthEnd);
    }

    private async Task PopulatePurchaseHistoryDropdownsAsync(PurchaseHistoryViewModel model, int? classId)
    {
        model.Students = await _context.Students.OrderBy(s => s.StudentName)
            .Select(s => new SelectListItem { Value = s.StudentId.ToString(), Text = $"{s.AdmissionNo} - {s.StudentName}" })
            .ToListAsync();
        model.AcademicYears = await _context.AcademicYears.OrderByDescending(y => y.IsCurrent)
            .Select(y => new SelectListItem { Value = y.AcademicYearId.ToString(), Text = y.YearName }).ToListAsync();
        model.Classes = await _context.Classes.OrderBy(c => c.DisplayOrder).ThenBy(c => c.ClassName)
            .Select(c => new SelectListItem { Value = c.ClassId.ToString(), Text = c.ClassName }).ToListAsync();
        if (classId.HasValue && classId.Value > 0)
            model.Sections = await _context.Sections.Where(s => s.ClassId == classId.Value && s.IsActive)
                .OrderBy(s => s.SectionName)
                .Select(s => new SelectListItem { Value = s.SectionId.ToString(), Text = s.SectionName }).ToListAsync();
    }

    private async Task PopulateTransactionHistoryDropdownsAsync(TransactionHistoryViewModel model, int? classId)
    {
        model.Students = await _context.Students.OrderBy(s => s.StudentName)
            .Select(s => new SelectListItem { Value = s.StudentId.ToString(), Text = $"{s.AdmissionNo} - {s.StudentName}" })
            .ToListAsync();
        model.AcademicYears = await _context.AcademicYears.OrderByDescending(y => y.IsCurrent)
            .Select(y => new SelectListItem { Value = y.AcademicYearId.ToString(), Text = y.YearName }).ToListAsync();
        model.Classes = await _context.Classes.OrderBy(c => c.DisplayOrder).ThenBy(c => c.ClassName)
            .Select(c => new SelectListItem { Value = c.ClassId.ToString(), Text = c.ClassName }).ToListAsync();
        if (classId.HasValue && classId.Value > 0)
            model.Sections = await _context.Sections.Where(s => s.ClassId == classId.Value && s.IsActive)
                .OrderBy(s => s.SectionName)
                .Select(s => new SelectListItem { Value = s.SectionId.ToString(), Text = s.SectionName }).ToListAsync();
    }
}
