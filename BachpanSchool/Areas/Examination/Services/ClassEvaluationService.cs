using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using BachpanSchool.Areas.Examination.Data;
using BachpanSchool.Areas.Examination.Models;
using BachpanSchool.Areas.Examination.ViewModels;

namespace BachpanSchool.Areas.Examination.Services
{
    public interface IClassEvaluationService
    {
        Task<ClassEvaluationViewModel> EvaluateAllClassesAsync(int? academicYearId = null, string scope = "ALL");
    }

    public class ClassEvaluationService : IClassEvaluationService
    {
        private readonly ExamDbContext _context;
        private readonly IExamService _examService;
        private readonly IConfiguration _configuration;
        private readonly IHttpClientFactory _httpClientFactory;

        public ClassEvaluationService(
            ExamDbContext context,
            IExamService examService,
            IConfiguration configuration,
            IHttpClientFactory httpClientFactory)
        {
            _context = context;
            _examService = examService;
            _configuration = configuration;
            _httpClientFactory = httpClientFactory;
        }

        public async Task<ClassEvaluationViewModel> EvaluateAllClassesAsync(int? academicYearId = null, string scope = "ALL")
        {
            int targetYearId = await _examService.GetDefaultAcademicYearIdAsync(academicYearId);
            scope = string.IsNullOrWhiteSpace(scope) ? "ALL" : scope.Trim().ToUpperInvariant();

            var years = await _context.AcademicYears
                .OrderByDescending(y => y.StartDate)
                .ToListAsync();

            var selectedYear = years.FirstOrDefault(y => y.AcademicYearId == targetYearId);

            var vm = new ClassEvaluationViewModel
            {
                AcademicYearId = targetYearId,
                SelectedYearName = selectedYear?.YearName ?? targetYearId.ToString(),
                SelectedScope = scope,
                AvailableYears = years.Select(y => new SelectListItem
                {
                    Value = y.AcademicYearId.ToString(),
                    Text = y.YearName + (y.IsCurrent ? " (Current)" : ""),
                    Selected = y.AcademicYearId == targetYearId
                }).ToList()
            };

            foreach (var item in vm.AvailableScopes)
            {
                item.Selected = item.Value == scope;
            }

            // 1. Load assessments newest-first for the selected Academic Year & Scope
            var assessmentsQuery = _context.Assessments
                .Include(a => a.AssessmentSubjects)
                    .ThenInclude(asub => asub.Subject)
                .Include(a => a.AssessmentSubjects)
                    .ThenInclude(asub => asub.AssessmentResults)
                .Where(a => a.AcademicYearId == targetYearId);

            assessmentsQuery = scope switch
            {
                "FIRST_TERM" => assessmentsQuery.Where(a => a.AssessmentType == AssessmentTypeEnum.FIRST_TERM),
                "SECOND_TERM" => assessmentsQuery.Where(a => a.AssessmentType == AssessmentTypeEnum.SECOND_TERM),
                "THIRD_TERM" => assessmentsQuery.Where(a => a.AssessmentType == AssessmentTypeEnum.THIRD_TERM),
                "MONTHLY_TEST" => assessmentsQuery.Where(a => a.AssessmentType == AssessmentTypeEnum.MONTHLY_TEST),
                _ => assessmentsQuery
            };

            var assessments = await assessmentsQuery
                .OrderByDescending(a => a.AssessmentDate)
                .ThenByDescending(a => a.AssessmentId)
                .ToListAsync();

            // 2. Load Classes and Enrollments for the selected Academic Year
            var classes = await _context.Classes
                .OrderBy(c => c.DisplayOrder)
                .ToListAsync();

            var enrollments = await _context.StudentEnrollments
                .Where(e => e.AcademicYearId == targetYearId)
                .ToListAsync();

            var studentClassLookup = enrollments
                .GroupBy(e => e.StudentId)
                .ToDictionary(g => g.Key, g => g.First().ClassId);

            var metricsList = new List<ClassPerformanceMetric>();

            foreach (var cls in classes)
            {
                var classStudentIds = enrollments
                    .Where(e => e.ClassId == cls.ClassId)
                    .Select(e => e.StudentId)
                    .Distinct()
                    .ToHashSet();

                var classResultEntries = new List<(long StudentId, string SubjectName, decimal Obtained, decimal Total)>();
                Assessment? mostRecentEvaluatedAssessment = null;
                Assessment? fallbackScopeAssessment = null;

                foreach (var assessment in assessments)
                {
                    if (assessment.ClassId.HasValue && assessment.ClassId.Value != cls.ClassId)
                        continue;

                    bool hasClassSubject = assessment.AssessmentSubjects
                        .Any(asub => !asub.ClassId.HasValue || asub.ClassId.Value == cls.ClassId);

                    if (hasClassSubject && fallbackScopeAssessment == null)
                    {
                        fallbackScopeAssessment = assessment;
                    }

                    bool foundResultsForClassInThisAssessment = false;

                    foreach (var asub in assessment.AssessmentSubjects)
                    {
                        if (asub.ClassId.HasValue && asub.ClassId.Value != cls.ClassId)
                            continue;

                        if (asub.TotalMarks <= 0)
                            continue;

                        string subjectName = asub.Subject?.SubjectName ?? "Unknown";

                        foreach (var res in asub.AssessmentResults)
                        {
                            if (classStudentIds.Contains(res.StudentId) ||
                                (studentClassLookup.TryGetValue(res.StudentId, out var enrolledClass) && enrolledClass == cls.ClassId))
                            {
                                classResultEntries.Add((res.StudentId, subjectName, res.ObtainedMarks, asub.TotalMarks));
                                foundResultsForClassInThisAssessment = true;
                            }
                        }
                    }

                    if (foundResultsForClassInThisAssessment && mostRecentEvaluatedAssessment == null)
                    {
                        mostRecentEvaluatedAssessment = assessment;
                    }
                }

                var targetResultAssessment = mostRecentEvaluatedAssessment ?? fallbackScopeAssessment;

                // Group per student to calculate each student's overall percentage
                var studentSummaries = classResultEntries
                    .GroupBy(x => x.StudentId)
                    .Select(g =>
                    {
                        decimal totalObt = g.Sum(x => x.Obtained);
                        decimal totalMax = g.Sum(x => x.Total);
                        decimal pct = totalMax > 0 ? (totalObt / totalMax) * 100m : 0m;
                        return new { StudentId = g.Key, Percentage = pct };
                    })
                    .ToList();

                // Group per subject to identify strongest and weakest subjects in this class
                var subjectSummaries = classResultEntries
                    .GroupBy(x => x.SubjectName)
                    .Select(g =>
                    {
                        decimal subObt = g.Sum(x => x.Obtained);
                        decimal subMax = g.Sum(x => x.Total);
                        decimal subPct = subMax > 0 ? Math.Round((subObt / subMax) * 100m, 1) : 0m;
                        return new { SubjectName = g.Key, AvgPct = subPct };
                    })
                    .OrderByDescending(s => s.AvgPct)
                    .ToList();

                int evaluatedCount = studentSummaries.Count;
                decimal classAvg = evaluatedCount > 0
                    ? Math.Round(studentSummaries.Average(s => s.Percentage), 2)
                    : 0m;

                int passedCount = studentSummaries.Count(s => s.Percentage >= 40m);
                int failedCount = evaluatedCount - passedCount;
                decimal passRate = evaluatedCount > 0
                    ? Math.Round((passedCount * 100m) / evaluatedCount, 1)
                    : 0m;

                var bestSub = subjectSummaries.FirstOrDefault();
                var weakSub = subjectSummaries.LastOrDefault();

                var (statusLabel, badgeClass) = evaluatedCount == 0
                    ? ("No Data", "bg-secondary")
                    : classAvg >= 75m ? ("Excelling", "bg-success")
                    : classAvg >= 55m ? ("Satisfactory", "bg-primary")
                    : ("Needs Attention", "bg-danger");

                metricsList.Add(new ClassPerformanceMetric
                {
                    ClassId = cls.ClassId,
                    ClassName = cls.ClassName,
                    DisplayOrder = cls.DisplayOrder,
                    EnrolledStudentsCount = classStudentIds.Count,
                    EvaluatedStudentsCount = evaluatedCount,
                    AveragePercentage = classAvg,
                    PassRatePercentage = passRate,
                    PassedStudentsCount = passedCount,
                    FailedStudentsCount = failedCount,
                    TopSubjectName = bestSub?.SubjectName ?? "-",
                    TopSubjectAverage = bestSub?.AvgPct ?? 0m,
                    WeakestSubjectName = weakSub?.SubjectName ?? "-",
                    WeakestSubjectAverage = weakSub?.AvgPct ?? 0m,
                    PerformanceStatus = statusLabel,
                    StatusBadgeClass = badgeClass,
                    LatestAssessmentId = targetResultAssessment?.AssessmentId,
                    LatestAssessmentType = targetResultAssessment?.AssessmentType,
                    LatestAssessmentName = targetResultAssessment?.AssessmentName ?? "-"
                });
            }

            // 3. Rank classes: evaluated classes first (highest AveragePercentage -> PassRate), then unevaluated classes
            var ranked = metricsList
                .OrderByDescending(m => m.EvaluatedStudentsCount > 0)
                .ThenByDescending(m => m.AveragePercentage)
                .ThenByDescending(m => m.PassRatePercentage)
                .ThenBy(m => m.DisplayOrder)
                .ToList();

            for (int i = 0; i < ranked.Count; i++)
            {
                ranked[i].Rank = i + 1;
            }

            var evaluatedClasses = ranked.Where(r => r.EvaluatedStudentsCount > 0).ToList();
            vm.RankedClasses = ranked;
            vm.BestPerformingClass = evaluatedClasses.FirstOrDefault();
            vm.LowestPerformingClass = evaluatedClasses.Count > 1
                ? evaluatedClasses.Last()
                : evaluatedClasses.FirstOrDefault();

            // 4. Generate AI Academic Analysis (LLM with deterministic fallback)
            await PopulateAiNarrativeAsync(vm, evaluatedClasses);

            return vm;
        }

        private async Task PopulateAiNarrativeAsync(ClassEvaluationViewModel vm, List<ClassPerformanceMetric> evaluatedClasses)
        {
            if (!evaluatedClasses.Any())
            {
                vm.AiExecutiveSummary = $"No examination marks have been recorded yet for Academic Year {vm.SelectedYearName} ({vm.SelectedScope}). Once marks are entered, the AI Evaluator will rank classes and highlight intervention areas.";
                vm.RecommendationsFallback(evaluatedClasses);
                return;
            }

            var apiKey = _configuration["OpenAI:ApiKey"];
            if (!string.IsNullOrWhiteSpace(apiKey))
            {
                try
                {
                    var statsPayload = string.Join("\n", evaluatedClasses.Select(c =>
                        $"- Rank #{c.Rank}: {c.ClassName} | Avg: {c.AveragePercentage}% | Pass Rate: {c.PassRatePercentage}% ({c.PassedStudentsCount}/{c.EvaluatedStudentsCount}) | Strongest: {c.TopSubjectName} ({c.TopSubjectAverage}%) | Weakest: {c.WeakestSubjectName} ({c.WeakestSubjectAverage}%)"));

                    var prompt = $@"You are an academic performance analyst for Bachpan School. Analyze the following class exam performance for Academic Year {vm.SelectedYearName} (Scope: {vm.SelectedScope}):

{statsPayload}

Respond strictly in JSON with two fields:
1. ""summary"": A concise 2-3 sentence executive summary identifying the best-performing class, the lowest-performing class, and overall school trend.
2. ""recommendations"": An array of 3 specific, actionable academic recommendations targeting the weakest classes and weakest subjects.";

                    var client = _httpClientFactory.CreateClient();
                    client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

                    var requestBody = new
                    {
                        model = _configuration["OpenAI:Model"] ?? "gpt-4o-mini",
                        response_format = new { type = "json_object" },
                        messages = new[]
                        {
                            new { role = "system", content = "You output valid JSON only." },
                            new { role = "user", content = prompt }
                        },
                        temperature = 0.3
                    };

                    var response = await client.PostAsync(
                        "https://api.openai.com/v1/chat/completions",
                        new StringContent(JsonSerializer.Serialize(requestBody), Encoding.UTF8, "application/json"));

                    if (response.IsSuccessStatusCode)
                    {
                        var json = await response.Content.ReadAsStringAsync();
                        using var doc = JsonDocument.Parse(json);
                        var content = doc.RootElement
                            .GetProperty("choices")[0]
                            .GetProperty("message")
                            .GetProperty("content")
                            .GetString();

                        if (!string.IsNullOrWhiteSpace(content))
                        {
                            using var parsed = JsonDocument.Parse(content);
                            vm.AiExecutiveSummary = parsed.RootElement.GetProperty("summary").GetString() ?? "";
                            vm.AiRecommendations = parsed.RootElement.GetProperty("recommendations")
                                .EnumerateArray()
                                .Select(x => x.GetString() ?? "")
                                .Where(s => !string.IsNullOrWhiteSpace(s))
                                .ToList();
                            vm.IsAiGenerated = true;
                            return;
                        }
                    }
                }
                catch
                {
                    // Fall through to deterministic academic intelligence
                }
            }

            var best = vm.BestPerformingClass!;
            var lowest = vm.LowestPerformingClass!;
            decimal schoolAvg = Math.Round(evaluatedClasses.Average(c => c.AveragePercentage), 1);

            if (best.ClassId == lowest.ClassId)
            {
                vm.AiExecutiveSummary = $"In Academic Year {vm.SelectedYearName}, only {best.ClassName} currently has recorded marks with an average score of {best.AveragePercentage}% and a {best.PassRatePercentage}% pass rate. {best.TopSubjectName} ({best.TopSubjectAverage}%) is leading, while {best.WeakestSubjectName} ({best.WeakestSubjectAverage}%) needs closer monitoring.";
            }
            else
            {
                decimal gap = Math.Round(best.AveragePercentage - lowest.AveragePercentage, 1);
                vm.AiExecutiveSummary = $"Across {evaluatedClasses.Count} evaluated classes in {vm.SelectedYearName} (school average: {schoolAvg}%), {best.ClassName} is the best-performing class at {best.AveragePercentage}% ({best.PassRatePercentage}% pass rate), outperforming {lowest.ClassName} ({lowest.AveragePercentage}%) by {gap} percentage points. {lowest.ClassName} requires targeted academic intervention, particularly in {lowest.WeakestSubjectName} ({lowest.WeakestSubjectAverage}%).";
            }

            vm.RecommendationsFallback(evaluatedClasses);
        }
    }

    internal static class EvaluationFallbackExtensions
    {
        public static void RecommendationsFallback(this ClassEvaluationViewModel vm, List<ClassPerformanceMetric> evaluatedClasses)
        {
            vm.AiRecommendations.Clear();
            if (!evaluatedClasses.Any())
            {
                vm.AiRecommendations.Add("Enter marks for 1st Term or Monthly Assessments to unlock automated class ranking.");
                return;
            }

            var struggling = evaluatedClasses.Where(c => c.AveragePercentage < 55m || c.FailedStudentsCount > 0).ToList();
            if (struggling.Any())
            {
                foreach (var cls in struggling.Take(2))
                {
                    vm.AiRecommendations.Add($"Schedule remedial coaching in {cls.ClassName} focusing on {cls.WeakestSubjectName} (avg {cls.WeakestSubjectAverage}%), where {cls.FailedStudentsCount} student(s) scored below the 40% passing threshold.");
                }
            }
            else
            {
                var lowest = evaluatedClasses.Last();
                vm.AiRecommendations.Add($"Review lesson pacing in {lowest.ClassName} for {lowest.WeakestSubjectName} ({lowest.WeakestSubjectAverage}%) to bring it closer to the school's top-performing benchmark.");
            }

            var best = evaluatedClasses.First();
            vm.AiRecommendations.Add($"Replicate {best.ClassName}'s assessment and revision structure—especially in {best.TopSubjectName} ({best.TopSubjectAverage}%)—across lower-ranked sections.");
        }
    }
}