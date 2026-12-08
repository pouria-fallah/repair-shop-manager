using Microsoft.EntityFrameworkCore;
using RepairShop.Application;
using RepairShop.Domain;
using RepairShop.Infrastructure.Data;
using Xunit;

namespace RepairShop.Tests;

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
            var reopened = await ReceiveAsync(options, device, ct);
            Assert.NotEqual(id, reopened);

            await using var verify = new RepairDbContext(options);
            var movements = await verify.StockMovements.Where(item => item.RepairOrderId == id)
                .OrderBy(item => item.Id).ToListAsync(ct);
            Assert.Equal(new[] { -2, 2 }, movements.Select(item => item.QuantityDelta));
            Assert.Equal(5, (await verify.Parts.SingleAsync(item => item.Id == part, ct)).Quantity);
            Assert.False(await verify.RepairParts.AnyAsync(item => item.RepairOrderId == id, ct));
            Assert.True(await verify.RepairStatusEvents.AnyAsync(item =>
                item.RepairOrderId == id && item.ToStatus == RepairStatus.Cancelled, ct));
            Assert.True(await verify.RepairOrders.AnyAsync(item => item.Id == reopened && item.Status == RepairStatus.Received, ct));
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

    [SqlServerFact]
    public Task DifferentRepairsCannotConsumeTheSameRemainingStock() =>
        WithDatabaseAsync(async (options, ct) =>
        {
            var (device, part) = await SeedAsync(options, ct);
            int otherDeviceId;
            await using (var seed = new RepairDbContext(options))
            {
                var canonical = await seed.Devices.SingleAsync(item => item.Id == device, ct);
                var other = new Device { CustomerId = canonical.CustomerId, Brand = "Test", Model = "P2", Category = "لپ‌تاپ" };
                seed.Devices.Add(other);
                await seed.SaveChangesAsync(ct);
                otherDeviceId = other.Id;
            }
            var first = await ReceiveAsync(options, device, ct);
            var second = await ReceiveAsync(options, otherDeviceId, ct);
            await StartRepairAsync(options, first, ct);
            await StartRepairAsync(options, second, ct);

            async Task<bool> UseAsync(int orderId)
            {
                try
                {
                    await RunAsync(options, orderId, (flow, version) => flow.UsePartAsync(orderId, part, 3, version, Actor, ct), ct);
                    return true;
                }
                catch (ShopRuleException)
                {
                    return false;
                }
            }

            var outcomes = await Task.WhenAll(UseAsync(first), UseAsync(second));
            Assert.Single(outcomes, success => success);
            await using var verify = new RepairDbContext(options);
            Assert.Equal(2, (await verify.Parts.SingleAsync(ct)).Quantity);
            var usage = await verify.RepairParts.SingleAsync(ct);
            var movement = await verify.StockMovements.SingleAsync(item => item.Kind == MovementKind.Consumption, ct);
            Assert.Equal(3, usage.Quantity);
            Assert.Equal(-3, movement.QuantityDelta);
            Assert.Equal(usage.RepairOrderId, movement.RepairOrderId);
            Assert.Equal(2, movement.BalanceAfter);
        });

    [SqlServerFact]
    public Task ReceiptAndCorrectionValidateBalancesAndRejectStaleInventoryForms() =>
        WithDatabaseAsync(async (options, ct) =>
        {
            var (_, partId) = await SeedAsync(options, ct);

            async Task<string> VersionAsync()
            {
                await using var read = new RepairDbContext(options);
                return Convert.ToBase64String(await read.Parts.Select(item => item.RowVersion).SingleAsync(ct));
            }

            async Task AdjustAsync(MovementKind kind, int delta, string? note, string version)
            {
                await using var write = new RepairDbContext(options);
                await new InventoryService(new EfWorkshopStore(write), TimeProvider.System)
                    .AdjustAsync(partId, kind, delta, note, version, Actor, ct);
            }

            var originalVersion = await VersionAsync();
            await Assert.ThrowsAsync<ShopRuleException>(() => AdjustAsync(MovementKind.Receipt, -1, "منفی", originalVersion));
            await Assert.ThrowsAsync<ShopRuleException>(() => AdjustAsync(MovementKind.Adjustment, -6, "مازاد", originalVersion));
            await Assert.ThrowsAsync<ShopRuleException>(() => AdjustAsync(MovementKind.Adjustment, -2, null, originalVersion));
            await AdjustAsync(MovementKind.Adjustment, -2, "اصلاح شمارش", originalVersion);
            await Assert.ThrowsAsync<ShopRuleException>(() => AdjustAsync(MovementKind.Receipt, 2, "نسخهٔ قدیمی", originalVersion));
            await AdjustAsync(MovementKind.Receipt, 2, "رسید تازه", await VersionAsync());

            await using var verify = new RepairDbContext(options);
            Assert.Equal(5, (await verify.Parts.SingleAsync(ct)).Quantity);
            var ledger = await verify.StockMovements.OrderBy(item => item.Id).ToArrayAsync(ct);
            Assert.Equal(new[] { 5, -2, 2 }, ledger.Select(item => item.QuantityDelta));
            Assert.Equal(new[] { 5, 3, 5 }, ledger.Select(item => item.BalanceAfter));
            Assert.All(ledger, movement => Assert.Equal(Actor, movement.ActorName));
        });

    private static async Task WithDatabaseAsync(Func<DbContextOptions<RepairDbContext>, CancellationToken, Task> test)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var database = new SqlTestDatabase();
        await database.MigrateAsync(ct);
        await test(database.Options, ct);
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
        await new InventoryService(new EfWorkshopStore(db), TimeProvider.System).AdjustAsync(part.Id, MovementKind.Receipt, 5,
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

    private static RepairWorkflow Workflow(RepairDbContext db)
    {
        var store = new EfWorkshopStore(db);
        return new RepairWorkflow(store, new InventoryService(store, TimeProvider.System), TimeProvider.System);
    }
}
