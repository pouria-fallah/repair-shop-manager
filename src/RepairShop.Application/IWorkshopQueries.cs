using RepairShop.Domain;

namespace RepairShop.Application;

public interface IWorkshopQueries
{
    Task<Page<Customer>> SearchCustomersAsync(string search, string mobile, int page, CancellationToken ct);
    Task<Customer?> FindCustomerAsync(int id, CancellationToken ct);
    Task<Device?> FindDeviceAsync(int id, CancellationToken ct);
    Task<IReadOnlyList<Device>> FindIntakeDevicesAsync(int selectedId, string search, string mobile, CancellationToken ct);
    Task<Page<RepairOrder>> SearchRepairsAsync(string search, string mobile, int? ticket, RepairStatus? status,
        bool openOnly, int page, CancellationToken ct);
    Task<RepairOrder?> FindRepairDetailsAsync(int id, CancellationToken ct);
    Task<Invoice?> FindInvoiceAsync(int repairId, CancellationToken ct);
    Task<Page<Part>> SearchPartsAsync(string search, bool lowStock, int page, CancellationToken ct);
    Task<Part?> FindPartAsync(int id, CancellationToken ct);
    Task<IReadOnlyList<Part>> ListAvailablePartsAsync(CancellationToken ct);
    Task<Page<StockMovement>> ListStockMovementsAsync(int partId, int page, CancellationToken ct);
    Task<WorkshopDashboard> ReadDashboardAsync(DateTime startUtc, DateTime endUtc, CancellationToken ct);
    Task<WorkshopReport> ReadReportAsync(DateTime startUtc, DateTime endUtc, CancellationToken ct);
}

public sealed record Pagination(int Current, int TotalPages, int TotalItems);

public sealed record Page<T>(IReadOnlyList<T> Items, Pagination Pagination);

public sealed record WorkshopDashboard(int OpenRepairs, int ReadyRepairs, int LowStock, long PaidThisMonth,
    IReadOnlyList<RepairOrder> RecentRepairs, IReadOnlyList<Part> ReorderParts);

public sealed record WorkshopReport(int Received, int Delivered, int Cancelled, int Invoices, long Billed,
    long Paid, long TotalOpenBalance, IReadOnlyList<Payment> RecentPayments);
