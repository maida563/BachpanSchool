using BachpanSchool.Areas.Examination.Data;
using BachpanSchool.Authorization;
using BachpanSchool.Data;
using BachpanSchool.Models;
using Elfie.Serialization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using AssessmentTypeEnum =
    BachpanSchool.Areas.Examination.Models.AssessmentTypeEnum;

namespace BachpanSchool.Areas.Students.Controllers;

[Area("Students")]
[Authorize(Roles = "ADMIN")]
[AdminOnlyWrites]
public class StudentPromotionController : Controller
{
    private const decimal PassPercentage = 40m;

    private readonly SchoolDbContext _school;
    private readonly ExamDbContext _exam;

    public StudentPromotionController(SchoolDbContext school, ExamDbContext exam)
    {
        _school = school;
        _exam = exam;
    }

    [HttpGet]
    public async Task<IActionResult> Index(
        int? sourceAcademicYearId,
        int? targetAcademicYearId,
        int? classId)
    {
        var years = await _school.AcademicYears
            .AsNoTracking()
            .OrderBy(y => y.StartDate)
            .ToListAsync();

        var sourceYear = years.FirstOrDefault(y => y.AcademicYearId == sourceAcademicYearId)
            ?? years.FirstOrDefault(y => y.IsCurrent)
            ?? years.OrderByDescending(y => y.StartDate).FirstOrDefault();

        var targetYear = years
            .Where(y => sourceYear != null && y.StartDate > sourceYear.StartDate)
            .OrderBy(y => y.StartDate)
            .FirstOrDefault(y => y.AcademicYearId == targetAcademicYearId)
            ?? years.Where(y => sourceYear != null && y.StartDate > sourceYear.StartDate)
                .OrderBy(y => y.StartDate).FirstOrDefault();

        var model = new StudentPromotionViewModel
        {
            SourceAcademicYearId = sourceYear?.AcademicYearId ?? 0,
            TargetAcademicYearId = targetYear?.AcademicYearId ?? 0,
            ClassId = classId ?? 0,
            AnnualFeeDueDate = targetYear != null
                ? targetYear.StartDate.AddDays(15)
                : DateOnly.FromDateTime(DateTime.Today.AddDays(15))
        };

        await PopulateDropdownsAsync(model);

        if (model.SourceAcademicYearId > 0 && model.TargetAcademicYearId > 0 && model.ClassId > 0)
        {
            await LoadStudentRowsAsync(model);
        }

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Apply(StudentPromotionViewModel model)
    {
        if (model.SourceAcademicYearId <= 0 ||
            model.TargetAcademicYearId <= 0 ||
            model.ClassId <= 0)
        {
            ModelState.AddModelError("", "Select the source year, target year, and class.");
        }

        var sourceYear = await _school.AcademicYears
            .FirstOrDefaultAsync(y => y.AcademicYearId == model.SourceAcademicYearId);
        var targetYear = await _school.AcademicYears
            .FirstOrDefaultAsync(y => y.AcademicYearId == model.TargetAcademicYearId);

        if (sourceYear == null)
            ModelState.AddModelError(nameof(model.SourceAcademicYearId), "The source academic year is invalid.");

        if (targetYear == null)
            ModelState.AddModelError(nameof(model.TargetAcademicYearId), "The target academic year is invalid.");

        if (sourceYear != null && targetYear != null &&
            (targetYear.AcademicYearId == sourceYear.AcademicYearId ||
             targetYear.StartDate <= sourceYear.StartDate))
        {
            ModelState.AddModelError(nameof(model.TargetAcademicYearId),
                "Choose an academic year that starts after the source academic year.");
        }

        var sourceClass = await _school.Classes
            .FirstOrDefaultAsync(c => c.ClassId == model.ClassId);

        if (sourceClass == null)
            ModelState.AddModelError(nameof(model.ClassId), "The selected class is invalid.");

        if (model.Students == null || model.Students.Count == 0)
            ModelState.AddModelError("", "There are no students to process. Load a class first.");

        if (!ModelState.IsValid)
        {
            await PopulateDropdownsAsync(model);
            return View("Index", model);
        }

        var orderedClasses = await _school.Classes
            .AsNoTracking()
            .OrderBy(c => c.DisplayOrder)
            .ThenBy(c => c.ClassId)
            .ToListAsync();

        var classIndex = orderedClasses.FindIndex(c => c.ClassId == model.ClassId);
        var nextClass = classIndex >= 0 && classIndex < orderedClasses.Count - 1
            ? orderedClasses[classIndex + 1]
            : null;

        var submittedEnrollmentIds = model.Students.Select(s => s.EnrollmentId).Distinct().ToList();
        if (submittedEnrollmentIds.Count != model.Students.Count)
        {
            ModelState.AddModelError("", "Duplicate student rows were submitted. Reload the page and try again.");
            await PopulateDropdownsAsync(model);
            return View("Index", model);
        }

        var sourceEnrollments = await _school.StudentEnrollments
            .Include(e => e.Student)
            .Include(e => e.Section)
            .Where(e => submittedEnrollmentIds.Contains(e.EnrollmentId)
                     && e.AcademicYearId == model.SourceAcademicYearId
                     && e.ClassId == model.ClassId
                     && e.Status.ToUpper() == "ACTIVE")
            .ToListAsync();

        if (sourceEnrollments.Count != model.Students.Count)
        {
            ModelState.AddModelError("", "The student list has changed or contains invalid enrollments. Reload the page.");
            await PopulateDropdownsAsync(model);
            return View("Index", model);
        }


        var postedByEnrollment = model.Students.ToDictionary(s => s.EnrollmentId);

        var targetSections = await _school.Sections
            .AsNoTracking()
            .Where(s => s.IsActive)
            .ToListAsync();

        // Students who will be promoted or repeat
        var destinationRows = new List<(
            StudentEnrollment Source,
            StudentPromotionRowViewModel Posted,
            int TargetClassId,
            int? TargetSectionId,
            string RollNo,
            string Decision
        )>();

        // Students who have completed the final class
        var graduatedEnrollments = new List<StudentEnrollment>();

        // =====================================================
        // 1. VALIDATE STUDENT DECISIONS
        // =====================================================

        foreach (var enrollment in sourceEnrollments)
        {
            var posted = postedByEnrollment[enrollment.EnrollmentId];

            var decision = (posted.Decision ?? "PENDING")
                .Trim()
                .ToUpperInvariant();

            if (decision is not ("PROMOTE" or "REPEAT"))
            {
                ModelState.AddModelError(
                    "",
                    $"Select Promote or Repeat for {enrollment.Student.StudentName}."
                );
                continue;
            }

            // =================================================
            // 2. GRADUATE STUDENT IF NO NEXT CLASS EXISTS
            // =================================================

            if (decision == "PROMOTE" && nextClass == null)
            {
                graduatedEnrollments.Add(enrollment);
                continue;
            }

            int destinationClassId;

            if (decision == "PROMOTE")
            {
                destinationClassId = nextClass!.ClassId;
            }
            else
            {
                // Repeat the same class
                destinationClassId = enrollment.ClassId;
            }

            var rollNo = (posted.NewRollNo ?? "").Trim();

            if (string.IsNullOrWhiteSpace(rollNo) || rollNo.Length > 30)
            {
                ModelState.AddModelError(
                    "",
                    $"Enter a valid roll number (maximum 30 characters) for {enrollment.Student.StudentName}."
                );
                continue;
            }

            int? sectionId = posted.TargetSectionId;

            var sectionsForClass = targetSections
                .Where(s => s.ClassId == destinationClassId)
                .ToList();

            if (sectionsForClass.Count > 0 && !sectionId.HasValue)
            {
                ModelState.AddModelError(
                    "",
                    $"Select a destination section for {enrollment.Student.StudentName}."
                );
                continue;
            }

            if (sectionId.HasValue &&
                !targetSections.Any(s =>
                    s.SectionId == sectionId.Value &&
                    s.ClassId == destinationClassId))
            {
                ModelState.AddModelError(
                    "",
                    $"The selected section does not belong to the destination class for {enrollment.Student.StudentName}."
                );
                continue;
            }

            destinationRows.Add((
                enrollment,
                posted,
                destinationClassId,
                sectionId,
                rollNo,
                decision
            ));
        }

        // =====================================================
        // 3. VALIDATE PROCESSED STUDENT COUNT
        // =====================================================

        if (!ModelState.IsValid ||
            destinationRows.Count + graduatedEnrollments.Count != sourceEnrollments.Count)
        {
            await PopulateDropdownsAsync(model);
            return View("Index", model);
        }

        // =====================================================
        // 4. CHECK TARGET YEAR EXISTING ENROLLMENTS
        // =====================================================

        var targetExisting = await _school.StudentEnrollments
            .Where(e => e.AcademicYearId == targetYear!.AcademicYearId)
            .ToListAsync();

        var movingStudentIds = sourceEnrollments
            .Select(e => e.StudentId)
            .ToHashSet();

        // Prevent duplicate inactive target enrollments
        var inactiveTargetEnrollment = targetExisting.FirstOrDefault(e =>
            movingStudentIds.Contains(e.StudentId) &&
            !string.Equals(
                e.Status,
                "ACTIVE",
                StringComparison.OrdinalIgnoreCase
            ));

        if (inactiveTargetEnrollment != null)
        {
            ModelState.AddModelError(
                "",
                "At least one student already has a non-active enrollment in the target year. Review that enrollment before promoting."
            );

            await PopulateDropdownsAsync(model);
            return View("Index", model);
        }

        // =====================================================
        // 5. CHECK DUPLICATE ROLL NUMBERS
        // =====================================================

        var usedRolls = targetExisting
            .Where(e => !movingStudentIds.Contains(e.StudentId))
            .Select(e => (
                e.ClassId,
                e.SectionId,
                Roll: (e.RollNo ?? "").Trim().ToUpperInvariant()
            ))
            .ToHashSet();

        foreach (var row in destinationRows)
        {
            var key = (
                row.TargetClassId,
                row.TargetSectionId,
                row.RollNo.ToUpperInvariant()
            );

            if (!usedRolls.Add(key))
            {
                ModelState.AddModelError(
                    "",
                    $"Roll number '{row.RollNo}' is already used in the selected destination class/section."
                );
            }
        }

        if (!ModelState.IsValid)
        {
            await PopulateDropdownsAsync(model);
            return View("Index", model);
        }

        // =====================================================
        // 6. BEGIN TRANSACTION
        // =====================================================

        await using var transaction = await _school.Database.BeginTransactionAsync();

        try
        {
            // =================================================
            // 7. GRADUATE STUDENTS WITH NO NEXT CLASS
            // =================================================

            foreach (var enrollment in graduatedEnrollments)
            {
                enrollment.Status = "GRADUATED";

                enrollment.Student.CurrentStatus = "GRADUATED";

                enrollment.LeavingDate = DateOnly.FromDateTime(DateTime.Today);
            }

            // =================================================
            // 8. PROCESS PROMOTION AND REPEAT
            // =================================================

            var existingTargetByStudent = targetExisting
                .ToDictionary(e => e.StudentId);

            var targetEnrollmentsByStudent =
                new Dictionary<long, StudentEnrollment>();

            foreach (var row in destinationRows)
            {
                var leavingDate = targetYear!.StartDate.AddDays(-1);

                // Close the source academic year enrollment
                row.Source.Status = "GRADUATED";
                row.Source.LeavingDate = leavingDate;

                // Student continues as active
                row.Source.Student.CurrentStatus = "ACTIVE";

                if (existingTargetByStudent.TryGetValue(
                    row.Source.StudentId,
                    out var targetEnrollment))
                {
                    // Update existing target enrollment
                    targetEnrollment.ClassId = row.TargetClassId;
                    targetEnrollment.SectionId = row.TargetSectionId;
                    targetEnrollment.RollNo = row.RollNo;
                    targetEnrollment.EnrollmentDate = targetYear.StartDate;
                    targetEnrollment.LeavingDate = null;
                    targetEnrollment.Status = "ACTIVE";

                    targetEnrollmentsByStudent[row.Source.StudentId] =
                        targetEnrollment;
                }
                else
                {
                    // Create new target enrollment
                    var newEnrollment = new StudentEnrollment
                    {
                        StudentId = row.Source.StudentId,
                        AcademicYearId = targetYear.AcademicYearId,
                        ClassId = row.TargetClassId,
                        SectionId = row.TargetSectionId,
                        RollNo = row.RollNo,
                        EnrollmentDate = targetYear.StartDate,
                        LeavingDate = null,
                        Status = "ACTIVE"
                    };

                    _school.StudentEnrollments.Add(newEnrollment);

                    targetEnrollmentsByStudent[row.Source.StudentId] =
                        newEnrollment;
                }
            }

            // Save graduation and enrollment changes
            await _school.SaveChangesAsync();

            // =================================================
            // 9. GENERATE ANNUAL FUND FOR PROMOTED/REPEATING STUDENTS
            // =================================================

            var destinationClassIds = destinationRows
                .Select(r => r.TargetClassId)
                .Distinct()
                .ToList();

            var targetFees = await _school.FeeStructures
                .Where(f =>
                    f.AcademicYearId == targetYear!.AcademicYearId &&
                    destinationClassIds.Contains(f.ClassId))
                .ToDictionaryAsync(f => f.ClassId);

            var studentIds = destinationRows
                .Select(r => r.Source.StudentId)
                .Distinct()
                .ToList();

            var existingAnnualCharges = await _school.StudentCharges
                .Include(c => c.PaymentAllocations)
                .Include(c => c.FeeDiscounts)
                .Where(c =>
                    c.AcademicYearId == targetYear!.AcademicYearId &&
                    c.ChargeType == "ANNUAL_FUND" &&
                    studentIds.Contains(c.StudentId))
                .ToListAsync();
            int monthlyChargesCreated = 0;
            int annualChargesCreated = 0;
            int annualChargesUpdated = 0;
            int annualChargesSkipped = 0;
            int noFeeStructure = 0;

            foreach (var row in destinationRows)
            {
                if (!targetFees.TryGetValue(row.TargetClassId, out var fee))
                {
                    noFeeStructure++;
                    continue;
                }

                var targetEnrollment =
                    targetEnrollmentsByStudent[row.Source.StudentId];

                // =====================================================
                // 1. GENERATE MONTHLY FEE ACCORDING TO ENROLLMENT MONTH
                // =====================================================

                if (fee.MonthlyFee > 0)
                {
                    var enrollmentDate = targetEnrollment.EnrollmentDate;

                    var month = new DateOnly(
                        enrollmentDate.Year,
                        enrollmentDate.Month,
                        1
                    );

                    var monthlyDueDate = new DateOnly(
                        enrollmentDate.Year,
                        enrollmentDate.Month,
                        10
                    );

                    // Check whether this month's fee already exists
                    var existingMonthlyCharge = await _school.StudentCharges
                        .FirstOrDefaultAsync(c =>
                            c.StudentId == row.Source.StudentId &&
                            c.AcademicYearId == targetYear.AcademicYearId &&
                            c.ChargeType == "MONTHLY_FEE" &&
                            c.ChargeMonth.HasValue &&
                            c.ChargeMonth.Value.Year == month.Year &&
                            c.ChargeMonth.Value.Month == month.Month
                        );

                    if (existingMonthlyCharge == null)
                    {
                        _school.StudentCharges.Add(new StudentCharge
                        {
                            StudentId = row.Source.StudentId,
                            EnrollmentId = targetEnrollment.EnrollmentId,
                            AcademicYearId = targetYear.AcademicYearId,
                            ChargeType = "MONTHLY_FEE",
                            ChargeMonth = month,
                            Description = $"Monthly Fee - {month:MMM yyyy}",
                            Amount = fee.MonthlyFee,
                            DueDate = monthlyDueDate,
                            CreatedAt = DateTime.Now
                        });

                        monthlyChargesCreated++;
                    }
                }

                // =====================================================
                // 2. GENERATE ANNUAL FUND
                // =====================================================

                if (fee.AnnualFund <= 0)
                {
                    continue;
                }

                var existingCharge = existingAnnualCharges
                    .FirstOrDefault(c => c.StudentId == row.Source.StudentId);

                if (existingCharge != null)
                {
                    // Do not modify charges that have payments or discounts
                    if (existingCharge.PaymentAllocations.Count > 0 ||
                        existingCharge.FeeDiscounts.Count > 0)
                    {
                        annualChargesSkipped++;
                        continue;
                    }

                    existingCharge.EnrollmentId =
                        targetEnrollment.EnrollmentId;

                    existingCharge.Amount = fee.AnnualFund;

                    existingCharge.Description =
                        $"Annual Fund - {targetYear.YearName}";

                    existingCharge.DueDate = model.AnnualFeeDueDate;

                    annualChargesUpdated++;
                }
                else
                {
                    _school.StudentCharges.Add(new StudentCharge
                    {
                        StudentId = row.Source.StudentId,
                        EnrollmentId = targetEnrollment.EnrollmentId,
                        AcademicYearId = targetYear.AcademicYearId,
                        ChargeType = "ANNUAL_FUND",
                        ChargeMonth = null,
                        Description = $"Annual Fund - {targetYear.YearName}",
                        Amount = fee.AnnualFund,
                        DueDate = model.AnnualFeeDueDate,
                        CreatedAt = DateTime.Now
                    });

                    annualChargesCreated++;
                }
            }

            // =================================================
            // 10. SAVE AND COMMIT
            // =================================================

            await _school.SaveChangesAsync();

            await transaction.CommitAsync();

            // Continue with your existing success message/redirect here.
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
        TempData["SuccessMessage"] =
       $"{destinationRows.Count} students promoted/repeated and " +
       $"{graduatedEnrollments.Count} students graduated successfully.";

        return RedirectToAction(nameof(Index));
    }

    private async Task LoadStudentRowsAsync(StudentPromotionViewModel model)
    {
        var sourceEnrollments = await _school.StudentEnrollments
            .AsNoTracking()
            .Include(e => e.Student)
            .Include(e => e.Section)
            .Where(e => e.AcademicYearId == model.SourceAcademicYearId
                     && e.ClassId == model.ClassId
                     && e.Status.ToUpper() == "ACTIVE")
            .OrderBy(e => e.RollNo)
            .ThenBy(e => e.Student.StudentName)
            .ToListAsync();

        var terms = new[]
        {
            AssessmentTypeEnum.FIRST_TERM,
            AssessmentTypeEnum.SECOND_TERM,
            AssessmentTypeEnum.THIRD_TERM
        };

        var assessments = await _exam.Assessments
            .AsNoTracking()
            .Include(a => a.AssessmentSubjects)
                .ThenInclude(s => s.AssessmentResults)
            .Where(a => a.AcademicYearId == model.SourceAcademicYearId &&
                        terms.Contains(a.AssessmentType))
            .ToListAsync();

        var allClasses = await _school.Classes.AsNoTracking()
            .OrderBy(c => c.DisplayOrder)
            .ThenBy(c => c.ClassId)
            .ToListAsync();
        var classIndex = allClasses.FindIndex(c => c.ClassId == model.ClassId);
        var nextClass = classIndex >= 0 && classIndex < allClasses.Count - 1
            ? allClasses[classIndex + 1]
            : null;

        var targetYear = await _school.AcademicYears.AsNoTracking()
            .FirstOrDefaultAsync(y => y.AcademicYearId == model.TargetAcademicYearId);
        var activeSections = await _school.Sections.AsNoTracking()
            .Where(s => s.IsActive)
            .ToListAsync();

        var feeStructures = targetYear == null
            ? new Dictionary<int, FeeStructure>()
            : await _school.FeeStructures.AsNoTracking()
                .Where(f => f.AcademicYearId == model.TargetAcademicYearId)
                .ToDictionaryAsync(f => f.ClassId);

        model.Students = new List<StudentPromotionRowViewModel>();

        foreach (var enrollment in sourceEnrollments)
        {
            decimal obtainedTotal = 0m;
            decimal maxTotal = 0m;
            bool complete = true;

            foreach (var term in terms)
            {
                var assessment = assessments
                    .Where(a => a.AssessmentType == term &&
                                (!a.ClassId.HasValue || a.ClassId.Value == enrollment.ClassId) &&
                                (!a.SectionId.HasValue || a.SectionId.Value == enrollment.SectionId))
                    .OrderByDescending(a => a.ClassId == enrollment.ClassId)
                    .ThenByDescending(a => a.SectionId == enrollment.SectionId)
                    .ThenByDescending(a => a.AssessmentId)
                    .FirstOrDefault();

                if (assessment == null)
                {
                    complete = false;
                    continue;
                }

                var subjects = assessment.AssessmentSubjects
                    .Where(s => !s.ClassId.HasValue || s.ClassId.Value == enrollment.ClassId)
                    .GroupBy(s => s.SubjectId)
                    .Select(g => g.OrderByDescending(s => s.ClassId == enrollment.ClassId)
                                  .ThenByDescending(s => s.AssessmentSubjectId)
                                  .First())
                    .ToList();

                if (subjects.Count == 0)
                {
                    complete = false;
                    continue;
                }

                foreach (var subject in subjects)
                {
                    maxTotal += subject.TotalMarks;
                    var result = subject.AssessmentResults
                        .FirstOrDefault(r => r.StudentId == enrollment.StudentId);

                    if (result == null)
                    {
                        // A missing result is treated as incomplete, not silently as zero.
                        complete = false;
                    }
                    else
                    {
                        obtainedTotal += result.ObtainedMarks;
                    }
                }
            }

            var percentage = maxTotal > 0
                ? Math.Round(obtainedTotal / maxTotal * 100m, 2)
                : 0m;

            var status = !complete || maxTotal <= 0
                ? "INCOMPLETE"
                : percentage >= PassPercentage ? "PASS" : "FAIL";

            var defaultDecision = status == "PASS" && nextClass != null
                ? "PROMOTE"
                : "PENDING";

            int? defaultTargetSection = null;

            if (defaultDecision == "PROMOTE" && nextClass != null)
            {
                var previousSectionName = enrollment.Section?.SectionName;

                if (!string.IsNullOrWhiteSpace(previousSectionName))
                {
                    defaultTargetSection = activeSections
                        .Where(s => s.ClassId == nextClass.ClassId &&
                                    s.SectionName == previousSectionName)
                        .Select(s => (int?)s.SectionId)
                        .FirstOrDefault();
                }
            }
            else if (defaultDecision == "PENDING")
            {
                defaultTargetSection = activeSections
                    .Where(s => s.ClassId == enrollment.ClassId &&
                                s.SectionId == enrollment.SectionId)
                    .Select(s => (int?)s.SectionId)
                    .FirstOrDefault();
            }

            var destinationClassId = defaultDecision == "PROMOTE" && nextClass != null
                ? nextClass.ClassId
                : enrollment.ClassId;

            model.Students.Add(new StudentPromotionRowViewModel
            {
                EnrollmentId = enrollment.EnrollmentId,
                StudentId = enrollment.StudentId,
                AdmissionNo = enrollment.Student.AdmissionNo,
                StudentName = enrollment.Student.StudentName,
                FatherName = enrollment.Student.FatherName,
                CurrentRollNo = enrollment.RollNo,
                CurrentSectionName = enrollment.Section?.SectionName ?? "-",
                ObtainedMarks = obtainedTotal,
                TotalMarks = maxTotal,
                Percentage = percentage,
                ResultStatus = status,
                Decision = defaultDecision,
                TargetSectionId = defaultTargetSection,
                NewRollNo = enrollment.RollNo,
                TargetClassName = allClasses.FirstOrDefault(c => c.ClassId == destinationClassId)?.ClassName ?? "-",
                AnnualFund = feeStructures.TryGetValue(destinationClassId, out var fee) ? fee.AnnualFund : 0m
            });
        }

        model.SourceYearName = await _school.AcademicYears
            .Where(y => y.AcademicYearId == model.SourceAcademicYearId)
            .Select(y => y.YearName).FirstOrDefaultAsync();
        model.TargetYearName = targetYear?.YearName;
        model.ClassName = await _school.Classes
            .Where(c => c.ClassId == model.ClassId)
            .Select(c => c.ClassName).FirstOrDefaultAsync();
    }

    private async Task PopulateDropdownsAsync(StudentPromotionViewModel model)
    {
        var years = await _school.AcademicYears.AsNoTracking()
            .OrderByDescending(y => y.StartDate)
            .ToListAsync();

        model.AcademicYears = years.Select(y => new SelectListItem
        {
            Value = y.AcademicYearId.ToString(),
            Text = y.YearName + (y.IsCurrent ? " (Current)" : ""),
            Selected = y.AcademicYearId == model.SourceAcademicYearId ||
                       y.AcademicYearId == model.TargetAcademicYearId
        }).ToList();

        var classes = await _school.Classes.AsNoTracking()
            .OrderBy(c => c.DisplayOrder)
            .ThenBy(c => c.ClassId)
            .ToListAsync();

        model.Classes = classes.Select(c => new SelectListItem
        {
            Value = c.ClassId.ToString(),
            Text = c.ClassName,
            Selected = c.ClassId == model.ClassId
        }).ToList();

        model.Sections = await _school.Sections.AsNoTracking()
            .Include(s => s.Class)
            .Where(s => s.IsActive)
            .OrderBy(s => s.Class.DisplayOrder)
            .ThenBy(s => s.SectionName)
            .Select(s => new SelectListItem
            {
                Value = s.SectionId.ToString(),
                Text = s.Class.ClassName + " - " + s.SectionName
            })
            .ToListAsync();

        if (model.TargetAcademicYearId > 0)
        {
            var targetYear = years.FirstOrDefault(y => y.AcademicYearId == model.TargetAcademicYearId);
            if (targetYear != null)
            {
                model.TargetYearName = targetYear.YearName;
                if (model.AnnualFeeDueDate == default)
                    model.AnnualFeeDueDate = targetYear.StartDate.AddDays(15);
            }
        }
    }
}

