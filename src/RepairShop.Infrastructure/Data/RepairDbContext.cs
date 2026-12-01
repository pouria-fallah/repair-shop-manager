using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using RepairShop.Domain;
using RepairShop.Infrastructure.Identity;

namespace RepairShop.Infrastructure.Data;

public sealed class RepairDbContext(DbContextOptions<RepairDbContext> options)
    : IdentityDbContext<ShopUser>(options)
{
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Device> Devices => Set<Device>();
    public DbSet<RepairOrder> RepairOrders => Set<RepairOrder>();
    public DbSet<Part> Parts => Set<Part>();
    public DbSet<RepairPart> RepairParts => Set<RepairPart>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();
    public DbSet<RepairStatusEvent> RepairStatusEvents => Set<RepairStatusEvent>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<Payment> Payments => Set<Payment>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        base.OnModelCreating(model);
        model.Entity<ShopUser>().Property(user => user.FullName).HasMaxLength(120);

        model.Entity<Customer>(entity =>
        {
            entity.ToTable(table => table.HasCheckConstraint("CK_Customers_Mobile",
                "LEN([Mobile]) = 11 AND [Mobile] LIKE '09%' AND [Mobile] NOT LIKE '%[^0-9]%'"));
            entity.Property(x => x.FullName).HasMaxLength(120);
            entity.Property(x => x.Mobile).HasMaxLength(11).IsUnicode(false);
            entity.Property(x => x.Note).HasMaxLength(500);
            entity.HasIndex(x => x.Mobile).IsUnique();
        });

        model.Entity<Device>(entity =>
        {
            entity.Property(x => x.Category).HasMaxLength(60);
            entity.Property(x => x.Brand).HasMaxLength(60);
            entity.Property(x => x.Model).HasMaxLength(80);
            entity.Property(x => x.SerialNumber).HasMaxLength(80);
            entity.HasOne(x => x.Customer).WithMany(x => x.Devices).HasForeignKey(x => x.CustomerId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        model.Entity<RepairOrder>(entity =>
        {
            entity.ToTable(table =>
            {
                table.HasCheckConstraint("CK_RepairOrders_Status", "[Status] BETWEEN 1 AND 6");
                table.HasCheckConstraint("CK_RepairOrders_Delivery",
                    "([Status] = 5 AND [DeliveredAtUtc] IS NOT NULL) OR ([Status] <> 5 AND [DeliveredAtUtc] IS NULL)");
            });
            entity.Property(x => x.Problem).HasMaxLength(1000);
            entity.Property(x => x.IntakeNote).HasMaxLength(1000);
            entity.Property(x => x.RowVersion).IsRowVersion();
            entity.HasIndex(x => x.ReceivedAtUtc);
            entity.HasIndex(x => new { x.Status, x.ReceivedAtUtc });
            entity.HasIndex(x => x.DeviceId, "UX_RepairOrders_OpenDevice").IsUnique().HasFilter("[Status] IN (1, 2, 3, 4)");
            entity.HasOne(x => x.Device).WithMany(x => x.Repairs).HasForeignKey(x => x.DeviceId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        model.Entity<Part>(entity =>
        {
            entity.ToTable(table =>
            {
                table.HasCheckConstraint("CK_Parts_Quantity", "[Quantity] BETWEEN 0 AND 1000000");
                table.HasCheckConstraint("CK_Parts_ReorderLevel", "[ReorderLevel] BETWEEN 0 AND 1000000");
                table.HasCheckConstraint("CK_Parts_UnitPrice", "[UnitPrice] BETWEEN 0 AND 10000000000");
            });
            entity.Property(x => x.Sku).HasMaxLength(40).IsUnicode(false);
            entity.Property(x => x.Name).HasMaxLength(120);
            entity.Property(x => x.RowVersion).IsRowVersion();
            entity.HasIndex(x => x.Sku).IsUnique();
        });

        model.Entity<RepairPart>(entity =>
        {
            entity.ToTable(table =>
            {
                table.HasCheckConstraint("CK_RepairParts_Quantity", "[Quantity] BETWEEN 1 AND 10000");
                table.HasCheckConstraint("CK_RepairParts_UnitPrice", "[UnitPrice] BETWEEN 0 AND 10000000000");
            });
            entity.Ignore(x => x.Total);
            entity.Property(x => x.Sku).HasMaxLength(40).IsUnicode(false);
            entity.Property(x => x.Name).HasMaxLength(120);
            entity.HasOne(x => x.RepairOrder).WithMany(x => x.Parts).HasForeignKey(x => x.RepairOrderId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Part).WithMany().HasForeignKey(x => x.PartId).OnDelete(DeleteBehavior.Restrict);
        });

        model.Entity<StockMovement>(entity =>
        {
            entity.ToTable(table =>
            {
                table.HasCheckConstraint("CK_StockMovements_Balance", "[BalanceAfter] BETWEEN 0 AND 1000000");
                table.HasCheckConstraint("CK_StockMovements_KindAndDelta",
                    """
                    ([Kind] = 1 AND [QuantityDelta] > 0 AND [RepairOrderId] IS NULL) OR
                    ([Kind] = 2 AND [QuantityDelta] <> 0 AND [RepairOrderId] IS NULL) OR
                    ([Kind] = 3 AND [QuantityDelta] < 0 AND [RepairOrderId] IS NOT NULL) OR
                    ([Kind] = 4 AND [QuantityDelta] > 0 AND [RepairOrderId] IS NOT NULL)
                    """);
            });
            entity.Property(x => x.Note).HasMaxLength(500);
            entity.Property(x => x.ActorName).HasMaxLength(120);
            entity.HasIndex(x => new { x.PartId, x.OccurredAtUtc });
            entity.HasOne(x => x.Part).WithMany().HasForeignKey(x => x.PartId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.RepairOrder).WithMany().HasForeignKey(x => x.RepairOrderId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        model.Entity<RepairStatusEvent>(entity =>
        {
            entity.ToTable(table => table.HasCheckConstraint("CK_RepairStatusEvents_Status",
                "([FromStatus] IS NULL OR [FromStatus] BETWEEN 1 AND 6) AND [ToStatus] BETWEEN 1 AND 6"));
            entity.Property(x => x.Note).HasMaxLength(500);
            entity.Property(x => x.ActorName).HasMaxLength(120);
            entity.HasIndex(x => new { x.RepairOrderId, x.OccurredAtUtc });
            entity.HasIndex(x => new { x.ToStatus, x.OccurredAtUtc });
            entity.HasOne(x => x.RepairOrder).WithMany(x => x.Events).HasForeignKey(x => x.RepairOrderId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        model.Entity<Invoice>(entity =>
        {
            entity.ToTable(table => table.HasCheckConstraint("CK_Invoices_Amounts",
                "[LaborAmount] BETWEEN 0 AND 10000000000 AND [PartsAmount] >= 0"));
            entity.Ignore(x => x.Total);
            entity.Ignore(x => x.Paid);
            entity.Ignore(x => x.Balance);
            entity.Property(x => x.CustomerName).HasMaxLength(120);
            entity.Property(x => x.CustomerMobile).HasMaxLength(11).IsUnicode(false);
            entity.Property(x => x.DeviceDescription).HasMaxLength(220);
            entity.Property(x => x.IssuedBy).HasMaxLength(120);
            entity.HasIndex(x => x.IssuedAtUtc);
            entity.HasOne(x => x.RepairOrder).WithOne(x => x.Invoice).HasForeignKey<Invoice>(x => x.RepairOrderId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        model.Entity<Payment>(entity =>
        {
            entity.ToTable(table =>
            {
                table.HasCheckConstraint("CK_Payments_Amount", "[Amount] > 0");
                table.HasCheckConstraint("CK_Payments_Method", "[Method] BETWEEN 1 AND 3");
            });
            entity.Property(x => x.Reference).HasMaxLength(80);
            entity.Property(x => x.ReceivedBy).HasMaxLength(120);
            entity.HasIndex(x => x.PaidAtUtc);
            entity.HasOne(x => x.Invoice).WithMany(x => x.Payments).HasForeignKey(x => x.InvoiceId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
