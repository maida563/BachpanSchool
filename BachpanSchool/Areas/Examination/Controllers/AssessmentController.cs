using BachpanSchool.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using BachpanSchool.Areas.Examination.Data;
using BachpanSchool.Areas.Examination.Models;
using BachpanSchool.Areas.Examination.Services;
using BachpanSchool.Areas.Examination.ViewModels;

namespace BachpanSchool.Areas.Examination.Controllers
{
    [Authorize]
    [Area("Examination")]
    [AdminOnlyWrites]  // only ADMIN may add / edit / delete here
    public class AssessmentController : Controller
    {
        private readonly IExamService _examService;
        private readonly ExamDbContext _context;
        private readonly IClassEvaluationService _evaluationService;

        public AssessmentController(ExamDbContext context, IExamService examService, IClassEvaluationService evaluationService)
        {
            _context = context;
            _examService = examService;
            _evaluationService = evaluationService;
        }

        // GET: Assessment
        public async Task<IActionResult> Index(AssessmentTypeEnum? viewTerm, long? viewAssessmentId, int? academicYearId, int? classId, int? sectionId)
        {
            var assessments = await _examService.GetAssessmentsAsync(academicYearId, classId);
            TermResultOverviewViewModel? overview;

            if (viewAssessmentId.HasValue)
            {
                overview = await _examService.GetAssessmentResultsOverviewAsync(viewAssessmentId.Value, classId, sectionId);
            }
            else
            {
                var activeTerm = viewTerm ?? AssessmentTypeEnum.FIRST_TERM;
                int targetYearId = await _examService.GetDefaultAcademicYearIdAsync(academicYearId);
                overview = await _examService.GetTermResultsAsync(activeTerm, targetYearId, classId, sectionId);

                if (overview != null && overview.AssessmentId == 0 && classId.HasValue)
                {
                    await _examService.GetOrInitializeTermSheetAsync(activeTerm, targetYearId);
                    overview = await _examService.GetTermResultsAsync(activeTerm, targetYearId, classId, sectionId);
                }
            }

            ViewBag.SelectedTerm = overview;
            ViewBag.SubjectTotals = (overview != null && overview.AssessmentId > 0)
                ? await SubjectTotalsAsync(overview.AssessmentId, classId)
                : new List<SubjectTotalItem>();

            return View(assessments);
        }

        // GET: Assessment/Create
        // GET: Assessment/Create
        public async Task<IActionResult> Create()
        {
            int defaultYearId = await _examService.GetDefaultAcademicYearIdAsync();
            PopulateDropDowns(selectedYear: defaultYearId);
            ViewBag.ActiveSubjects = await _context.Subjects
                .Where(s => s.IsActive)
                .OrderBy(s => s.SubjectName)
                .ToListAsync();
            return View(new Assessment
            {
                AcademicYearId = defaultYearId,
                AssessmentDate = DateTime.UtcNow
            });
        }

        // GET: Assessment/SubjectsForClass?classChoice=ALL (or classChoice=3)
        [HttpGet]
        public async Task<IActionResult> SubjectsForClass(string? classChoice)
        {
            var activeSubjects = await _context.Subjects
                .Where(s => s.IsActive)
                .OrderBy(s => s.SubjectName)
                .ToListAsync();

            if (int.TryParse(classChoice, out int classId))
            {
                var classLinks = await _context.ClassSubjects
                    .Where(cs => cs.ClassId == classId)
                    .ToListAsync();

                if (classLinks.Any())
                {
                    var activeIds = classLinks.Where(cs => cs.IsActive).Select(cs => cs.SubjectId).ToHashSet();
                    activeSubjects = activeSubjects.Where(s => activeIds.Contains(s.SubjectId)).ToList();
                }
            }

            return Json(activeSubjects.Select(s => new
            {
                subjectId = s.SubjectId,
                subjectName = s.SubjectName
            }));
        }

        // POST: Assessment/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            Assessment assessment,
            decimal defaultTotalMarks,
            string? classChoice,
            Dictionary<int, decimal>? subjectTotalMarks)
        {
            bool allClasses = string.Equals(classChoice, "ALL", StringComparison.OrdinalIgnoreCase);

            if (allClasses)
            {
                // NULL ClassId means this single assessment covers ALL classes & all their sections
                assessment.ClassId = null;
                assessment.SectionId = null;
            }
            else if (int.TryParse(classChoice, out var chosenClassId))
            {
                // Specific class ONLY (and all of that class's sections)
                assessment.ClassId = chosenClassId;
                assessment.SectionId = null;
            }

            ModelState.Remove(nameof(Assessment.ClassId));
            ModelState.Remove(nameof(Assessment.AcademicYear));
            ModelState.Remove(nameof(Assessment.Class));
            ModelState.Remove(nameof(Assessment.Section));
            ModelState.Remove(nameof(Assessment.AssessmentSubjects));

            if (!allClasses && !assessment.ClassId.HasValue)
            {
                ModelState.AddModelError(nameof(Assessment.ClassId), "Please select a class, or All Classes.");
            }

            if (ModelState.IsValid)
            {
                assessment.AssessmentDate = DateTime.SpecifyKind(assessment.AssessmentDate, DateTimeKind.Utc);
                assessment.AssessmentType = AssessmentTypeEnum.MONTHLY_TEST;
                var fallbackMarks = defaultTotalMarks > 0 ? defaultTotalMarks : 100m;

                var created = await _examService.CreateAssessmentWithDefaultMarksAsync(
                    assessment,
                    fallbackMarks,
                    1,
                    subjectTotalMarks);

                TempData["SuccessMessage"] = allClasses
                    ? $"'{assessment.AssessmentName}' created for All Classes & Sections."
                    : $"'{assessment.AssessmentName}' created for the selected class.";

                return RedirectToAction(nameof(Index), new { viewAssessmentId = created.AssessmentId });
            }

            PopulateDropDowns(assessment.AcademicYearId, assessment.ClassId);
            ViewBag.ClassChoice = classChoice;
            ViewBag.ActiveSubjects = await _context.Subjects.Where(s => s.IsActive).OrderBy(s => s.SubjectName).ToListAsync();
            return View(assessment);
        }
        // GET: Assessment/Edit/5
        public async Task<IActionResult> Edit(long? id, AssessmentTypeEnum? termType, int? academicYearId, int? classId, int? sectionId)
        {
            ViewBag.SelectedClassId = classId;
            ViewBag.SelectedSectionId = sectionId;

            if (termType.HasValue)
            {
                int targetYearId = await _examService.GetDefaultAcademicYearIdAsync(academicYearId);
                var termSheet = await _examService.GetTermResultsAsync(termType.Value, targetYearId, classId, sectionId);
                if (termSheet.AssessmentId == 0)
                {
                    await _examService.GetOrInitializeTermSheetAsync(termType.Value, targetYearId);
                    termSheet = await _examService.GetTermResultsAsync(termType.Value, targetYearId, classId, sectionId);
                }

                ViewBag.IsTermEdit = true;
                ViewBag.TermSheet = termSheet;
                ViewBag.SubjectTotals = await SubjectTotalsAsync(termSheet.AssessmentId, classId);
                return View(new Assessment { AssessmentType = termType.Value, AcademicYearId = targetYearId });
            }

            if (id == null) return NotFound();

            var assessment = await _examService.GetAssessmentByIdAsync(id.Value);
            if (assessment == null) return NotFound();

            if (assessment.AssessmentType != AssessmentTypeEnum.MONTHLY_TEST)
            {
                var termSheet = await _examService.GetTermResultsAsync(assessment.AssessmentType, assessment.AcademicYearId, classId, sectionId);
                ViewBag.IsTermEdit = true;
                ViewBag.TermSheet = termSheet;
                ViewBag.SubjectTotals = await SubjectTotalsAsync(termSheet.AssessmentId, classId);
                return View(assessment);
            }

            var multiClassSheet = await _examService.GetAssessmentResultsOverviewAsync(id.Value, classId, sectionId);
            ViewBag.IsMultiClassEdit = true;
            ViewBag.MultiClassSheet = multiClassSheet;
            ViewBag.SubjectTotals = await SubjectTotalsAsync(id.Value, classId);

            return View(assessment);
        }

        // POST: Assessment/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(long id, Assessment assessment, int? newSubjectId, decimal? newTotalMarks)
        {
            if (id != assessment.AssessmentId) return NotFound();

            ModelState.Remove(nameof(Assessment.AcademicYear));
            ModelState.Remove(nameof(Assessment.Class));
            ModelState.Remove(nameof(Assessment.Section));
            ModelState.Remove(nameof(Assessment.AssessmentSubjects));

            // assessments.class_id is required by the database
            if (assessment.ClassId == null)
            {
                ModelState.AddModelError(nameof(Assessment.ClassId), "Please select a class.");
            }

            if (ModelState.IsValid)
            {
                assessment.AssessmentDate = DateTime.SpecifyKind(assessment.AssessmentDate, DateTimeKind.Utc);
                _context.Update(assessment);
                await _context.SaveChangesAsync();

                if (newSubjectId.HasValue && newTotalMarks.HasValue && newTotalMarks > 0)
                {
                    bool exists = await _context.AssessmentSubjects
                        .AnyAsync(s => s.AssessmentId == id && s.SubjectId == newSubjectId.Value);

                    if (!exists)
                    {
                        await _examService.AddSubjectToAssessmentAsync(new AssessmentSubject
                        {
                            AssessmentId = id,
                            SubjectId = newSubjectId.Value,
                            TotalMarks = newTotalMarks.Value
                        });
                    }
                    return RedirectToAction(nameof(Edit), new { id });
                }

                return RedirectToAction(nameof(Index), new { viewAssessmentId = id });
            }

            PopulateDropDowns(assessment.AcademicYearId, assessment.ClassId, assessment.SectionId);
            return View(assessment);
        }

        // POST: Assessment/SaveTermGrid
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveTermGrid(
            AssessmentTypeEnum termType,
            int academicYearId,
            int? classId,
            int? sectionId,
            Dictionary<long, Dictionary<string, decimal>> marks)
        {
            int targetYearId = await _examService.GetDefaultAcademicYearIdAsync(academicYearId);

            if (marks != null && marks.Any())
            {
                await _examService.SaveTermGridMarksAsync(termType, targetYearId, classId, marks, 1);
            }

            return RedirectToAction(nameof(Index), new { viewTerm = termType, academicYearId = targetYearId, classId, sectionId });
        }

        // POST: Assessment/SaveMultiClassMarks
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveMultiClassMarks(
            long assessmentId,
            int? classId,
            int? sectionId,
            Dictionary<long, Dictionary<string, decimal>> marks)
        {
            if (assessmentId <= 0) return BadRequest("Invalid Assessment ID.");

            if (marks != null && marks.Any())
            {
                await _examService.SaveAssessmentMarksByIdAsync(assessmentId, classId, marks, 1);
            }

            return RedirectToAction(nameof(Index), new { viewAssessmentId = assessmentId, classId, sectionId });
        }

        // GET: Assessment/Delete/5
        public async Task<IActionResult> Delete(long? id)
        {
            if (id == null) return NotFound();

            var assessment = await _examService.GetAssessmentByIdAsync(id.Value);
            if (assessment == null) return NotFound();

            return View(assessment);
        }

        // POST: Assessment/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(long id)
        {
            var assessment = await _context.Assessments
                .Include(a => a.AssessmentSubjects)
                    .ThenInclude(asub => asub.AssessmentResults)
                .FirstOrDefaultAsync(a => a.AssessmentId == id);

            if (assessment != null)
            {
                foreach (var subject in assessment.AssessmentSubjects)
                {
                    if (subject.AssessmentResults.Any())
                    {
                        _context.AssessmentResults.RemoveRange(subject.AssessmentResults);
                    }
                }

                if (assessment.AssessmentSubjects.Any())
                {
                    _context.AssessmentSubjects.RemoveRange(assessment.AssessmentSubjects);
                }

                _context.Assessments.Remove(assessment);
                await _context.SaveChangesAsync();
            }

            return RedirectToAction(nameof(Index));
        }

        // GET: Assessment/History
        // Every assessment of every academic year with a result summary,
        // and the complete result history of one student when one is chosen.
        public async Task<IActionResult> History(int? academicYearId, int? classId, AssessmentTypeEnum? assessmentType, long? studentId, string? search)
        {
            var vm = new AssessmentHistoryViewModel
            {
                AcademicYearId = academicYearId,
                ClassId = classId,
                AssessmentType = assessmentType,
                StudentId = studentId,
                Search = search,
                Years = new SelectList(await _context.AcademicYears.OrderByDescending(y => y.StartDate).ToListAsync(), "AcademicYearId", "YearName", academicYearId),
                Classes = new SelectList(await _context.Classes.OrderBy(c => c.DisplayOrder).ToListAsync(), "ClassId", "ClassName", classId),
                Students = new SelectList(await _context.Students.OrderBy(s => s.StudentName)
                    .Select(s => new { s.StudentId, Text = s.StudentName + " (" + s.AdmissionNo + ")" }).ToListAsync(), "StudentId", "Text", studentId)
            };

            // Assessment History shows assessments (monthly tests) only - exam results are excluded
            assessmentType = AssessmentTypeEnum.MONTHLY_TEST;
            vm.AssessmentType = assessmentType;
            var query = _context.Assessments
                .Include(a => a.AcademicYear)
                .Include(a => a.Class)
                .Include(a => a.AssessmentSubjects).ThenInclude(s => s.AssessmentResults)
                .Where(a => a.AssessmentType == AssessmentTypeEnum.MONTHLY_TEST)
                .AsQueryable();
            if (academicYearId.HasValue) query = query.Where(a => a.AcademicYearId == academicYearId);
            if (classId.HasValue) query = query.Where(a => a.ClassId == classId);
            if (assessmentType.HasValue) query = query.Where(a => a.AssessmentType == assessmentType);
            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim().ToLower();
                query = query.Where(a => a.AssessmentName.ToLower().Contains(term));
            }

            var assessments = await query.OrderByDescending(a => a.AssessmentDate).ThenByDescending(a => a.AssessmentId).ToListAsync();

            foreach (var a in assessments)
            {
                // per-student totals across all subjects of this assessment
                var perStudent = a.AssessmentSubjects
                    .SelectMany(s => s.AssessmentResults.Select(r => new { r.StudentId, r.ObtainedMarks, s.TotalMarks }))
                    .GroupBy(x => x.StudentId)
                    .Select(g => new { Obtained = g.Sum(x => x.ObtainedMarks), Total = g.Sum(x => x.TotalMarks) })
                    .Where(x => x.Total > 0)
                    .Select(x => x.Obtained * 100m / x.Total)
                    .ToList();

                vm.Assessments.Add(new AssessmentHistoryRow
                {
                    AssessmentId = a.AssessmentId,
                    AssessmentName = a.AssessmentName,
                    AssessmentType = a.AssessmentType,
                    AssessmentDate = a.AssessmentDate,
                    YearName = a.AcademicYear?.YearName ?? "",
                    ClassName = a.Class?.ClassName ?? "All classes",
                    SubjectCount = a.AssessmentSubjects.Count,
                    StudentsMarked = perStudent.Count,
                    AveragePercent = perStudent.Count > 0 ? Math.Round(perStudent.Average(), 1) : null,
                    HighestPercent = perStudent.Count > 0 ? Math.Round(perStudent.Max(), 1) : null,
                    PassedCount = perStudent.Count(p => p >= 40m)   // below 40% is grade F (ExamService)
                });
            }

            if (studentId.HasValue)
            {
                var student = await _context.Students.FindAsync(studentId.Value);
                if (student != null)
                {
                    vm.StudentName = student.StudentName;
                    vm.StudentAdmissionNo = student.AdmissionNo;

                    var results = await _context.AssessmentResults
                        .Include(r => r.AssessmentSubject).ThenInclude(s => s.Subject)
                        .Include(r => r.AssessmentSubject).ThenInclude(s => s.Assessment).ThenInclude(a => a.AcademicYear)
                        .Include(r => r.AssessmentSubject).ThenInclude(s => s.Assessment).ThenInclude(a => a.Class)
                        .Where(r => r.StudentId == studentId.Value
                                    && r.AssessmentSubject.Assessment.AssessmentType == AssessmentTypeEnum.MONTHLY_TEST)
                        .ToListAsync();

                    vm.StudentResults = results
                        .GroupBy(r => r.AssessmentSubject.Assessment)
                        .Select(g =>
                        {
                            var obtained = g.Sum(r => r.ObtainedMarks);
                            var total = g.Sum(r => r.AssessmentSubject.TotalMarks);
                            return new StudentHistoryRow
                            {
                                AssessmentId = g.Key.AssessmentId,
                                AssessmentName = g.Key.AssessmentName,
                                AssessmentType = g.Key.AssessmentType,
                                AssessmentDate = g.Key.AssessmentDate,
                                YearName = g.Key.AcademicYear?.YearName ?? "",
                                ClassName = g.Key.Class?.ClassName ?? "",
                                Obtained = obtained,
                                Total = total,
                                Grade = _examService.CalculateGrade(obtained, total),
                                Position = g.Select(r => r.PositionInClass).FirstOrDefault(p => p.HasValue),
                                Subjects = g.OrderBy(r => r.AssessmentSubject.Subject.SubjectName)
                                    .Select(r => (r.AssessmentSubject.Subject.SubjectName, r.ObtainedMarks, r.AssessmentSubject.TotalMarks, r.Grade))
                                    .ToList()
                            };
                        })
                        .OrderByDescending(r => r.AssessmentDate)
                        .ToList();
                }
            }

            return View(vm);
        }

        // GET: Assessment/Dashboard  (two cards: Exams and Assessments)
        public async Task<IActionResult> Dashboard()
        {
            ViewBag.ExamCount = await _context.Assessments.CountAsync(a => a.AssessmentType != AssessmentTypeEnum.MONTHLY_TEST);
            ViewBag.AssessmentCount = await _context.Assessments.CountAsync(a => a.AssessmentType == AssessmentTypeEnum.MONTHLY_TEST);
            return View();
        }

        // GET: Assessment/Exams?academicYearId=&classId=&sectionId=   (1st / 2nd / 3rd term exams)
        public async Task<IActionResult> Exams(int? academicYearId, int? classId, int? sectionId)
        {
            var vm = await BuildListAsync(true, academicYearId, classId, sectionId, null);
            return View("ExamList", vm);
        }

        // GET: Assessment/Assessments?academicYearId=&month=&classId=&sectionId=   (monthly tests)
        public async Task<IActionResult> Assessments(int? academicYearId, string? month, int? classId, int? sectionId)
        {
            var vm = await BuildListAsync(false, academicYearId, classId, sectionId, month);
            return View("ExamList", vm);
        }

        // GET: Assessment/SectionsForClass?classId=3   (filters: sections of the chosen class)
        [HttpGet]
        public async Task<IActionResult> SectionsForClass(int classId) =>
            Json(await _context.Sections.Where(s => s.ClassId == classId && s.IsActive)
                .OrderBy(s => s.SectionName).Select(s => new { value = s.SectionId, text = s.SectionName }).ToListAsync());

        // POST: Assessment/UpdateTotalMarks
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateTotalMarks(
            long assessmentId,
            int? classId,
            Dictionary<long, decimal> totalMarks,
            string? returnUrl)
        {
            var assessment = await _context.Assessments
                .Include(a => a.AssessmentSubjects)
                    .ThenInclude(s => s.Subject)
                .Include(a => a.AssessmentSubjects)
                    .ThenInclude(s => s.AssessmentResults)
                .FirstOrDefaultAsync(a => a.AssessmentId == assessmentId);

            if (assessment == null) return NotFound();

            // 1. Validate submitted total marks against highest obtained marks in the active sheet
            foreach (var kv in totalMarks)
            {
                var asub = assessment.AssessmentSubjects.FirstOrDefault(x => x.AssessmentSubjectId == kv.Key);
                if (asub == null) continue;

                if (kv.Value <= 0)
                {
                    TempData["ErrorMessage"] = $"Total marks for {asub.Subject?.SubjectName} must be greater than 0.";
                    return RedirectToSafeUrl(returnUrl, assessmentId, classId);
                }

                var maxObtained = asub.AssessmentResults.Any()
                    ? asub.AssessmentResults.Max(r => r.ObtainedMarks)
                    : 0m;

                if (kv.Value < maxObtained)
                {
                    TempData["ErrorMessage"] = $"{asub.Subject?.SubjectName}: total marks ({kv.Value:0.##}) cannot be less than the highest obtained mark ({maxObtained:0.##}).";
                    return RedirectToSafeUrl(returnUrl, assessmentId, classId);
                }
            }

            // 2. Determine target assessments:
            //    - If Term Exam + specific ClassId -> sync across 1st, 2nd, and 3rd Term for THAT class & academic year
            //    - Otherwise (Monthly Test) -> update only this assessment
            var targetAssessments = new List<Assessment> { assessment };
            bool isTermExamWithClass = assessment.AssessmentType != AssessmentTypeEnum.MONTHLY_TEST && classId.HasValue;

            if (isTermExamWithClass)
            {
                var termTypes = new[]
                {
            AssessmentTypeEnum.FIRST_TERM,
            AssessmentTypeEnum.SECOND_TERM,
            AssessmentTypeEnum.THIRD_TERM
        };

                foreach (var t in termTypes)
                {
                    if (t == assessment.AssessmentType) continue;
                    await _examService.GetOrInitializeTermSheetAsync(t, assessment.AcademicYearId);
                }

                targetAssessments = await _context.Assessments
                    .Include(a => a.AssessmentSubjects)
                        .ThenInclude(s => s.Subject)
                    .Include(a => a.AssessmentSubjects)
                        .ThenInclude(s => s.AssessmentResults)
                    .Where(a => a.AcademicYearId == assessment.AcademicYearId
                             && termTypes.Contains(a.AssessmentType))
                    .ToListAsync();
            }

            // 3. Apply updated TotalMarks to each matching (ClassId, SubjectId) across target assessments
            foreach (var kv in totalMarks)
            {
                var sourceAsub = assessment.AssessmentSubjects.FirstOrDefault(x => x.AssessmentSubjectId == kv.Key);
                if (sourceAsub == null) continue;

                int? effectiveClassId = classId ?? sourceAsub.ClassId;

                foreach (var targetAssessment in targetAssessments)
                {
                    var matchingAsubs = targetAssessment.AssessmentSubjects
                        .Where(x => x.SubjectId == sourceAsub.SubjectId
                                 && (!effectiveClassId.HasValue || x.ClassId == effectiveClassId))
                        .ToList();

                    foreach (var targetAsub in matchingAsubs)
                    {
                        // Skip if another term already has a student score higher than the new total
                        var targetMaxObtained = targetAsub.AssessmentResults.Any()
                            ? targetAsub.AssessmentResults.Max(r => r.ObtainedMarks)
                            : 0m;

                        if (kv.Value < targetMaxObtained)
                        {
                            TempData["ErrorMessage"] = $"{sourceAsub.Subject?.SubjectName}: cannot set total marks to {kv.Value:0.##} because {targetAssessment.AssessmentName} already has a mark of {targetMaxObtained:0.##}.";
                            return RedirectToSafeUrl(returnUrl, assessmentId, classId);
                        }

                        targetAsub.TotalMarks = kv.Value;
                        foreach (var r in targetAsub.AssessmentResults)
                        {
                            r.Grade = _examService.CalculateGrade(r.ObtainedMarks, kv.Value);
                        }
                    }
                }
            }

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = isTermExamWithClass
                ? "Subject total marks updated for 1st, 2nd, and 3rd Term exams for this class."
                : "Subject total marks updated and grades recalculated.";

            return RedirectToSafeUrl(returnUrl, assessmentId, classId);
        }

        private IActionResult RedirectToSafeUrl(string? returnUrl, long assessmentId, int? classId)
        {
            if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return Redirect(returnUrl);
            }
            return RedirectToAction(nameof(Edit), new { id = assessmentId, classId });
        }

        private async Task<List<SubjectTotalItem>> SubjectTotalsAsync(long assessmentId, int? classId = null)
        {
            var query = _context.AssessmentSubjects
                .Where(s => s.AssessmentId == assessmentId);

            if (classId.HasValue)
            {
                bool hasClassSpecific = await query.AnyAsync(s => s.ClassId == classId.Value);
                query = hasClassSpecific
                    ? query.Where(s => s.ClassId == classId.Value)
                    : query.Where(s => s.ClassId == null);
            }

            return await query
                .OrderBy(s => s.Subject.SubjectName)
                .Select(s => new SubjectTotalItem
                {
                    AssessmentSubjectId = s.AssessmentSubjectId,
                    ClassId = s.ClassId,
                    SubjectName = s.Subject.SubjectName,
                    TotalMarks = s.TotalMarks,
                    HighestObtained = s.AssessmentResults.Max(r => (decimal?)r.ObtainedMarks) ?? 0m
                })
                .ToListAsync();
        }


        private async Task<ExamListViewModel> BuildListAsync(bool exams, int? academicYearId, int? classId, int? sectionId, string? month)
        {
            var currentYear = await _context.AcademicYears
                .OrderByDescending(y => y.IsCurrent)
                .ThenByDescending(y => y.StartDate)
                .FirstOrDefaultAsync();

            academicYearId ??= currentYear?.AcademicYearId;

            if (sectionId.HasValue && classId.HasValue && !await _context.Sections.AnyAsync(s => s.SectionId == sectionId && s.ClassId == classId))
            {
                sectionId = null;
            }

            var vm = new ExamListViewModel
            {
                IsExams = exams,
                AcademicYearId = academicYearId,
                ClassId = classId,
                SectionId = sectionId,
                Month = month,
                Years = new SelectList(await _context.AcademicYears.OrderByDescending(y => y.StartDate).ToListAsync(), "AcademicYearId", "YearName", academicYearId),
                Classes = new SelectList(await _context.Classes.OrderBy(c => c.DisplayOrder).ToListAsync(), "ClassId", "ClassName", classId),
                Sections = new SelectList(classId.HasValue
                    ? await _context.Sections.Where(s => s.ClassId == classId && s.IsActive).OrderBy(s => s.SectionName).ToListAsync()
                    : new List<Section>(), "SectionId", "SectionName", sectionId)
            };

            var query = _context.Assessments
                .Include(a => a.AcademicYear)
                .Include(a => a.Class)
                .Include(a => a.Section)
                .Include(a => a.AssessmentSubjects).ThenInclude(s => s.AssessmentResults)
                .Where(a => exams ? a.AssessmentType != AssessmentTypeEnum.MONTHLY_TEST : a.AssessmentType == AssessmentTypeEnum.MONTHLY_TEST);

            if (academicYearId.HasValue) query = query.Where(a => a.AcademicYearId == academicYearId);

            if (!exams)
            {
                if (classId.HasValue) query = query.Where(a => a.ClassId == null || a.ClassId == classId);
                if (sectionId.HasValue) query = query.Where(a => a.SectionId == null || a.SectionId == sectionId);
                if (!string.IsNullOrWhiteSpace(month) && DateTime.TryParseExact(month + "-01", "yyyy-MM-dd",
                        System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var m))
                {
                    var next = m.AddMonths(1);
                    query = query.Where(a => a.AssessmentDate >= m && a.AssessmentDate < next);
                }
            }

            var list = await query.OrderByDescending(a => a.AssessmentDate).ThenByDescending(a => a.AssessmentId).ToListAsync();

            HashSet<long>? scope = null;
            if (classId.HasValue || sectionId.HasValue)
            {
                var enr = _context.StudentEnrollments.AsQueryable();
                if (academicYearId.HasValue) enr = enr.Where(e => e.AcademicYearId == academicYearId);
                if (classId.HasValue) enr = enr.Where(e => e.ClassId == classId);
                if (sectionId.HasValue) enr = enr.Where(e => e.SectionId == sectionId);
                scope = (await enr.Select(e => e.StudentId).ToListAsync()).ToHashSet();
            }

            foreach (var a in list)
            {
                // Filter AssessmentSubjects to the selected class when calculating summary stats
                var relevantSubjects = classId.HasValue
                    ? a.AssessmentSubjects.Where(s => s.ClassId == classId.Value || s.ClassId == null)
                    : a.AssessmentSubjects;

                var perStudent = relevantSubjects
                    .SelectMany(s => s.AssessmentResults.Select(r => new { r.StudentId, r.ObtainedMarks, s.TotalMarks }))
                    .Where(x => scope == null || scope.Contains(x.StudentId))
                    .GroupBy(x => x.StudentId)
                    .Select(g => new { Obtained = g.Sum(x => x.ObtainedMarks), Total = g.Sum(x => x.TotalMarks) })
                    .Where(x => x.Total > 0)
                    .Select(x => x.Obtained * 100m / x.Total)
                    .ToList();

                vm.Rows.Add(new AssessmentHistoryRow
                {
                    AssessmentId = a.AssessmentId,
                    AssessmentName = a.AssessmentName,
                    AssessmentType = a.AssessmentType,
                    AssessmentDate = a.AssessmentDate,
                    YearName = a.AcademicYear?.YearName ?? "",
                    ClassName = a.Class?.ClassName ?? "All classes",
                    SectionName = a.Section?.SectionName ?? "All sections",
                    SubjectCount = relevantSubjects.Select(s => s.SubjectId).Distinct().Count(),
                    SubjectTotalMarks = relevantSubjects.Sum(s => s.TotalMarks),
                    StudentsMarked = perStudent.Count,
                    AveragePercent = perStudent.Count > 0 ? Math.Round(perStudent.Average(), 1) : null,
                    HighestPercent = perStudent.Count > 0 ? Math.Round(perStudent.Max(), 1) : null,
                    PassedCount = perStudent.Count(p => p >= 40m)
                });
            }

            if (exams)
            {
                foreach (var t in new[] { AssessmentTypeEnum.FIRST_TERM, AssessmentTypeEnum.SECOND_TERM, AssessmentTypeEnum.THIRD_TERM })
                {
                    if (vm.Rows.Any(r => r.AssessmentType == t)) continue;
                    vm.Rows.Add(new AssessmentHistoryRow
                    {
                        Exists = false,
                        AssessmentType = t,
                        AssessmentName = t switch
                        {
                            AssessmentTypeEnum.FIRST_TERM => "1st Term Exam",
                            AssessmentTypeEnum.SECOND_TERM => "2nd Term Exam",
                            _ => "3rd Term (Finals)"
                        },
                        ClassName = "All classes",
                        SectionName = "All sections"
                    });
                }
                vm.Rows = vm.Rows.OrderBy(r => r.AssessmentType).ToList();
            }

            return vm;
        }
        private void PopulateDropDowns(int? selectedYear = null, int? selectedClass = null, int? selectedSection = null)
        {
            var years = _context.AcademicYears
                .OrderByDescending(y => y.IsCurrent)
                .ThenByDescending(y => y.StartDate)
                .ToList();

            selectedYear ??= years.FirstOrDefault(y => y.IsCurrent)?.AcademicYearId
                             ?? years.FirstOrDefault(y => y.YearName.Contains(DateTime.UtcNow.Year.ToString()))?.AcademicYearId
                             ?? years.FirstOrDefault()?.AcademicYearId;

            ViewBag.AcademicYearId = new SelectList(years, "AcademicYearId", "YearName", selectedYear);
            ViewBag.ClassId = new SelectList(_context.Classes.OrderBy(c => c.DisplayOrder), "ClassId", "ClassName", selectedClass);
            ViewBag.SectionId = new SelectList(_context.Sections.Where(s => s.IsActive), "SectionId", "SectionName", selectedSection);
            ViewBag.SubjectId = new SelectList(_context.Subjects.Where(s => s.IsActive), "SubjectId", "SubjectName");
        }
        // GET: Examination/Assessment/Evaluation
        public async Task<IActionResult> Evaluation(int? academicYearId, string scope = "ALL")
        {
            var model = await _evaluationService.EvaluateAllClassesAsync(academicYearId, scope);
            return View(model);
        }
    }
}