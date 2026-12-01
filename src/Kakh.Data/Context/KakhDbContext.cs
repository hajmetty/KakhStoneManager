using Kakh.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Kakh.Data.Context;

/// <summary>
/// DbContext اصلی نرم‌افزار
/// - SQLite با SQLCipher (AES-256)
/// - تمام ۱۷ جدول
/// - ایندکس‌ها برای جستجوی سریع
/// </summary>
public class KakhDbContext : DbContext
{
    private readonly string _connectionString;
    private readonly string _encryptionKey;

    public KakhDbContext(DbContextOptions<KakhDbContext> options) : base(options)
    {
        // در زمان اجرا، options حاوی connection string رمزنگاری‌شده است
        _connectionString = string.Empty;
        _encryptionKey = string.Empty;
    }

    public KakhDbContext(string connectionString, string encryptionKey)
    {
        _connectionString = connectionString ?? throw new ArgumentNullException(nameof(connectionString));
        _encryptionKey = encryptionKey ?? throw new ArgumentNullException(nameof(encryptionKey));
    }

    // DbSets
    public DbSet<User> Users => Set<User>();
    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<StoreInfo> StoreInfo => Set<StoreInfo>();
    public DbSet<Unit> Units => Set<Unit>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<InventoryTransaction> InventoryTransactions => Set<InventoryTransaction>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<InvoiceItem> InvoiceItems => Set<InvoiceItem>();
    public DbSet<BankCheck> Checks => Set<BankCheck>();
    public DbSet<Return> Returns => Set<Return>();
    public DbSet<ReturnItem> ReturnItems => Set<ReturnItem>();
    public DbSet<Income> Incomes => Set<Income>();
    public DbSet<Expense> Expenses => Set<Expense>();
    public DbSet<ActivityLog> ActivityLogs => Set<ActivityLog>();
    public DbSet<BackupHistory> BackupHistories => Set<BackupHistory>();
    public DbSet<SmsSetting> SmsSettings => Set<SmsSetting>();

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        if (!optionsBuilder.IsConfigured)
        {
            // connection string باید حاوی Password برای SQLCipher باشد
            // مثال: Data Source=data.kakh.db;Password=<encryption-key>;
            optionsBuilder.UseSqlite(_connectionString);
            optionsBuilder.EnableSensitiveDataLogging(false);
            optionsBuilder.EnableDetailedErrors(false);
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // ===== User =====
        modelBuilder.Entity<User>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.Username).IsUnique();
            entity.Property(e => e.Username).IsRequired().HasMaxLength(50);
            entity.Property(e => e.PasswordHash).IsRequired();
            entity.Property(e => e.PasswordSalt).IsRequired();
            entity.Property(e => e.Role).HasConversion<string>();
            entity.Property(e => e.CreatedAt).IsRequired();
            entity.Property(e => e.UpdatedAt).IsRequired();
            entity.HasMany(e => e.Permissions)
                .WithOne(p => p.User)
                .HasForeignKey(p => p.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // ===== Permission =====
        modelBuilder.Entity<Permission>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.UserId, e.ModuleKey }).IsUnique();
            entity.Property(e => e.ModuleKey).IsRequired().HasMaxLength(50);
        });

        // ===== StoreInfo (singleton — Id=1) =====
        modelBuilder.Entity<StoreInfo>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasDefaultValue(1);
        });

        // ===== Unit =====
        modelBuilder.Entity<Unit>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.Name).IsUnique();
            entity.Property(e => e.Name).IsRequired().HasMaxLength(30);
            entity.HasMany(e => e.Products)
                .WithOne(p => p.Unit)
                .HasForeignKey(p => p.UnitId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // ===== Product =====
        modelBuilder.Entity<Product>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.Code).IsUnique();
            entity.HasIndex(e => e.Name);
            entity.Property(e => e.Code).IsRequired().HasMaxLength(30);
            entity.Property(e => e.Name).IsRequired().HasMaxLength(100);
            entity.Property(e => e.CurrentStock).HasDefaultValue(0);
            entity.Property(e => e.MinStock).HasDefaultValue(0);
            entity.Property(e => e.IsActive).HasDefaultValue(true);
            entity.Property(e => e.CreatedAt).IsRequired();
            entity.Property(e => e.UpdatedAt).IsRequired();
            entity.HasMany(e => e.InventoryTransactions)
                .WithOne(t => t.Product)
                .HasForeignKey(t => t.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasMany(e => e.InvoiceItems)
                .WithOne(i => i.Product)
                .HasForeignKey(i => i.ProductId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        // ===== InventoryTransaction =====
        modelBuilder.Entity<InventoryTransaction>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.ProductId);
            entity.HasIndex(e => e.CreatedAt);
            entity.Property(e => e.TransactionType).HasConversion<string>();
            entity.Property(e => e.Reason).HasConversion<string>();
            entity.Property(e => e.CreatedAt).IsRequired();
            entity.HasQueryFilter(e => !e.IsDeleted); // soft delete
        });

        // ===== Customer =====
        modelBuilder.Entity<Customer>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.LastName, e.FirstName });
            entity.HasIndex(e => e.Mobile);
            entity.Property(e => e.FirstName).IsRequired().HasMaxLength(50);
            entity.Property(e => e.LastName).IsRequired().HasMaxLength(50);
            entity.Property(e => e.DebtAmount).HasDefaultValue(0);
            entity.Property(e => e.CreatedAt).IsRequired();
            entity.Property(e => e.UpdatedAt).IsRequired();
            entity.HasMany(e => e.Invoices)
                .WithOne(i => i.Customer)
                .HasForeignKey(i => i.CustomerId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasMany(e => e.Checks)
                .WithOne(c => c.Customer)
                .HasForeignKey(c => c.CustomerId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // ===== Invoice =====
        modelBuilder.Entity<Invoice>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.InvoiceNumber).IsUnique();
            entity.HasIndex(e => e.CustomerId);
            entity.HasIndex(e => new { e.PersianYear, e.PersianMonth, e.PersianDay });
            entity.Property(e => e.InvoiceNumber).IsRequired().HasMaxLength(20);
            entity.Property(e => e.IssueTime).IsRequired();
            entity.Property(e => e.Status).HasConversion<string>();
            entity.Property(e => e.PaymentMethod).HasConversion<string>();
            entity.Property(e => e.PaperSize).HasConversion<string>();
            entity.Property(e => e.TotalText).IsRequired();
            entity.Property(e => e.CreatedAt).IsRequired();
            entity.Property(e => e.UpdatedAt).IsRequired();
            entity.HasMany(e => e.Items)
                .WithOne(i => i.Invoice)
                .HasForeignKey(i => i.InvoiceId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasMany(e => e.Checks)
                .WithOne(c => c.Invoice)
                .HasForeignKey(c => c.InvoiceId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        // ===== InvoiceItem =====
        modelBuilder.Entity<InvoiceItem>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.ProductCode).IsRequired().HasMaxLength(30);
            entity.Property(e => e.ProductName).IsRequired().HasMaxLength(100);
            entity.Property(e => e.UnitName).IsRequired().HasMaxLength(30);
            entity.HasIndex(e => e.InvoiceId);
        });

        // ===== BankCheck =====
        modelBuilder.Entity<BankCheck>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.DueDate);
            entity.HasIndex(e => e.Status);
            entity.Property(e => e.CheckNumber).IsRequired().HasMaxLength(30);
            entity.Property(e => e.BankName).IsRequired().HasMaxLength(50);
            entity.Property(e => e.IssueDate).IsRequired();
            entity.Property(e => e.DueDate).IsRequired();
            entity.Property(e => e.Status).HasConversion<string>();
            entity.Property(e => e.CreatedAt).IsRequired();
        });

        // ===== Return =====
        modelBuilder.Entity<Return>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.ReturnNumber).IsUnique();
            entity.Property(e => e.ReturnNumber).IsRequired().HasMaxLength(20);
            entity.Property(e => e.ReturnDate).IsRequired();
            entity.Property(e => e.ReturnTime).IsRequired();
            entity.Property(e => e.CreatedAt).IsRequired();
            entity.HasMany(e => e.Items)
                .WithOne(i => i.Return)
                .HasForeignKey(i => i.ReturnId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // ===== ReturnItem =====
        modelBuilder.Entity<ReturnItem>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.ReturnId);
        });

        // ===== Income =====
        modelBuilder.Entity<Income>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.CreatedAt);
            entity.Property(e => e.Title).IsRequired().HasMaxLength(100);
            entity.Property(e => e.CreatedAt).IsRequired();
        });

        // ===== Expense =====
        modelBuilder.Entity<Expense>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.CreatedAt);
            entity.Property(e => e.Title).IsRequired().HasMaxLength(100);
            entity.Property(e => e.CreatedAt).IsRequired();
        });

        // ===== ActivityLog =====
        modelBuilder.Entity<ActivityLog>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.UserId);
            entity.HasIndex(e => e.CreatedAt);
            entity.Property(e => e.Action).IsRequired().HasMaxLength(50);
            entity.Property(e => e.CreatedAt).IsRequired();
            entity.HasOne(e => e.User)
                .WithMany()
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // ===== BackupHistory =====
        modelBuilder.Entity<BackupHistory>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.CreatedAt);
            entity.Property(e => e.FileName).IsRequired().HasMaxLength(100);
            entity.Property(e => e.FilePath).IsRequired();
            entity.Property(e => e.BackupType).HasConversion<string>();
            entity.Property(e => e.Status).HasConversion<string>();
            entity.Property(e => e.CreatedAt).IsRequired();
        });

        // ===== SmsSetting (singleton — Id=1) =====
        modelBuilder.Entity<SmsSetting>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasDefaultValue(1);
            entity.Property(e => e.Provider).HasConversion<string>();
        });
    }
}
