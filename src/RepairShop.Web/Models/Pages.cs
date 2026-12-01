using Microsoft.EntityFrameworkCore;
using RepairShop.Domain;

namespace RepairShop.Web.Models;

public sealed record Pagination(int Current, int TotalPages, int TotalItems);

public sealed record Page<T>(IReadOnlyList<T> Items, Pagination Pagination)
{
    public static async Task<Page<T>> LoadAsync(IQueryable<T> query, int page, CancellationToken ct)
    {
        const int pageSize = 20;
        var count = await query.CountAsync(ct);
        var totalPages = Math.Max(1, (int)Math.Ceiling(count / (double)pageSize));
        var current = Math.Clamp(page, 1, totalPages);
        var items = await query.Skip((current - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new Page<T>(items, new Pagination(current, totalPages, count));
    }
}

public sealed record DashboardPage(int OpenRepairs, int ReadyRepairs, int LowStock, long PaidThisMonth,
    IReadOnlyList<RepairOrder> RecentRepairs, IReadOnlyList<Part> ReorderParts);

public sealed record RepairListPage(Page<RepairOrder> Orders, string Search, RepairStatus? Status, bool OpenOnly);

public sealed record RepairDetailsPage(RepairOrder Order, IReadOnlyList<Part> AvailableParts);

public sealed record PartListPage(Page<Part> Parts, string Search, bool LowStock);

public sealed record InventoryPage(Part Part, Page<StockMovement> Movements);

public sealed record StaffEntry(string FullName, string Email, string Role);

public sealed record ReportPage(string From, string To, int Received, int Delivered, int Cancelled,
    int Invoices, long Billed, long Paid, long TotalOpenBalance, IReadOnlyList<Payment> RecentPayments);
