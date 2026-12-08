using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using RepairShop.Domain;
using Xunit;

namespace RepairShop.Tests;

public sealed class SqlSchemaTests
{
    [SqlServerFact]
    public async Task DatabaseEnforcesChecksAndRestrictedForeignKeys()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var database = new SqlTestDatabase();
        await database.MigrateAsync(ct);
        await database.MigrateAsync(ct);
        await using var db = database.CreateContext();
        Assert.NotEmpty(await db.Database.GetAppliedMigrationsAsync(ct));
        Assert.Empty(await db.Database.GetPendingMigrationsAsync(ct));

        async Task RejectAsync(FormattableString statement, string constraint)
        {
            var error = await Assert.ThrowsAsync<SqlException>(() => db.Database.ExecuteSqlInterpolatedAsync(statement, ct));
            Assert.Equal(547, error.Number);
            Assert.Contains(constraint, error.Message);
        }

        var now = new DateTime(2026, 12, 8, 8, 0, 0, DateTimeKind.Utc);
        await RejectAsync($"INSERT INTO Customers (FullName, Mobile, CreatedAtUtc) VALUES ({"مشتری آزمون"}, {"0912345678A"}, {now})",
            "CK_Customers_Mobile");
        await RejectAsync($"INSERT INTO Parts (Sku, Name, UnitPrice, Quantity, ReorderLevel, IsActive) VALUES ({"NEGATIVE"}, {"آزمون"}, {1}, {-1}, {0}, {true})",
            "CK_Parts_Quantity");

        var device = new Device
        {
            Brand = "Schema test", Category = "لپ‌تاپ", Model = "A1",
            Customer = new Customer { FullName = "مشتری آزمون", Mobile = "09123456789", CreatedAtUtc = now }
        };
        db.Devices.Add(device);
        await db.SaveChangesAsync(ct);
        await RejectAsync($"DELETE FROM Customers WHERE Id = {device.CustomerId}", "FK_Devices_Customers_CustomerId");
        await RejectAsync($"INSERT INTO RepairOrders (DeviceId, Status, Problem, ReceivedAtUtc, UpdatedAtUtc) VALUES ({device.Id}, {(int)RepairStatus.Delivered}, {"آزمون"}, {now}, {now})",
            "CK_RepairOrders_Delivery");

        Assert.Equal(1, await db.Customers.CountAsync(ct));
        Assert.Equal(1, await db.Devices.CountAsync(ct));
        Assert.False(await db.Parts.AnyAsync(ct));
        Assert.False(await db.RepairOrders.AnyAsync(ct));
    }
}
