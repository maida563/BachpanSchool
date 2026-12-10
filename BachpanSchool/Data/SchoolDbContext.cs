using System;
using System.Collections.Generic;
using BachpanSchool.Models;
using Microsoft.EntityFrameworkCore;

namespace BachpanSchool.Data;

public partial class SchoolDbContext : DbContext
{
    public SchoolDbContext(DbContextOptions<SchoolDbContext> options)
        : base(options)
    {
    }

    public virtual DbSet<AcademicYear> AcademicYears { get; set; }

    public virtual DbSet<Assessment> Assessments { get; set; }

    public virtual DbSet<AssessmentResult> AssessmentResults { get; set; }

    public virtual DbSet<AssessmentSubject> AssessmentSubjects { get; set; }

    public virtual DbSet<AuditLog> AuditLogs { get; set; }

    public virtual DbSet<Budget> Budgets { get; set; }

    public virtual DbSet<BudgetCategory> BudgetCategories { get; set; }

    public virtual DbSet<Class> Classes { get; set; }

    public virtual DbSet<DiaryEntry> DiaryEntries { get; set; }

    public virtual DbSet<DiaryStudentRemark> DiaryStudentRemarks { get; set; }

    public virtual DbSet<Expense> Expenses { get; set; }

    public virtual DbSet<FeeDiscount> FeeDiscounts { get; set; }

    public virtual DbSet<FeePayment> FeePayments { get; set; }

    public virtual DbSet<FeeStructure> FeeStructures { get; set; }

    public virtual DbSet<Guardian> Guardians { get; set; }

    public virtual DbSet<InventoryCategory> InventoryCategories { get; set; }

    public virtual DbSet<InventoryTransaction> InventoryTransactions { get; set; }

    public virtual DbSet<NotificationLog> NotificationLogs { get; set; }

    public virtual DbSet<PaymentAllocation> PaymentAllocations { get; set; }

    public virtual DbSet<Product> Products { get; set; }

    public virtual DbSet<Role> Roles { get; set; }

    public virtual DbSet<Section> Sections { get; set; }

    public virtual DbSet<Student> Students { get; set; }

    public virtual DbSet<StudentAttendance> StudentAttendances { get; set; }

    public virtual DbSet<StudentCharge> StudentCharges { get; set; }

    public virtual DbSet<StudentEnrollment> StudentEnrollments { get; set; }

    public virtual DbSet<StudentGuardian> StudentGuardians { get; set; }

    public virtual DbSet<StudentPurchase> StudentPurchases { get; set; }

    public virtual DbSet<StudentPurchaseItem> StudentPurchaseItems { get; set; }

    public virtual DbSet<StudentStatusHistory> StudentStatusHistories { get; set; }

    public virtual DbSet<Subject> Subjects { get; set; }

    public virtual DbSet<ClassSubject> ClassSubjects { get; set; }

    public virtual DbSet<AnnualBudget> AnnualBudgets { get; set; }

    public virtual DbSet<BudgetFund> BudgetFunds { get; set; }

    public virtual DbSet<Teacher> Teachers { get; set; }

    public virtual DbSet<TeacherAssignment> TeacherAssignments { get; set; }

    public virtual DbSet<TeacherAttendance> TeacherAttendances { get; set; }

    public virtual DbSet<TeacherPayroll> TeacherPayrolls { get; set; }

    public virtual DbSet<TeacherStatusHistory> TeacherStatusHistories { get; set; }

    public virtual DbSet<User> Users { get; set; }

    public virtual DbSet<VBudgetUsage> VBudgetUsages { get; set; }

    public virtual DbSet<VInventoryStock> VInventoryStocks { get; set; }

    public virtual DbSet<VLowStock> VLowStocks { get; set; }

    public virtual DbSet<VStudentFeeBalance> VStudentFeeBalances { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AcademicYear>(entity =>
        {
            entity.HasKey(e => e.AcademicYearId).HasName("academic_years_pkey");

            entity.ToTable("academic_years");

            entity.HasIndex(e => e.YearName, "academic_years_year_name_key").IsUnique();

            entity.Property(e => e.AcademicYearId).HasColumnName("academic_year_id");
            entity.Property(e => e.EndDate).HasColumnName("end_date");
            entity.Property(e => e.IsCurrent).HasColumnName("is_current");
            entity.Property(e => e.StartDate).HasColumnName("start_date");
            entity.Property(e => e.YearName)
                .HasMaxLength(20)
                .HasColumnName("year_name");
        });

        modelBuilder.Entity<Assessment>(entity =>
        {
            entity.HasKey(e => e.AssessmentId).HasName("assessments_pkey");

            entity.ToTable("assessments");

            entity.Property(e => e.AssessmentId).HasColumnName("assessment_id");
            entity.Property(e => e.AcademicYearId).HasColumnName("academic_year_id");
            entity.Property(e => e.AssessmentDate)
                .HasColumnType("date")
                .HasDefaultValueSql("CURRENT_DATE")
                .HasColumnName("assessment_date");
            entity.Property(e => e.AssessmentName)
                .HasMaxLength(100)
                .HasColumnName("assessment_name");
            entity.Property(e => e.AssessmentType)
                .HasConversion<string>()
                .HasMaxLength(20)
                .HasColumnName("assessment_type");
            entity.Property(e => e.ClassId).HasColumnName("class_id");
            entity.Property(e => e.SectionId).HasColumnName("section_id");

            entity.HasOne(d => d.AcademicYear).WithMany(p => p.Assessments)
                .HasForeignKey(d => d.AcademicYearId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("assessments_academic_year_id_fkey");

            entity.HasOne(d => d.Class).WithMany(p => p.Assessments)
                .HasForeignKey(d => d.ClassId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("assessments_class_id_fkey");

            entity.HasOne(d => d.Section).WithMany(p => p.Assessments)
                .HasForeignKey(d => d.SectionId)
                .HasConstraintName("assessments_section_id_fkey");
        });

        modelBuilder.Entity<AssessmentResult>(entity =>
        {
            entity.HasKey(e => e.ResultId).HasName("assessment_results_pkey");

            entity.ToTable("assessment_results");

            entity.HasIndex(e => new { e.AssessmentSubjectId, e.StudentId }, "assessment_results_assessment_subject_id_student_id_key").IsUnique();

            entity.Property(e => e.ResultId).HasColumnName("result_id");
            entity.Property(e => e.AssessmentSubjectId).HasColumnName("assessment_subject_id");
            entity.Property(e => e.EnteredAt)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnType("timestamp without time zone")
                .HasColumnName("entered_at");
            entity.Property(e => e.EnteredBy).HasColumnName("entered_by");
            entity.Property(e => e.Grade)
                .HasMaxLength(5)
                .HasColumnName("grade");
            entity.Property(e => e.ObtainedMarks)
                .HasPrecision(8, 2)
                .HasColumnName("obtained_marks");
            entity.Property(e => e.PositionInClass).HasColumnName("position_in_class");
            entity.Property(e => e.StudentId).HasColumnName("student_id");
            entity.Property(e => e.UpdatedAt)
                .HasColumnType("timestamp without time zone")
                .HasColumnName("updated_at");

            entity.HasOne(d => d.AssessmentSubject).WithMany(p => p.AssessmentResults)
                .HasForeignKey(d => d.AssessmentSubjectId)
                .HasConstraintName("assessment_results_assessment_subject_id_fkey");

            entity.HasOne(d => d.EnteredByNavigation).WithMany(p => p.AssessmentResults)
                .HasForeignKey(d => d.EnteredBy)
                .HasConstraintName("assessment_results_entered_by_fkey");

            entity.HasOne(d => d.Student).WithMany(p => p.AssessmentResults)
                .HasForeignKey(d => d.StudentId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("assessment_results_student_id_fkey");
        });

        modelBuilder.Entity<AssessmentSubject>(entity =>
        {
            entity.HasKey(e => e.AssessmentSubjectId).HasName("assessment_subjects_pkey");

            entity.ToTable("assessment_subjects");

            entity.HasIndex(e => new { e.AssessmentId, e.SubjectId }, "assessment_subjects_assessment_id_subject_id_key").IsUnique();

            entity.Property(e => e.AssessmentSubjectId).HasColumnName("assessment_subject_id");
            entity.Property(e => e.AssessmentId).HasColumnName("assessment_id");
            entity.Property(e => e.ClassId).HasColumnName("class_id");
            entity.Property(e => e.SubjectId).HasColumnName("subject_id");
            entity.Property(e => e.TotalMarks)
                .HasPrecision(8, 2)
                .HasColumnName("total_marks");

            entity.HasOne(d => d.Assessment).WithMany(p => p.AssessmentSubjects)
                .HasForeignKey(d => d.AssessmentId)
                .HasConstraintName("assessment_subjects_assessment_id_fkey");

            entity.HasOne(d => d.Class).WithMany()
                .HasForeignKey(d => d.ClassId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(d => d.Subject).WithMany(p => p.AssessmentSubjects)
                .HasForeignKey(d => d.SubjectId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("assessment_subjects_subject_id_fkey");
        });

        modelBuilder.Entity<AuditLog>(entity =>
        {
            entity.HasKey(e => e.AuditId).HasName("audit_log_pkey");

            entity.ToTable("audit_log");

            entity.Property(e => e.AuditId).HasColumnName("audit_id");
            entity.Property(e => e.ActionAt)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnType("timestamp without time zone")
                .HasColumnName("action_at");
            entity.Property(e => e.ActionType)
                .HasMaxLength(50)
                .HasColumnName("action_type");
            entity.Property(e => e.NewValues)
                .HasColumnType("json")
                .HasColumnName("new_values");
            entity.Property(e => e.OldValues)
                .HasColumnType("json")
                .HasColumnName("old_values");
            entity.Property(e => e.RecordId)
                .HasMaxLength(100)
                .HasColumnName("record_id");
            entity.Property(e => e.TableName)
                .HasMaxLength(100)
                .HasColumnName("table_name");
            entity.Property(e => e.UserId).HasColumnName("user_id");

            entity.HasOne(d => d.User).WithMany(p => p.AuditLogs)
                .HasForeignKey(d => d.UserId)
                .HasConstraintName("audit_log_user_id_fkey");
        });

        modelBuilder.Entity<Budget>(entity =>
        {
            entity.HasKey(e => e.BudgetId).HasName("budgets_pkey");

            entity.ToTable("budgets");

            entity.Property(e => e.BudgetId).HasColumnName("budget_id");
            entity.Property(e => e.AcademicYearId).HasColumnName("academic_year_id");
            entity.Property(e => e.AllocatedAmount)
                .HasPrecision(14, 2)
                .HasColumnName("allocated_amount");
            entity.Property(e => e.BudgetCategoryId).HasColumnName("budget_category_id");
            entity.Property(e => e.BudgetName)
                .HasMaxLength(150)
                .HasColumnName("budget_name");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnType("timestamp without time zone")
                .HasColumnName("created_at");
            entity.Property(e => e.CreatedBy).HasColumnName("created_by");

            entity.HasOne(d => d.AcademicYear).WithMany(p => p.Budgets)
                .HasForeignKey(d => d.AcademicYearId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("budgets_academic_year_id_fkey");

            entity.HasOne(d => d.BudgetCategory).WithMany(p => p.Budgets)
                .HasForeignKey(d => d.BudgetCategoryId)
                .HasConstraintName("budgets_budget_category_id_fkey");

            entity.HasOne(d => d.CreatedByNavigation).WithMany(p => p.Budgets)
                .HasForeignKey(d => d.CreatedBy)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("budgets_created_by_fkey");
        });

        modelBuilder.Entity<BudgetCategory>(entity =>
        {
            entity.HasKey(e => e.BudgetCategoryId).HasName("budget_categories_pkey");

            entity.ToTable("budget_categories");

            entity.HasIndex(e => e.CategoryName, "budget_categories_category_name_key").IsUnique();

            entity.Property(e => e.BudgetCategoryId).HasColumnName("budget_category_id");
            entity.Property(e => e.CategoryName)
                .HasMaxLength(100)
                .HasColumnName("category_name");
        });

        modelBuilder.Entity<Class>(entity =>
        {
            entity.HasKey(e => e.ClassId).HasName("classes_pkey");

            entity.ToTable("classes");

            entity.HasIndex(e => e.ClassName, "classes_class_name_key").IsUnique();

            entity.Property(e => e.ClassId).HasColumnName("class_id");
            entity.Property(e => e.ClassName)
                .HasMaxLength(30)
                .HasColumnName("class_name");
            entity.Property(e => e.DisplayOrder).HasColumnName("display_order");
        });

        modelBuilder.Entity<DiaryEntry>(entity =>
        {
            entity.HasKey(e => e.DiaryEntryId).HasName("diary_entries_pkey");

            entity.ToTable("diary_entries");

            entity.HasIndex(e => new { e.DiaryDate, e.ClassId, e.SectionId }, "idx_diary_date_class");

            entity.Property(e => e.DiaryEntryId).HasColumnName("diary_entry_id");
            entity.Property(e => e.AcademicYearId).HasColumnName("academic_year_id");
            entity.Property(e => e.Announcement).HasColumnName("announcement");
            entity.Property(e => e.ClassId).HasColumnName("class_id");
            entity.Property(e => e.Classwork).HasColumnName("classwork");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnType("timestamp without time zone")
                .HasColumnName("created_at");
            entity.Property(e => e.DiaryDate).HasColumnName("diary_date");
            entity.Property(e => e.Homework).HasColumnName("homework");
            entity.Property(e => e.SectionId).HasColumnName("section_id");
            entity.Property(e => e.SubjectId).HasColumnName("subject_id");
            entity.Property(e => e.TeacherId).HasColumnName("teacher_id");
            entity.Property(e => e.UpdatedAt)
                .HasColumnType("timestamp without time zone")
                .HasColumnName("updated_at");

            entity.HasOne(d => d.AcademicYear).WithMany(p => p.DiaryEntries)
                .HasForeignKey(d => d.AcademicYearId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("diary_entries_academic_year_id_fkey");

            entity.HasOne(d => d.Class).WithMany(p => p.DiaryEntries)
                .HasForeignKey(d => d.ClassId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("diary_entries_class_id_fkey");

            entity.HasOne(d => d.Section).WithMany(p => p.DiaryEntries)
                .HasForeignKey(d => d.SectionId)
                .HasConstraintName("diary_entries_section_id_fkey");

            entity.HasOne(d => d.Subject).WithMany(p => p.DiaryEntries)
                .HasForeignKey(d => d.SubjectId)
                .HasConstraintName("diary_entries_subject_id_fkey");

            entity.HasOne(d => d.Teacher).WithMany(p => p.DiaryEntries)
                .HasForeignKey(d => d.TeacherId)
                .HasConstraintName("diary_entries_teacher_id_fkey");
        });

        modelBuilder.Entity<DiaryStudentRemark>(entity =>
        {
            entity.HasKey(e => e.DiaryRemarkId).HasName("diary_student_remarks_pkey");

            entity.ToTable("diary_student_remarks");

            entity.HasIndex(e => new { e.DiaryEntryId, e.StudentId }, "diary_student_remarks_diary_entry_id_student_id_key").IsUnique();

            entity.Property(e => e.DiaryRemarkId).HasColumnName("diary_remark_id");
            entity.Property(e => e.DiaryEntryId).HasColumnName("diary_entry_id");
            entity.Property(e => e.Remarks).HasColumnName("remarks");
            entity.Property(e => e.StudentId).HasColumnName("student_id");

            entity.HasOne(d => d.DiaryEntry).WithMany(p => p.DiaryStudentRemarks)
                .HasForeignKey(d => d.DiaryEntryId)
                .HasConstraintName("diary_student_remarks_diary_entry_id_fkey");

            entity.HasOne(d => d.Student).WithMany(p => p.DiaryStudentRemarks)
                .HasForeignKey(d => d.StudentId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("diary_student_remarks_student_id_fkey");
        });

        modelBuilder.Entity<Expense>(entity =>
        {
            entity.HasKey(e => e.ExpenseId).HasName("expenses_pkey");

            entity.ToTable("expenses");

            entity.Property(e => e.ExpenseId).HasColumnName("expense_id");
            entity.Property(e => e.AcademicYearId).HasColumnName("academic_year_id");
            entity.Property(e => e.Amount)
                .HasPrecision(14, 2)
                .HasColumnName("amount");
            entity.Property(e => e.BudgetCategoryId).HasColumnName("budget_category_id");
            entity.Property(e => e.BudgetId).HasColumnName("budget_id");
            entity.Property(e => e.Description)
                .HasMaxLength(500)
                .HasColumnName("description");
            entity.Property(e => e.ExpenseDate).HasColumnName("expense_date");
            entity.Property(e => e.RecordedBy).HasColumnName("recorded_by");

            entity.HasOne(d => d.AcademicYear).WithMany(p => p.Expenses)
                .HasForeignKey(d => d.AcademicYearId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("expenses_academic_year_id_fkey");

            entity.HasOne(d => d.BudgetCategory).WithMany(p => p.Expenses)
                .HasForeignKey(d => d.BudgetCategoryId)
                .HasConstraintName("expenses_budget_category_id_fkey");

            entity.HasOne(d => d.Budget).WithMany(p => p.Expenses)
                .HasForeignKey(d => d.BudgetId)
                .HasConstraintName("expenses_budget_id_fkey");

            entity.HasOne(d => d.RecordedByNavigation).WithMany(p => p.Expenses)
                .HasForeignKey(d => d.RecordedBy)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("expenses_recorded_by_fkey");
        });

        modelBuilder.Entity<FeeDiscount>(entity =>
        {
            entity.HasKey(e => e.DiscountId).HasName("fee_discounts_pkey");

            entity.ToTable("fee_discounts");

            entity.Property(e => e.DiscountId).HasColumnName("discount_id");
            entity.Property(e => e.ApprovedAt)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnType("timestamp without time zone")
                .HasColumnName("approved_at");
            entity.Property(e => e.ApprovedBy).HasColumnName("approved_by");
            entity.Property(e => e.ChargeId).HasColumnName("charge_id");
            entity.Property(e => e.DiscountAmount)
                .HasPrecision(12, 2)
                .HasColumnName("discount_amount");
            entity.Property(e => e.Reason)
                .HasMaxLength(500)
                .HasColumnName("reason");

            entity.HasOne(d => d.ApprovedByNavigation).WithMany(p => p.FeeDiscounts)
                .HasForeignKey(d => d.ApprovedBy)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fee_discounts_approved_by_fkey");

            entity.HasOne(d => d.Charge).WithMany(p => p.FeeDiscounts)
                .HasForeignKey(d => d.ChargeId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fee_discounts_charge_id_fkey");
        });

        modelBuilder.Entity<FeePayment>(entity =>
        {
            entity.HasKey(e => e.PaymentId).HasName("fee_payments_pkey");

            entity.ToTable("fee_payments");

            entity.Property(e => e.PaymentId).HasColumnName("payment_id");
            entity.Property(e => e.Amount)
                .HasPrecision(12, 2)
                .HasColumnName("amount");
            entity.Property(e => e.PaymentDate).HasColumnName("payment_date");
            entity.Property(e => e.PaymentMethod)
                .HasMaxLength(6)
                .HasDefaultValueSql("'CASH'::character varying")
                .HasColumnName("payment_method");
            entity.Property(e => e.ReceivedBy).HasColumnName("received_by");
            entity.Property(e => e.ReferenceNo)
                .HasMaxLength(100)
                .HasColumnName("reference_no");
            entity.Property(e => e.Remarks)
                .HasMaxLength(500)
                .HasColumnName("remarks");
            entity.Property(e => e.StudentId).HasColumnName("student_id");

            entity.HasOne(d => d.ReceivedByNavigation).WithMany(p => p.FeePayments)
                .HasForeignKey(d => d.ReceivedBy)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fee_payments_received_by_fkey");

            entity.HasOne(d => d.Student).WithMany(p => p.FeePayments)
                .HasForeignKey(d => d.StudentId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fee_payments_student_id_fkey");
        });

        modelBuilder.Entity<FeeStructure>(entity =>
        {
            entity.HasKey(e => e.FeeStructureId).HasName("fee_structures_pkey");

            entity.ToTable("fee_structures");

            entity.HasIndex(e => new { e.AcademicYearId, e.ClassId }, "fee_structures_academic_year_id_class_id_key").IsUnique();

            entity.Property(e => e.FeeStructureId).HasColumnName("fee_structure_id");
            entity.Property(e => e.AcademicYearId).HasColumnName("academic_year_id");
            entity.Property(e => e.AnnualFund)
                .HasPrecision(12, 2)
                .HasColumnName("annual_fund");
            entity.Property(e => e.ClassId).HasColumnName("class_id");
            entity.Property(e => e.EffectiveFrom).HasColumnName("effective_from");
            entity.Property(e => e.EffectiveTo).HasColumnName("effective_to");
            entity.Property(e => e.MonthlyFee)
                .HasPrecision(12, 2)
                .HasColumnName("monthly_fee");

            entity.HasOne(d => d.AcademicYear).WithMany(p => p.FeeStructures)
                .HasForeignKey(d => d.AcademicYearId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fee_structures_academic_year_id_fkey");

            entity.HasOne(d => d.Class).WithMany(p => p.FeeStructures)
                .HasForeignKey(d => d.ClassId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fee_structures_class_id_fkey");
        });

        modelBuilder.Entity<Guardian>(entity =>
        {
            entity.HasKey(e => e.GuardianId).HasName("guardians_pkey");

            entity.ToTable("guardians");

            entity.Property(e => e.GuardianId).HasColumnName("guardian_id");
            entity.Property(e => e.Address)
                .HasMaxLength(500)
                .HasColumnName("address");
            entity.Property(e => e.Cnic)
                .HasMaxLength(30)
                .HasColumnName("cnic");
            entity.Property(e => e.GuardianName)
                .HasMaxLength(150)
                .HasColumnName("guardian_name");
            entity.Property(e => e.Phone)
                .HasMaxLength(30)
                .HasColumnName("phone");
            entity.Property(e => e.RelationshipDefault)
                .HasMaxLength(30)
                .HasColumnName("relationship_default");
            entity.Property(e => e.WhatsappNumber)
                .HasMaxLength(30)
                .HasColumnName("whatsapp_number");
        });

        modelBuilder.Entity<InventoryCategory>(entity =>
        {
            entity.HasKey(e => e.CategoryId).HasName("inventory_categories_pkey");

            entity.ToTable("inventory_categories");

            entity.HasIndex(e => e.CategoryName, "inventory_categories_category_name_key").IsUnique();

            entity.Property(e => e.CategoryId).HasColumnName("category_id");
            entity.Property(e => e.CategoryName)
                .HasMaxLength(50)
                .HasColumnName("category_name");
        });

        modelBuilder.Entity<InventoryTransaction>(entity =>
        {
            entity.HasKey(e => e.InventoryTransactionId).HasName("inventory_transactions_pkey");

            entity.ToTable("inventory_transactions");

            entity.Property(e => e.InventoryTransactionId).HasColumnName("inventory_transaction_id");
            entity.Property(e => e.Description)
                .HasMaxLength(500)
                .HasColumnName("description");
            entity.Property(e => e.ProductId).HasColumnName("product_id");
            entity.Property(e => e.Quantity).HasColumnName("quantity");
            entity.Property(e => e.RecordedBy).HasColumnName("recorded_by");
            entity.Property(e => e.StudentId).HasColumnName("student_id");
            entity.Property(e => e.TransactionDate)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnType("timestamp without time zone")
                .HasColumnName("transaction_date");
            entity.Property(e => e.TransactionType)
                .HasMaxLength(10)
                .HasColumnName("transaction_type");
            entity.Property(e => e.UnitCost)
                .HasPrecision(12, 2)
                .HasColumnName("unit_cost");

            entity.HasOne(d => d.Product).WithMany(p => p.InventoryTransactions)
                .HasForeignKey(d => d.ProductId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("inventory_transactions_product_id_fkey");

            entity.HasOne(d => d.RecordedByNavigation).WithMany(p => p.InventoryTransactions)
                .HasForeignKey(d => d.RecordedBy)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("inventory_transactions_recorded_by_fkey");

            entity.HasOne(d => d.Student).WithMany(p => p.InventoryTransactions)
                .HasForeignKey(d => d.StudentId)
                .HasConstraintName("inventory_transactions_student_id_fkey");
        });

        modelBuilder.Entity<NotificationLog>(entity =>
        {
            entity.HasKey(e => e.NotificationId).HasName("notification_log_pkey");

            entity.ToTable("notification_log");

            entity.Property(e => e.NotificationId).HasColumnName("notification_id");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnType("timestamp without time zone")
                .HasColumnName("created_at");
            entity.Property(e => e.ErrorMessage)
                .HasMaxLength(500)
                .HasColumnName("error_message");
            entity.Property(e => e.GuardianId).HasColumnName("guardian_id");
            entity.Property(e => e.Message).HasColumnName("message");
            entity.Property(e => e.NotificationType)
                .HasMaxLength(20)
                .HasColumnName("notification_type");
            entity.Property(e => e.ReferenceId).HasColumnName("reference_id");
            entity.Property(e => e.SentAt)
                .HasColumnType("timestamp without time zone")
                .HasColumnName("sent_at");
            entity.Property(e => e.Status)
                .HasMaxLength(7)
                .HasDefaultValueSql("'PENDING'::character varying")
                .HasColumnName("status");
            entity.Property(e => e.StudentId).HasColumnName("student_id");
            entity.Property(e => e.WhatsappNumber)
                .HasMaxLength(30)
                .HasColumnName("whatsapp_number");

            entity.HasOne(d => d.Guardian).WithMany(p => p.NotificationLogs)
                .HasForeignKey(d => d.GuardianId)
                .HasConstraintName("notification_log_guardian_id_fkey");

            entity.HasOne(d => d.Student).WithMany(p => p.NotificationLogs)
                .HasForeignKey(d => d.StudentId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("notification_log_student_id_fkey");
        });

        modelBuilder.Entity<PaymentAllocation>(entity =>
        {
            entity.HasKey(e => e.AllocationId).HasName("payment_allocations_pkey");

            entity.ToTable("payment_allocations");

            entity.HasIndex(e => new { e.PaymentId, e.ChargeId }, "payment_allocations_payment_id_charge_id_key").IsUnique();

            entity.Property(e => e.AllocationId).HasColumnName("allocation_id");
            entity.Property(e => e.AllocatedAmount)
                .HasPrecision(12, 2)
                .HasColumnName("allocated_amount");
            entity.Property(e => e.ChargeId).HasColumnName("charge_id");
            entity.Property(e => e.PaymentId).HasColumnName("payment_id");

            entity.HasOne(d => d.Charge).WithMany(p => p.PaymentAllocations)
                .HasForeignKey(d => d.ChargeId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("payment_allocations_charge_id_fkey");

            entity.HasOne(d => d.Payment).WithMany(p => p.PaymentAllocations)
                .HasForeignKey(d => d.PaymentId)
                .HasConstraintName("payment_allocations_payment_id_fkey");
        });

        modelBuilder.Entity<Product>(entity =>
        {
            entity.HasKey(e => e.ProductId).HasName("products_pkey");

            entity.ToTable("products");

            entity.Property(e => e.ProductId).HasColumnName("product_id");
            entity.Property(e => e.CategoryId).HasColumnName("category_id");
            entity.Property(e => e.ClassId).HasColumnName("class_id");
            entity.Property(e => e.Gender)
                .HasMaxLength(6)
                .HasColumnName("gender");
            entity.Property(e => e.IsActive)
                .HasDefaultValue(true)
                .HasColumnName("is_active");
            entity.Property(e => e.ProductName)
                .HasMaxLength(150)
                .HasColumnName("product_name");
            entity.Property(e => e.ReorderLevel).HasColumnName("reorder_level");
            entity.Property(e => e.SalePrice)
                .HasPrecision(12, 2)
                .HasColumnName("sale_price");
            entity.Property(e => e.Size)
                .HasMaxLength(30)
                .HasColumnName("size");
            entity.Property(e => e.SubjectId).HasColumnName("subject_id");

            entity.HasOne(d => d.Category).WithMany(p => p.Products)
                .HasForeignKey(d => d.CategoryId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("products_category_id_fkey");

            entity.HasOne(d => d.Class).WithMany(p => p.Products)
                .HasForeignKey(d => d.ClassId)
                .HasConstraintName("products_class_id_fkey");

            entity.HasOne(d => d.Subject).WithMany(p => p.Products)
                .HasForeignKey(d => d.SubjectId)
                .HasConstraintName("products_subject_id_fkey");
        });

        modelBuilder.Entity<Role>(entity =>
        {
            entity.HasKey(e => e.RoleId).HasName("roles_pkey");

            entity.ToTable("roles");

            entity.HasIndex(e => e.RoleName, "roles_role_name_key").IsUnique();

            entity.Property(e => e.RoleId).HasColumnName("role_id");
            entity.Property(e => e.RoleName)
                .HasMaxLength(30)
                .HasColumnName("role_name");
        });

        modelBuilder.Entity<Section>(entity =>
        {
            entity.HasKey(e => e.SectionId).HasName("sections_pkey");

            entity.ToTable("sections");

            entity.HasIndex(e => new { e.ClassId, e.SectionName }, "sections_class_id_section_name_key").IsUnique();

            entity.Property(e => e.SectionId).HasColumnName("section_id");
            entity.Property(e => e.ClassId).HasColumnName("class_id");
            entity.Property(e => e.IsActive)
                .HasDefaultValue(true)
                .HasColumnName("is_active");
            entity.Property(e => e.SectionName)
                .HasMaxLength(30)
                .HasColumnName("section_name");

            entity.HasOne(d => d.Class).WithMany(p => p.Sections)
                .HasForeignKey(d => d.ClassId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("sections_class_id_fkey");
        });

        modelBuilder.Entity<Student>(entity =>
        {
            entity.HasKey(e => e.StudentId).HasName("students_pkey");

            entity.ToTable("students");

            entity.HasIndex(e => e.StudentName, "idx_student_name");

            entity.HasIndex(e => e.AdmissionNo, "students_admission_no_key").IsUnique();

            entity.HasIndex(e => e.CnicBform, "students_cnic_bform_key").IsUnique();

            entity.HasIndex(e => e.RollNo, "students_roll_no_key").IsUnique();

            entity.Property(e => e.StudentId).HasColumnName("student_id");
            entity.Property(e => e.Address)
                .HasMaxLength(500)
                .HasColumnName("address");
            entity.Property(e => e.AdmissionNo)
                .HasMaxLength(30)
                .HasColumnName("admission_no");
            entity.Property(e => e.CnicBform)
                .HasMaxLength(30)
                .HasColumnName("cnic_bform");
            entity.Property(e => e.RollNo)
            .HasColumnName("roll_no");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnType("timestamp without time zone")
                .HasColumnName("created_at");
            entity.Property(e => e.CurrentStatus)
                .HasMaxLength(11)
                .HasDefaultValueSql("'ACTIVE'::character varying")
                .HasColumnName("current_status");
            entity.Property(e => e.DateOfBirth).HasColumnName("date_of_birth");
            entity.Property(e => e.FatherName)
                .HasMaxLength(150)
                .HasColumnName("father_name");
            entity.Property(e => e.Gender)
                .HasMaxLength(15)
                .HasColumnName("gender");
            entity.Property(e => e.Phone)
                .HasMaxLength(30)
                .HasColumnName("phone");
            entity.Property(e => e.RollNo)
                .HasMaxLength(30)
                .HasColumnName("roll_no");
            entity.Property(e => e.StudentName)
                .HasMaxLength(150)
                .HasColumnName("student_name");
            entity.Property(e => e.WhatsappNumber)
                .HasMaxLength(30)
                .HasColumnName("whatsapp_number");
        });

        modelBuilder.Entity<StudentAttendance>(entity =>
        {
            entity.HasKey(e => e.AttendanceId).HasName("student_attendance_pkey");

            entity.ToTable("student_attendance");

            entity.HasIndex(e => new { e.EnrollmentId, e.AttendanceDate }, "student_attendance_enrollment_id_attendance_date_key").IsUnique();

            entity.Property(e => e.AttendanceId).HasColumnName("attendance_id");
            entity.Property(e => e.AttendanceDate).HasColumnName("attendance_date");
            entity.Property(e => e.EnrollmentId).HasColumnName("enrollment_id");
            entity.Property(e => e.RecordedAt)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnType("timestamp without time zone")
                .HasColumnName("recorded_at");
            entity.Property(e => e.RecordedBy).HasColumnName("recorded_by");
            entity.Property(e => e.Remarks)
                .HasMaxLength(255)
                .HasColumnName("remarks");
            entity.Property(e => e.Status)
                .HasMaxLength(7)
                .HasColumnName("status");

            entity.HasOne(d => d.Enrollment).WithMany(p => p.StudentAttendances)
                .HasForeignKey(d => d.EnrollmentId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("student_attendance_enrollment_id_fkey");

            entity.HasOne(d => d.RecordedByNavigation).WithMany(p => p.StudentAttendances)
                .HasForeignKey(d => d.RecordedBy)
                .HasConstraintName("student_attendance_recorded_by_fkey");
        });

        modelBuilder.Entity<StudentCharge>(entity =>
        {
            entity.HasKey(e => e.ChargeId).HasName("student_charges_pkey");

            entity.ToTable("student_charges");

            entity.Property(e => e.ChargeId).HasColumnName("charge_id");
            entity.Property(e => e.AcademicYearId).HasColumnName("academic_year_id");
            entity.Property(e => e.Amount)
                .HasPrecision(12, 2)
                .HasColumnName("amount");
            entity.Property(e => e.ChargeMonth).HasColumnName("charge_month");
            entity.Property(e => e.ChargeType)
                .HasMaxLength(11)
                .HasColumnName("charge_type");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnType("timestamp without time zone")
                .HasColumnName("created_at");
            entity.Property(e => e.Description)
                .HasMaxLength(255)
                .HasColumnName("description");
            entity.Property(e => e.DueDate).HasColumnName("due_date");
            entity.Property(e => e.EnrollmentId).HasColumnName("enrollment_id");
            entity.Property(e => e.StudentId).HasColumnName("student_id");

            entity.HasOne(d => d.AcademicYear).WithMany(p => p.StudentCharges)
                .HasForeignKey(d => d.AcademicYearId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("student_charges_academic_year_id_fkey");

            entity.HasOne(d => d.Enrollment).WithMany(p => p.StudentCharges)
                .HasForeignKey(d => d.EnrollmentId)
                .HasConstraintName("student_charges_enrollment_id_fkey");

            entity.HasOne(d => d.Student).WithMany(p => p.StudentCharges)
                .HasForeignKey(d => d.StudentId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("student_charges_student_id_fkey");
        });

        modelBuilder.Entity<StudentEnrollment>(entity =>
        {
            entity.HasKey(e => e.EnrollmentId).HasName("student_enrollments_pkey");

            entity.ToTable("student_enrollments");

            entity.HasIndex(e => new { e.StudentId, e.AcademicYearId }, "student_enrollments_student_id_academic_year_id_key").IsUnique();

            entity.Property(e => e.EnrollmentId).HasColumnName("enrollment_id");
            entity.Property(e => e.AcademicYearId).HasColumnName("academic_year_id");
            entity.Property(e => e.ClassId).HasColumnName("class_id");
            entity.Property(e => e.EnrollmentDate).HasColumnName("enrollment_date");
            entity.Property(e => e.LeavingDate).HasColumnName("leaving_date");
            entity.Property(e => e.SectionId).HasColumnName("section_id");
            entity.Property(e => e.Status)
                .HasMaxLength(11)
                .HasDefaultValueSql("'ACTIVE'::character varying")
                .HasColumnName("status");
            entity.Property(e => e.StudentId).HasColumnName("student_id");
            entity.Property(e => e.RollNo)
            .HasColumnName("roll_no");

            entity.HasOne(d => d.AcademicYear).WithMany(p => p.StudentEnrollments)
                .HasForeignKey(d => d.AcademicYearId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("student_enrollments_academic_year_id_fkey");

            entity.HasOne(d => d.Class).WithMany(p => p.StudentEnrollments)
                .HasForeignKey(d => d.ClassId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("student_enrollments_class_id_fkey");

            entity.HasOne(d => d.Section).WithMany(p => p.StudentEnrollments)
                .HasForeignKey(d => d.SectionId)
                .HasConstraintName("student_enrollments_section_id_fkey");

            entity.HasOne(d => d.Student).WithMany(p => p.StudentEnrollments)
                .HasForeignKey(d => d.StudentId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("student_enrollments_student_id_fkey");
        });

        modelBuilder.Entity<StudentGuardian>(entity =>
        {
            entity.HasKey(e => new { e.StudentId, e.GuardianId }).HasName("student_guardians_pkey");

            entity.ToTable("student_guardians");

            entity.Property(e => e.StudentId).HasColumnName("student_id");
            entity.Property(e => e.GuardianId).HasColumnName("guardian_id");
            entity.Property(e => e.CanReceiveWhatsapp)
                .HasDefaultValue(true)
                .HasColumnName("can_receive_whatsapp");
            entity.Property(e => e.IsPrimary).HasColumnName("is_primary");
            entity.Property(e => e.Relationship)
                .HasMaxLength(30)
                .HasColumnName("relationship");

            entity.HasOne(d => d.Guardian).WithMany(p => p.StudentGuardians)
                .HasForeignKey(d => d.GuardianId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("student_guardians_guardian_id_fkey");

            entity.HasOne(d => d.Student).WithMany(p => p.StudentGuardians)
                .HasForeignKey(d => d.StudentId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("student_guardians_student_id_fkey");
        });

        modelBuilder.Entity<StudentPurchase>(entity =>
        {
            entity.HasKey(e => e.PurchaseId).HasName("student_purchases_pkey");

            entity.ToTable("student_purchases");

            entity.Property(e => e.PurchaseId).HasColumnName("purchase_id");
            entity.Property(e => e.PaymentMethod)
                .HasMaxLength(6)
                .HasDefaultValueSql("'CASH'::character varying")
                .HasColumnName("payment_method");
            entity.Property(e => e.PurchaseDate)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnType("timestamp without time zone")
                .HasColumnName("purchase_date");
            entity.Property(e => e.RecordedBy).HasColumnName("recorded_by");
            entity.Property(e => e.ReferenceNo)
                .HasMaxLength(100)
                .HasColumnName("reference_no");
            entity.Property(e => e.StudentId).HasColumnName("student_id");
            entity.Property(e => e.TotalAmount)
                .HasPrecision(12, 2)
                .HasColumnName("total_amount");

            entity.HasOne(d => d.RecordedByNavigation).WithMany(p => p.StudentPurchases)
                .HasForeignKey(d => d.RecordedBy)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("student_purchases_recorded_by_fkey");

            entity.HasOne(d => d.Student).WithMany(p => p.StudentPurchases)
                .HasForeignKey(d => d.StudentId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("student_purchases_student_id_fkey");
        });

        modelBuilder.Entity<StudentPurchaseItem>(entity =>
        {
            entity.HasKey(e => e.PurchaseItemId).HasName("student_purchase_items_pkey");

            entity.ToTable("student_purchase_items");

            entity.Property(e => e.PurchaseItemId).HasColumnName("purchase_item_id");
            entity.Property(e => e.ProductId).HasColumnName("product_id");
            entity.Property(e => e.PurchaseId).HasColumnName("purchase_id");
            entity.Property(e => e.Quantity).HasColumnName("quantity");
            entity.Property(e => e.UnitPrice)
                .HasPrecision(12, 2)
                .HasColumnName("unit_price");

            entity.HasOne(d => d.Product).WithMany(p => p.StudentPurchaseItems)
                .HasForeignKey(d => d.ProductId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("student_purchase_items_product_id_fkey");

            entity.HasOne(d => d.Purchase).WithMany(p => p.StudentPurchaseItems)
                .HasForeignKey(d => d.PurchaseId)
                .HasConstraintName("student_purchase_items_purchase_id_fkey");
        });

        modelBuilder.Entity<StudentStatusHistory>(entity =>
        {
            entity.HasKey(e => e.StatusHistoryId).HasName("student_status_history_pkey");

            entity.ToTable("student_status_history");

            entity.Property(e => e.StatusHistoryId).HasColumnName("status_history_id");
            entity.Property(e => e.NewStatus)
                .HasMaxLength(30)
                .HasColumnName("new_status");
            entity.Property(e => e.OldStatus)
                .HasMaxLength(30)
                .HasColumnName("old_status");
            entity.Property(e => e.Reason)
                .HasMaxLength(500)
                .HasColumnName("reason");
            entity.Property(e => e.RecordedBy).HasColumnName("recorded_by");
            entity.Property(e => e.StatusDate).HasColumnName("status_date");
            entity.Property(e => e.StudentId).HasColumnName("student_id");

            entity.HasOne(d => d.RecordedByNavigation).WithMany(p => p.StudentStatusHistories)
                .HasForeignKey(d => d.RecordedBy)
                .HasConstraintName("student_status_history_recorded_by_fkey");

            entity.HasOne(d => d.Student).WithMany(p => p.StudentStatusHistories)
                .HasForeignKey(d => d.StudentId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("student_status_history_student_id_fkey");
        });

        modelBuilder.Entity<BudgetFund>(entity =>
        {
            entity.HasKey(e => e.FundId).HasName("budget_funds_pkey");
            entity.ToTable("budget_funds");
            entity.Property(e => e.FundId).HasColumnName("fund_id");
            entity.Property(e => e.AcademicYearId).HasColumnName("academic_year_id");
            entity.Property(e => e.FundDate).HasColumnName("fund_date");
            entity.Property(e => e.Source).HasMaxLength(100).HasColumnName("source");
            entity.Property(e => e.Amount).HasPrecision(14, 2).HasColumnName("amount");
            entity.Property(e => e.Description).HasMaxLength(300).HasColumnName("description");
            entity.Property(e => e.RecordedBy).HasColumnName("recorded_by");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnType("timestamp without time zone")
                .HasColumnName("created_at");
            entity.HasOne(d => d.AcademicYear).WithMany().HasForeignKey(d => d.AcademicYearId);
        });

        modelBuilder.Entity<AnnualBudget>(entity =>
        {
            entity.HasKey(e => e.AcademicYearId).HasName("annual_budgets_pkey");
            entity.ToTable("annual_budgets");

            entity.Property(e => e.AcademicYearId).ValueGeneratedNever().HasColumnName("academic_year_id");
            entity.Property(e => e.TotalAmount).HasPrecision(14, 2).HasColumnName("total_amount");
            entity.Property(e => e.Notes).HasMaxLength(300).HasColumnName("notes");
            entity.Property(e => e.SetBy).HasColumnName("set_by");
            entity.Property(e => e.SetAt)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnType("timestamp without time zone")
                .HasColumnName("set_at");

            entity.HasOne(d => d.AcademicYear).WithMany()
                .HasForeignKey(d => d.AcademicYearId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(d => d.SetByNavigation).WithMany()
                .HasForeignKey(d => d.SetBy)
                .OnDelete(DeleteBehavior.ClientSetNull);
        });

        modelBuilder.Entity<ClassSubject>(entity =>
        {
            entity.HasKey(e => e.ClassSubjectId).HasName("class_subjects_pkey");
            entity.ToTable("class_subjects");
            entity.HasIndex(e => new { e.ClassId, e.SubjectId }, "uq_class_subject").IsUnique();

            entity.Property(e => e.ClassSubjectId).HasColumnName("class_subject_id");
            entity.Property(e => e.ClassId).HasColumnName("class_id");
            entity.Property(e => e.SubjectId).HasColumnName("subject_id");
            entity.Property(e => e.IsCompulsory).HasColumnName("is_compulsory");
            entity.Property(e => e.IsActive).HasColumnName("is_active");

            entity.HasOne(d => d.Class).WithMany()
                .HasForeignKey(d => d.ClassId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(d => d.Subject).WithMany()
                .HasForeignKey(d => d.SubjectId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Subject>(entity =>
        {
            entity.HasKey(e => e.SubjectId).HasName("subjects_pkey");

            entity.ToTable("subjects");

            entity.HasIndex(e => e.SubjectName, "subjects_subject_name_key").IsUnique();

            entity.Property(e => e.SubjectId).HasColumnName("subject_id");
            entity.Property(e => e.IsActive)
                .HasDefaultValue(true)
                .HasColumnName("is_active");
            entity.Property(e => e.SubjectName)
                .HasMaxLength(100)
                .HasColumnName("subject_name");
        });

        modelBuilder.Entity<Teacher>(entity =>
        {
            entity.HasKey(e => e.TeacherId).HasName("teachers_pkey");

            entity.ToTable("teachers");

            entity.HasIndex(e => e.Cnic, "teachers_cnic_key").IsUnique();

            entity.HasIndex(e => e.TeacherCode, "teachers_teacher_code_key").IsUnique();

            entity.Property(e => e.TeacherId).HasColumnName("teacher_id");
            entity.Property(e => e.Address)
                .HasMaxLength(500)
                .HasColumnName("address");
            entity.Property(e => e.AttendanceBonus)
                .HasPrecision(12, 2)
                .HasColumnName("attendance_bonus");
            entity.Property(e => e.Cnic)
                .HasMaxLength(30)
                .HasColumnName("cnic");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnType("timestamp without time zone")
                .HasColumnName("created_at");
            entity.Property(e => e.CurrentStatus)
                .HasMaxLength(10)
                .HasDefaultValueSql("'ACTIVE'::character varying")
                .HasColumnName("current_status");
            entity.Property(e => e.FatherName)
                .HasMaxLength(150)
                .HasColumnName("father_name");
            entity.Property(e => e.JoiningDate).HasColumnName("joining_date");
            entity.Property(e => e.MonthlySalary)
                .HasPrecision(12, 2)
                .HasColumnName("monthly_salary");
            entity.Property(e => e.Phone)
                .HasMaxLength(30)
                .HasColumnName("phone");
            entity.Property(e => e.ResignationPenalty)
                .HasPrecision(12, 2)
                .HasColumnName("resignation_penalty");
            entity.Property(e => e.TeacherCode)
                .HasMaxLength(30)
                .HasColumnName("teacher_code");
            entity.Property(e => e.TeacherName)
                .HasMaxLength(150)
                .HasColumnName("teacher_name");
        });

        modelBuilder.Entity<TeacherAssignment>(entity =>
        {
            entity.HasKey(e => e.AssignmentId).HasName("teacher_assignments_pkey");

            entity.ToTable("teacher_assignments");

            entity.HasIndex(e => new { e.TeacherId, e.AcademicYearId }, "idx_teacher_assignment");

            entity.Property(e => e.AssignmentId).HasColumnName("assignment_id");
            entity.Property(e => e.AcademicYearId).HasColumnName("academic_year_id");
            entity.Property(e => e.ClassId).HasColumnName("class_id");
            entity.Property(e => e.EndDate).HasColumnName("end_date");
            entity.Property(e => e.SectionId).HasColumnName("section_id");
            entity.Property(e => e.StartDate).HasColumnName("start_date");
            entity.Property(e => e.SubjectId).HasColumnName("subject_id");
            entity.Property(e => e.TeacherId).HasColumnName("teacher_id");

            entity.HasOne(d => d.AcademicYear).WithMany(p => p.TeacherAssignments)
                .HasForeignKey(d => d.AcademicYearId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("teacher_assignments_academic_year_id_fkey");

            entity.HasOne(d => d.Class).WithMany(p => p.TeacherAssignments)
                .HasForeignKey(d => d.ClassId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("teacher_assignments_class_id_fkey");

            entity.HasOne(d => d.Section).WithMany(p => p.TeacherAssignments)
                .HasForeignKey(d => d.SectionId)
                .HasConstraintName("teacher_assignments_section_id_fkey");

            entity.HasOne(d => d.Subject).WithMany(p => p.TeacherAssignments)
                .HasForeignKey(d => d.SubjectId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("teacher_assignments_subject_id_fkey");

            entity.HasOne(d => d.Teacher).WithMany(p => p.TeacherAssignments)
                .HasForeignKey(d => d.TeacherId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("teacher_assignments_teacher_id_fkey");
        });

        modelBuilder.Entity<TeacherAttendance>(entity =>
        {
            entity.HasKey(e => e.AttendanceId).HasName("teacher_attendance_pkey");

            entity.ToTable("teacher_attendance");

            entity.HasIndex(e => new { e.TeacherId, e.AttendanceDate }, "teacher_attendance_teacher_id_attendance_date_key").IsUnique();

            entity.Property(e => e.AttendanceId).HasColumnName("attendance_id");
            entity.Property(e => e.AttendanceDate).HasColumnName("attendance_date");
            entity.Property(e => e.RecordedBy).HasColumnName("recorded_by");
            entity.Property(e => e.Remarks)
                .HasMaxLength(255)
                .HasColumnName("remarks");
            entity.Property(e => e.Status)
                .HasMaxLength(7)
                .HasColumnName("status");
            entity.Property(e => e.TeacherId).HasColumnName("teacher_id");

            entity.HasOne(d => d.RecordedByNavigation).WithMany(p => p.TeacherAttendances)
                .HasForeignKey(d => d.RecordedBy)
                .HasConstraintName("teacher_attendance_recorded_by_fkey");

            entity.HasOne(d => d.Teacher).WithMany(p => p.TeacherAttendances)
                .HasForeignKey(d => d.TeacherId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("teacher_attendance_teacher_id_fkey");
        });

        modelBuilder.Entity<TeacherPayroll>(entity =>
        {
            entity.HasKey(e => e.PayrollId).HasName("teacher_payroll_pkey");

            entity.ToTable("teacher_payroll");

            entity.HasIndex(e => new { e.TeacherId, e.SalaryMonth }, "teacher_payroll_teacher_id_salary_month_key").IsUnique();

            entity.Property(e => e.PayrollId).HasColumnName("payroll_id");
            entity.Property(e => e.AcademicYearId).HasColumnName("academic_year_id");
            entity.Property(e => e.AttendancePercentage)
                .HasPrecision(5, 2)
                .HasColumnName("attendance_percentage");
            entity.Property(e => e.BaseSalary)
                .HasPrecision(12, 2)
                .HasColumnName("base_salary");
            entity.Property(e => e.BonusAmount)
                .HasPrecision(12, 2)
                .HasColumnName("bonus_amount");
            entity.Property(e => e.LeaveDays).HasColumnName("leave_days");
            entity.Property(e => e.NetSalary)
                .HasPrecision(12, 2)
                .HasColumnName("net_salary");
            entity.Property(e => e.PaidDate).HasColumnName("paid_date");
            entity.Property(e => e.PenaltyAmount)
                .HasPrecision(12, 2)
                .HasColumnName("penalty_amount");
            entity.Property(e => e.PresentDays).HasColumnName("present_days");
            entity.Property(e => e.SalaryMonth).HasColumnName("salary_month");
            entity.Property(e => e.Status)
                .HasMaxLength(6)
                .HasDefaultValueSql("'UNPAID'::character varying")
                .HasColumnName("status");
            entity.Property(e => e.TeacherId).HasColumnName("teacher_id");
            entity.Property(e => e.WorkingDays).HasColumnName("working_days");

            entity.HasOne(d => d.AcademicYear).WithMany(p => p.TeacherPayrolls)
                .HasForeignKey(d => d.AcademicYearId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("teacher_payroll_academic_year_id_fkey");

            entity.HasOne(d => d.Teacher).WithMany(p => p.TeacherPayrolls)
                .HasForeignKey(d => d.TeacherId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("teacher_payroll_teacher_id_fkey");
        });

        modelBuilder.Entity<TeacherStatusHistory>(entity =>
        {
            entity.HasKey(e => e.StatusHistoryId).HasName("teacher_status_history_pkey");

            entity.ToTable("teacher_status_history");

            entity.Property(e => e.StatusHistoryId).HasColumnName("status_history_id");
            entity.Property(e => e.EffectiveDate).HasColumnName("effective_date");
            entity.Property(e => e.NewStatus)
                .HasMaxLength(30)
                .HasColumnName("new_status");
            entity.Property(e => e.NoticeGivenDate).HasColumnName("notice_given_date");
            entity.Property(e => e.OldStatus)
                .HasMaxLength(30)
                .HasColumnName("old_status");
            entity.Property(e => e.Reason)
                .HasMaxLength(500)
                .HasColumnName("reason");
            entity.Property(e => e.TeacherId).HasColumnName("teacher_id");

            entity.HasOne(d => d.Teacher).WithMany(p => p.TeacherStatusHistories)
                .HasForeignKey(d => d.TeacherId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("teacher_status_history_teacher_id_fkey");
        });

        modelBuilder.Entity<User>(entity =>
        {
            entity.HasKey(e => e.UserId).HasName("users_pkey");

            entity.ToTable("users");

            entity.HasIndex(e => e.Username, "users_username_key").IsUnique();

            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnType("timestamp without time zone")
                .HasColumnName("created_at");
            entity.Property(e => e.IsActive)
                .HasDefaultValue(true)
                .HasColumnName("is_active");
            entity.Property(e => e.PasswordHash)
                .HasMaxLength(255)
                .HasColumnName("password_hash");
            entity.Property(e => e.RoleId).HasColumnName("role_id");
            entity.Property(e => e.TeacherId).HasColumnName("teacher_id");
            entity.Property(e => e.Username)
                .HasMaxLength(50)
                .HasColumnName("username");

            entity.HasOne(d => d.Role).WithMany(p => p.Users)
                .HasForeignKey(d => d.RoleId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("users_role_id_fkey");

            entity.HasOne(d => d.Teacher).WithMany(p => p.Users)
                .HasForeignKey(d => d.TeacherId)
                .HasConstraintName("fk_users_teacher");
        });

        modelBuilder.Entity<VBudgetUsage>(entity =>
        {
            entity
                .HasNoKey()
                .ToView("v_budget_usage");

            entity.Property(e => e.AllocatedAmount)
                .HasPrecision(14, 2)
                .HasColumnName("allocated_amount");
            entity.Property(e => e.BudgetId).HasColumnName("budget_id");
            entity.Property(e => e.BudgetName)
                .HasMaxLength(150)
                .HasColumnName("budget_name");
            entity.Property(e => e.RemainingAmount).HasColumnName("remaining_amount");
            entity.Property(e => e.UsedAmount).HasColumnName("used_amount");
        });

        modelBuilder.Entity<VInventoryStock>(entity =>
        {
            entity
                .HasNoKey()
                .ToView("v_inventory_stock");

            entity.Property(e => e.AvailableStock).HasColumnName("available_stock");
            entity.Property(e => e.ProductId).HasColumnName("product_id");
            entity.Property(e => e.ProductName)
                .HasMaxLength(150)
                .HasColumnName("product_name");
            entity.Property(e => e.ReorderLevel).HasColumnName("reorder_level");
        });

        modelBuilder.Entity<VLowStock>(entity =>
        {
            entity
                .HasNoKey()
                .ToView("v_low_stock");

            entity.Property(e => e.AvailableStock).HasColumnName("available_stock");
            entity.Property(e => e.ProductId).HasColumnName("product_id");
            entity.Property(e => e.ProductName)
                .HasMaxLength(150)
                .HasColumnName("product_name");
            entity.Property(e => e.ReorderLevel).HasColumnName("reorder_level");
        });

        modelBuilder.Entity<VStudentFeeBalance>(entity =>
        {
            entity
                .HasNoKey()
                .ToView("v_student_fee_balance");

            entity.Property(e => e.AdmissionNo)
                .HasMaxLength(30)
                .HasColumnName("admission_no");
            entity.Property(e => e.OutstandingBalance).HasColumnName("outstanding_balance");
            entity.Property(e => e.StudentId).HasColumnName("student_id");
            entity.Property(e => e.StudentName)
                .HasMaxLength(150)
                .HasColumnName("student_name");
            entity.Property(e => e.TotalCharges).HasColumnName("total_charges");
            entity.Property(e => e.TotalDiscounts).HasColumnName("total_discounts");
            entity.Property(e => e.TotalPayments).HasColumnName("total_payments");
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        NormaliseDateTimes();
        return base.SaveChangesAsync(cancellationToken);
    }

    public override int SaveChanges()
    {
        NormaliseDateTimes();
        return base.SaveChanges();
    }

    private void NormaliseDateTimes()
    {
        var entries = ChangeTracker.Entries()
            .Where(e => e.State == EntityState.Added || e.State == EntityState.Modified);

        foreach (var entry in entries)
        {
            foreach (var property in entry.Properties)
            {
                if (property.CurrentValue is not DateTime dt) continue;

                var local = dt.Kind == DateTimeKind.Utc ? dt.ToLocalTime() : dt;
                property.CurrentValue = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
            }
        }
    }
}
