using BachpanSchool.Data;
using BachpanSchool.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using static Microsoft.EntityFrameworkCore.DbLoggerCategory.Model;

namespace BachpanSchool.Areas.Students.Controllers;

[Area("Students")]

public class StudentsController : Controller
{
    private readonly SchoolDbContext _context;

    public StudentsController(SchoolDbContext context)
    {
        _context = context;
    }

    // GET: Students
    public async Task<IActionResult> Index(
        int? classId,
        int? sectionId,
        int? academicYearId,
        string? statusFilter,
        string? search)
    {
        var students = await _context.Students
            .Include(s => s.StudentGuardians)
                .ThenInclude(sg => sg.Guardian)
            .Include(s => s.StudentEnrollments)
                .ThenInclude(se => se.AcademicYear)
            .Include(s => s.StudentEnrollments)
                .ThenInclude(se => se.Class)
            .Include(s => s.StudentEnrollments)
                .ThenInclude(se => se.Section)
            .OrderByDescending(s => s.StudentId)
            .ToListAsync();

        var feeStructures = await _context.FeeStructures
            .AsNoTracking()
            .ToDictionaryAsync(f => (f.AcademicYearId, f.ClassId));

        var allViewModels = students.Select(student =>
        {
            var primarySg = student.StudentGuardians
                .OrderByDescending(sg => sg.IsPrimary)
                .FirstOrDefault();

            var selectedEnrollment = academicYearId.HasValue
                ? student.StudentEnrollments.FirstOrDefault(se => se.AcademicYearId == academicYearId.Value)
                : student.StudentEnrollments
                    .OrderByDescending(se => se.AcademicYear.IsCurrent)
                    .ThenByDescending(se => se.EnrollmentDate)
                    .ThenByDescending(se => se.EnrollmentId)
                    .FirstOrDefault();

            FeeStructure? fee = null;
            if (selectedEnrollment != null)
            {
                feeStructures.TryGetValue((selectedEnrollment.AcademicYearId, selectedEnrollment.ClassId), out fee);
            }

            return new CreateStudentViewModel
            {
                student = student,
                guardian = primarySg?.Guardian ?? new Guardian(),
                studentGuardian = primarySg ?? new StudentGuardian(),
                studentEnrollment = selectedEnrollment ?? new StudentEnrollment(),
                Class = selectedEnrollment?.Class ?? new Class(),
                section = selectedEnrollment?.Section,
                academicYear = selectedEnrollment?.AcademicYear ?? new AcademicYear(),
                feeStructure = fee ?? new FeeStructure()
            };
        }).ToList();

        IEnumerable<CreateStudentViewModel> filtered = allViewModels;

        if (academicYearId.HasValue)
        {
            filtered = filtered.Where(vm =>
                vm.studentEnrollment.EnrollmentId > 0 &&
                vm.studentEnrollment.AcademicYearId == academicYearId.Value);
        }

        if (classId.HasValue)
        {
            filtered = filtered.Where(vm =>
                vm.studentEnrollment.EnrollmentId > 0 &&
                vm.studentEnrollment.ClassId == classId.Value);
        }

        if (sectionId.HasValue)
        {
            filtered = filtered.Where(vm =>
                vm.studentEnrollment.EnrollmentId > 0 &&
                vm.studentEnrollment.SectionId == sectionId.Value);
        }

        if (!string.IsNullOrWhiteSpace(statusFilter))
        {
            var normalizedFilter = statusFilter.Trim().ToUpperInvariant();
            if (normalizedFilter == "ACTIVE")
            {
                filtered = filtered.Where(vm =>
                    (vm.student.CurrentStatus ?? string.Empty).Trim().ToUpperInvariant() == "ACTIVE");
            }
            else if (normalizedFilter == "DROP")
            {
                filtered = filtered.Where(vm =>
                    (vm.student.CurrentStatus ?? string.Empty).Trim().ToUpperInvariant() != "ACTIVE");
            }
            else
            {
                filtered = filtered.Where(vm =>
                    (vm.student.CurrentStatus ?? string.Empty).Trim().ToUpperInvariant() == normalizedFilter);
            }
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            // CNIC / B-Form may be typed with or without dashes
            var termDigits = new string(term.Where(char.IsDigit).ToArray());
            filtered = filtered.Where(vm =>
                (vm.student.CnicBform ?? string.Empty).ToLowerInvariant().Contains(term) ||
                (termDigits.Length >= 4 && new string((vm.student.CnicBform ?? string.Empty).Where(char.IsDigit).ToArray()).Contains(termDigits)) ||
                (vm.student.StudentName ?? string.Empty).ToLowerInvariant().Contains(term) ||
                (vm.student.FatherName ?? string.Empty).ToLowerInvariant().Contains(term) ||
                (vm.student.AdmissionNo ?? string.Empty).ToLowerInvariant().Contains(term) ||
                (vm.student.RollNo ?? string.Empty).ToLowerInvariant().Contains(term) ||
                (vm.guardian.GuardianName ?? string.Empty).ToLowerInvariant().Contains(term));
        }

        var result = filtered.ToList();

        var dropdownHolder = new CreateStudentViewModel();
        await PopulateDropdownsAsync(dropdownHolder, classId);

        ViewBag.Classes = dropdownHolder.Classes;
        ViewBag.Sections = dropdownHolder.Section;
        ViewBag.AcademicYears = dropdownHolder.AcademicYears;
        ViewBag.ClassId = classId;
        ViewBag.SectionId = sectionId;
        ViewBag.AcademicYearId = academicYearId;
        ViewBag.StatusFilter = statusFilter ?? string.Empty;
        ViewBag.Search = search ?? string.Empty;

        ViewBag.TotalAll = allViewModels.Count;
        ViewBag.TotalActive = allViewModels.Count(vm =>
            (vm.student.CurrentStatus ?? string.Empty).Trim().ToUpperInvariant() == "ACTIVE");
        ViewBag.TotalDrop = allViewModels.Count(vm =>
            (vm.student.CurrentStatus ?? string.Empty).Trim().ToUpperInvariant() != "ACTIVE");

        return View(result);
    }

    // GET: Students/Details/5
    public async Task<IActionResult> Details(long? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var viewModel = await BuildStudentViewModelAsync(id.Value);
        if (viewModel == null)
        {
            return NotFound();
        }

        return View(viewModel);
    }

    // GET: Students/Create
    [HttpGet]
    public async Task<IActionResult> Create()
    {
        var currentYear = await _context.AcademicYears
            .OrderByDescending(y => y.IsCurrent)
            .ThenByDescending(y => y.StartDate)
            .FirstOrDefaultAsync();

        var model = new CreateStudentViewModel();
        model.student.CurrentStatus = "ACTIVE";
        model.studentEnrollment.EnrollmentDate = DateOnly.FromDateTime(DateTime.Today);

        if (currentYear != null)
        {
            model.academicYear = new AcademicYear
            {
                AcademicYearId = currentYear.AcademicYearId,
                YearName = currentYear.YearName,
                IsCurrent = currentYear.IsCurrent
            };
        }

        await PopulateDropdownsAsync(model);
        return View("Create", model);
    }

    // GET: Students/GetFeeStructure?academicYearId=1&classId=2
    [HttpGet]
    public async Task<IActionResult> GetFeeStructure(int academicYearId, int classId)
    {
        if (academicYearId <= 0 || classId <= 0)
        {
            return Json(new { found = false, monthlyFee = 0m, annualFund = 0m });
        }

        var fee = await _context.FeeStructures
            .AsNoTracking()
            .Include(f => f.Class)
            .Include(f => f.AcademicYear)
            .FirstOrDefaultAsync(f => f.AcademicYearId == academicYearId && f.ClassId == classId);

        if (fee == null)
        {
            return Json(new { found = false, monthlyFee = 0m, annualFund = 0m });
        }

        return Json(new
        {
            found = true,
            monthlyFee = fee.MonthlyFee,
            annualFund = fee.AnnualFund,
            className = fee.Class.ClassName,
            yearName = fee.AcademicYear.YearName
        });
    }

    // GET: Students/GetSections?classId=1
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

    // POST: Students/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateStudentViewModel cv)
    {
        PrepareModelStateForStudentForm(cv);
        NormalizeNullableFields(cv);

        // Copy RollNo from Student to StudentEnrollment
        cv.student.RollNo = (cv.student.RollNo ?? string.Empty).Trim();
        cv.studentEnrollment.RollNo = cv.student.RollNo;

        // Remove the previous validation error
        ModelState.Remove("studentEnrollment.RollNo");

        await ValidateUniqueStudentFieldsAsync(cv, null, null);
        await ValidateSelectedReferencesAsync(cv);
        
        if (ModelState.IsValid)
        {
            await using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                _context.Students.Add(cv.student);
                await _context.SaveChangesAsync();

                cv.guardian.RelationshipDefault = cv.studentGuardian.Relationship;
                _context.Guardians.Add(cv.guardian);
                await _context.SaveChangesAsync();

                cv.studentGuardian.StudentId = cv.student.StudentId;
                cv.studentGuardian.GuardianId = cv.guardian.GuardianId;
                cv.studentGuardian.IsPrimary = true;
                cv.studentGuardian.CanReceiveWhatsapp = !string.IsNullOrWhiteSpace(cv.guardian.WhatsappNumber);
                _context.StudentGuardians.Add(cv.studentGuardian);
                await _context.SaveChangesAsync();

                await UpsertFeeStructureAsync(
                    cv.academicYear.AcademicYearId,
                    cv.Class.ClassId,
                    cv.feeStructure.MonthlyFee,
                    cv.feeStructure.AnnualFund,
                    cv.studentEnrollment.EnrollmentDate);

                cv.studentEnrollment.StudentId = cv.student.StudentId;
                cv.studentEnrollment.AcademicYearId = cv.academicYear.AcademicYearId;
                cv.studentEnrollment.ClassId = cv.Class.ClassId;
                cv.studentEnrollment.SectionId = await ResolveValidSectionIdAsync(cv.Class.ClassId, cv.section?.SectionId);
                cv.studentEnrollment.Status = cv.student.CurrentStatus;
                _context.StudentEnrollments.Add(cv.studentEnrollment);
                await _context.SaveChangesAsync();

                // a newly admitted student gets this month's fee and the annual fund straight away
                var feesAdded = await AddAdmissionFeesAsync(cv.studentEnrollment);

                await transaction.CommitAsync();
                if (feesAdded.Count > 0)
                    TempData["SuccessMessage"] = $"Student admitted. {string.Join(" and ", feesAdded)} added to the student's fees.";
                return RedirectToAction(nameof(Index));
            }
            catch (DbUpdateException ex)
            {
                await transaction.RollbackAsync();
                var dbMsg = ex.InnerException?.Message ?? ex.Message;
                if (dbMsg.Contains("students_roll_no_key", StringComparison.OrdinalIgnoreCase) ||
                    dbMsg.Contains("roll_no", StringComparison.OrdinalIgnoreCase))
                {
                    ModelState.AddModelError("student.RollNo", "This Roll No already exists. Please enter a unique Roll No.");
                }
                else
                {
                    ModelState.AddModelError(string.Empty, $"Unable to save student record: {dbMsg}");
                }
            }
        }

        await PopulateDropdownsAsync(cv, cv.Class.ClassId > 0 ? cv.Class.ClassId : null);
        return View(cv);
    }

    /// <summary>
    /// Adds the current month's MONTHLY_FEE and the session's ANNUAL_FUND for a newly admitted ACTIVE student
    /// (same charge format as Fees &amp; Charges -> Generate Fees). Charges that already exist are not repeated.
    /// </summary>
    private async Task<List<string>> AddAdmissionFeesAsync(StudentEnrollment enrollment)
    {
        var added = new List<string>();
        if (!string.Equals(enrollment.Status, "ACTIVE", StringComparison.OrdinalIgnoreCase)) return added;

        var fee = await _context.FeeStructures.AsNoTracking()
            .FirstOrDefaultAsync(f => f.AcademicYearId == enrollment.AcademicYearId && f.ClassId == enrollment.ClassId);
        if (fee == null) return added;
        var yearName = await _context.AcademicYears.Where(y => y.AcademicYearId == enrollment.AcademicYearId)
            .Select(y => y.YearName).FirstOrDefaultAsync() ?? "";

        var today = enrollment.EnrollmentDate;
        var month = new DateOnly(enrollment.EnrollmentDate.Year,enrollment.EnrollmentDate.Month,1);
        var due = new DateOnly(
    enrollment.EnrollmentDate.Year,
    enrollment.EnrollmentDate.Month,
    Math.Min(10, DateTime.DaysInMonth(
        enrollment.EnrollmentDate.Year,
        enrollment.EnrollmentDate.Month
    ))
);
        if (due < today) due = today;   // admitted after the 10th: due today, not already overdue

        var hasMonthly = await _context.StudentCharges.AnyAsync(c => c.StudentId == enrollment.StudentId
            && c.AcademicYearId == enrollment.AcademicYearId && c.ChargeType == "MONTHLY_FEE"
            && c.ChargeMonth.HasValue && c.ChargeMonth.Value.Year == month.Year && c.ChargeMonth.Value.Month == month.Month);
        if (!hasMonthly && fee.MonthlyFee > 0)
        {
            _context.StudentCharges.Add(new StudentCharge
            {
                StudentId = enrollment.StudentId,
                EnrollmentId = enrollment.EnrollmentId,
                AcademicYearId = enrollment.AcademicYearId,
                ChargeType = "MONTHLY_FEE",
                ChargeMonth = month,
                Description = $"Monthly Fee - {month:MMM yyyy}",
                Amount = fee.MonthlyFee,
                DueDate = due,
                CreatedAt = DateTime.Now
            });
            added.Add($"Monthly fee ({month:MMM yyyy})");
        }

        var hasAnnual = await _context.StudentCharges.AnyAsync(c => c.StudentId == enrollment.StudentId
            && c.AcademicYearId == enrollment.AcademicYearId && c.ChargeType == "ANNUAL_FUND");
        if (!hasAnnual && fee.AnnualFund > 0)
        {
            _context.StudentCharges.Add(new StudentCharge
            {
                StudentId = enrollment.StudentId,
                EnrollmentId = enrollment.EnrollmentId,
                AcademicYearId = enrollment.AcademicYearId,
                ChargeType = "ANNUAL_FUND",
                ChargeMonth = null,
                Description = $"Annual Fund - {yearName}",
                Amount = fee.AnnualFund,
                DueDate = due,
                CreatedAt = DateTime.Now
            });
            added.Add("Annual fund");
        }

        if (added.Count > 0) await _context.SaveChangesAsync();
        return added;
    }

    // GET: Students/Edit/5
    [HttpGet]
    public async Task<IActionResult> Edit(long? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var viewModel = await BuildStudentViewModelAsync(id.Value);
        if (viewModel == null)
        {
            return NotFound();
        }

        await PopulateDropdownsAsync(viewModel, viewModel.Class.ClassId > 0 ? viewModel.Class.ClassId : null);
        return View(viewModel);
    }

    // POST: Students/Edit/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(long id, CreateStudentViewModel cv)
    {
        if (id != cv.student.StudentId)
        {
            return NotFound();
        }

        PrepareModelStateForStudentForm(cv);
        NormalizeNullableFields(cv);

        cv.student.RollNo = (cv.student.RollNo ?? string.Empty).Trim();
        cv.studentEnrollment.RollNo = cv.student.RollNo;

        // Remove the previous validation error
        ModelState.Remove("studentEnrollment.RollNo");

        await ValidateUniqueStudentFieldsAsync(cv, excludeStudentId: id, excludeEnrollmentId: cv.studentEnrollment.EnrollmentId);
        await ValidateSelectedReferencesAsync(cv);

        if (ModelState.IsValid)
        {
            await using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                var existingStudent = await _context.Students.FindAsync(id);
                if (existingStudent == null)
                {
                    return NotFound();
                }

                existingStudent.AdmissionNo = cv.student.AdmissionNo;
                existingStudent.StudentName = cv.student.StudentName;
                existingStudent.FatherName = cv.student.FatherName;
                existingStudent.DateOfBirth = cv.student.DateOfBirth;
                existingStudent.CnicBform = cv.student.CnicBform;
                existingStudent.RollNo = cv.student.RollNo;
                existingStudent.Gender = cv.student.Gender;
                existingStudent.Address = cv.student.Address;
                existingStudent.Phone = cv.student.Phone;
                existingStudent.WhatsappNumber = cv.student.WhatsappNumber;
                existingStudent.CurrentStatus = cv.student.CurrentStatus;
                await _context.SaveChangesAsync();

                await UpdateOrCreateGuardianAsync(id, cv);

                await UpsertFeeStructureAsync(
                    cv.academicYear.AcademicYearId,
                    cv.Class.ClassId,
                    cv.feeStructure.MonthlyFee,
                    cv.feeStructure.AnnualFund,
                    cv.studentEnrollment.EnrollmentDate);

                await UpdateOrCreateEnrollmentAsync(id, cv);

                await transaction.CommitAsync();
                return RedirectToAction(nameof(Index));
            }
            catch (DbUpdateConcurrencyException)
            {
                await transaction.RollbackAsync();
                if (!StudentExists(cv.student.StudentId))
                {
                    return NotFound();
                }
                throw;
            }
            catch (DbUpdateException ex)
            {
                await transaction.RollbackAsync();
                var dbMsg = ex.InnerException?.Message ?? ex.Message;
                if (dbMsg.Contains("students_roll_no_key", StringComparison.OrdinalIgnoreCase) ||
                    dbMsg.Contains("roll_no", StringComparison.OrdinalIgnoreCase))
                {
                    ModelState.AddModelError("student.RollNo", "This Roll No already exists. Please enter a unique Roll No.");
                }
                else
                {
                    ModelState.AddModelError(string.Empty, $"Unable to update student record: {dbMsg}");
                }
            }
        }

        await PopulateDropdownsAsync(cv, cv.Class.ClassId > 0 ? cv.Class.ClassId : null);
        return View(cv);
    }

    // GET: Students/Delete/5
    [HttpGet]
    public async Task<IActionResult> Delete(long? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var viewModel = await BuildStudentViewModelAsync(id.Value);
        if (viewModel == null)
        {
            return NotFound();
        }

        return View(viewModel);
    }

    // POST: Students/Delete/5
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(long id)
    {
        var student = await _context.Students.FindAsync(id);
        if (student == null)
        {
            return RedirectToAction(nameof(Index));
        }

        // Prevent deletion if related records exist
        var hasRelatedRecords =
            await _context.StudentEnrollments.AnyAsync(x => x.StudentId == id)
            || await _context.StudentGuardians.AnyAsync(x => x.StudentId == id)
            || await _context.StudentCharges.AnyAsync(x => x.StudentId == id)
            || await _context.FeePayments.AnyAsync(x => x.StudentId == id)
            || await _context.StudentPurchases.AnyAsync(x => x.StudentId == id)
            || await _context.AssessmentResults.AnyAsync(x => x.StudentId == id)
            || await _context.DiaryStudentRemarks.AnyAsync(x => x.StudentId == id)
            || await _context.NotificationLogs.AnyAsync(x => x.StudentId == id)
            || await _context.StudentStatusHistories.AnyAsync(x => x.StudentId == id)
            || await _context.InventoryTransactions.AnyAsync(x => x.StudentId == id);

        if (hasRelatedRecords)
        {
            TempData["Error"] = "Student cannot be deleted because linked records exist.";
            return RedirectToAction(nameof(Index));
        }

        await using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            var enrollmentIds = await _context.StudentEnrollments
                .Where(e => e.StudentId == id)
                .Select(e => e.EnrollmentId)
                .ToListAsync();

            var hasEnrollmentCharges = await _context.StudentCharges
    .AnyAsync(c => c.EnrollmentId != null &&
                   enrollmentIds.Contains(c.EnrollmentId.Value));

            var chargeIds = await _context.StudentCharges
                .Where(c => c.StudentId == id || (c.EnrollmentId != null && enrollmentIds.Contains(c.EnrollmentId.Value)))
                .Select(c => c.ChargeId)
                .ToListAsync();

            var paymentIds = await _context.FeePayments
                .Where(p => p.StudentId == id)
                .Select(p => p.PaymentId)
                .ToListAsync();

            if (chargeIds.Count > 0 || paymentIds.Count > 0)
            {
                var allocations = await _context.PaymentAllocations
                    .Where(pa => chargeIds.Contains(pa.ChargeId) || paymentIds.Contains(pa.PaymentId))
                    .ToListAsync();
                _context.PaymentAllocations.RemoveRange(allocations);
            }

            if (chargeIds.Count > 0)
            {
                var discounts = await _context.FeeDiscounts
                    .Where(fd => chargeIds.Contains(fd.ChargeId))
                    .ToListAsync();
                _context.FeeDiscounts.RemoveRange(discounts);

                var charges = await _context.StudentCharges
                    .Where(c => chargeIds.Contains(c.ChargeId))
                    .ToListAsync();
                _context.StudentCharges.RemoveRange(charges);
            }

            if (paymentIds.Count > 0)
            {
                var payments = await _context.FeePayments
                    .Where(p => paymentIds.Contains(p.PaymentId))
                    .ToListAsync();
                _context.FeePayments.RemoveRange(payments);
            }

            if (enrollmentIds.Count > 0)
            {
                var attendances = await _context.StudentAttendances
                    .Where(a => enrollmentIds.Contains(a.EnrollmentId))
                    .ToListAsync();
                _context.StudentAttendances.RemoveRange(attendances);

                var enrollments = await _context.StudentEnrollments
                    .Where(e => e.StudentId == id)
                    .ToListAsync();
                _context.StudentEnrollments.RemoveRange(enrollments);
            }

            var purchaseIds = await _context.StudentPurchases
                .Where(p => p.StudentId == id)
                .Select(p => p.PurchaseId)
                .ToListAsync();

            if (purchaseIds.Count > 0)
            {
                var purchaseItems = await _context.StudentPurchaseItems
                    .Where(pi => purchaseIds.Contains(pi.PurchaseId))
                    .ToListAsync();
                _context.StudentPurchaseItems.RemoveRange(purchaseItems);

                var purchases = await _context.StudentPurchases
                    .Where(p => purchaseIds.Contains(p.PurchaseId))
                    .ToListAsync();
                _context.StudentPurchases.RemoveRange(purchases);
            }

            var assessmentResults = await _context.AssessmentResults
                .Where(ar => ar.StudentId == id)
                .ToListAsync();
            _context.AssessmentResults.RemoveRange(assessmentResults);

            var diaryRemarks = await _context.DiaryStudentRemarks
                .Where(dr => dr.StudentId == id)
                .ToListAsync();
            _context.DiaryStudentRemarks.RemoveRange(diaryRemarks);

            var notifications = await _context.NotificationLogs
                .Where(nl => nl.StudentId == id)
                .ToListAsync();
            _context.NotificationLogs.RemoveRange(notifications);

            var statusHistories = await _context.StudentStatusHistories
                .Where(sh => sh.StudentId == id)
                .ToListAsync();
            _context.StudentStatusHistories.RemoveRange(statusHistories);

            var inventoryTransactions = await _context.InventoryTransactions
                .Where(it => it.StudentId == id)
                .ToListAsync();
            foreach (var inv in inventoryTransactions)
            {
                inv.StudentId = null;
            }

            var studentGuardians = await _context.StudentGuardians
                .Where(sg => sg.StudentId == id)
                .ToListAsync();
            var guardianIds = studentGuardians.Select(sg => sg.GuardianId).Distinct().ToList();
            _context.StudentGuardians.RemoveRange(studentGuardians);

            await _context.SaveChangesAsync();

            foreach (var guardianId in guardianIds)
            {
                var usedElsewhere = await _context.StudentGuardians.AnyAsync(sg => sg.GuardianId == guardianId)
                    || await _context.NotificationLogs.AnyAsync(nl => nl.GuardianId == guardianId);

                if (!usedElsewhere)
                {
                    var guardian = await _context.Guardians.FindAsync(guardianId);
                    if (guardian != null)
                    {
                        _context.Guardians.Remove(guardian);
                    }
                }
            }

            _context.Students.Remove(student);
            await _context.SaveChangesAsync();

            await transaction.CommitAsync();
            return RedirectToAction(nameof(Index));
        }
        catch (DbUpdateException ex)
        {
            await transaction.RollbackAsync();
            ModelState.AddModelError(string.Empty, $"Unable to delete student: {ex.InnerException?.Message ?? ex.Message}");
            var viewModel = await BuildStudentViewModelAsync(id);
            return View("Delete", viewModel);
        }
    }

    private async Task<CreateStudentViewModel?> BuildStudentViewModelAsync(long studentId)
    {
        var student = await _context.Students
            .Include(s => s.StudentGuardians)
                .ThenInclude(sg => sg.Guardian)
            .Include(s => s.StudentEnrollments)
                .ThenInclude(se => se.AcademicYear)
            .Include(s => s.StudentEnrollments)
                .ThenInclude(se => se.Class)
            .Include(s => s.StudentEnrollments)
                .ThenInclude(se => se.Section)
            .FirstOrDefaultAsync(m => m.StudentId == studentId);

        if (student == null)
        {
            return null;
        }

        var primarySg = student.StudentGuardians
            .OrderByDescending(sg => sg.IsPrimary)
            .FirstOrDefault();

        var latestEnrollment = student.StudentEnrollments
            .OrderByDescending(se => se.AcademicYear.IsCurrent)
            .ThenByDescending(se => se.EnrollmentDate)
            .ThenByDescending(se => se.EnrollmentId)
            .FirstOrDefault();

        FeeStructure? feeStructure = null;
        if (latestEnrollment != null)
        {
            feeStructure = await _context.FeeStructures
                .FirstOrDefaultAsync(f => f.AcademicYearId == latestEnrollment.AcademicYearId
                                       && f.ClassId == latestEnrollment.ClassId);
        }

        return new CreateStudentViewModel
        {
            student = student,
            guardian = primarySg?.Guardian ?? new Guardian(),
            studentGuardian = primarySg ?? new StudentGuardian(),
            studentEnrollment = latestEnrollment ?? new StudentEnrollment(),
            Class = latestEnrollment?.Class ?? new Class(),
            section = latestEnrollment?.Section ?? new Section(),
            academicYear = latestEnrollment?.AcademicYear ?? new AcademicYear(),
            feeStructure = feeStructure ?? new FeeStructure()
        };
    }

    private async Task PopulateDropdownsAsync(CreateStudentViewModel model, int? selectedClassId = null)
    {
        model.Classes = await _context.Classes
            .OrderBy(c => c.DisplayOrder)
            .ThenBy(c => c.ClassName)
            .Select(c => new SelectListItem
            {
                Value = c.ClassId.ToString(),
                Text = c.ClassName
            })
            .ToListAsync();

        model.AcademicYears = await _context.AcademicYears
            .OrderByDescending(y => y.IsCurrent)
            .ThenBy(y => y.YearName)
            .Select(c => new SelectListItem
            {
                Value = c.AcademicYearId.ToString(),
                Text = c.IsCurrent ? $"{c.YearName} (Current)" : c.YearName
            })
            .ToListAsync();

        if (selectedClassId.HasValue && selectedClassId.Value > 0)
        {
            model.Section = await _context.Sections
                .Where(s => s.ClassId == selectedClassId.Value && s.IsActive)
                .OrderBy(s => s.SectionName)
                .Select(s => new SelectListItem
                {
                    Value = s.SectionId.ToString(),
                    Text = s.SectionName
                })
                .ToListAsync();
        }
        else
        {
            model.Section = new List<SelectListItem>();
        }
    }

    private void PrepareModelStateForStudentForm(CreateStudentViewModel cv)
    {
        // Clear non-form navigation and server-assigned properties from ModelState.
        string[] nonFormKeys =
        [
            "Class.ClassName",
            "academicYear.YearName",
            "section.SectionName",
            "section.Class",
            "studentGuardian.Student",
            "studentGuardian.Guardian",
            "studentEnrollment.Status",
            "studentEnrollment.Student",
            "studentEnrollment.Class",
            "studentEnrollment.AcademicYear",
            "feeStructure.AcademicYear",
            "feeStructure.Class"
        ];

        foreach (var key in nonFormKeys)
        {
            ModelState.Remove(key);
        }

        // Section is optional; clear validation error when not selected.
        var rawSectionValue = Request != null && Request.HasFormContentType
            ? Request.Form["section.SectionId"].ToString()
            : string.Empty;

        if (cv.section == null || string.IsNullOrWhiteSpace(rawSectionValue) || cv.section.SectionId <= 0)
        {
            ModelState.Remove("section.SectionId");
        }
    }

    private static void NormalizeNullableFields(CreateStudentViewModel cv)
    {
        cv.student.CnicBform = NullIfWhiteSpace(cv.student.CnicBform);
        cv.student.WhatsappNumber = NullIfWhiteSpace(cv.student.WhatsappNumber);
        cv.student.Address = NullIfWhiteSpace(cv.student.Address);
        cv.guardian.Cnic = NullIfWhiteSpace(cv.guardian.Cnic);
        cv.guardian.WhatsappNumber = NullIfWhiteSpace(cv.guardian.WhatsappNumber);
        cv.guardian.Address = NullIfWhiteSpace(cv.guardian.Address);
    }

    private static string? NullIfWhiteSpace(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private async Task ValidateUniqueStudentFieldsAsync(CreateStudentViewModel cv, long? excludeStudentId, long? excludeEnrollmentId)
    {
        if (!string.IsNullOrWhiteSpace(cv.student.AdmissionNo))
        {
            var rollNoExists = await _context.Students.AnyAsync(s =>
                s.AdmissionNo == cv.student.AdmissionNo && 
                s.CurrentStatus != "GRADUATED" &&
                s.CurrentStatus != "LEFT" &&
                s.CurrentStatus != "DROPPED" &&
                (!excludeStudentId.HasValue || s.StudentId != excludeStudentId.Value));
            if (rollNoExists)
            {
                ModelState.AddModelError("student.AdmissionNo", "Admission No already exists.");
            }
        }

        int? selectedSectionId = cv.section != null && cv.section.SectionId > 0
            ? cv.section.SectionId
            : null;

        if (!string.IsNullOrWhiteSpace(cv.studentEnrollment.RollNo))
        {
            var normalizedRoll = cv.studentEnrollment.RollNo.Trim().ToLower();
            var exists = await _context.StudentEnrollments.AnyAsync(e =>
                e.RollNo.ToLower() == normalizedRoll &&
                e.ClassId == cv.Class.ClassId &&
                e.AcademicYearId == cv.academicYear.AcademicYearId &&
                e.SectionId == selectedSectionId &&
                (!excludeEnrollmentId.HasValue ||
                 e.EnrollmentId != excludeEnrollmentId.Value) &&
                 e.Status != "GRADUATED" &&
                 e.Status != "LEFT" &&
                 e.Status != "DROPPED"
            );

            if (exists)
            {
                ModelState.AddModelError(
                    "student.RollNo",
                    "This Roll No already exists in the selected class and section."
                );
            }
        }

        if (!string.IsNullOrWhiteSpace(cv.student.CnicBform))
        {
            var rollNoExists = await _context.Students.AnyAsync(s =>
                s.CnicBform == cv.student.CnicBform &&
                (!excludeStudentId.HasValue || s.StudentId != excludeStudentId.Value));
            if (rollNoExists)
            {
                ModelState.AddModelError("student.CnicBform", "CNIC / B-Form already exists.");
            }
        }
    }

    private async Task ValidateSelectedReferencesAsync(CreateStudentViewModel cv)
    {
        if (cv.Class.ClassId > 0)
        {
            var classExists = await _context.Classes.AnyAsync(c => c.ClassId == cv.Class.ClassId);
            if (!classExists)
            {
                ModelState.AddModelError("Class.ClassId", "Selected class does not exist.");
            }
            else
            {
                var activeSections = await _context.Sections
                    .Where(s => s.ClassId == cv.Class.ClassId && s.IsActive)
                    .Select(s => s.SectionId)
                    .ToListAsync();

                if (activeSections.Count > 0)
                {
                    if (cv.section == null || cv.section.SectionId <= 0)
                    {
                        ModelState.AddModelError("section.SectionId", "Section is required because sections exist for the selected class.");
                    }
                    else if (!activeSections.Contains(cv.section.SectionId))
                    {
                        ModelState.AddModelError("section.SectionId", "Please select a valid active section for the chosen class.");
                    }
                }
            }
        }

        if (cv.academicYear.AcademicYearId > 0)
        {
            var yearExists = await _context.AcademicYears.AnyAsync(y => y.AcademicYearId == cv.academicYear.AcademicYearId);
            if (!yearExists)
            {
                ModelState.AddModelError("academicYear.AcademicYearId", "Selected academic year does not exist.");
            }
        }
    }

    private async Task<int?> ResolveValidSectionIdAsync(int classId, int? sectionId)
    {
        if (!sectionId.HasValue || sectionId.Value <= 0)
        {
            return null;
        }

        var exists = await _context.Sections
            .AnyAsync(x => x.SectionId == sectionId.Value && x.ClassId == classId);

        return exists ? sectionId.Value : null;
    }

    private async Task UpsertFeeStructureAsync(
        int academicYearId,
        int classId,
        decimal monthlyFee,
        decimal annualFund,
        DateOnly effectiveFrom)
    {
        var existingFee = await _context.FeeStructures
            .FirstOrDefaultAsync(f => f.AcademicYearId == academicYearId && f.ClassId == classId);

        if (existingFee != null)
        {
            existingFee.MonthlyFee = monthlyFee;
            existingFee.AnnualFund = annualFund;
            existingFee.EffectiveFrom = effectiveFrom;
        }
        else
        {
            _context.FeeStructures.Add(new FeeStructure
            {
                AcademicYearId = academicYearId,
                ClassId = classId,
                MonthlyFee = monthlyFee,
                AnnualFund = annualFund,
                EffectiveFrom = effectiveFrom
            });
        }

        await _context.SaveChangesAsync();
    }

    private async Task UpdateOrCreateGuardianAsync(long studentId, CreateStudentViewModel cv)
    {
        var canReceiveWhatsapp = !string.IsNullOrWhiteSpace(cv.guardian.WhatsappNumber);
        Guardian? existingGuardian = null;

        if (cv.guardian.GuardianId > 0)
        {
            existingGuardian = await _context.Guardians.FindAsync(cv.guardian.GuardianId);
        }

        if (existingGuardian == null)
        {
            var existingLink = await _context.StudentGuardians
                .Include(sg => sg.Guardian)
                .Where(sg => sg.StudentId == studentId)
                .OrderByDescending(sg => sg.IsPrimary)
                .FirstOrDefaultAsync();
            existingGuardian = existingLink?.Guardian;
        }

        if (existingGuardian != null)
        {
            existingGuardian.GuardianName = cv.guardian.GuardianName;
            existingGuardian.Cnic = cv.guardian.Cnic;
            existingGuardian.Address = cv.guardian.Address;
            existingGuardian.Phone = cv.guardian.Phone;
            existingGuardian.WhatsappNumber = cv.guardian.WhatsappNumber;
            existingGuardian.RelationshipDefault = cv.studentGuardian.Relationship;

            var sgLink = await _context.StudentGuardians
                .FirstOrDefaultAsync(sg => sg.StudentId == studentId && sg.GuardianId == existingGuardian.GuardianId);

            if (sgLink != null)
            {
                sgLink.Relationship = cv.studentGuardian.Relationship;
                sgLink.CanReceiveWhatsapp = canReceiveWhatsapp;
            }
            else
            {
                _context.StudentGuardians.Add(new StudentGuardian
                {
                    StudentId = studentId,
                    GuardianId = existingGuardian.GuardianId,
                    Relationship = cv.studentGuardian.Relationship,
                    IsPrimary = true,
                    CanReceiveWhatsapp = canReceiveWhatsapp
                });
            }
        }
        else
        {
            var newGuardian = new Guardian
            {
                GuardianName = cv.guardian.GuardianName,
                Cnic = cv.guardian.Cnic,
                Address = cv.guardian.Address,
                Phone = cv.guardian.Phone,
                WhatsappNumber = cv.guardian.WhatsappNumber,
                RelationshipDefault = cv.studentGuardian.Relationship
            };
            _context.Guardians.Add(newGuardian);
            await _context.SaveChangesAsync();

            _context.StudentGuardians.Add(new StudentGuardian
            {
                StudentId = studentId,
                GuardianId = newGuardian.GuardianId,
                Relationship = cv.studentGuardian.Relationship,
                IsPrimary = true,
                CanReceiveWhatsapp = canReceiveWhatsapp
            });
        }

        await _context.SaveChangesAsync();
    }

    private async Task UpdateOrCreateEnrollmentAsync(long studentId, CreateStudentViewModel cv)
    {
        var validSectionId = await ResolveValidSectionIdAsync(cv.Class.ClassId, cv.section?.SectionId);

        StudentEnrollment? existingEnrollment = null;
        if (cv.studentEnrollment.EnrollmentId > 0)
        {
            existingEnrollment = await _context.StudentEnrollments
                .FirstOrDefaultAsync(e => e.EnrollmentId == cv.studentEnrollment.EnrollmentId && e.StudentId == studentId);
        }

        if (existingEnrollment == null)
        {
            existingEnrollment = await _context.StudentEnrollments
                .Where(e => e.StudentId == studentId)
                .OrderByDescending(e => e.EnrollmentDate)
                .ThenByDescending(e => e.EnrollmentId)
                .FirstOrDefaultAsync();
        }

        if (existingEnrollment != null)
        {
            existingEnrollment.AcademicYearId = cv.academicYear.AcademicYearId;
            existingEnrollment.ClassId = cv.Class.ClassId;
            existingEnrollment.SectionId = validSectionId;
            existingEnrollment.EnrollmentDate = cv.studentEnrollment.EnrollmentDate;
            existingEnrollment.LeavingDate = cv.studentEnrollment.LeavingDate;
            existingEnrollment.Status = cv.student.CurrentStatus;
            existingEnrollment.RollNo = cv.studentEnrollment.RollNo;
        }
        else
        {
            _context.StudentEnrollments.Add(new StudentEnrollment
            {
                StudentId = studentId,
                AcademicYearId = cv.academicYear.AcademicYearId,
                ClassId = cv.Class.ClassId,
                SectionId = validSectionId,
                EnrollmentDate = cv.studentEnrollment.EnrollmentDate,
                LeavingDate = cv.studentEnrollment.LeavingDate,
                Status = cv.student.CurrentStatus,
                RollNo = cv.student.RollNo
            });
        }

        await _context.SaveChangesAsync();
    }

    private bool StudentExists(long id)
    {
        return _context.Students.Any(e => e.StudentId == id);
    }
}
