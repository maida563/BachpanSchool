using Microsoft.EntityFrameworkCore;
using BachpanSchool.Areas.Examination.Models;

namespace BachpanSchool.Areas.Examination.Data
{
    // Examination module keeps its own DbContext (its models have the same
    // class names as the shared ones, so they live in their own namespace).
    public class ExamDbContext : DbContext
    {
        public ExamDbContext(DbContextOptions<ExamDbContext> options)
            : base(options)
        {
        }

        // Examination Module DbSets
        public DbSet<Assessment> Assessments { get; set; } = null!;
        public DbSet<AssessmentSubject> AssessmentSubjects { get; set; } = null!;
        public DbSet<AssessmentResult> AssessmentResults { get; set; } = null!;

        // Core Academic DbSets
        public DbSet<AcademicYear> AcademicYears { get; set; } = null!;
        public DbSet<Class> Classes { get; set; } = null!;
        public DbSet<Section> Sections { get; set; } = null!;
        public DbSet<Subject> Subjects { get; set; } = null!;
        public DbSet<ClassSubject> ClassSubjects { get; set; } = null!;
        public DbSet<Student> Students { get; set; } = null!;
        public DbSet<StudentEnrollment> StudentEnrollments { get; set; } = null!;
        public DbSet<User> Users { get; set; } = null!;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // 1. Enums are stored as text in the unified database
            //    (VARCHAR + CHECK constraint), so convert them to/from strings.
            //    The original module used native PostgreSQL enum types.
            modelBuilder.Entity<Student>()
                .Property(e => e.CurrentStatus).HasConversion<string>();

            modelBuilder.Entity<Student>()
                .Property(e => e.DateOfBirth).HasColumnType("date");

            modelBuilder.Entity<StudentEnrollment>()
                .Property(e => e.Status).HasConversion<string>();

            modelBuilder.Entity<AcademicYear>(entity =>
            {
                entity.Property(e => e.StartDate).HasColumnType("date");
                entity.Property(e => e.EndDate).HasColumnType("date");
            });

            // 2. Core Academic Entity Configurations
            modelBuilder.Entity<Student>(entity =>
            {
                entity.ToTable("students");
                entity.HasKey(e => e.StudentId);
            });

            modelBuilder.Entity<StudentEnrollment>(entity =>
            {
                entity.HasOne(e => e.Student)
                      .WithMany(s => s.StudentEnrollments) // Use .WithMany() if Student.cs has no collection property
                      .HasForeignKey(e => e.StudentId)
                      .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.Section)
                      .WithMany() // Use .WithMany(sec => sec.StudentEnrollments) if Section.cs has the collection
                      .HasForeignKey(e => e.SectionId)
                      .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<Subject>(entity =>
            {
                entity.ToTable("subjects");
                entity.HasKey(e => e.SubjectId);
            });

            modelBuilder.Entity<Class>(entity =>
            {
                entity.ToTable("classes");
                entity.HasKey(e => e.ClassId);
            });

            modelBuilder.Entity<ClassSubject>(entity =>
            {
                entity.ToTable("class_subjects");
                entity.HasKey(e => e.ClassSubjectId);
                entity.Property(e => e.IsActive).HasColumnName("is_active").HasDefaultValue(true);

                entity.HasOne(e => e.Class)
                      .WithMany()
                      .HasForeignKey(e => e.ClassId);

                entity.HasOne(e => e.Subject)
                      .WithMany()
                      .HasForeignKey(e => e.SubjectId);
            });

            modelBuilder.Entity<Section>(entity =>
            {
                entity.ToTable("sections");
                entity.HasKey(e => e.SectionId);
                entity.HasAlternateKey(e => new { e.SectionId, e.ClassId });
            });

            // 3. Assessment Entity Configuration (Crucial column type mapping)
            modelBuilder.Entity<Assessment>(entity =>
            {
                entity.ToTable("assessments");
                entity.HasKey(e => e.AssessmentId);
                entity.Property(e => e.AssessmentId).UseIdentityAlwaysColumn();

                entity.Property(e => e.AssessmentType)
                      .HasConversion<string>()
                      .HasMaxLength(20);

                entity.Property(e => e.AssessmentDate)
                      .HasColumnType("date");

                entity.Property(e => e.AssessmentDate)
                      .HasDefaultValueSql("CURRENT_DATE");

                entity.HasOne(e => e.Section)
                      .WithMany()
                      .HasPrincipalKey(s => new { s.SectionId, s.ClassId })
                      .HasForeignKey(e => new { e.SectionId, e.ClassId })
                      .HasConstraintName("fk_assessment_section_class")
                      .OnDelete(DeleteBehavior.ClientSetNull);
            });

            // 4. Assessment Subject Configuration
            modelBuilder.Entity<AssessmentSubject>(entity =>
            {
                entity.ToTable("assessment_subjects");
                entity.HasKey(e => e.AssessmentSubjectId);
                entity.Property(e => e.AssessmentSubjectId).UseIdentityAlwaysColumn();

                entity.HasIndex(e => new { e.AssessmentId, e.SubjectId })
                      .IsUnique()
                      .HasDatabaseName("uq_assessment_subject");

                entity.Property(e => e.TotalMarks)
                      .HasPrecision(8, 2);

                entity.HasOne(e => e.Assessment)
                      .WithMany(a => a.AssessmentSubjects)
                      .HasForeignKey(e => e.AssessmentId)
                      .OnDelete(DeleteBehavior.Cascade);
            });

            // 5. Assessment Result Configuration
            modelBuilder.Entity<AssessmentResult>(entity =>
            {
                entity.ToTable("assessment_results");
                entity.HasKey(e => e.ResultId);
                entity.Property(e => e.ResultId).UseIdentityAlwaysColumn();

                entity.HasIndex(e => new { e.AssessmentSubjectId, e.StudentId })
                      .IsUnique()
                      .HasDatabaseName("uq_assessment_student");

                entity.Property(e => e.ObtainedMarks)
                      .HasPrecision(8, 2);

                entity.Property(e => e.EnteredAt)
                      .HasColumnType("timestamp without time zone")
                      .HasDefaultValueSql("CURRENT_TIMESTAMP");

                entity.Property(e => e.UpdatedAt)
                      .HasColumnType("timestamp without time zone");

                entity.HasOne(e => e.AssessmentSubject)
                      .WithMany(s => s.AssessmentResults)
                      .HasForeignKey(e => e.AssessmentSubjectId)
                      .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(e => e.Student)
                      .WithMany()
                      .HasForeignKey(e => e.StudentId)
                      .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(e => e.User)
                      .WithMany()
                      .HasForeignKey(e => e.EnteredBy)
                      .OnDelete(DeleteBehavior.SetNull);
            });
        }

        // -------------------------------------------------------------------
        // DATETIME KIND HANDLING
        // The unified database stores timestamps as "timestamp without time
        // zone" (local school time), like the Student and Teacher modules.
        // Npgsql only accepts local/unspecified DateTimes for those columns,
        // so UTC values (e.g. DateTime.UtcNow) are converted to local time.
        // -------------------------------------------------------------------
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
}