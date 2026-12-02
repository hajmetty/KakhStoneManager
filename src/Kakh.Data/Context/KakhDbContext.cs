using Kakh.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Kakh.Data.Context;

public class KakhDbContext : DbContext
{
    public KakhDbContext(DbContextOptions<KakhDbContext> options) : base(options)
    {
    }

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

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<User>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.Username).IsUnique();
            entity.Property(e => e.Role).HasConversion<string>();
            entity.HasMany(e => e.Permissions)
                .WithOne(p => p.User)
                .HasForeignKey(p => p.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Permission>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.UserId, e.ModuleKey }).IsUnique();
        });

        modelBuilder.Entity<StoreInfo>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasDefaultValue(1);
        });

        modelBuilder.Entity<Unit>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.Name).IsUnique();
            entity.HasMany(e => e.Products)
                .WithOne(p => p.Unit)
                .HasForeignKey(p => p.UnitId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Product>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.Code).IsUnique();
            entity.HasIndex(e => e.Name);
            entity.Property(e => e.CurrentStock).HasDefaultValue(0);
        });

        modelBuilder.Entity<Customer>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.Mobile);
            entity.Property(e => e.DebtAmount).HasDefaultValue(0);
        });

        modelBuilder.Entity<Invoice>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.InvoiceNumber).IsUnique();
            entity.Property(e => e.Status).HasConversion<string>();
            entity.Property(e => e.PaymentMethod).HasConversion<string>();
            entity.Property(e => e.PaperSize).HasConversion<string>();
            entity.HasMany(e => e.Items)
                .WithOne(i => i.Invoice)
                .HasForeignKey(i => i.InvoiceId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<InvoiceItem>(entity =>
        {
            entity.HasKey(e => e.Id);
        });

        modelBuilder.Entity<BankCheck>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.DueDate);
            entity.Property(e => e.Status).HasConversion<string>();
        });

        modelBuilder.Entity<Return>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.ReturnNumber).IsUnique();
            entity.HasMany(e => e.Items)
                .WithOne(i => i.Return)
                .HasForeignKey(i => i.ReturnId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Income>(entity => { entity.HasKey(e => e.Id); });
        modelBuilder.Entity<Expense>(entity => { entity.HasKey(e => e.Id); });
        modelBuilder.Entity<ActivityLog>(entity => { entity.HasKey(e => e.Id); });
        modelBuilder.Entity<BackupHistory>(entity => { entity.HasKey(e => e.Id); entity.Property(e => e.BackupType).HasConversion<string>(); entity.Property(e => e.Status).HasConversion<string>(); });
        modelBuilder.Entity<SmsSetting>(entity => { entity.HasKey(e => e.Id); entity.Property(e => e.Id).HasDefaultValue(1); entity.Property(e => e.Provider).HasConversion<string>(); });
    }
}
