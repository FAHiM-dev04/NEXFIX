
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
        public DbSet<Supplier> Suppliers { get; set; }
        public DbSet<InventoryCategory> InventoryCategories { get; set; }
        public DbSet<InventoryUnit> InventoryUnits { get; set; }
        public DbSet<InventoryItem> InventoryItems { get; set; }
        public DbSet<Purchase> Purchases { get; set; }
        public DbSet<PurchaseItem> PurchaseItems { get; set; }
        public DbSet<StockTransaction> StockTransactions { get; set; }
        public DbSet<StockAdjustment> StockAdjustments { get; set; }
        public DbSet<RepairJobPart> RepairJobParts { get; set; }
        public DbSet<SupplierReturn> SupplierReturns { get; set; }
        public DbSet<SupplierReturnItem> SupplierReturnItems { get; set; }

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

            // Suppliers
            modelBuilder.Entity<Supplier>(entity =>
            {
                entity.ToTable("suppliers");
                entity.HasKey(s => s.SupplierId);

                entity.Property(s => s.SupplierName).IsRequired().HasMaxLength(150);
                entity.Property(s => s.ContactPerson).HasMaxLength(150);
                entity.Property(s => s.Phone).IsRequired().HasMaxLength(25);
                entity.Property(s => s.Email).HasMaxLength(150);
                entity.Property(s => s.Address).HasMaxLength(500);
                entity.Property(s => s.Notes).HasMaxLength(500);

                entity.HasIndex(s => new { s.CompanyId, s.SupplierName });
                entity.HasIndex(s => new { s.CompanyId, s.Phone });

                entity.HasOne(s => s.Company)
                    .WithMany()
                    .HasForeignKey(s => s.CompanyId)
                    .IsRequired()
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // Inventory Categories
            modelBuilder.Entity<InventoryCategory>(entity =>
            {
                entity.ToTable("inventory_categories");
                entity.HasKey(c => c.InventoryCategoryId);

                entity.Property(c => c.Name).IsRequired().HasMaxLength(100);
                entity.Property(c => c.Description).HasMaxLength(300);

                entity.HasIndex(c => new { c.CompanyId, c.Name }).IsUnique();

                entity.HasOne(c => c.Company)
                    .WithMany()
                    .HasForeignKey(c => c.CompanyId)
                    .IsRequired()
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // Inventory Units
            modelBuilder.Entity<InventoryUnit>(entity =>
            {
                entity.ToTable("inventory_units");
                entity.HasKey(u => u.InventoryUnitId);

                entity.Property(u => u.Name).IsRequired().HasMaxLength(50);
                entity.Property(u => u.Abbreviation).IsRequired().HasMaxLength(15);

                entity.HasIndex(u => new { u.CompanyId, u.Name }).IsUnique();

                entity.HasOne(u => u.Company)
                    .WithMany()
                    .HasForeignKey(u => u.CompanyId)
                    .IsRequired()
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // Inventory Items
            modelBuilder.Entity<InventoryItem>(entity =>
            {
                entity.ToTable("inventory_items");
                entity.HasKey(i => i.InventoryItemId);

                entity.Property(i => i.SKU).IsRequired().HasMaxLength(60);
                entity.Property(i => i.ItemName).IsRequired().HasMaxLength(150);
                entity.Property(i => i.Brand).HasMaxLength(100);
                entity.Property(i => i.ModelCompatibility).HasMaxLength(200);
                entity.Property(i => i.Location).HasMaxLength(100);

                entity.Property(i => i.CostPrice).HasPrecision(12, 2);
                entity.Property(i => i.SellingPrice).HasPrecision(12, 2);
                entity.Property(i => i.QuantityOnHand).HasPrecision(12, 2);
                entity.Property(i => i.ReorderLevel).HasPrecision(12, 2);

                entity.HasIndex(i => new { i.CompanyId, i.SKU }).IsUnique();
                entity.HasIndex(i => new { i.CompanyId, i.ItemName });
                entity.HasIndex(i => i.InventoryCategoryId);
                entity.HasIndex(i => i.InventoryUnitId);

                entity.HasOne(i => i.Company)
                    .WithMany()
                    .HasForeignKey(i => i.CompanyId)
                    .IsRequired()
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(i => i.Category)
                    .WithMany(c => c.Items)
                    .HasForeignKey(i => i.InventoryCategoryId)
                    .IsRequired()
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(i => i.Unit)
                    .WithMany(u => u.Items)
                    .HasForeignKey(i => i.InventoryUnitId)
                    .IsRequired()
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // Purchases
            modelBuilder.Entity<Purchase>(entity =>
            {
                entity.ToTable("purchases");
                entity.HasKey(p => p.PurchaseId);

                entity.Property(p => p.PurchaseNumber).IsRequired().HasMaxLength(30);
                entity.Property(p => p.InvoiceNumber).HasMaxLength(80);
                entity.Property(p => p.PaymentStatus).IsRequired().HasMaxLength(30);
                entity.Property(p => p.Notes).HasMaxLength(500);
                entity.Property(p => p.TotalAmount).HasPrecision(12, 2);

                entity.HasIndex(p => new { p.CompanyId, p.PurchaseNumber }).IsUnique();
                entity.HasIndex(p => p.SupplierId);
                entity.HasIndex(p => p.PurchaseDate);
                entity.HasIndex(p => p.RecordedByUserId);

                entity.HasOne(p => p.Company)
                    .WithMany()
                    .HasForeignKey(p => p.CompanyId)
                    .IsRequired()
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(p => p.Supplier)
                    .WithMany(s => s.Purchases)
                    .HasForeignKey(p => p.SupplierId)
                    .IsRequired()
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(p => p.RecordedByUser)
                    .WithMany()
                    .HasForeignKey(p => p.RecordedByUserId)
                    .IsRequired()
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // Purchase Items
            modelBuilder.Entity<PurchaseItem>(entity =>
            {
                entity.ToTable("purchase_items");
                entity.HasKey(pi => pi.PurchaseItemId);

                entity.Property(pi => pi.Quantity).HasPrecision(12, 2);
                entity.Property(pi => pi.UnitCost).HasPrecision(12, 2);
                entity.Property(pi => pi.LineTotal).HasPrecision(12, 2);

                entity.HasIndex(pi => pi.PurchaseId);
                entity.HasIndex(pi => pi.InventoryItemId);

                entity.HasOne(pi => pi.Purchase)
                    .WithMany(p => p.Items)
                    .HasForeignKey(pi => pi.PurchaseId)
                    .IsRequired()
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(pi => pi.InventoryItem)
                    .WithMany(i => i.PurchaseItems)
                    .HasForeignKey(pi => pi.InventoryItemId)
                    .IsRequired()
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // Stock Transactions
            modelBuilder.Entity<StockTransaction>(entity =>
            {
                entity.ToTable("stock_transactions");
                entity.HasKey(t => t.StockTransactionId);

                entity.Property(t => t.TransactionType).IsRequired().HasMaxLength(30);
                entity.Property(t => t.ReferenceType).HasMaxLength(40);
                entity.Property(t => t.ReferenceNumber).HasMaxLength(60);
                entity.Property(t => t.Notes).HasMaxLength(500);

                entity.Property(t => t.QuantityChange).HasPrecision(12, 2);
                entity.Property(t => t.BalanceAfter).HasPrecision(12, 2);
                entity.Property(t => t.UnitCost).HasPrecision(12, 2);

                entity.HasIndex(t => t.CompanyId);
                entity.HasIndex(t => t.InventoryItemId);
                entity.HasIndex(t => t.TransactionDate);
                entity.HasIndex(t => t.PerformedByUserId);

                entity.HasOne(t => t.Company)
                    .WithMany()
                    .HasForeignKey(t => t.CompanyId)
                    .IsRequired()
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(t => t.InventoryItem)
                    .WithMany(i => i.StockTransactions)
                    .HasForeignKey(t => t.InventoryItemId)
                    .IsRequired()
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(t => t.PerformedByUser)
                    .WithMany()
                    .HasForeignKey(t => t.PerformedByUserId)
                    .IsRequired()
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // Stock Adjustments
            modelBuilder.Entity<StockAdjustment>(entity =>
            {
                entity.ToTable("stock_adjustments");
                entity.HasKey(a => a.StockAdjustmentId);

                entity.Property(a => a.AdjustmentType).IsRequired().HasMaxLength(20);
                entity.Property(a => a.Reason).IsRequired().HasMaxLength(150);
                entity.Property(a => a.Notes).HasMaxLength(500);
                entity.Property(a => a.Quantity).HasPrecision(12, 2);

                entity.HasIndex(a => a.CompanyId);
                entity.HasIndex(a => a.InventoryItemId);
                entity.HasIndex(a => a.AdjustedAt);
                entity.HasIndex(a => a.AdjustedByUserId);

                entity.HasOne(a => a.Company)
                    .WithMany()
                    .HasForeignKey(a => a.CompanyId)
                    .IsRequired()
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(a => a.InventoryItem)
                    .WithMany(i => i.StockAdjustments)
                    .HasForeignKey(a => a.InventoryItemId)
                    .IsRequired()
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(a => a.AdjustedByUser)
                    .WithMany()
                    .HasForeignKey(a => a.AdjustedByUserId)
                    .IsRequired()
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // Repair Job Parts
            modelBuilder.Entity<RepairJobPart>(entity =>
            {
                entity.ToTable("repair_job_parts");
                entity.HasKey(rp => rp.RepairJobPartId);

                entity.Property(rp => rp.QuantityUsed).HasPrecision(12, 2);
                entity.Property(rp => rp.UnitCost).HasPrecision(12, 2);
                entity.Property(rp => rp.UnitSellingPrice).HasPrecision(12, 2);
                entity.Property(rp => rp.LineTotal).HasPrecision(12, 2);
                entity.Property(rp => rp.Notes).HasMaxLength(300);

                entity.HasIndex(rp => rp.CompanyId);
                entity.HasIndex(rp => rp.RepairJobId);
                entity.HasIndex(rp => rp.InventoryItemId);
                entity.HasIndex(rp => rp.AddedByUserId);

                entity.HasOne(rp => rp.Company)
                    .WithMany()
                    .HasForeignKey(rp => rp.CompanyId)
                    .IsRequired()
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(rp => rp.RepairJob)
                    .WithMany(r => r.RepairJobParts)
                    .HasForeignKey(rp => rp.RepairJobId)
                    .IsRequired()
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(rp => rp.InventoryItem)
                    .WithMany(i => i.RepairJobParts)
                    .HasForeignKey(rp => rp.InventoryItemId)
                    .IsRequired()
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(rp => rp.AddedByUser)
                    .WithMany()
                    .HasForeignKey(rp => rp.AddedByUserId)
                    .IsRequired()
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // Supplier Returns
            modelBuilder.Entity<SupplierReturn>(entity =>
            {
                entity.ToTable("supplier_returns");
                entity.HasKey(sr => sr.SupplierReturnId);

                entity.Property(sr => sr.ReturnNumber).IsRequired().HasMaxLength(30);
                entity.Property(sr => sr.Reason).IsRequired().HasMaxLength(300);
                entity.Property(sr => sr.Notes).HasMaxLength(500);
                entity.Property(sr => sr.TotalAmount).HasPrecision(12, 2);

                entity.HasIndex(sr => new { sr.CompanyId, sr.ReturnNumber }).IsUnique();
                entity.HasIndex(sr => sr.SupplierId);
                entity.HasIndex(sr => sr.PurchaseId);
                entity.HasIndex(sr => sr.ReturnDate);
                entity.HasIndex(sr => sr.CreatedByUserId);

                entity.HasOne(sr => sr.Company)
                    .WithMany()
                    .HasForeignKey(sr => sr.CompanyId)
                    .IsRequired()
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(sr => sr.Supplier)
                    .WithMany(s => s.SupplierReturns)
                    .HasForeignKey(sr => sr.SupplierId)
                    .IsRequired()
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(sr => sr.Purchase)
                    .WithMany()
                    .HasForeignKey(sr => sr.PurchaseId)
                    .IsRequired(false)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(sr => sr.CreatedByUser)
                    .WithMany()
                    .HasForeignKey(sr => sr.CreatedByUserId)
                    .IsRequired()
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // Supplier Return Items
            modelBuilder.Entity<SupplierReturnItem>(entity =>
            {
                entity.ToTable("supplier_return_items");
                entity.HasKey(sri => sri.SupplierReturnItemId);

                entity.Property(sri => sri.Quantity).HasPrecision(12, 2);
                entity.Property(sri => sri.UnitCost).HasPrecision(12, 2);
                entity.Property(sri => sri.LineTotal).HasPrecision(12, 2);
                entity.Property(sri => sri.Reason).HasMaxLength(200);

                entity.HasIndex(sri => sri.SupplierReturnId);
                entity.HasIndex(sri => sri.InventoryItemId);

                entity.HasOne(sri => sri.SupplierReturn)
                    .WithMany(sr => sr.Items)
                    .HasForeignKey(sri => sri.SupplierReturnId)
                    .IsRequired()
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(sri => sri.InventoryItem)
                    .WithMany(i => i.SupplierReturnItems)
                    .HasForeignKey(sri => sri.InventoryItemId)
                    .IsRequired()
                    .OnDelete(DeleteBehavior.Restrict);
            });
        }
    }
}
