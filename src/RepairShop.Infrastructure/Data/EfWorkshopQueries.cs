using Microsoft.EntityFrameworkCore;
using RepairShop.Application;
using RepairShop.Domain;

namespace RepairShop.Infrastructure.Data;

public sealed class EfWorkshopQueries(RepairDbContext db) : IWorkshopQueries
{
    private IQueryable<RepairOrder> ListedRepairs =>
        db.RepairOrders.AsNoTracking().Include(order => order.Device).ThenInclude(device => device.Customer);

    private IQueryable<Part> LowStockParts =>
        db.Parts.AsNoTracking().Where(part => part.IsActive && part.Quantity <= part.ReorderLevel);

    public Task<Page<Customer>> SearchCustomersAsync(string search, string mobile, int page, CancellationToken ct)
    {
        var query = db.Customers.AsNoTracking();
        if (search.Length > 0)
            query = query.Where(customer => customer.FullName.Contains(search) || customer.Mobile.Contains(mobile));

        return ReadPageAsync(query.OrderBy(customer => customer.FullName).ThenBy(customer => customer.Id), page, ct);
    }

    public Task<Customer?> FindCustomerAsync(int id, CancellationToken ct) => db.Customers.AsNoTracking()
        .Include(customer => customer.Devices).SingleOrDefaultAsync(customer => customer.Id == id, ct);

    public Task<Device?> FindDeviceAsync(int id, CancellationToken ct) => db.Devices.AsNoTracking()
        .Include(device => device.Customer).SingleOrDefaultAsync(device => device.Id == id, ct);

    public async Task<IReadOnlyList<Device>> FindIntakeDevicesAsync(int selectedId, string search, string mobile, CancellationToken ct)
    {
        var query = db.Devices.AsNoTracking().Include(device => device.Customer).AsQueryable();
        if (search.Length > 0)
            query = query.Where(device => device.Id == selectedId || device.Customer.FullName.Contains(search) ||
                device.Customer.Mobile.Contains(mobile) || device.Brand.Contains(search) || device.Model.Contains(search) ||
                (device.SerialNumber != null && device.SerialNumber.Contains(search)));

        return await query.OrderByDescending(device => device.Id == selectedId)
            .ThenByDescending(device => device.Id).Take(50).ToListAsync(ct);
    }

    public Task<Page<RepairOrder>> SearchRepairsAsync(string search, string mobile, int? ticket,
        RepairStatus? status, bool openOnly, int page, CancellationToken ct)
    {
        var query = ListedRepairs;
        if (search.Length > 0)
            query = query.Where(order => order.Id == ticket || order.Device.Customer.FullName.Contains(search) ||
                order.Device.Customer.Mobile.Contains(mobile) || order.Device.Brand.Contains(search) ||
                order.Device.Model.Contains(search) || (order.Device.SerialNumber != null && order.Device.SerialNumber.Contains(search)));
        if (status.HasValue)
            query = query.Where(order => order.Status == status.Value);
        if (openOnly)
            query = OpenRepairs(query);

        return ReadPageAsync(NewestFirst(query), page, ct);
    }

    public Task<RepairOrder?> FindRepairDetailsAsync(int id, CancellationToken ct) => ListedRepairs
        .Include(order => order.Parts).Include(order => order.Events)
        .Include(order => order.Invoice).ThenInclude(invoice => invoice!.Payments)
        .AsSplitQuery().SingleOrDefaultAsync(order => order.Id == id, ct);

    public Task<Invoice?> FindInvoiceAsync(int repairId, CancellationToken ct) => db.Invoices.AsNoTracking()
        .Include(item => item.Payments).Include(item => item.RepairOrder).ThenInclude(order => order.Parts)
        .AsSplitQuery().SingleOrDefaultAsync(item => item.RepairOrderId == repairId, ct);

    public Task<Page<Part>> SearchPartsAsync(string search, bool lowStock, int page, CancellationToken ct)
    {
        var query = lowStock ? LowStockParts : db.Parts.AsNoTracking();
        if (search.Length > 0)
            query = query.Where(part => part.Name.Contains(search) || part.Sku.Contains(search));

        return ReadPageAsync(query.OrderByDescending(part => part.IsActive).ThenBy(part => part.Name)
            .ThenBy(part => part.Id), page, ct);
    }

    public Task<Part?> FindPartAsync(int id, CancellationToken ct) =>
        db.Parts.AsNoTracking().SingleOrDefaultAsync(part => part.Id == id, ct);

    public async Task<IReadOnlyList<Part>> ListAvailablePartsAsync(CancellationToken ct) =>
        await db.Parts.AsNoTracking().Where(part => part.IsActive && part.Quantity > 0)
            .OrderBy(part => part.Name).ThenBy(part => part.Id).ToListAsync(ct);

    public Task<Page<StockMovement>> ListStockMovementsAsync(int partId, int page, CancellationToken ct) =>
        ReadPageAsync(db.StockMovements.AsNoTracking().Where(item => item.PartId == partId)
            .OrderByDescending(item => item.OccurredAtUtc).ThenByDescending(item => item.Id), page, ct);

    public async Task<WorkshopDashboard> ReadDashboardAsync(DateTime startUtc, DateTime endUtc, CancellationToken ct)
    {
        var open = await OpenRepairs(db.RepairOrders).CountAsync(ct);
        var ready = await db.RepairOrders.CountAsync(order => order.Status == RepairStatus.Ready, ct);
        var low = await LowStockParts.CountAsync(ct);
        var reorder = await LowStockParts.OrderBy(part => part.Quantity).ThenBy(part => part.Id).Take(5).ToListAsync(ct);
        var latest = await NewestFirst(ListedRepairs).Take(7).ToListAsync(ct);
        var paid = await PaymentsInRange(startUtc, endUtc).SumAsync(payment => (long?)payment.Amount, ct) ?? 0;
        return new WorkshopDashboard(open, ready, low, paid, latest, reorder);
    }

    public async Task<WorkshopReport> ReadReportAsync(DateTime startUtc, DateTime endUtc, CancellationToken ct)
    {
        var received = await db.RepairOrders.CountAsync(order => order.ReceivedAtUtc >= startUtc && order.ReceivedAtUtc < endUtc, ct);
        var delivered = await db.RepairOrders.CountAsync(order => order.DeliveredAtUtc >= startUtc && order.DeliveredAtUtc < endUtc, ct);
        var cancelled = await db.RepairStatusEvents.CountAsync(item => item.ToStatus == RepairStatus.Cancelled &&
            item.OccurredAtUtc >= startUtc && item.OccurredAtUtc < endUtc, ct);
        var invoices = await db.Invoices.Where(invoice => invoice.IssuedAtUtc >= startUtc && invoice.IssuedAtUtc < endUtc)
            .GroupBy(_ => 1).Select(group => new
            {
                Count = group.Count(),
                Total = group.Sum(invoice => invoice.LaborAmount + invoice.PartsAmount)
            }).SingleOrDefaultAsync(ct);
        var payments = PaymentsInRange(startUtc, endUtc);
        var paid = await payments.SumAsync(payment => (long?)payment.Amount, ct) ?? 0;
        var balance = await db.Invoices.Select(invoice => (long?)(invoice.LaborAmount + invoice.PartsAmount))
            .Concat(db.Payments.Select(payment => (long?)-payment.Amount)).SumAsync(ct) ?? 0;
        var recent = await payments.Include(payment => payment.Invoice).OrderByDescending(payment => payment.PaidAtUtc)
            .ThenByDescending(payment => payment.Id).Take(25).ToListAsync(ct);
        return new WorkshopReport(received, delivered, cancelled, invoices?.Count ?? 0, invoices?.Total ?? 0, paid, balance, recent);
    }

    private IQueryable<Payment> PaymentsInRange(DateTime startUtc, DateTime endUtc) => db.Payments.AsNoTracking()
        .Where(payment => payment.PaidAtUtc >= startUtc && payment.PaidAtUtc < endUtc);

    private static IQueryable<RepairOrder> OpenRepairs(IQueryable<RepairOrder> query) =>
        query.Where(order => order.Status != RepairStatus.Delivered && order.Status != RepairStatus.Cancelled);

    private static IOrderedQueryable<RepairOrder> NewestFirst(IQueryable<RepairOrder> query) =>
        query.OrderByDescending(order => order.ReceivedAtUtc).ThenByDescending(order => order.Id);

    private static async Task<Page<T>> ReadPageAsync<T>(IOrderedQueryable<T> query, int page, CancellationToken ct)
    {
        const int pageSize = 20;
        var count = await query.CountAsync(ct);
        var totalPages = Math.Max(1, (int)Math.Ceiling(count / (double)pageSize));
        var current = Math.Clamp(page, 1, totalPages);
        var items = await query.Skip((current - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new Page<T>(items, new Pagination(current, totalPages, count));
    }
}
