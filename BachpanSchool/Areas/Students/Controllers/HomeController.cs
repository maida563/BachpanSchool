using BachpanSchool.Data;
using BachpanSchool.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Diagnostics;

namespace BachpanSchool.Areas.Students.Controllers
{
    [Area("Students")]
    public class HomeController : Controller
    {
        private readonly SchoolDbContext _context;

        public HomeController(SchoolDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            // Academic Setup checklist shown at the start of the dashboard
            var currentYear = await _context.AcademicYears
                .OrderByDescending(y => y.IsCurrent).ThenByDescending(y => y.StartDate)
                .FirstOrDefaultAsync();
            var classCount = await _context.Classes.CountAsync();
            var sectionCount = await _context.Sections.CountAsync();
            var classesWithSubjects = await _context.ClassSubjects.Where(cs => cs.IsActive).Select(cs => cs.ClassId).Distinct().CountAsync();
            var classesWithFees = currentYear == null ? 0 : await _context.FeeStructures
                .Where(f => f.AcademicYearId == currentYear.AcademicYearId)
                .Select(f => f.ClassId).Distinct().CountAsync();
            var enrolled = currentYear == null ? 0 : await _context.StudentEnrollments
                .CountAsync(e => e.AcademicYearId == currentYear.AcademicYearId);

            var steps = new List<SetupStep>
            {
                new() { Number = 1, Title = "Academic Year", Controller = "AcademicYears", ButtonText = "Academic Years",
                        Done = currentYear != null && currentYear.IsCurrent,
                        Detail = currentYear != null ? $"Current session: {currentYear.YearName}" : "Create the session and mark it current" },
                new() { Number = 2, Title = "Classes", Controller = "Classes", ButtonText = "Classes",
                        Done = classCount > 0, Detail = classCount > 0 ? $"{classCount} class(es)" : "Add Playgroup, Nursery, Class 1..." },
                new() { Number = 3, Title = "Sections", Controller = "Sections", ButtonText = "Sections",
                        Done = sectionCount > 0, Detail = sectionCount > 0 ? $"{sectionCount} section(s)" : "Add sections such as A, B" },
                new() { Number = 4, Title = "Subjects per Class", Controller = "Classes", Action = "Subjects", ButtonText = "Subjects",
                        Done = classCount > 0 && classesWithSubjects >= classCount,
                        Detail = classCount > 0 ? $"{classesWithSubjects} of {classCount} classes have subjects" : "Add classes first" },
                new() { Number = 5, Title = "Fee Structures", Controller = "FeeStructures", ButtonText = "Fee Structures",
                        Done = classCount > 0 && classesWithFees >= classCount,
                        Detail = classCount > 0 ? $"{classesWithFees} of {classCount} classes have fees for {currentYear?.YearName ?? "this year"}" : "Add classes first" }
            };

            ViewBag.SetupSteps = steps;
            return View();
        }

        public IActionResult Privacy()
        {
            return View();
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
