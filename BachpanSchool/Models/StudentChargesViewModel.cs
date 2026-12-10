using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace BachpanSchool.Models;

/// <summary>
/// One charge with its calculated paid, discounted, and outstanding amounts.
/// </summary>
public class StudentChargeRowViewModel
{
    public StudentCharge Charge { get; set; } = new();
    public Student Student { get; set; } = new();

    public string ClassName { get; set; } = "-";
    public string SectionName { get; set; } = "-";
    public string YearName { get; set; } = "-";

    public decimal DiscountAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public decimal NetAmount { get; set; }
    public decimal BalanceDue { get; set; }

    public bool IsOverdue { get; set; }
    public string Status { get; set; } = "UNPAID";

    public bool IsLateFeeApplied { get; set; }
    public bool IsLateFeeApplicableForPaymentDate { get; set; }
    public decimal SuggestedLateFee { get; set; }
}

/// <summary>
/// Summary of one student's main fee schedule for the selected academic year, month, or date.
/// Includes Monthly Fee, Annual Fee (locked when paid), Purchase Items, and Other Charges.
/// </summary>

/// <summary>Student list used by the dedicated fee collection page.</summary>
public class PayFeesViewModel
{
    public string? Search { get; set; }
    public int? AcademicYearId { get; set; }
    public int? ClassId { get; set; }
    public int? SectionId { get; set; }
    public List<SelectListItem> AcademicYears { get; set; } = new();
    public List<SelectListItem> Classes { get; set; } = new();
    public List<SelectListItem> Sections { get; set; } = new();
    public List<PayFeesStudentRow> Students { get; set; } = new();
}

public class PayFeesStudentRow
{
    public long StudentId { get; set; }
    public string StudentName { get; set; } = string.Empty;
    public string FatherName { get; set; } = string.Empty;
    public string AdmissionNo { get; set; } = string.Empty;
    public string? CnicBform { get; set; }
    public string RollNo { get; set; } = "-";
    public string CurrentStatus { get; set; } = string.Empty;
    public string ClassName { get; set; } = "-";
    public string SectionName { get; set; } = "-";
    public string YearName { get; set; } = "-";
    public decimal TotalBalanceDue { get; set; }
    public int UnpaidChargeCount { get; set; }
}

/// <summary>Complete lifetime fee ledger and current balance for one student.</summary>
public class StudentFeeOverviewViewModel
{
    public Student Student { get; set; } = new();
    public string ClassName { get; set; } = "-";
    public string SectionName { get; set; } = "-";
    public string YearName { get; set; } = "-";
    public List<StudentChargeRowViewModel> Charges { get; set; } = new();
    public decimal TotalGrossCharges => Charges.Sum(x => x.Charge.Amount);
    public decimal TotalDiscounts => Charges.Sum(x => x.DiscountAmount);
    public decimal TotalPaid => Charges.Sum(x => x.PaidAmount);
    public decimal TotalBalanceDue => Charges.Sum(x => x.BalanceDue);
}
public class StudentFeeSummaryItem
{
    public long StudentId { get; set; }
    public long EnrollmentId { get; set; }
    public int AcademicYearId { get; set; }
    public int ClassId { get; set; }

    public string AdmissionNo { get; set; } = string.Empty;
    public string RollNo { get; set; } = string.Empty;
    public string StudentName { get; set; } = string.Empty;
    public string FatherName { get; set; } = string.Empty;
    public string ClassName { get; set; } = string.Empty;
    public string SectionName { get; set; } = "-";
    public string YearName { get; set; } = string.Empty;

    // Monthly fee & arrears
    public decimal FeeStructureMonthlyFee { get; set; }
    public decimal PreviousUnpaidAmount { get; set; }
    public int PreviousUnpaidCount { get; set; }

    public long? CurrentMonthChargeId { get; set; }
    public bool CurrentMonthFeeAdded { get; set; }
    public decimal CurrentMonthChargedAmount { get; set; }
    public decimal CurrentMonthDiscountAmount { get; set; }
    public decimal CurrentMonthPaidAmount { get; set; }
    public decimal CurrentMonthBalanceDue { get; set; }
    public DateOnly? CurrentMonthDueDate { get; set; }
    public bool CurrentMonthIsOverdue { get; set; }

    // Annual fee (ANNUAL_FUND) - column disabled when AnnualFeePaid is true
    public decimal FeeStructureAnnualFund { get; set; }
    public long? AnnualFeeChargeId { get; set; }
    public bool AnnualFeeAdded { get; set; }
    public decimal AnnualFeeChargedAmount { get; set; }
    public decimal AnnualFeeDiscountAmount { get; set; }
    public decimal AnnualFeePaidAmount { get; set; }
    public decimal AnnualFeeBalanceDue { get; set; }
    public DateOnly? AnnualFeeDueDate { get; set; }
    public bool AnnualFeeIsOverdue { get; set; }
    public bool AnnualFeePaid { get; set; }

    // Other charges (EXAM_FEE, ADMISSION, TUITION, OTHER)
    public decimal OtherChargesDiscountAmount { get; set; }

    // Overall totals
    public decimal TotalDiscountAmount =>
        CurrentMonthDiscountAmount +
        AnnualFeeDiscountAmount +
        OtherChargesDiscountAmount;


    // Purchase items charges (from StudentPurchases & PURCHASE charges)
    public decimal PurchaseItemsTotal { get; set; }
    public int PurchaseCount { get; set; }
    public int PurchaseItemsCount { get; set; }
    public string PurchaseItemsSummary { get; set; } = "-";
    public decimal PurchaseUnpaidBalance { get; set; }

    // Other charges (EXAM_FEE, ADMISSION, TUITION, OTHER)
    public decimal OtherChargesAmount { get; set; }
    public decimal OtherChargesBalanceDue { get; set; }

    // Overall totals
    public decimal TotalFeePaidAmount { get; set; }
    public decimal TotalRecordedBalanceDue { get; set; }
    public decimal TotalPayableWithCurrent { get; set; }

    public string Status { get; set; } = "UNPAID";
}

/// <summary>
/// Unified row for the separated Transaction History section.
/// </summary>
public class TransactionHistoryItem
{
    public DateOnly TransactionDate { get; set; }
    public DateTime SortTimestamp { get; set; }
    public string Category { get; set; } = string.Empty; // PAYMENT, CHARGE, PURCHASE, DISCOUNT
    public long ReferenceId { get; set; }

    public long StudentId { get; set; }
    public string AdmissionNo { get; set; } = string.Empty;
    public string StudentName { get; set; } = string.Empty;
    public string ClassName { get; set; } = "-";
    public string SectionName { get; set; } = "-";
    public string YearName { get; set; } = "-";

    public string Title { get; set; } = string.Empty;
    public string MethodOrType { get; set; } = string.Empty;
    public string? ReferenceNo { get; set; }
    public decimal Amount { get; set; }
    public decimal? BalanceDue { get; set; }
    public DateOnly? DueDate { get; set; }
    public bool IsOverdue { get; set; }
    public string Status { get; set; } = string.Empty;
    public string RecordedBy { get; set; } = "-";
    public string? Notes { get; set; }
}

/// <summary>
/// Main Student Charges page model with separated Main Charges and Transaction History sections.
/// </summary>
/// <summary>One store purchase with its Paid / Unpaid status (Fees &amp; Charges page).</summary>
public class PurchaseStatusRow
{
    public long PurchaseId { get; set; }
    public long StudentId { get; set; }
    public DateTime PurchaseDate { get; set; }
    public string StudentName { get; set; } = string.Empty;
    public string AdmissionNo { get; set; } = string.Empty;
    public string ClassName { get; set; } = "-";
    public string Items { get; set; } = string.Empty;
    public decimal TotalAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public decimal BalanceDue { get; set; }
    public long? ChargeId { get; set; }
    /// <summary>PAID or UNPAID</summary>
    public string Status { get; set; } = "PAID";
}

public class StudentChargesIndexViewModel
{
    public List<PurchaseStatusRow> PurchaseRows { get; set; } = new();

    public string? BillingMonthInput { get; set; } = DateTime.Today.ToString("yyyy-MM");
    public DateOnly BillingMonth { get; set; } = new(DateTime.Today.Year, DateTime.Today.Month, 1);
    public bool FilterByMonth { get; set; } = true;

    public DateOnly DefaultDueDate { get; set; } =
        new(DateTime.Today.Year, DateTime.Today.Month,
            Math.Min(10, DateTime.DaysInMonth(DateTime.Today.Year, DateTime.Today.Month)));

    public DateOnly? SpecificDate { get; set; }
    public long? StudentId { get; set; }
    public int? AcademicYearId { get; set; }
    public int? ClassId { get; set; }
    public int? SectionId { get; set; }
    public string? StatusFilter { get; set; }
    public string? Search { get; set; }
    public string ActiveSection { get; set; } = "BOTH"; // BOTH, MAIN, HISTORY

    public List<SelectListItem> Students { get; set; } = new();
    public List<SelectListItem> AcademicYears { get; set; } = new();
    public List<SelectListItem> Classes { get; set; } = new();
    public List<SelectListItem> Sections { get; set; } = new();
    public List<SelectListItem> Statuses { get; set; } = new();

    // Section 1: Student Main Charges (Fee Schedule)
    public List<StudentFeeSummaryItem> StudentSummaries { get; set; } = new();
    public List<StudentChargeRowViewModel> Charges { get; set; } = new();

    // Section 2: Transaction History
    public List<TransactionHistoryItem> TransactionHistory { get; set; } = new();

    public decimal TotalPreviousUnpaid => StudentSummaries.Sum(s => s.PreviousUnpaidAmount);
    public decimal TotalCurrentBalance => StudentSummaries.Sum(s => s.CurrentMonthBalanceDue);
    public decimal TotalAnnualPending => StudentSummaries.Sum(s => s.AnnualFeeAdded ? s.AnnualFeeBalanceDue : 0m);
    public decimal TotalPurchaseItemsAmount => StudentSummaries.Sum(s => s.PurchaseItemsTotal);
    public decimal TotalOtherChargesAmount => StudentSummaries.Sum(s => s.OtherChargesAmount);
    public decimal TotalRecordedOutstanding => StudentSummaries.Sum(s => s.TotalRecordedBalanceDue);
    public decimal TotalPayableWithCurrent => StudentSummaries.Sum(s => s.TotalPayableWithCurrent);

    public int MissingCurrentFeeCount =>
        StudentSummaries.Count(s => !s.CurrentMonthFeeAdded && s.FeeStructureMonthlyFee > 0m);

    public int MissingAnnualFeeCount =>
        StudentSummaries.Count(s => !s.AnnualFeeAdded && s.FeeStructureAnnualFund > 0m);
}

/// <summary>
/// Used by Create, Edit, Details, and Delete charge pages.
/// </summary>
public class StudentChargeFormViewModel
{
    public StudentCharge Charge { get; set; } = new();
    public Student Student { get; set; } = new();
    public StudentEnrollment? Enrollment { get; set; }

    public string ClassName { get; set; } = "-";
    public string SectionName { get; set; } = "-";
    public string YearName { get; set; } = "-";

    public string? BillingMonthInput { get; set; }

    // Mode for +Charge page: NEW_CHARGE or DISCOUNT_ONLY
    public string ActionMode { get; set; } = "NEW_CHARGE";

    // Actual (Monthly/Annual/Other) fee + Extra charge breakdown
    [Range(0, 10000000)]
    public decimal BaseAmount { get; set; }

    [Range(0, 10000000)]
    public decimal ExtraChargeAmount { get; set; }

    // Fee discount fields (optional on new charge, required on discount-only)
    [Range(0, 10000000)]
    public decimal NewDiscountAmount { get; set; }

    [StringLength(500)]
    public string? NewDiscountReason { get; set; }

    public int? DiscountApprovedBy { get; set; }

    // Target existing charge when applying discount to an existing charge
    public long? TargetChargeId { get; set; }

    // Class FeeStructure reference values for UI display
    public decimal ClassMonthlyFee { get; set; }
    public decimal ClassAnnualFund { get; set; }

    public decimal DiscountAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public decimal BalanceDue { get; set; }

    public bool IsOverdue { get; set; }
    public string Status { get; set; } = "UNPAID";

    public List<PaymentAllocation> Allocations { get; set; } = new();
    public List<FeeDiscount> Discounts { get; set; } = new();

    public List<SelectListItem> Students { get; set; } = new();
    public List<SelectListItem> AcademicYears { get; set; } = new();
    public List<SelectListItem> ChargeTypes { get; set; } = new();
    public List<SelectListItem> Users { get; set; } = new();
    public List<SelectListItem> ExistingUnpaidCharges { get; set; } = new();
}

/// <summary>
/// Used by the Pay page.
/// </summary>
public class RecordPaymentViewModel
{
    public long StudentId { get; set; }

    public string AdmissionNo { get; set; } = string.Empty;
    public string StudentName { get; set; } = string.Empty;
    public string ClassName { get; set; } = "-";
    public string SectionName { get; set; } = "-";
    public string YearName { get; set; } = "-";

    public long? FocusChargeId { get; set; }
    public string? ReturnMonth { get; set; }

    public FeePayment Payment { get; set; } = new();

    public List<StudentChargeRowViewModel> UnpaidCharges { get; set; } = new();

    public decimal TotalPreviousUnpaid { get; set; }
    public decimal TotalCurrentUnpaid { get; set; }
    public decimal TotalBalanceDue { get; set; }

    public bool ApplyLateFeeOnOverdueMonths { get; set; }
    [Range(0, 1000000)]
    public decimal LateFeePerOverdueMonth { get; set; }
    public int LateFeeGraceDays { get; set; }
    public int OverdueMonthlyEligibleCount { get; set; }

    public List<SelectListItem> Users { get; set; } = new();
    public List<SelectListItem> PaymentMethods { get; set; } = new();
}

public class ExtraChargeDisplayItem
{
    public StudentChargeRowViewModel Row { get; set; } = new();
    public decimal ExtraChargeOnlyAmount { get; set; }
    public string ExtraChargeSource { get; set; } = string.Empty;
}

public class ExtraChargesManagementViewModel
{
    public LateFeeSettings Settings { get; set; } = new();
    public List<StudentChargeRowViewModel> OverdueMonthlyCharges { get; set; } = new();
    public List<ExtraChargeDisplayItem> ExtraChargeRecords { get; set; } = new();
}

/// <summary>
/// Separate page model for generating Monthly Fees and/or Annual Funds for
/// All Classes, Specific Class, Specific Section, or Specific Student.
/// </summary>
public class GenerateFeesViewModel
{
    [Required]
    public string FeeType { get; set; } = "MONTHLY_FEE"; // MONTHLY_FEE, ANNUAL_FUND, BOTH

    [Required]
    public string TargetScope { get; set; } = "ALL_CLASSES"; // ALL_CLASSES, CLASS, SECTION, STUDENT

    [Required]
    public int AcademicYearId { get; set; }

    public int? ClassId { get; set; }
    public int? SectionId { get; set; }
    public long? StudentId { get; set; }

    public string? BillingMonthInput { get; set; } = DateTime.Today.ToString("yyyy-MM");

    [Required]
    public DateOnly DueDate { get; set; } =
        new(DateTime.Today.Year, DateTime.Today.Month,
            Math.Min(10, DateTime.DaysInMonth(DateTime.Today.Year, DateTime.Today.Month)));

    [Range(0, 1000000)]
    public decimal? LateFeeExtraCharge { get; set; }

    public List<SelectListItem> AcademicYears { get; set; } = new();
    public List<SelectListItem> Classes { get; set; } = new();
    public List<SelectListItem> Sections { get; set; } = new();
    public List<SelectListItem> Students { get; set; } = new();

    public List<StudentChargeRowViewModel> GeneratedRecords { get; set; } = new();
}

public class FeeChallanLineItem
{
    public long ChargeId { get; set; }
    public string Description { get; set; } = string.Empty;
    public string ChargeType { get; set; } = string.Empty;
    public decimal GrossAmount { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public decimal BalanceDue { get; set; }
}

public class FeeChallanViewModel
{
    public string ChallanNo { get; set; } = string.Empty;
    public DateOnly IssueDate { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public DateOnly? DueDate { get; set; }
    public string BillingMonthLabel { get; set; } = string.Empty;

    public long StudentId { get; set; }
    public long? FocusChargeId { get; set; }
    public string AdmissionNo { get; set; } = string.Empty;
    public string RollNo { get; set; } = string.Empty;
    public string StudentName { get; set; } = string.Empty;
    public string FatherName { get; set; } = string.Empty;
    public string ClassName { get; set; } = "-";
    public string SectionName { get; set; } = "-";
    public string YearName { get; set; } = "-";

    public List<FeeChallanLineItem> Items { get; set; } = new();
    public decimal TotalWithinDueDate => Items.Sum(i => i.BalanceDue);

    public decimal OptionalExtraCharge { get; set; }
    public bool LateFeeAlreadyIncluded { get; set; }
    public bool IncludeExtraCharge => !LateFeeAlreadyIncluded && OptionalExtraCharge > 0m;
    public decimal TotalAfterDueDate => TotalWithinDueDate + (IncludeExtraCharge ? OptionalExtraCharge : 0m);
}

/// <summary>
/// Next academic session setup & fee increase: supports All Classes or Specific Classes,
/// percentage/fixed fee increase, and automatic Annual Fee generation.
/// </summary>
public class NextSessionSetupViewModel
{
    public int SourceAcademicYearId { get; set; }
    public int? TargetAcademicYearId { get; set; }
    public bool CreateNewYear { get; set; }

    [StringLength(20)]
    public string? NewYearName { get; set; }
    public DateOnly NewStartDate { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public DateOnly NewEndDate { get; set; } = DateOnly.FromDateTime(DateTime.Today.AddYears(1).AddDays(-1));
    public bool MarkTargetAsCurrent { get; set; } = true;

    public int? ClassId { get; set; }

    // Explicit All Classes vs Specific Class(es) scope for fee increase & setup
    public string ClassScope { get; set; } = "ALL"; // ALL or SPECIFIC
    public List<int> SelectedClassIds { get; set; } = new();

    // Optional fee increase
    public bool ApplyFeeIncrease { get; set; }
    public string IncreaseMode { get; set; } = "PERCENT"; // PERCENT or FIXED
    [Range(0, 1000000)]
    public decimal IncreaseValue { get; set; }
    public bool IncreaseMonthlyFee { get; set; } = true;
    public bool IncreaseAnnualFund { get; set; } = true;

    // Next session enrollment & auto Annual Fee generation
    public bool PromoteActiveEnrollments { get; set; } = true;
    public bool AutoIncludeAnnualFees { get; set; } = true;
    public DateOnly AnnualFeeDueDate { get; set; } = DateOnly.FromDateTime(DateTime.Today.AddDays(15));

    public List<SelectListItem> AcademicYears { get; set; } = new();
    public List<SelectListItem> Classes { get; set; } = new();
    public List<NextSessionFeePreviewRow> Previews { get; set; } = new();
}

public class NextSessionFeePreviewRow
{
    public int ClassId { get; set; }
    public string ClassName { get; set; } = string.Empty;
    public bool HasDefinedFeeStructure { get; set; }
    public decimal CurrentMonthlyFee { get; set; }
    public decimal RevisedMonthlyFee { get; set; }
    public decimal CurrentAnnualFund { get; set; }
    public decimal RevisedAnnualFund { get; set; }
    public int ActiveStudentCount { get; set; }
}

/// <summary>
/// Purchase items entry inside StudentCharges module.
/// </summary>
public class StudentPurchaseCreateViewModel
{
    [Required]
    public long StudentId { get; set; }

    public int? AcademicYearId { get; set; }

    [Required]
    public string PaymentMethod { get; set; } = "CASH";

    [StringLength(100)]
    public string? ReferenceNo { get; set; }

    public int RecordedBy { get; set; }

    /// <summary>
    /// When true, also posts a PURCHASE charge into student_charges (unpaid on account until paid).
    /// </summary>
    public bool AddAsStudentCharge { get; set; }

    /// <summary>FULL = paid in full now, NONE = not paid (whole amount becomes a due),
    /// PARTIAL = part paid now (the rest becomes a due).</summary>
    public string PaymentStatus { get; set; } = "FULL";

    /// <summary>Amount received at the counter when PaymentStatus = PARTIAL.</summary>
    [Display(Name = "Amount Paid Now (Rs.)")]
    public decimal? AmountPaidNow { get; set; }

    public Dictionary<long, decimal> ProductPrices { get; set; } = new();
    public DateOnly? DueDate { get; set; } = DateOnly.FromDateTime(DateTime.Today.AddDays(10));

    public List<StudentPurchaseLineViewModel> Lines { get; set; } = [new()];

    public List<SelectListItem> Students { get; set; } = new();
    public List<SelectListItem> AcademicYears { get; set; } = new();
    public List<SelectListItem> Products { get; set; } = new();
    public List<SelectListItem> Users { get; set; } = new();
}

public class StudentPurchaseLineViewModel
{
    public long ProductId { get; set; }

    [Range(1, 10000)]
    public int Quantity { get; set; } = 1;
}

public class StudentPurchaseDetailsViewModel
{
    public StudentPurchase Purchase { get; set; } = new();
    public List<StudentPurchaseItem> Items { get; set; } = new();
}

/// <summary>One row in the Purchase Items page.</summary>
public class PurchaseHistoryRowViewModel
{
    public StudentPurchase Purchase { get; set; } = new();
    public string ClassName { get; set; } = "-";
    public string SectionName { get; set; } = "-";
    public string YearName { get; set; } = "-";
    public string PayStatus { get; set; } = "UNPAID";
    public decimal PaidAmount { get; set; }
    public decimal BalanceDue { get; set; }
    public long? RelatedChargeId { get; set; }
}

/// <summary>View model for the standalone Purchase Items page.</summary>
public class PurchaseHistoryViewModel
{
    public long? StudentId { get; set; }
    public int? AcademicYearId { get; set; }
    public int? ClassId { get; set; }
    public int? SectionId { get; set; }
    public string? Search { get; set; }
    public string? StatusFilter { get; set; }
    public string? DateRange { get; set; }
    public string? MonthInput { get; set; }
    public DateOnly? SpecificDate { get; set; }
    public DateOnly? DateFrom { get; set; }
    public DateOnly? DateTo { get; set; }

    public List<SelectListItem> Students { get; set; } = new();
    public List<SelectListItem> AcademicYears { get; set; } = new();
    public List<SelectListItem> Classes { get; set; } = new();
    public List<SelectListItem> Sections { get; set; } = new();

    public List<PurchaseHistoryRowViewModel> Rows { get; set; } = new();

    public decimal TotalAmount => Rows.Sum(r => r.Purchase.TotalAmount);
    public decimal TotalPaid => Rows.Sum(r => r.PaidAmount);
    public decimal TotalDue => Rows.Sum(r => r.BalanceDue);
}

/// <summary>View model for the standalone Transaction History page.</summary>
public class TransactionHistoryViewModel
{
    public long? StudentId { get; set; }
    public int? AcademicYearId { get; set; }
    public int? ClassId { get; set; }
    public int? SectionId { get; set; }
    public string? Search { get; set; }
    public string? Category { get; set; }
    public string? DateRange { get; set; }
    public string? MonthInput { get; set; }
    public DateOnly? SpecificDate { get; set; }
    public DateOnly? DateFrom { get; set; }
    public DateOnly? DateTo { get; set; }

    public List<SelectListItem> Students { get; set; } = new();
    public List<SelectListItem> AcademicYears { get; set; } = new();
    public List<SelectListItem> Classes { get; set; } = new();
    public List<SelectListItem> Sections { get; set; } = new();

    public List<TransactionHistoryItem> History { get; set; } = new();

    public decimal TotalPayments => History.Where(h => h.Category == "PAYMENT").Sum(h => h.Amount);
    public decimal TotalCharges => History.Where(h => h.Category == "CHARGE").Sum(h => h.Amount);
    public decimal TotalDiscounts => History.Where(h => h.Category == "DISCOUNT").Sum(h => h.Amount);
    public decimal TotalPurchases => History.Where(h => h.Category == "PURCHASE").Sum(h => h.Amount);
}
