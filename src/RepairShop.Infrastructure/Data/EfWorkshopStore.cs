using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using RepairShop.Application;
using RepairShop.Domain;

namespace RepairShop.Infrastructure.Data;

public sealed class EfWorkshopStore(RepairDbContext db) : IWorkshopStore
{
    public Task<bool> DeviceExistsAsync(int deviceId, CancellationToken ct) =>
        db.Devices.AnyAsync(device => device.Id == deviceId, ct);

    public Task<RepairOrder?> FindRepairAsync(int id, CancellationToken ct) =>
        db.RepairOrders.Include(order => order.Invoice).ThenInclude(invoice => invoice!.Payments)
            .Include(order => order.Device).ThenInclude(device => device.Customer)
            .Include(order => order.Parts).ThenInclude(usage => usage.Part)
            .AsSplitQuery().SingleOrDefaultAsync(order => order.Id == id, ct);

    public async Task<Part?> FindPartAsync(int id, CancellationToken ct) => await db.Parts.FindAsync([id], ct);

    public async Task<Customer?> FindCustomerAsync(int id, CancellationToken ct) => await db.Customers.FindAsync([id], ct);

    public async Task<Device?> FindDeviceAsync(int id, CancellationToken ct) => await db.Devices.FindAsync([id], ct);

    public void AddRepair(RepairOrder repair) => db.RepairOrders.Add(repair);

    public void AddMovement(StockMovement movement) => db.StockMovements.Add(movement);

    public void RemoveUsage(RepairPart usage) => db.RepairParts.Remove(usage);

    public void AddCustomer(Customer customer) => db.Customers.Add(customer);

    public void AddDevice(Device device) => db.Devices.Add(device);

    public void AddPart(Part part) => db.Parts.Add(part);

    public async Task<WorkshopWriteResult> SaveAsync(RepairOrder? modifiedRepair, CancellationToken ct)
    {
        // The root rowversion also guards commands that modify only dependent rows.
        if (modifiedRepair is not null)
            db.Entry(modifiedRepair).Property(repair => repair.UpdatedAtUtc).IsModified = true;

        try
        {
            await db.SaveChangesAsync(ct);
            return WorkshopWriteResult.Saved;
        }
        catch (DbUpdateException error) when (error is DbUpdateConcurrencyException ||
            error.InnerException is SqlException { Number: 1205 })
        {
            db.ChangeTracker.Clear();
            return WorkshopWriteResult.ConcurrentUpdate;
        }
        catch (DbUpdateException error) when (error.InnerException is SqlException { Number: 2601 or 2627 })
        {
            db.ChangeTracker.Clear();
            return WorkshopWriteResult.Duplicate;
        }
    }
}
