using RepairShop.Domain;

namespace RepairShop.Application;

public interface IWorkshopStore
{
    Task<bool> DeviceExistsAsync(int deviceId, CancellationToken ct);
    Task<RepairOrder?> FindRepairAsync(int id, CancellationToken ct);
    Task<Part?> FindPartAsync(int id, CancellationToken ct);
    Task<Customer?> FindCustomerAsync(int id, CancellationToken ct);
    Task<Device?> FindDeviceAsync(int id, CancellationToken ct);
    void AddRepair(RepairOrder repair);
    void AddMovement(StockMovement movement);
    void RemoveUsage(RepairPart usage);
    void AddCustomer(Customer customer);
    void AddDevice(Device device);
    void AddPart(Part part);
    Task<WorkshopWriteResult> SaveAsync(RepairOrder? modifiedRepair, CancellationToken ct);
}

public enum WorkshopWriteResult
{
    Saved,
    ConcurrentUpdate,
    Duplicate
}
