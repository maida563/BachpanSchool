using System.Text.RegularExpressions;
using BachpanSchool.Data;
using BachpanSchool.Models;
using Microsoft.EntityFrameworkCore;

namespace BachpanSchool.Services;

/// <summary>
/// The school's money for one academic year.
/// Total Budget = money the school already has (opening balance) + student fees received
///                + store sales paid on the spot + other funds received.
/// Spent = all expenses (salaries, stock purchases, other expenses).
/// Remaining = Total Budget - Spent, and it is never allowed to go below zero.
/// </summary>
public class SchoolFunds
{
    public const string InsufficientMessage = "Insufficient amount";
    private readonly SchoolDbContext _context;

    public SchoolFunds(SchoolDbContext context) => _context = context;

    public async Task<FundPosition> GetAsync(int academicYearId)
    {
        var year = await _context.AcademicYears.AsNoTracking().FirstOrDefaultAsync(y => y.AcademicYearId == academicYearId);
        var pos = new FundPosition { AcademicYearId = academicYearId };
        if (year == null) return pos;

        pos.OpeningBalance = await _context.AnnualBudgets.Where(a => a.AcademicYearId == academicYearId)
            .Select(a => (decimal?)a.TotalAmount).FirstOrDefaultAsync() ?? 0m;

        pos.FeeIncome = await _context.FeePayments
            .Where(p => p.PaymentDate >= year.StartDate && p.PaymentDate <= year.EndDate)
            .SumAsync(p => (decimal?)p.Amount) ?? 0m;

        // store sales paid on the spot (purchases put on the fee account are collected through fee payments)
        var startDt = year.StartDate.ToDateTime(TimeOnly.MinValue);
        var endDt = year.EndDate.ToDateTime(TimeOnly.MaxValue);
        var purchases = await _context.StudentPurchases
            .Where(p => p.PurchaseDate >= startDt && p.PurchaseDate <= endDt)
            .Select(p => new { p.PurchaseId, p.TotalAmount })
            .ToListAsync();
        var charged = (await _context.StudentCharges
                .Where(c => c.Description != null && c.Description.StartsWith("Purchase #"))
                .Select(c => c.Description!).ToListAsync())
            .Select(d => Regex.Match(d, @"^Purchase #(\d+)"))
            .Where(m => m.Success).Select(m => long.Parse(m.Groups[1].Value)).ToHashSet();
        pos.StoreIncome = purchases.Where(p => !charged.Contains(p.PurchaseId)).Sum(p => p.TotalAmount);

        pos.OtherFunds = await _context.BudgetFunds.Where(f => f.AcademicYearId == academicYearId)
            .SumAsync(f => (decimal?)f.Amount) ?? 0m;

        pos.Spent = await _context.Expenses.Where(e => e.AcademicYearId == academicYearId)
            .SumAsync(e => (decimal?)e.Amount) ?? 0m;
        return pos;
    }

    /// <summary>Message when <paramref name="amount"/> cannot be spent (null when there is enough money).</summary>
    public async Task<string?> CheckSpendAsync(int academicYearId, decimal amount, decimal alreadyCountedAmount = 0m)
    {
        var pos = await GetAsync(academicYearId);
        var available = pos.Remaining + alreadyCountedAmount;   // editing: the old amount is given back first
        if (amount <= available) return null;
        return $"{InsufficientMessage}: Rs. {amount:N0} is needed but only Rs. {Math.Max(0m, available):N0} is left in the school budget " +
               $"(Total Rs. {pos.TotalBudget:N0} - Spent Rs. {pos.Spent:N0}). Add funds in Budget > Total School Budget first.";
    }

    /// <summary>
    /// A teacher salary marked PAID is spent from the Total Budget straight away (same expense format the
    /// Budget module uses: "[PAYROLL#id]"). Returns null on success, otherwise the "Insufficient amount" message.
    /// </summary>
    public async Task<string?> SpendSalaryAsync(TeacherPayroll payroll, string? username)
    {
        var tag = $"[PAYROLL#{payroll.PayrollId}]";
        if (await _context.Expenses.AnyAsync(e => e.Description.Contains(tag))) return null;   // already counted
        var error = await CheckSpendAsync(payroll.AcademicYearId, payroll.NetSalary);
        if (error != null) return error;
        if (payroll.NetSalary <= 0) return null;

        var userId = await ResolveUserIdAsync(username);
        if (userId == null) return null;   // no user account: the Budget module adds it on its next sync
        var teacherName = await _context.Teachers.Where(t => t.TeacherId == payroll.TeacherId).Select(t => t.TeacherName).FirstOrDefaultAsync() ?? "Teacher";
        var salaryCatId = await _context.BudgetCategories.Where(c => c.CategoryName == "SALARY").Select(c => (int?)c.BudgetCategoryId).FirstOrDefaultAsync();
        _context.Expenses.Add(new Expense
        {
            AcademicYearId = payroll.AcademicYearId,
            BudgetCategoryId = salaryCatId,
            ExpenseDate = payroll.PaidDate ?? DateOnly.FromDateTime(DateTime.Today),
            Amount = payroll.NetSalary,
            Description = $"Salary - {teacherName} - {payroll.SalaryMonth.ToString("MMM yyyy", System.Globalization.CultureInfo.InvariantCulture)} {tag}",
            RecordedBy = userId.Value
        });
        return null;
    }

    /// <summary>Salary changed back to unpaid: its expense is removed, so the money is available again.</summary>
    public async Task RefundSalaryAsync(long payrollId)
    {
        var tag = $"[PAYROLL#{payrollId}]";
        var rows = await _context.Expenses.Where(e => e.Description.Contains(tag)).ToListAsync();
        _context.Expenses.RemoveRange(rows);
    }

    public async Task<int?> ResolveUserIdAsync(string? username)
    {
        if (!string.IsNullOrEmpty(username))
        {
            var lowered = username.ToLower();
            var id = await _context.Users.Where(u => u.Username.ToLower() == lowered).Select(u => (int?)u.UserId).FirstOrDefaultAsync();
            if (id.HasValue) return id;
        }
        return await _context.Users.Where(u => u.IsActive)
            .OrderBy(u => u.Role.RoleName == "ADMIN" ? 0 : 1).ThenBy(u => u.UserId)
            .Select(u => (int?)u.UserId).FirstOrDefaultAsync();
    }

    /// <summary>Academic year that contains a date (falls back to the current year).</summary>
    public async Task<int?> YearForDateAsync(DateOnly date) =>
        await _context.AcademicYears.Where(y => y.StartDate <= date && y.EndDate >= date)
            .OrderByDescending(y => y.IsCurrent).Select(y => (int?)y.AcademicYearId).FirstOrDefaultAsync()
        ?? await _context.AcademicYears.OrderByDescending(y => y.IsCurrent).ThenByDescending(y => y.StartDate)
            .Select(y => (int?)y.AcademicYearId).FirstOrDefaultAsync();
}

public class FundPosition
{
    public int AcademicYearId { get; set; }
    public decimal OpeningBalance { get; set; }
    public decimal FeeIncome { get; set; }
    public decimal StoreIncome { get; set; }
    public decimal OtherFunds { get; set; }
    public decimal TotalBudget => OpeningBalance + FeeIncome + StoreIncome + OtherFunds;
    public decimal Spent { get; set; }
    /// <summary>Never negative.</summary>
    public decimal Remaining => Math.Max(0m, TotalBudget - Spent);
    public decimal UsedPercent => TotalBudget > 0 ? Math.Min(100m, Math.Round(Spent * 100m / TotalBudget, 1)) : 0m;
}
