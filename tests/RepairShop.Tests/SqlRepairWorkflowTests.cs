using System.Runtime.CompilerServices;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using RepairShop.Domain;
using RepairShop.Infrastructure.Data;
using RepairShop.Infrastructure.Services;
using Xunit;

namespace RepairShop.Tests;

public sealed class SqlServerFactAttribute : FactAttribute
{
    public const string ConnectionVariable = "RepairShop_TestSql";

    public SqlServerFactAttribute([CallerFilePath] string? sourceFilePath = null, [CallerLineNumber] int sourceLineNumber = -1)
        : base(sourceFilePath, sourceLineNumber)
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(ConnectionVariable)))
            Skip = $"Set {ConnectionVariable} to enable disposable SQL Server integration databases.";
    }
}

public sealed class SqlRepairWorkflowTests
{
    private const string Actor = "کاربر آزمون";

    [SqlServerFact]
    public Task RepairCanBeDeliveredOnlyAfterItsInvoiceIsFullyPaid() =>
        WithDatabaseAsync(async (options, ct) =>
        {
            var (device, part) = await SeedAsync(options, ct);
            var id = await ReceiveAsync(options, device, ct);
            await Assert.ThrowsAsync<ShopRuleException>(() => ReceiveAsync(options, device, ct));
            await StartRepairAsync(options, id, ct);
            await RunAsync(options, id, (flow, version) => flow.UsePartAsync(id, part, 2, version, Actor, ct), ct);
            await RunAsync(options, id, (flow, version) => flow.ChangeStatusAsync(id, RepairStatus.Ready, null, version, Actor, ct), ct);
            await RunAsync(options, id, (flow, version) => flow.IssueInvoiceAsync(id, 80_000, version, Actor, ct), ct);

            var staleVersion = await ReadVersionAsync(options, id, ct);
            await RunAsync(options, id, (flow, version) => flow.PayAsync(id, 150_000, PaymentMethod.Card, "TEST-1", version, Actor, ct), ct);
            await Assert.ThrowsAsync<ShopRuleException>(() => RunAsync(options, id,
                (flow, _) => flow.PayAsync(id, 150_000, PaymentMethod.Card, "TEST-1", staleVersion, Actor, ct), ct));
            await Assert.ThrowsAsync<ShopRuleException>(() => RunAsync(options, id,
                (flow, version) => flow.ChangeStatusAsync(id, RepairStatus.Delivered, null, version, Actor, ct), ct));
            await Assert.ThrowsAsync<ShopRuleException>(() => RunAsync(options, id,
                (flow, version) => flow.PayAsync(id, 130_001, PaymentMethod.Cash, null, version, Actor, ct), ct));

            await RunAsync(options, id, (flow, version) => flow.PayAsync(id, 130_000, PaymentMethod.Cash, null, version, Actor, ct), ct);
            await RunAsync(options, id, (flow, version) => flow.ChangeStatusAsync(id, RepairStatus.Delivered, null, version, Actor, ct), ct);

            await using var verify = new RepairDbContext(options);
            var order = await verify.RepairOrders.Include(item => item.Invoice).ThenInclude(invoice => invoice!.Payments)
                .Include(item => item.Parts).SingleAsync(item => item.Id == id, ct);
            Assert.Equal(RepairStatus.Delivered, order.Status);
            Assert.NotNull(order.DeliveredAtUtc);
            Assert.NotNull(order.Invoice);
            Assert.Equal(280_000, order.Invoice.Total);
            Assert.Equal(0, order.Invoice.Balance);
            Assert.Equal(2, order.Invoice.Payments.Count);
            Assert.Equal(200_000, Assert.Single(order.Parts).Total);
            Assert.Equal(3, (await verify.Parts.SingleAsync(item => item.Id == part, ct)).Quantity);
        });

    [SqlServerFact]
    public Task CancellationRestoresConsumedStockAndRetainsAuditHistory() =>
        WithDatabaseAsync(async (options, ct) =>
        {
            var (device, part) = await SeedAsync(options, ct);
            var id = await ReceiveAsync(options, device, ct);
            await StartRepairAsync(options, id, ct);
            await Assert.ThrowsAsync<ShopRuleException>(() => RunAsync(options, id,
                (flow, version) => flow.UsePartAsync(id, part, 6, version, Actor, ct), ct));
            await RunAsync(options, id, (flow, version) => flow.UsePartAsync(id, part, 2, version, Actor, ct), ct);
            await RunAsync(options, id, (flow, version) => flow.ChangeStatusAsync(id, RepairStatus.Cancelled, "درخواست مشتری", version, Actor, ct), ct);
            await Assert.ThrowsAsync<ShopRuleException>(() => RunAsync(options, id,
                (flow, version) => flow.ChangeStatusAsync(id, RepairStatus.Cancelled, "تلاش دوباره", version, Actor, ct), ct));

            await using var verify = new RepairDbContext(options);
            var movements = await verify.StockMovements.Where(item => item.RepairOrderId == id)
                .OrderBy(item => item.Id).ToListAsync(ct);
            Assert.Equal(new[] { -2, 2 }, movements.Select(item => item.QuantityDelta));
            Assert.Equal(5, (await verify.Parts.SingleAsync(item => item.Id == part, ct)).Quantity);
            Assert.False(await verify.RepairParts.AnyAsync(item => item.RepairOrderId == id, ct));
            Assert.True(await verify.RepairStatusEvents.AnyAsync(item =>
                item.RepairOrderId == id && item.ToStatus == RepairStatus.Cancelled, ct));
        });

    [SqlServerFact]
    public Task ConcurrentConsumptionKeepsStockAndRowsConsistent() =>
        WithDatabaseAsync(async (options, ct) =>
        {
            var (device, part) = await SeedAsync(options, ct);
            var id = await ReceiveAsync(options, device, ct);
            await StartRepairAsync(options, id, ct);
            var version = await ReadVersionAsync(options, id, ct);

            async Task<bool> UseAsync()
            {
                try
                {
                    await RunAsync(options, id, (flow, _) => flow.UsePartAsync(id, part, 3, version, Actor, ct), ct);
                    return true;
                }
                catch (ShopRuleException)
                {
                    return false;
                }
            }

            var results = await Task.WhenAll(UseAsync(), UseAsync());
            Assert.Single(results, success => success);
            await using var verify = new RepairDbContext(options);
            Assert.Equal(2, (await verify.Parts.SingleAsync(item => item.Id == part, ct)).Quantity);
            Assert.Equal(1, await verify.RepairParts.CountAsync(item => item.RepairOrderId == id, ct));
            Assert.Equal(1, await verify.StockMovements.CountAsync(item => item.RepairOrderId == id, ct));
        });

    private static async Task WithDatabaseAsync(Func<DbContextOptions<RepairDbContext>, CancellationToken, Task> test)
    {
        var ct = TestContext.Current.CancellationToken;
        var server = Environment.GetEnvironmentVariable(SqlServerFactAttribute.ConnectionVariable)!;
        var connection = new SqlConnectionStringBuilder(server);
        if (!string.IsNullOrEmpty(connection.AttachDBFilename))
            throw new InvalidOperationException("Integration tests need a server connection without AttachDBFilename.");
        connection.InitialCatalog = $"RepairShop_Test_{Guid.NewGuid():N}";
        var options = new DbContextOptionsBuilder<RepairDbContext>()
            .UseSqlServer(connection.ConnectionString, sql => sql.UseCompatibilityLevel(150)).Options;

        await using var db = new RepairDbContext(options);
        try
        {
            await db.Database.MigrateAsync(ct);
            await test(options, ct);
        }
        finally
        {
            await db.Database.EnsureDeletedAsync(CancellationToken.None);
        }
    }

    private static async Task<(int Device, int Part)> SeedAsync(DbContextOptions<RepairDbContext> options, CancellationToken ct)
    {
        await using var db = new RepairDbContext(options);
        var device = new Device
        {
            Brand = "Test", Model = "P1", Category = "لپ‌تاپ",
            Customer = new Customer { FullName = "مشتری آزمون", Mobile = "09000000019", CreatedAtUtc = DateTime.UtcNow }
        };
        var part = new Part { Sku = "TEST-PART", Name = "قطعهٔ آزمون", UnitPrice = 100_000, ReorderLevel = 1 };
        db.AddRange(device, part);
        await db.SaveChangesAsync(ct);
        await new InventoryService(db, TimeProvider.System).AdjustAsync(part.Id, MovementKind.Receipt, 5,
            "موجودی افتتاحیهٔ آزمون", Convert.ToBase64String(part.RowVersion), Actor, ct);
        return (device.Id, part.Id);
    }

    private static async Task<int> ReceiveAsync(DbContextOptions<RepairDbContext> options, int device, CancellationToken ct)
    {
        await using var db = new RepairDbContext(options);
        return await Workflow(db).ReceiveAsync(device, "دستگاه شارژ نمی‌شود.", null, Actor, ct);
    }

    private static async Task StartRepairAsync(DbContextOptions<RepairDbContext> options, int id, CancellationToken ct)
    {
        await RunAsync(options, id, (flow, version) => flow.ChangeStatusAsync(id, RepairStatus.Diagnosing, null, version, Actor, ct), ct);
        await RunAsync(options, id, (flow, version) => flow.ChangeStatusAsync(id, RepairStatus.InProgress, null, version, Actor, ct), ct);
    }

    private static async Task<string> ReadVersionAsync(DbContextOptions<RepairDbContext> options, int id, CancellationToken ct)
    {
        await using var db = new RepairDbContext(options);
        var bytes = await db.RepairOrders.Where(item => item.Id == id).Select(item => item.RowVersion).SingleAsync(ct);
        return Convert.ToBase64String(bytes);
    }

    private static async Task RunAsync(DbContextOptions<RepairDbContext> options, int id,
        Func<RepairWorkflow, string, Task> command, CancellationToken ct)
    {
        var version = await ReadVersionAsync(options, id, ct);
        await using var db = new RepairDbContext(options);
        await command(Workflow(db), version);
    }

    private static RepairWorkflow Workflow(RepairDbContext db) =>
        new(db, new InventoryService(db, TimeProvider.System), TimeProvider.System);
}
