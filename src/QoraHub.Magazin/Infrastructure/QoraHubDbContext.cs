using System.Linq.Expressions;
using QoraHub.Magazin.Modules.Clubs;
using QoraHub.Magazin.Modules.Finance;
using QoraHub.Magazin.Modules.Sales;
using QoraHub.Magazin.Modules.Shifts;
using QoraHub.Magazin.Modules.Staff;
using Microsoft.EntityFrameworkCore;

namespace QoraHub.Magazin.Infrastructure;

/// <summary>The store's database. «Club» in code = one store (точка); the name stays from QoraHub so shared code fits.</summary>
public sealed class QoraHubDbContext(DbContextOptions<QoraHubDbContext> options, TenantContext tenant)
    : DbContext(options)
{
    /// <summary>Evaluated per query by the global filter (R-TENANT-1). Empty = sees nothing.</summary>
    public Guid CurrentClubId => tenant.ClubId ?? Guid.Empty;

    public DbSet<Club> Clubs => Set<Club>();
    public DbSet<ProcessedOperation> ProcessedOperations => Set<ProcessedOperation>();
    public DbSet<AuditEntry> AuditLog => Set<AuditEntry>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<Shift> Shifts => Set<Shift>();
    public DbSet<LedgerEntry> LedgerEntries => Set<LedgerEntry>();
    public DbSet<ExpenseCategory> ExpenseCategories => Set<ExpenseCategory>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();
    public DbSet<Sale> Sales => Set<Sale>();
    public DbSet<SaleLine> SaleLines => Set<SaleLine>();
    public DbSet<SaleReturn> SaleReturns => Set<SaleReturn>();
    public DbSet<SaleReturnLine> SaleReturnLines => Set<SaleReturnLine>();

    protected override void ConfigureConventions(ModelConfigurationBuilder c)
    {
        // Enums as readable text (DATABASE.md conventions).
        c.Properties<LedgerType>().HaveConversion<string>().HaveMaxLength(30);
        c.Properties<PaymentMethod>().HaveConversion<string>().HaveMaxLength(20);
        c.Properties<ProductUnit>().HaveConversion<string>().HaveMaxLength(20);
        c.Properties<StockMoveKind>().HaveConversion<string>().HaveMaxLength(20);
    }

    protected override void OnModelCreating(ModelBuilder b)
    {

        b.Entity<Club>(e =>
        {
            e.ToTable("Clubs");
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Name).HasMaxLength(100).IsRequired();
            e.Property(x => x.TimeZone).HasMaxLength(64).IsRequired();
            e.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            e.Property(x => x.SettingsJson).HasColumnType("jsonb");
            e.Property(x => x.Version).IsRowVersion();
            e.HasQueryFilter(x => x.Id == CurrentClubId);
        });

        b.Entity<ProcessedOperation>(e =>
        {
            e.ToTable("ProcessedOperations");
            e.HasKey(x => x.OperationId);
            e.Property(x => x.Kind).HasMaxLength(100).IsRequired();
            e.Property(x => x.ResultJson).HasColumnType("jsonb");
            e.HasIndex(x => x.ClubId);
        });

        b.Entity<AuditEntry>(e =>
        {
            e.ToTable("AuditLog");
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.ActorType).HasMaxLength(20).IsRequired();
            e.Property(x => x.Action).HasMaxLength(100).IsRequired();
            e.Property(x => x.EntityType).HasMaxLength(50).IsRequired();
            e.Property(x => x.OldJson).HasColumnType("jsonb");
            e.Property(x => x.NewJson).HasColumnType("jsonb");
            e.Property(x => x.Ip).HasMaxLength(64);
            e.Property(x => x.TraceId).HasMaxLength(64);
            e.HasIndex(x => new { x.ClubId, x.OccurredAt });
            e.HasIndex(x => new { x.EntityType, x.EntityId });
        });

        b.Entity<Role>(e =>
        {
            e.ToTable("Roles");
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Name).HasMaxLength(50).IsRequired();
            e.Property(x => x.Version).IsRowVersion();
            e.HasIndex(x => new { x.ClubId, x.Name }).IsUnique().HasFilter("\"ArchivedAt\" IS NULL");
            e.HasMany(x => x.Permissions).WithOne().HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<RolePermission>(e =>
        {
            e.ToTable("RolePermissions");
            e.HasKey(x => new { x.RoleId, x.Permission });
            e.Property(x => x.Permission).HasMaxLength(64);
        });

        b.Entity<Employee>(e =>
        {
            e.ToTable("Employees");
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.DisplayName).HasMaxLength(100).IsRequired();
            e.Property(x => x.PinHash).HasMaxLength(200).IsRequired();
            e.Property(x => x.Theme).HasMaxLength(10);
            e.Property(x => x.Phone).HasMaxLength(20);
            e.Property(x => x.CloudPasswordHash).HasMaxLength(200);
            e.HasIndex(x => new { x.ClubId, x.Phone }).IsUnique().HasFilter("\"Phone\" IS NOT NULL");
            e.Property(x => x.Version).IsRowVersion();
            e.HasOne(x => x.Role).WithMany().HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.ClubId);
            e.Ignore(x => x.IsActive);
        });

        b.Entity<Shift>(e =>
        {
            e.ToTable("Shifts", t => t.HasCheckConstraint("CK_Shifts_OpeningCash", "\"OpeningCash\" >= 0"));
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Comment).HasMaxLength(500);
            e.Property(x => x.HandoverNote).HasMaxLength(500);
            e.Property(x => x.Version).IsRowVersion();
            e.HasIndex(x => x.ClubId).IsUnique().HasFilter("\"ClosedAt\" IS NULL").HasDatabaseName("IX_Shifts_Club_Open");
            e.HasIndex(x => new { x.ClubId, x.OpenedAt });
        });

        b.Entity<LedgerEntry>(e =>
        {
            e.ToTable("LedgerEntries");
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Comment).HasMaxLength(500);
            e.HasOne<Shift>().WithMany().HasForeignKey(x => x.ShiftId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ExpenseCategory>().WithMany().HasForeignKey(x => x.ExpenseCategoryId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<LedgerEntry>().WithMany().HasForeignKey(x => x.ReversalOfId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.ReversalOfId).IsUnique().HasFilter("\"ReversalOfId\" IS NOT NULL").HasDatabaseName("IX_Ledger_Reversal_Once");
            e.HasIndex(x => new { x.ClubId, x.ShiftId });
            e.HasIndex(x => new { x.ClubId, x.OccurredAt });
            e.HasIndex(x => x.OperationId);
            e.HasOne<Sale>().WithMany().HasForeignKey(x => x.SaleId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<SaleReturn>().WithMany().HasForeignKey(x => x.SaleReturnId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.SaleId);
        });

        // Stage 1: products, stock journal, receipts, returns.
        b.Entity<Product>(e =>
        {
            e.ToTable("Products", t =>
            {
                t.HasCheckConstraint("CK_Products_Price", "\"Price\" >= 0 AND \"CostPrice\" >= 0");
            });
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Name).HasMaxLength(200).IsRequired();
            e.Property(x => x.Code).HasMaxLength(50);
            e.Property(x => x.Barcode).HasMaxLength(64);
            e.Property(x => x.Version).IsRowVersion();
            e.HasIndex(x => new { x.ClubId, x.Barcode }).IsUnique().HasFilter("\"Barcode\" IS NOT NULL AND \"ArchivedAt\" IS NULL").HasDatabaseName("IX_Products_Club_Barcode");
            e.HasIndex(x => new { x.ClubId, x.Code });
            e.HasIndex(x => new { x.ClubId, x.Name });
        });

        b.Entity<StockMovement>(e =>
        {
            e.ToTable("StockMovements");
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Comment).HasMaxLength(200);
            e.HasOne<Product>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Sale>().WithMany().HasForeignKey(x => x.SaleId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<SaleReturn>().WithMany().HasForeignKey(x => x.SaleReturnId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.ProductId, x.OccurredAt });
        });

        b.Entity<Sale>(e =>
        {
            e.ToTable("Sales", t => t.HasCheckConstraint("CK_Sales_Money",
                "\"Total\" > 0 AND \"Discount\" >= 0 AND \"Total\" = \"Subtotal\" - \"Discount\" AND \"Total\" = \"CashAmount\" + \"CardAmount\" AND \"CashAmount\" >= 0 AND \"CardAmount\" >= 0"));
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasIndex(x => new { x.ClubId, x.Number }).IsUnique().HasDatabaseName("IX_Sales_Club_Number");
            e.HasIndex(x => new { x.ClubId, x.OccurredAt });
            e.HasIndex(x => x.ShiftId);
            e.HasIndex(x => x.OperationId).IsUnique();
            e.HasOne<Shift>().WithMany().HasForeignKey(x => x.ShiftId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Employee>().WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.Lines).WithOne().HasForeignKey(x => x.SaleId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<SaleLine>(e =>
        {
            e.ToTable("SaleLines", t => t.HasCheckConstraint("CK_SaleLines_Money",
                "\"Qty\" > 0 AND \"Discount\" >= 0 AND \"Amount\" = \"Gross\" - \"Discount\" AND \"Amount\" >= 0"));
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.ProductName).HasMaxLength(200).IsRequired();
            e.HasOne<Product>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.ProductId);
        });

        b.Entity<SaleReturn>(e =>
        {
            e.ToTable("SaleReturns", t => t.HasCheckConstraint("CK_SaleReturns_Amount", "\"Amount\" >= 0"));
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Reason).HasMaxLength(200);
            e.HasOne<Sale>().WithMany().HasForeignKey(x => x.SaleId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Shift>().WithMany().HasForeignKey(x => x.ShiftId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Employee>().WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.Lines).WithOne().HasForeignKey(x => x.SaleReturnId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.SaleId);
            e.HasIndex(x => new { x.ClubId, x.OccurredAt });
            e.HasIndex(x => x.OperationId).IsUnique();
        });

        b.Entity<SaleReturnLine>(e =>
        {
            e.ToTable("SaleReturnLines", t => t.HasCheckConstraint("CK_SaleReturnLines_Qty", "\"Qty\" > 0 AND \"Amount\" >= 0"));
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasOne<SaleLine>().WithMany().HasForeignKey(x => x.SaleLineId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.SaleLineId);
        });

        b.Entity<ExpenseCategory>(e =>
        {
            e.ToTable("ExpenseCategories");
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Name).HasMaxLength(50).IsRequired();
            e.HasIndex(x => new { x.ClubId, x.Name }).IsUnique().HasFilter("\"ArchivedAt\" IS NULL").HasDatabaseName("IX_ExpenseCategories_Club_Name");
        });
        // 0.26 R-PAY
        b.Entity<Modules.Staff.EmployeePay>(e =>
        {
            e.ToTable("EmployeePay");
            e.HasKey(x => x.EmployeeId);
            e.HasOne<Modules.Staff.Employee>().WithOne().HasForeignKey<Modules.Staff.EmployeePay>(x => x.EmployeeId).OnDelete(DeleteBehavior.Cascade);
        });
        b.Entity<Modules.Staff.PayAdjustment>(e =>
        {
            e.ToTable("PayAdjustments");
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Comment).HasMaxLength(200).IsRequired();
            e.HasIndex(x => new { x.ClubId, x.Month });
            e.HasOne<Modules.Staff.Employee>().WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<Modules.Staff.PayPayout>(e =>
        {
            e.ToTable("PayPayouts");
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasIndex(x => new { x.ClubId, x.Month });
            e.HasOne<Modules.Staff.Employee>().WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        });

        // Every club-owned table: FK to Clubs + tenant filter.
        foreach (var type in b.Model.GetEntityTypes().Where(t => typeof(IClubOwned).IsAssignableFrom(t.ClrType) && t.ClrType != typeof(Club)))
        {
            b.Entity(type.ClrType).HasOne(typeof(Club)).WithMany().HasForeignKey(nameof(IClubOwned.ClubId)).OnDelete(DeleteBehavior.Restrict);
            b.Entity(type.ClrType).HasQueryFilter(BuildTenantFilter(type.ClrType));
        }
    }

    private LambdaExpression BuildTenantFilter(Type clrType)
    {
        var p = Expression.Parameter(clrType, "x");
        var clubId = Expression.Property(p, nameof(IClubOwned.ClubId));
        var current = Expression.Property(Expression.Constant(this), nameof(CurrentClubId));
        return Expression.Lambda(Expression.Equal(clubId, current), p);
    }
}
