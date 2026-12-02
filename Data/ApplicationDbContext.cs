
using Microsoft.EntityFrameworkCore;
using NEXFIX.Models;

namespace NEXFIX.Data
{
    public class ApplicationDbContext : DbContext
    {
        public ApplicationDbContext(
            DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        public DbSet<Company> Companies { get; set; }
        public DbSet<User> Users { get; set; }
        public DbSet<UserRole> UserRoles { get; set; }
        public DbSet<Customer> Customers { get; set; }
        public DbSet<Device> Devices { get; set; }
        public DbSet<RepairJob> RepairJobs { get; set; }
        public DbSet<Payment> Payments { get; set; }
        public DbSet<Expense> Expenses { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Company
            modelBuilder.Entity<Company>(entity =>
            {
                entity.ToTable("companies");
                entity.HasKey(c => c.CompanyId);

                entity.Property(c => c.CompanyName)
                    .IsRequired()
                    .HasMaxLength(150);

                entity.Property(c => c.Phone).HasMaxLength(20);
                entity.Property(c => c.Email).HasMaxLength(150);
            });

            // User roles
            modelBuilder.Entity<UserRole>(entity =>
            {
                entity.ToTable("user_roles");
                entity.HasKey(r => r.RoleId);

                entity.Property(r => r.RoleName)
                    .IsRequired()
                    .HasMaxLength(50);

                entity.Property(r => r.Description)
                    .HasMaxLength(200);

                entity.HasIndex(r => r.RoleName).IsUnique();

                entity.HasData(
                    new UserRole
                    {
                        RoleId = 1,
                        RoleName = "SuperAdmin",
                        Description = "Manages the entire NEXFIX system."
                    },
                    new UserRole
                    {
                        RoleId = 2,
                        RoleName = "Admin",
                        Description = "Manages one repair shop."
                    },
                    new UserRole
                    {
                        RoleId = 3,
                        RoleName = "Manager",
                        Description = "Manages daily shop operations."
                    },
                    new UserRole
                    {
                        RoleId = 4,
                        RoleName = "Technician",
                        Description = "Handles assigned repair jobs."
                    },
                    new UserRole
                    {
                        RoleId = 5,
                        RoleName = "Receptionist",
                        Description = "Handles customers and repair reception."
                    }
                );
            });

            // Users
            modelBuilder.Entity<User>(entity =>
            {
                entity.ToTable("users");
                entity.HasKey(u => u.UserId);

                entity.Property(u => u.FullName)
                    .IsRequired()
                    .HasMaxLength(150);

                entity.Property(u => u.Email)
                    .IsRequired()
                    .HasMaxLength(150);

                entity.Property(u => u.NormalizedEmail)
                    .IsRequired()
                    .HasMaxLength(150);

                entity.Property(u => u.PasswordHash)
                    .IsRequired();

                entity.HasOne(u => u.Company)
                    .WithMany(c => c.Users)
                    .HasForeignKey(u => u.CompanyId)
                    .IsRequired(false)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(u => u.Role)
                    .WithMany(r => r.Users)
                    .HasForeignKey(u => u.RoleId)
                    .IsRequired()
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(u => new
                {
                    u.CompanyId,
                    u.NormalizedEmail
                })
                .IsUnique()
                .HasFilter("\"CompanyId\" IS NOT NULL");

                entity.HasIndex(u => u.NormalizedEmail)
                    .IsUnique()
                    .HasFilter("\"CompanyId\" IS NULL");
            });

            // Customers
            modelBuilder.Entity<Customer>(entity =>
            {
                entity.ToTable("customers");
                entity.HasKey(c => c.CustomerId);

                entity.Property(c => c.FullName)
                    .IsRequired()
                    .HasMaxLength(150);

                entity.Property(c => c.Phone)
                    .IsRequired()
                    .HasMaxLength(20);

                entity.Property(c => c.Email).HasMaxLength(150);
                entity.Property(c => c.Address).HasMaxLength(500);

                entity.HasOne(c => c.Company)
                    .WithMany(company => company.Customers)
                    .HasForeignKey(c => c.CompanyId)
                    .IsRequired()
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(c => new
                {
                    c.CompanyId,
                    c.Phone
                });

                entity.HasIndex(c => new
                {
                    c.CompanyId,
                    c.FullName
                });
            });

            // Devices
            modelBuilder.Entity<Device>(entity =>
            {
                entity.ToTable("devices");
                entity.HasKey(d => d.DeviceId);

                entity.Property(d => d.DeviceType)
                    .IsRequired()
                    .HasMaxLength(50);

                entity.Property(d => d.Brand)
                    .IsRequired()
                    .HasMaxLength(100);

                entity.Property(d => d.Model)
                    .IsRequired()
                    .HasMaxLength(150);

                entity.Property(d => d.SerialNumber)
                    .HasMaxLength(100);

                entity.Property(d => d.ProblemDescription)
                    .HasMaxLength(1000);

                entity.HasOne(d => d.Customer)
                    .WithMany(c => c.Devices)
                    .HasForeignKey(d => d.CustomerId)
                    .IsRequired()
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(d => d.CustomerId);
                entity.HasIndex(d => d.SerialNumber);
            });

            // Repair Jobs
            modelBuilder.Entity<RepairJob>(entity =>
            {
                entity.ToTable("repair_jobs");

                entity.HasKey(r => r.RepairJobId);

                entity.Property(r => r.JobNumber)
                    .IsRequired()
                    .HasMaxLength(30);

                entity.Property(r => r.ProblemReported)
                    .IsRequired()
                    .HasMaxLength(2000);

                entity.Property(r => r.Diagnosis)
                    .HasMaxLength(2000);

                entity.Property(r => r.Status)
                    .IsRequired()
                    .HasMaxLength(30);

                entity.Property(r => r.Priority)
                    .IsRequired()
                    .HasMaxLength(20);

                entity.Property(r => r.EstimatedCost)
                    .HasPrecision(12, 2);

                entity.Property(r => r.FinalCost)
                    .HasPrecision(12, 2);

                entity.HasIndex(r => new
                {
                    r.CompanyId,
                    r.JobNumber
                }).IsUnique();

                entity.HasIndex(r => r.CustomerId);
                entity.HasIndex(r => r.DeviceId);
                entity.HasIndex(r => r.AssignedTechnicianId);
                entity.HasIndex(r => r.CreatedByUserId);

                entity.HasOne(r => r.Company)
                    .WithMany()
                    .HasForeignKey(r => r.CompanyId)
                    .IsRequired()
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(r => r.Customer)
                    .WithMany()
                    .HasForeignKey(r => r.CustomerId)
                    .IsRequired()
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(r => r.Device)
                    .WithMany()
                    .HasForeignKey(r => r.DeviceId)
                    .IsRequired()
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(r => r.AssignedTechnician)
                    .WithMany()
                    .HasForeignKey(r => r.AssignedTechnicianId)
                    .IsRequired(false)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(r => r.CreatedByUser)
                    .WithMany()
                    .HasForeignKey(r => r.CreatedByUserId)
                    .IsRequired()
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // Payments
            modelBuilder.Entity<Payment>(entity =>
            {
                entity.ToTable("payments");

                entity.HasKey(p => p.PaymentId);

                entity.Property(p => p.Amount)
                    .HasPrecision(12, 2)
                    .IsRequired();

                entity.Property(p => p.PaymentMethod)
                    .IsRequired()
                    .HasMaxLength(30);

                entity.Property(p => p.TransactionReference)
                    .HasMaxLength(100);

                entity.Property(p => p.Notes)
                    .HasMaxLength(500);

                entity.HasIndex(p => p.CompanyId);
                entity.HasIndex(p => p.RepairJobId);
                entity.HasIndex(p => p.ReceivedByUserId);
                entity.HasIndex(p => p.PaidAt);

                entity.HasOne(p => p.Company)
                    .WithMany()
                    .HasForeignKey(p => p.CompanyId)
                    .IsRequired()
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(p => p.RepairJob)
                    .WithMany()
                    .HasForeignKey(p => p.RepairJobId)
                    .IsRequired()
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(p => p.ReceivedByUser)
                    .WithMany()
                    .HasForeignKey(p => p.ReceivedByUserId)
                    .IsRequired()
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // Expenses
            modelBuilder.Entity<Expense>(entity =>
            {
                entity.ToTable("expenses");

                entity.HasKey(e => e.ExpenseId);

                entity.Property(e => e.Category)
                    .IsRequired()
                    .HasMaxLength(100);

                entity.Property(e => e.Description)
                    .IsRequired()
                    .HasMaxLength(200);

                entity.Property(e => e.Amount)
                    .HasPrecision(12, 2)
                    .IsRequired();

                entity.Property(e => e.PaymentMethod)
                    .IsRequired()
                    .HasMaxLength(50);

                entity.Property(e => e.Notes)
                    .HasMaxLength(500);

                entity.HasIndex(e => e.CompanyId);
                entity.HasIndex(e => e.ExpenseDate);

                entity.HasOne(e => e.Company)
                    .WithMany()
                    .HasForeignKey(e => e.CompanyId)
                    .IsRequired()
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.RecordedByUser)
                    .WithMany()
                    .HasForeignKey(e => e.RecordedByUserId)
                    .IsRequired()
                    .OnDelete(DeleteBehavior.Restrict);
            });
        }
    }
}
