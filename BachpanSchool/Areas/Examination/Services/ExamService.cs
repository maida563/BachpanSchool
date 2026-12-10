using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using BachpanSchool.Areas.Examination.Data;
using BachpanSchool.Areas.Examination.Models;
using BachpanSchool.Areas.Examination.ViewModels;

namespace BachpanSchool.Areas.Examination.Services
{
    public interface IExamService
    {
        Task<int> GetDefaultAcademicYearIdAsync(int? requestedYearId = null);
        Task<List<Assessment>> GetAssessmentsAsync(int? academicYearId = null, int? classId = null);
        Task<Assessment?> GetAssessmentByIdAsync(long assessmentId);
        Task<Assessment> CreateAssessmentWithDefaultMarksAsync(Assessment assessment, decimal defaultTotalMarks, int userId, Dictionary<int, decimal>? customSubjectMarks = null);
        Task<AssessmentSubject> AddSubjectToAssessmentAsync(AssessmentSubject assessmentSubject);
        Task<MarkEntryBatchViewModel?> GetBatchMarksEntryModelAsync(long assessmentSubjectId);
        Task<MarkEntryBatchViewModel?> GetMarkEntrySheetAsync(long assessmentSubjectId);
        Task<bool> SaveBatchMarksAsync(MarkEntryBatchViewModel model, int enteredByUserId);
        Task<bool> SaveMarksBatchAsync(MarkEntryBatchViewModel model, int enteredByUserId);
        Task<TermResultOverviewViewModel?> GetAssessmentResultsOverviewAsync(long assessmentId, int? classId = null, int? sectionId = null);
        Task<TermResultOverviewViewModel> GetTermResultsAsync(AssessmentTypeEnum assessmentType, int? academicYearId = null, int? classId = null, int? sectionId = null);
        Task<TermResultOverviewViewModel> GetOrInitializeTermSheetAsync(AssessmentTypeEnum assessmentType, int? academicYearId = null);
        Task<bool> SaveTermGridMarksAsync(AssessmentTypeEnum assessmentType, int academicYearId, int? classId, Dictionary<long, Dictionary<string, decimal>> studentSubjectMarks, int userId);
        Task<bool> SaveAssessmentMarksByIdAsync(long assessmentId, int? classId, Dictionary<long, Dictionary<string, decimal>> studentSubjectMarks, int userId);
        string CalculateGrade(decimal obtained, decimal total);
    }

    public class ExamService : IExamService
    {
        private readonly ExamDbContext _context;

        public ExamService(ExamDbContext context)
        {
            _context = context;
        }

        public async Task<int> GetDefaultAcademicYearIdAsync(int? requestedYearId = null)
        {
            if (requestedYearId.HasValue && await _context.AcademicYears.AnyAsync(y => y.AcademicYearId == requestedYearId.Value))
            {
                return requestedYearId.Value;
            }

            var currentYear = await _context.AcademicYears
                .OrderByDescending(y => y.IsCurrent)
                .ThenByDescending(y => y.StartDate)
                .FirstOrDefaultAsync();

            return currentYear?.AcademicYearId ?? 1;
        }

        private async Task<List<SelectListItem>> GetYearSelectItemsAsync(int selectedYearId)
        {
            return await _context.AcademicYears
                .OrderByDescending(y => y.StartDate)
                .Select(y => new SelectListItem
                {
                    Value = y.AcademicYearId.ToString(),
                    Text = y.YearName + (y.IsCurrent ? " (Current)" : ""),
                    Selected = y.AcademicYearId == selectedYearId
                })
                .ToListAsync();
        }

        public async Task<List<Assessment>> GetAssessmentsAsync(int? academicYearId = null, int? classId = null)
        {
            var query = _context.Assessments
                .Include(a => a.AcademicYear)
                .Include(a => a.Class)
                .Include(a => a.Section)
                .Include(a => a.AssessmentSubjects)
                    .ThenInclude(asub => asub.Subject)
                .Where(a => a.AssessmentType == AssessmentTypeEnum.MONTHLY_TEST)
                .AsNoTracking();

            if (academicYearId.HasValue)
            {
                query = query.Where(a => a.AcademicYearId == academicYearId.Value);
            }

            if (classId.HasValue)
            {
                query = query.Where(a => a.ClassId == null || a.ClassId == classId.Value);
            }

            return await query.OrderByDescending(a => a.AssessmentDate).ToListAsync();
        }

        public async Task<Assessment?> GetAssessmentByIdAsync(long assessmentId)
        {
            return await _context.Assessments
                .Include(a => a.AcademicYear)
                .Include(a => a.Class)
                .Include(a => a.Section)
                .Include(a => a.AssessmentSubjects)
                    .ThenInclude(asub => asub.Subject)
                .FirstOrDefaultAsync(a => a.AssessmentId == assessmentId);
        }

        public async Task<Assessment> CreateAssessmentWithDefaultMarksAsync(
            Assessment assessment,
            decimal defaultTotalMarks,
            int userId,
            Dictionary<int, decimal>? customSubjectMarks = null)
        {
            _context.Assessments.Add(assessment);
            await _context.SaveChangesAsync();

            var classSubjects = await _context.ClassSubjects.ToListAsync();
            var activeSubjects = await _context.Subjects.Where(s => s.IsActive).ToListAsync();

            var classes = await _context.Classes
                .Where(c => !assessment.ClassId.HasValue || c.ClassId == assessment.ClassId.Value)
                .ToListAsync();

            decimal fallbackMarks = defaultTotalMarks > 0 ? defaultTotalMarks : 100m;

            foreach (var cls in classes)
            {
                var classLinks = classSubjects.Where(cs => cs.ClassId == cls.ClassId).ToList();
                var assignedSubjects = classLinks
                    .Where(cs => cs.IsActive)
                    .Select(cs => cs.SubjectId)
                    .ToList();

                if (!classLinks.Any())
                {
                    assignedSubjects = activeSubjects.Select(s => s.SubjectId).ToList();
                }

                foreach (var subId in assignedSubjects.Distinct())
                {
                    bool alreadyExists = await _context.AssessmentSubjects
                        .AnyAsync(asub => asub.AssessmentId == assessment.AssessmentId
                                       && asub.ClassId == cls.ClassId
                                       && asub.SubjectId == subId);

                    if (!alreadyExists)
                    {
                        decimal totalMarks = (customSubjectMarks != null
                                              && customSubjectMarks.TryGetValue(subId, out var customVal)
                                              && customVal > 0)
                            ? customVal
                            : fallbackMarks;

                        _context.AssessmentSubjects.Add(new AssessmentSubject
                        {
                            AssessmentId = assessment.AssessmentId,
                            ClassId = cls.ClassId,
                            SubjectId = subId,
                            TotalMarks = totalMarks
                        });
                    }
                }
            }

            await _context.SaveChangesAsync();
            return assessment;
        }

        public async Task<AssessmentSubject> AddSubjectToAssessmentAsync(AssessmentSubject assessmentSubject)
        {
            _context.AssessmentSubjects.Add(assessmentSubject);
            await _context.SaveChangesAsync();
            return assessmentSubject;
        }

        public async Task<MarkEntryBatchViewModel?> GetBatchMarksEntryModelAsync(long assessmentSubjectId)
        {
            var assessmentSubject = await _context.AssessmentSubjects
                .Include(asub => asub.Assessment)
                    .ThenInclude(a => a!.Class)
                .Include(asub => asub.Class)
                .Include(asub => asub.Subject)
                .FirstOrDefaultAsync(asub => asub.AssessmentSubjectId == assessmentSubjectId);

            if (assessmentSubject == null || assessmentSubject.Assessment == null) return null;

            var assessment = assessmentSubject.Assessment;
            int? targetClassId = assessmentSubject.ClassId ?? assessment.ClassId;

            var enrollmentsQuery = _context.StudentEnrollments
                .Where(e => e.AcademicYearId == assessment.AcademicYearId);

            if (targetClassId.HasValue)
            {
                enrollmentsQuery = enrollmentsQuery.Where(e => e.ClassId == targetClassId.Value);
            }

            var studentIds = await enrollmentsQuery
                .Select(e => e.StudentId)
                .Distinct()
                .ToListAsync();

            var enrolledStudents = await _context.Students
                .Where(s => studentIds.Contains(s.StudentId))
                .ToListAsync();

            var existingResults = await _context.AssessmentResults
                .Where(r => r.AssessmentSubjectId == assessmentSubjectId)
                .ToDictionaryAsync(r => r.StudentId);

            return new MarkEntryBatchViewModel
            {
                AssessmentSubjectId = assessmentSubject.AssessmentSubjectId,
                AssessmentName = assessment.AssessmentName,
                ClassName = assessmentSubject.Class?.ClassName ?? assessment.Class?.ClassName ?? "All Classes",
                SubjectName = assessmentSubject.Subject?.SubjectName ?? string.Empty,
                TotalMarks = assessmentSubject.TotalMarks,
                Students = enrolledStudents
                    .Select(s => new StudentMarkItem
                    {
                        StudentId = s.StudentId,
                        AdmissionNo = s.AdmissionNo,
                        StudentName = s.StudentName,
                        ObtainedMarks = existingResults.TryGetValue(s.StudentId, out var res) ? res.ObtainedMarks : 0,
                        Grade = existingResults.TryGetValue(s.StudentId, out var gRes) ? gRes.Grade : CalculateGrade(0, assessmentSubject.TotalMarks)
                    }).OrderBy(s => s.AdmissionNo).ToList()
            };
        }

        public async Task<MarkEntryBatchViewModel?> GetMarkEntrySheetAsync(long assessmentSubjectId)
        {
            return await GetBatchMarksEntryModelAsync(assessmentSubjectId);
        }

        public async Task<bool> SaveBatchMarksAsync(MarkEntryBatchViewModel model, int enteredByUserId)
        {
            var existingResults = await _context.AssessmentResults
                .Where(r => r.AssessmentSubjectId == model.AssessmentSubjectId)
                .ToListAsync();

            bool userExists = await _context.Users.AnyAsync(u => u.UserId == enteredByUserId);
            int? validUserId = userExists ? enteredByUserId : null;

            foreach (var studentMark in model.Students)
            {
                var result = existingResults.FirstOrDefault(r => r.StudentId == studentMark.StudentId);

                if (result == null)
                {
                    _context.AssessmentResults.Add(new AssessmentResult
                    {
                        AssessmentSubjectId = model.AssessmentSubjectId,
                        StudentId = studentMark.StudentId,
                        ObtainedMarks = studentMark.ObtainedMarks,
                        Grade = CalculateGrade(studentMark.ObtainedMarks, model.TotalMarks),
                        EnteredBy = validUserId,
                        EnteredAt = DateTime.UtcNow
                    });
                }
                else
                {
                    result.ObtainedMarks = studentMark.ObtainedMarks;
                    result.Grade = CalculateGrade(studentMark.ObtainedMarks, model.TotalMarks);
                    result.EnteredBy = validUserId;
                    result.UpdatedAt = DateTime.UtcNow;
                    _context.AssessmentResults.Update(result);
                }
            }

            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> SaveMarksBatchAsync(MarkEntryBatchViewModel model, int enteredByUserId)
        {
            return await SaveBatchMarksAsync(model, enteredByUserId);
        }

        public async Task<TermResultOverviewViewModel?> GetAssessmentResultsOverviewAsync(long assessmentId, int? classId = null, int? sectionId = null)
        {
            var assessment = await _context.Assessments
                .Include(a => a.AssessmentSubjects)
                    .ThenInclude(asub => asub.Subject)
                .Include(a => a.AssessmentSubjects)
                    .ThenInclude(asub => asub.AssessmentResults)
                .FirstOrDefaultAsync(a => a.AssessmentId == assessmentId);

            if (assessment == null) return null;

            var overview = new TermResultOverviewViewModel
            {
                AssessmentId = assessment.AssessmentId,
                AcademicYearId = assessment.AcademicYearId,
                AvailableYears = await GetYearSelectItemsAsync(assessment.AcademicYearId),
                SelectedClassId = classId,
                SelectedSectionId = sectionId,
                TermName = assessment.AssessmentName,
                AssessmentType = assessment.AssessmentType
            };

            var classesQuery = _context.Classes.AsQueryable();
            if (assessment.ClassId.HasValue)
            {
                classesQuery = classesQuery.Where(c => c.ClassId == assessment.ClassId.Value);
                overview.SelectedClassId = assessment.ClassId.Value;
            }
            else if (classId.HasValue)
            {
                classesQuery = classesQuery.Where(c => c.ClassId == classId.Value);
            }

            var classes = await classesQuery.OrderBy(c => c.DisplayOrder).ToListAsync();

            var classSubjectsMap = await _context.ClassSubjects
                .Include(cs => cs.Subject)
                .Where(cs => cs.IsActive && cs.Subject != null && cs.Subject.IsActive)
                .ToListAsync();

            var allActiveSubjects = await _context.Subjects.Where(s => s.IsActive).ToListAsync();
            var allStudentsMap = await _context.Students.ToDictionaryAsync(s => s.StudentId);
            var allSections = await _context.Sections.Where(sec => sec.IsActive).ToListAsync();
            var allSectionsMap = allSections.ToDictionary(sec => sec.SectionId);

            foreach (var cls in classes)
            {
                var rawEnrollments = await _context.StudentEnrollments
                    .Where(e => e.ClassId == cls.ClassId
                             && e.AcademicYearId == assessment.AcademicYearId)
                    .ToListAsync();

                var allClassEnrollments = rawEnrollments
                    .Where(e => allStudentsMap.ContainsKey(e.StudentId))
                    .Select(e =>
                    {
                        e.Student = allStudentsMap[e.StudentId];
                        if (e.SectionId.HasValue && allSectionsMap.TryGetValue(e.SectionId.Value, out var sec))
                        {
                            e.Section = sec;
                        }
                        return e;
                    })
                    .ToList();

                var availableSections = allSections
                    .Where(sec => sec.ClassId == cls.ClassId)
                    .OrderBy(sec => sec.SectionName)
                    .Select(sec => new SectionOptionItem
                    {
                        SectionId = sec.SectionId,
                        SectionName = sec.SectionName,
                        StudentCount = allClassEnrollments
                            .Where(e => e.SectionId == sec.SectionId)
                            .Select(e => e.StudentId)
                            .Distinct()
                            .Count()
                    })
                    .ToList();

                int? effectiveSectionId = sectionId;
                if (overview.SelectedClassId.HasValue && cls.ClassId == overview.SelectedClassId.Value && availableSections.Any())
                {
                    if (!effectiveSectionId.HasValue || !availableSections.Any(s => s.SectionId == effectiveSectionId.Value))
                    {
                        effectiveSectionId = availableSections.First().SectionId;
                    }
                    overview.SelectedSectionId = effectiveSectionId;
                }

                var filteredEnrollments = allClassEnrollments;
                if (effectiveSectionId.HasValue && availableSections.Any(s => s.SectionId == effectiveSectionId.Value))
                {
                    filteredEnrollments = allClassEnrollments
                        .Where(e => e.SectionId == effectiveSectionId.Value)
                        .ToList();
                }

                var orderedEnrollments = filteredEnrollments
                    .DistinctBy(e => e.StudentId)
                    .OrderBy(e => e.Student!.AdmissionNo)
                    .ToList();

                var classSubjectIds = classSubjectsMap
                    .Where(cs => cs.ClassId == cls.ClassId)
                    .Select(cs => cs.SubjectId)
                    .ToHashSet();

                var subjectsForClass = allActiveSubjects
                    .Where(s => classSubjectIds.Contains(s.SubjectId))
                    .OrderBy(s => s.SubjectName)
                    .ToList();

                if (!subjectsForClass.Any())
                {
                    subjectsForClass = allActiveSubjects.OrderBy(s => s.SubjectName).ToList();
                }

                var subjectNames = subjectsForClass.Select(s => s.SubjectName).ToList();
                var studentItems = new List<StudentTermResultItem>();

                // Load 1st and 2nd Term percentages ONLY when viewing 3rd Term (Finals)
                var priorTermPctMap = assessment.AssessmentType == AssessmentTypeEnum.THIRD_TERM
                    ? await GetFirstAndSecondTermPercentagesAsync(assessment.AcademicYearId, cls.ClassId, subjectsForClass)
                    : new Dictionary<long, (decimal FirstPct, decimal SecondPct)>();

                foreach (var enr in orderedEnrollments)
                {
                    var student = enr.Student!;
                    var markDict = new Dictionary<string, (decimal Obtained, decimal Total)>();

                    foreach (var sub in subjectsForClass)
                    {
                        var asub = assessment.AssessmentSubjects.FirstOrDefault(x => x.SubjectId == sub.SubjectId && x.ClassId == cls.ClassId)
                                   ?? assessment.AssessmentSubjects.FirstOrDefault(x => x.SubjectId == sub.SubjectId && x.ClassId == null);

                        decimal totalMarks = asub?.TotalMarks ?? 100m;
                        decimal obtained = 0m;

                        if (asub != null)
                        {
                            var res = asub.AssessmentResults.FirstOrDefault(r => r.StudentId == student.StudentId);
                            if (res != null)
                            {
                                obtained = res.ObtainedMarks;
                            }
                        }

                        markDict[sub.SubjectName] = (obtained, totalMarks);
                    }

                    decimal totalObtained = markDict.Values.Sum(v => v.Obtained);
                    decimal totalMax = markDict.Values.Sum(v => v.Total);
                    decimal pct = totalMax > 0 ? Math.Round((totalObtained / totalMax) * 100, 2) : 0;

                    decimal firstPct = 0m;
                    decimal secondPct = 0m;
                    decimal thirdPct = pct;
                    decimal overallThreeTermPct = pct;
                    string resultStatus = pct >= 40m ? "Pass" : "Fail";

                    if (assessment.AssessmentType == AssessmentTypeEnum.THIRD_TERM)
                    {
                        if (priorTermPctMap.TryGetValue(student.StudentId, out var prior))
                        {
                            firstPct = prior.FirstPct;
                            secondPct = prior.SecondPct;
                        }
                        overallThreeTermPct = Math.Round((firstPct + secondPct + thirdPct) / 3m, 2);
                        resultStatus = overallThreeTermPct >= 40m ? "Pass" : "Fail";
                    }

                    studentItems.Add(new StudentTermResultItem
                    {
                        StudentId = student.StudentId,
                        AdmissionNo = student.AdmissionNo,
                        StudentName = student.StudentName,
                        SectionName = enr.Section?.SectionName,
                        SubjectMarks = markDict,
                        TotalObtainedMarks = totalObtained,
                        TotalMaxMarks = totalMax,
                        Percentage = pct,
                        FirstTermPercentage = firstPct,
                        SecondTermPercentage = secondPct,
                        ThirdTermPercentage = thirdPct,
                        OverallThreeTermPercentage = overallThreeTermPct,
                        ResultStatus = resultStatus,
                        Grade = assessment.AssessmentType == AssessmentTypeEnum.THIRD_TERM
                            ? CalculateOverallGrade(overallThreeTermPct)
                            : CalculateOverallGrade(pct)
                    });
                }

                // Compute 1st, 2nd, 3rd positions ONLY for 3rd Term (Finals)
                var topPositions = assessment.AssessmentType == AssessmentTypeEnum.THIRD_TERM
                    ? ComputeTopPositions(studentItems)
                    : new List<StudentPositionItem>();

                overview.ClassGroups.Add(new ClassTermResultGroup
                {
                    ClassId = cls.ClassId,
                    ClassName = cls.ClassName,
                    AvailableSections = availableSections,
                    Subjects = subjectNames,
                    Students = studentItems,
                    TopPositions = topPositions
                });
            }

            return overview;
        }

        private async Task<Dictionary<long, (decimal FirstPct, decimal SecondPct)>> GetFirstAndSecondTermPercentagesAsync(
            int academicYearId,
            int classId,
            List<Subject> subjectsForClass)
        {
            var termAssessments = await _context.Assessments
                .Include(a => a.AssessmentSubjects)
                    .ThenInclude(asub => asub.AssessmentResults)
                .Where(a => a.AcademicYearId == academicYearId
                         && (a.AssessmentType == AssessmentTypeEnum.FIRST_TERM
                             || a.AssessmentType == AssessmentTypeEnum.SECOND_TERM))
                .OrderByDescending(a => a.AssessmentId)
                .ToListAsync();

            var firstTerm = termAssessments.FirstOrDefault(a => a.AssessmentType == AssessmentTypeEnum.FIRST_TERM);
            var secondTerm = termAssessments.FirstOrDefault(a => a.AssessmentType == AssessmentTypeEnum.SECOND_TERM);

            decimal ComputeStudentPct(Assessment? termAssessment, long studentId)
            {
                if (termAssessment == null) return 0m;

                decimal obtainedSum = 0m;
                decimal maxSum = 0m;

                foreach (var sub in subjectsForClass)
                {
                    var asub = termAssessment.AssessmentSubjects.FirstOrDefault(x => x.SubjectId == sub.SubjectId && x.ClassId == classId)
                               ?? termAssessment.AssessmentSubjects.FirstOrDefault(x => x.SubjectId == sub.SubjectId && x.ClassId == null);

                    decimal subMax = asub?.TotalMarks ?? 100m;
                    decimal subObt = 0m;

                    if (asub != null)
                    {
                        var res = asub.AssessmentResults.FirstOrDefault(r => r.StudentId == studentId);
                        if (res != null) subObt = res.ObtainedMarks;
                    }

                    obtainedSum += subObt;
                    maxSum += subMax;
                }

                return maxSum > 0 ? Math.Round((obtainedSum / maxSum) * 100m, 2) : 0m;
            }

            var map = new Dictionary<long, (decimal FirstPct, decimal SecondPct)>();
            var studentIds = termAssessments
                .SelectMany(a => a.AssessmentSubjects)
                .SelectMany(asub => asub.AssessmentResults)
                .Select(r => r.StudentId)
                .Distinct();

            foreach (var sid in studentIds)
            {
                map[sid] = (ComputeStudentPct(firstTerm, sid), ComputeStudentPct(secondTerm, sid));
            }

            return map;
        }

        public async Task<TermResultOverviewViewModel> GetTermResultsAsync(
            AssessmentTypeEnum assessmentType,
            int? academicYearId = null,
            int? classId = null,
            int? sectionId = null)
        {
            int targetYearId = await GetDefaultAcademicYearIdAsync(academicYearId);

            var termName = assessmentType switch
            {
                AssessmentTypeEnum.FIRST_TERM => "1st Term Exam",
                AssessmentTypeEnum.SECOND_TERM => "2nd Term Exam",
                AssessmentTypeEnum.THIRD_TERM => "3rd Term (Finals)",
                _ => "Term Exam"
            };

            var assessment = await _context.Assessments
                .Include(a => a.AssessmentSubjects)
                    .ThenInclude(asub => asub.Subject)
                .Include(a => a.AssessmentSubjects)
                    .ThenInclude(asub => asub.AssessmentResults)
                .Where(a => a.AssessmentType == assessmentType && a.AcademicYearId == targetYearId)
                .OrderByDescending(a => a.AssessmentId)
                .FirstOrDefaultAsync();

            if (assessment != null)
            {
                var overview = await GetAssessmentResultsOverviewAsync(assessment.AssessmentId, classId, sectionId);
                if (overview != null)
                {
                    overview.TermName = termName;
                    overview.AssessmentType = assessmentType;
                    overview.AcademicYearId = targetYearId;
                    overview.SelectedClassId = classId;
                    return overview;
                }
            }

            var emptyOverview = new TermResultOverviewViewModel
            {
                TermName = termName,
                AssessmentType = assessmentType,
                AcademicYearId = targetYearId,
                AvailableYears = await GetYearSelectItemsAsync(targetYearId),
                SelectedClassId = classId,
                SelectedSectionId = sectionId
            };

            var classes = await _context.Classes.OrderBy(c => c.DisplayOrder).ToListAsync();
            var allActiveSubjects = await _context.Subjects.Where(s => s.IsActive).OrderBy(s => s.SubjectName).ToListAsync();
            var classSubjectsMap = await _context.ClassSubjects
                .Include(cs => cs.Subject)
                .Where(cs => cs.IsActive && cs.Subject != null && cs.Subject.IsActive)
                .ToListAsync();
            var allStudentsMap = await _context.Students.ToDictionaryAsync(s => s.StudentId);
            var allSections = await _context.Sections.Where(sec => sec.IsActive).ToListAsync();
            var allSectionsMap = allSections.ToDictionary(sec => sec.SectionId);

            foreach (var cls in classes)
            {
                var rawEnrollments = await _context.StudentEnrollments
                    .Where(e => e.ClassId == cls.ClassId
                             && e.AcademicYearId == targetYearId)
                    .ToListAsync();

                var allClassEnrollments = rawEnrollments
                    .Where(e => allStudentsMap.ContainsKey(e.StudentId))
                    .Select(e =>
                    {
                        e.Student = allStudentsMap[e.StudentId];
                        if (e.SectionId.HasValue && allSectionsMap.TryGetValue(e.SectionId.Value, out var sec))
                        {
                            e.Section = sec;
                        }
                        return e;
                    })
                    .ToList();

                var availableSections = allSections
                    .Where(sec => sec.ClassId == cls.ClassId)
                    .OrderBy(sec => sec.SectionName)
                    .Select(sec => new SectionOptionItem
                    {
                        SectionId = sec.SectionId,
                        SectionName = sec.SectionName,
                        StudentCount = allClassEnrollments
                            .Where(e => e.SectionId == sec.SectionId)
                            .Select(e => e.StudentId)
                            .Distinct()
                            .Count()
                    })
                    .ToList();

                int? effectiveSectionId = sectionId;
                if (classId.HasValue && cls.ClassId == classId.Value && availableSections.Any())
                {
                    if (!effectiveSectionId.HasValue || !availableSections.Any(s => s.SectionId == effectiveSectionId.Value))
                    {
                        effectiveSectionId = availableSections.First().SectionId;
                    }
                    emptyOverview.SelectedSectionId = effectiveSectionId;
                }

                var filteredEnrollments = allClassEnrollments;
                if (effectiveSectionId.HasValue && availableSections.Any(s => s.SectionId == effectiveSectionId.Value))
                {
                    filteredEnrollments = allClassEnrollments
                        .Where(e => e.SectionId == effectiveSectionId.Value)
                        .ToList();
                }

                var orderedEnrollments = filteredEnrollments
                    .DistinctBy(e => e.StudentId)
                    .OrderBy(e => e.Student!.AdmissionNo)
                    .ToList();

                var classSubjectIds = classSubjectsMap
                    .Where(cs => cs.ClassId == cls.ClassId)
                    .Select(cs => cs.SubjectId)
                    .ToHashSet();

                var subjectsForClass = allActiveSubjects
                    .Where(s => classSubjectIds.Contains(s.SubjectId))
                    .ToList();

                if (!subjectsForClass.Any()) subjectsForClass = allActiveSubjects;

                var subjectNames = subjectsForClass.Select(s => s.SubjectName).ToList();
                var studentItems = new List<StudentTermResultItem>();

                var priorTermPctMap = assessmentType == AssessmentTypeEnum.THIRD_TERM
                    ? await GetFirstAndSecondTermPercentagesAsync(targetYearId, cls.ClassId, subjectsForClass)
                    : new Dictionary<long, (decimal FirstPct, decimal SecondPct)>();

                foreach (var enr in orderedEnrollments)
                {
                    var student = enr.Student!;
                    var markDict = new Dictionary<string, (decimal Obtained, decimal Total)>();
                    foreach (var sub in subjectsForClass)
                    {
                        markDict[sub.SubjectName] = (0m, 100m);
                    }

                    decimal firstPct = 0m;
                    decimal secondPct = 0m;
                    decimal overallThreeTermPct = 0m;
                    string resultStatus = "Fail";

                    if (assessmentType == AssessmentTypeEnum.THIRD_TERM && priorTermPctMap.TryGetValue(student.StudentId, out var prior))
                    {
                        firstPct = prior.FirstPct;
                        secondPct = prior.SecondPct;
                        overallThreeTermPct = Math.Round((firstPct + secondPct) / 3m, 2);
                        resultStatus = overallThreeTermPct >= 40m ? "Pass" : "Fail";
                    }

                    studentItems.Add(new StudentTermResultItem
                    {
                        StudentId = student.StudentId,
                        AdmissionNo = student.AdmissionNo,
                        StudentName = student.StudentName,
                        SectionName = enr.Section?.SectionName,
                        SubjectMarks = markDict,
                        TotalObtainedMarks = 0m,
                        TotalMaxMarks = subjectsForClass.Count * 100m,
                        Percentage = 0m,
                        FirstTermPercentage = firstPct,
                        SecondTermPercentage = secondPct,
                        ThirdTermPercentage = 0m,
                        OverallThreeTermPercentage = overallThreeTermPct,
                        ResultStatus = resultStatus,
                        Grade = assessmentType == AssessmentTypeEnum.THIRD_TERM
                            ? CalculateOverallGrade(overallThreeTermPct)
                            : "F"
                    });
                }

                emptyOverview.ClassGroups.Add(new ClassTermResultGroup
                {
                    ClassId = cls.ClassId,
                    ClassName = cls.ClassName,
                    AvailableSections = availableSections,
                    Subjects = subjectNames,
                    Students = studentItems,
                    TopPositions = new List<StudentPositionItem>()
                });
            }

            return emptyOverview;
        }

        public async Task<TermResultOverviewViewModel> GetOrInitializeTermSheetAsync(AssessmentTypeEnum assessmentType, int? academicYearId = null)
        {
            int targetYearId = await GetDefaultAcademicYearIdAsync(academicYearId);

            if (assessmentType != AssessmentTypeEnum.MONTHLY_TEST)
            {
                var existing = await _context.Assessments
                    .Where(a => a.AssessmentType == assessmentType && a.AcademicYearId == targetYearId)
                    .OrderByDescending(a => a.AssessmentId)
                    .FirstOrDefaultAsync();

                if (existing == null)
                {
                    var termTypes = new[]
                    {
                        AssessmentTypeEnum.FIRST_TERM,
                        AssessmentTypeEnum.SECOND_TERM,
                        AssessmentTypeEnum.THIRD_TERM
                    };

                    var existingTermTotals = await _context.AssessmentSubjects
                        .Include(asub => asub.Assessment)
                        .Where(asub => asub.Assessment != null
                                    && asub.Assessment.AcademicYearId == targetYearId
                                    && termTypes.Contains(asub.Assessment.AssessmentType)
                                    && asub.ClassId.HasValue)
                        .ToListAsync();

                    var totalsLookup = existingTermTotals
                        .GroupBy(x => (ClassId: x.ClassId!.Value, x.SubjectId))
                        .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.AssessmentSubjectId).First().TotalMarks);

                    var assessment = new Assessment
                    {
                        AcademicYearId = targetYearId,
                        ClassId = null,
                        AssessmentType = assessmentType,
                        AssessmentName = assessmentType switch
                        {
                            AssessmentTypeEnum.FIRST_TERM => "1st Term Exam",
                            AssessmentTypeEnum.SECOND_TERM => "2nd Term Exam",
                            AssessmentTypeEnum.THIRD_TERM => "3rd Term (Finals)",
                            _ => "Term Exam"
                        },
                        AssessmentDate = DateTime.UtcNow
                    };
                    _context.Assessments.Add(assessment);
                    await _context.SaveChangesAsync();

                    var classes = await _context.Classes.OrderBy(c => c.DisplayOrder).ToListAsync();
                    var classSubjects = await _context.ClassSubjects.Where(cs => cs.IsActive).ToListAsync();
                    var activeSubjects = await _context.Subjects.Where(s => s.IsActive).ToListAsync();

                    foreach (var cls in classes)
                    {
                        var assignedIds = classSubjects
                            .Where(cs => cs.ClassId == cls.ClassId)
                            .Select(cs => cs.SubjectId)
                            .ToList();

                        if (!assignedIds.Any())
                        {
                            assignedIds = activeSubjects.Select(s => s.SubjectId).ToList();
                        }

                        foreach (var subId in assignedIds.Distinct())
                        {
                            decimal inheritedTotal = totalsLookup.TryGetValue((cls.ClassId, subId), out var savedTotal)
                                ? savedTotal
                                : 100m;

                            _context.AssessmentSubjects.Add(new AssessmentSubject
                            {
                                AssessmentId = assessment.AssessmentId,
                                ClassId = cls.ClassId,
                                SubjectId = subId,
                                TotalMarks = inheritedTotal
                            });
                        }
                    }

                    await _context.SaveChangesAsync();
                }
            }

            return await GetTermResultsAsync(assessmentType, targetYearId);
        }

        public async Task<bool> SaveTermGridMarksAsync(
            AssessmentTypeEnum assessmentType,
            int academicYearId,
            int? classId,
            Dictionary<long, Dictionary<string, decimal>> studentSubjectMarks,
            int userId)
        {
            if (assessmentType == AssessmentTypeEnum.MONTHLY_TEST)
            {
                throw new InvalidOperationException("Use SaveAssessmentMarksByIdAsync for MONTHLY_TEST assessments.");
            }

            int targetYearId = await GetDefaultAcademicYearIdAsync(academicYearId);

            await GetOrInitializeTermSheetAsync(assessmentType, targetYearId);

            var assessment = await _context.Assessments
                .Where(a => a.AssessmentType == assessmentType && a.AcademicYearId == targetYearId)
                .OrderByDescending(a => a.AssessmentId)
                .FirstAsync();

            return await SaveAssessmentMarksByIdAsync(assessment.AssessmentId, classId, studentSubjectMarks, userId);
        }

        public async Task<bool> SaveAssessmentMarksByIdAsync(
            long assessmentId,
            int? classId,
            Dictionary<long, Dictionary<string, decimal>> studentSubjectMarks,
            int userId)
        {
            var assessment = await _context.Assessments
                .Include(a => a.AssessmentSubjects)
                    .ThenInclude(asub => asub.Subject)
                .FirstOrDefaultAsync(a => a.AssessmentId == assessmentId);

            if (assessment == null) return false;

            var allSubjects = await _context.Subjects.ToListAsync();
            var studentClassMap = await _context.StudentEnrollments
                .Where(e => e.AcademicYearId == assessment.AcademicYearId)
                .GroupBy(e => e.StudentId)
                .ToDictionaryAsync(g => g.Key, g => g.First().ClassId);

            bool userExists = await _context.Users.AnyAsync(u => u.UserId == userId);
            int? validUserId = userExists ? userId : null;

            foreach (var studentEntry in studentSubjectMarks)
            {
                long studentId = studentEntry.Key;
                int? effectiveClassId = classId
                    ?? assessment.ClassId
                    ?? (studentClassMap.TryGetValue(studentId, out var enrolledClassId) ? enrolledClassId : null);

                foreach (var subMark in studentEntry.Value)
                {
                    string subjectName = subMark.Key;
                    decimal obtainedMarks = subMark.Value;

                    var subject = allSubjects.FirstOrDefault(s => s.SubjectName.Equals(subjectName, StringComparison.OrdinalIgnoreCase));
                    if (subject == null) continue;

                    var asub = assessment.AssessmentSubjects
                        .FirstOrDefault(x => x.SubjectId == subject.SubjectId && x.ClassId == effectiveClassId);

                    if (asub == null)
                    {
                        var legacyAsub = assessment.AssessmentSubjects
                            .FirstOrDefault(x => x.SubjectId == subject.SubjectId && x.ClassId == null);

                        asub = new AssessmentSubject
                        {
                            AssessmentId = assessment.AssessmentId,
                            ClassId = effectiveClassId,
                            SubjectId = subject.SubjectId,
                            TotalMarks = legacyAsub?.TotalMarks ?? 100m
                        };
                        _context.AssessmentSubjects.Add(asub);
                        await _context.SaveChangesAsync();
                    }

                    var result = await _context.AssessmentResults
                        .FirstOrDefaultAsync(r => r.AssessmentSubjectId == asub.AssessmentSubjectId && r.StudentId == studentId);

                    if (result == null)
                    {
                        _context.AssessmentResults.Add(new AssessmentResult
                        {
                            AssessmentSubjectId = asub.AssessmentSubjectId,
                            StudentId = studentId,
                            ObtainedMarks = obtainedMarks,
                            Grade = CalculateGrade(obtainedMarks, asub.TotalMarks),
                            EnteredBy = validUserId,
                            EnteredAt = DateTime.UtcNow
                        });
                    }
                    else
                    {
                        result.ObtainedMarks = obtainedMarks;
                        result.Grade = CalculateGrade(obtainedMarks, asub.TotalMarks);
                        result.EnteredBy = validUserId;
                        result.UpdatedAt = DateTime.UtcNow;
                        _context.AssessmentResults.Update(result);
                    }
                }
            }

            await _context.SaveChangesAsync();
            return true;
        }

        private static List<StudentPositionItem> ComputeTopPositions(List<StudentTermResultItem> students)
        {
            var topPositions = new List<StudentPositionItem>();
            if (!students.Any() || students.All(s => s.OverallThreeTermPercentage <= 0 && s.TotalObtainedMarks <= 0))
            {
                return topPositions;
            }

            var rankedStudents = students
                .Where(s => s.OverallThreeTermPercentage > 0 || s.TotalObtainedMarks > 0)
                .OrderByDescending(s => s.OverallThreeTermPercentage)
                .ThenByDescending(s => s.TotalObtainedMarks)
                .ThenBy(s => s.AdmissionNo)
                .ToList();

            int currentRank = 1;
            decimal? previousScore = null;

            for (int i = 0; i < rankedStudents.Count; i++)
            {
                var st = rankedStudents[i];

                if (previousScore.HasValue && st.OverallThreeTermPercentage < previousScore.Value)
                {
                    currentRank = i + 1;
                }

                if (currentRank > 3) break;

                st.Position = currentRank;
                previousScore = st.OverallThreeTermPercentage;

                string label = currentRank switch
                {
                    1 => "1st Position",
                    2 => "2nd Position",
                    3 => "3rd Position",
                    _ => $"{currentRank}th Position"
                };

                topPositions.Add(new StudentPositionItem
                {
                    Rank = currentRank,
                    RankLabel = label,
                    StudentName = st.StudentName,
                    AdmissionNo = st.AdmissionNo,
                    TotalObtainedMarks = st.TotalObtainedMarks,
                    Percentage = st.OverallThreeTermPercentage
                });
            }

            return topPositions;
        }

        public string CalculateGrade(decimal obtained, decimal total)
        {
            if (total <= 0) return "F";
            var percentage = (obtained / total) * 100;
            return CalculateOverallGrade(percentage);
        }

        private static string CalculateOverallGrade(decimal percentage)
        {
            return percentage switch
            {
                >= 90 => "A+",
                >= 80 => "A+",
                >= 70 => "B+",
                >= 60 => "B",
                >= 50 => "C",
                >= 40 => "D",
                _ => "F"
            };
        }
    }
}