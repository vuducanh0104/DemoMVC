using DemoMVC.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace DemoMVC.Data
{
    public class ApplicationDbcontext(DbContextOptions<ApplicationDbcontext> options)
        : IdentityDbContext<ApplicationUser, IdentityRole, string>(options)
    {
        public DbSet<Student> Student { get; set; } = default!;
        public DbSet<Department> Departments { get; set; } = default!;
        public DbSet<DepartmentAssessment> DepartmentAssessments { get; set; } = default!;
        public DbSet<AssessmentRequirement> AssessmentRequirements { get; set; } = default!;
        public DbSet<AssessmentRegistration> AssessmentRegistrations { get; set; } = default!;
        public DbSet<AssessmentAttempt> AssessmentAttempts { get; set; } = default!;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<Student>()
                .HasOne(student => student.Department)
                .WithMany(department => department.Students)
                .HasForeignKey(student => student.DepartmentCode)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<ApplicationUser>()
                .HasOne(user => user.Student)
                .WithMany()
                .HasForeignKey(user => user.StudentCode)
                .OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<ApplicationUser>()
                .HasIndex(user => user.StudentCode)
                .IsUnique();

            modelBuilder.Entity<DepartmentAssessment>()
                .HasOne(assessment => assessment.Department)
                .WithMany()
                .HasForeignKey(assessment => assessment.DepartmentCode)
                .OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<DepartmentAssessment>()
                .HasOne(assessment => assessment.RetakeOfAssessment)
                .WithMany()
                .HasForeignKey(assessment => assessment.RetakeOfAssessmentId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<AssessmentRequirement>()
                .HasKey(requirement => new { requirement.AssessmentId, requirement.StudentCode });
            modelBuilder.Entity<AssessmentRequirement>()
                .HasOne(requirement => requirement.Assessment)
                .WithMany(assessment => assessment.Requirements)
                .HasForeignKey(requirement => requirement.AssessmentId)
                .OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<AssessmentRequirement>()
                .HasOne(requirement => requirement.Student)
                .WithMany()
                .HasForeignKey(requirement => requirement.StudentCode)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<AssessmentRegistration>()
                .HasKey(registration => new { registration.AssessmentId, registration.StudentCode });
            modelBuilder.Entity<AssessmentRegistration>()
                .HasOne(registration => registration.Assessment)
                .WithMany(assessment => assessment.Registrations)
                .HasForeignKey(registration => registration.AssessmentId)
                .OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<AssessmentRegistration>()
                .HasOne(registration => registration.Student)
                .WithMany()
                .HasForeignKey(registration => registration.StudentCode)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<AssessmentAttempt>()
                .HasKey(attempt => new { attempt.AssessmentId, attempt.StudentCode });
            modelBuilder.Entity<AssessmentAttempt>()
                .HasOne(attempt => attempt.Assessment)
                .WithMany(assessment => assessment.Attempts)
                .HasForeignKey(attempt => attempt.AssessmentId)
                .OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<AssessmentAttempt>()
                .HasOne(attempt => attempt.Student)
                .WithMany()
                .HasForeignKey(attempt => attempt.StudentCode)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Department>().HasData(
                new Department { DepartmentCode = "CNTT", Name = "Khoa Công nghệ thông tin" },
                new Department { DepartmentCode = "DK", Name = "Khoa Dầu khí" },
                new Department { DepartmentCode = "DC", Name = "Khoa Địa chất" },
                new Department { DepartmentCode = "M", Name = "Khoa Mỏ" },
                new Department { DepartmentCode = "MT", Name = "Khoa Môi trường" },
                new Department { DepartmentCode = "TDB", Name = "Khoa Trắc địa - Bản đồ và Quản lý đất đai" },
                new Department { DepartmentCode = "KT", Name = "Khoa Kinh tế và Quản trị kinh doanh" },
                new Department { DepartmentCode = "XD", Name = "Khoa Xây dựng" },
                new Department { DepartmentCode = "CD", Name = "Khoa Cơ - Điện" },
                new Department { DepartmentCode = "LLCT", Name = "Khoa Lý luận chính trị" },
                new Department { DepartmentCode = "GDQP", Name = "Khoa Giáo dục quốc phòng" },
                new Department { DepartmentCode = "KHCB", Name = "Khoa Khoa học cơ bản" });
        }
    }
}