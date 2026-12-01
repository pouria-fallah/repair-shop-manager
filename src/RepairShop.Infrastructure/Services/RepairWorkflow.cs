using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using RepairShop.Domain;
using RepairShop.Infrastructure.Data;

namespace RepairShop.Infrastructure.Services;

public sealed class RepairWorkflow(RepairDbContext db, InventoryService inventory, TimeProvider clock)
{
    public async Task<int> ReceiveAsync(int deviceId, string problem, string? note, string actor, CancellationToken ct)
    {
        if (!await db.Devices.AnyAsync(device => device.Id == deviceId, ct))
            throw new ShopRuleException("دستگاه انتخاب‌شده پیدا نشد.");

        var now = clock.GetUtcNow().UtcDateTime;
        var repair = new RepairOrder
        {
            DeviceId = deviceId,
            Problem = problem.Trim(),
            IntakeNote = note?.Trim(),
            Status = RepairStatus.Received,
            ReceivedAtUtc = now,
            UpdatedAtUtc = now
        };
        repair.Events.Add(new RepairStatusEvent
        {
            ToStatus = RepairStatus.Received,
            Note = "ثبت پذیرش دستگاه",
            ActorName = actor,
            OccurredAtUtc = now
        });
        db.RepairOrders.Add(repair);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException error) when (error.InnerException is SqlException { Number: 2601 or 2627 })
        {
            throw new ShopRuleException("این دستگاه یک پروندهٔ باز دارد. وضعیت آن را در فهرست تعمیرها بررسی کنید.");
        }
        return repair.Id;
    }

    public async Task ChangeStatusAsync(int id, RepairStatus next, string? note, string? version, string actor, CancellationToken ct)
    {
        var repair = await LoadAsync(id, version, ct);
        if (!RepairRules.NextStatuses(repair.Status, repair.Invoice is not null).Contains(next))
            throw new ShopRuleException("تغییر وضعیت انتخاب‌شده در این مرحله مجاز نیست.");

        note = note?.Trim();
        if (note?.Length > 500)
            throw new ShopRuleException("یادداشت وضعیت باید حداکثر ۵۰۰ نویسه باشد.");

        var now = clock.GetUtcNow().UtcDateTime;
        if (next == RepairStatus.Delivered)
        {
            if (!RepairRules.CanDeliver(repair.Invoice))
                throw new ShopRuleException("برای تحویل دستگاه، ابتدا فاکتور را کامل تسویه کنید.");
            repair.DeliveredAtUtc = now;
        }
        else if (next == RepairStatus.Cancelled)
        {
            if (string.IsNullOrEmpty(note))
                throw new ShopRuleException("برای لغو، علت را بنویسید.");

            foreach (var group in repair.Parts.GroupBy(usage => usage.Part))
            {
                inventory.RecordMovement(group.Key, MovementKind.Return, group.Sum(usage => usage.Quantity),
                    "برگشت قطعه در پی لغو پرونده", actor, repair.Id);
            }
            db.RepairParts.RemoveRange(repair.Parts.ToArray());
        }

        repair.Events.Add(new RepairStatusEvent
        {
            FromStatus = repair.Status,
            ToStatus = next,
            ActorName = actor,
            Note = note ?? "",
            OccurredAtUtc = now
        });
        repair.Status = next;
        await SaveAsync(repair, now, ct);
    }

    public async Task UsePartAsync(int id, int partId, int quantity, string? version, string actor, CancellationToken ct)
    {
        if (quantity is < 1 or > RepairRules.MaximumUsageQuantity)
            throw new ShopRuleException("تعداد مصرف باید بین ۱ تا ۱۰٬۰۰۰ باشد.");

        var repair = await LoadAsync(id, version, ct);
        RequireEditableParts(repair);
        var part = await db.Parts.FindAsync([partId], ct);
        if (part is null || !part.IsActive)
            throw new ShopRuleException("یک قطعهٔ فعال از انبار انتخاب کنید.");

        inventory.RecordMovement(part, MovementKind.Consumption, -quantity, "مصرف در تعمیر", actor, repair.Id);
        repair.Parts.Add(new RepairPart
        {
            Part = part,
            Sku = part.Sku,
            Name = part.Name,
            UnitPrice = part.UnitPrice,
            Quantity = quantity
        });
        await SaveAsync(repair, clock.GetUtcNow().UtcDateTime, ct);
    }

    public async Task ReturnPartAsync(int id, int usageId, string? version, string actor, CancellationToken ct)
    {
        var repair = await LoadAsync(id, version, ct);
        RequireEditableParts(repair);
        var usage = repair.Parts.SingleOrDefault(item => item.Id == usageId)
            ?? throw new ShopRuleException("ردیف مصرف در این پرونده پیدا نشد.");
        inventory.RecordMovement(usage.Part, MovementKind.Return, usage.Quantity,
            "برگشت ردیف مصرف به انبار", actor, repair.Id);
        db.RepairParts.Remove(usage);
        await SaveAsync(repair, clock.GetUtcNow().UtcDateTime, ct);
    }

    public async Task IssueInvoiceAsync(int id, long laborAmount, string? version, string actor, CancellationToken ct)
    {
        if (laborAmount is < 0 or > RepairRules.MaximumUnitPrice)
            throw new ShopRuleException("مبلغ اجرت خارج از محدودهٔ مجاز است.");

        var repair = await LoadAsync(id, version, ct);
        if (repair.Status != RepairStatus.Ready || repair.Invoice is not null)
            throw new ShopRuleException("صدور فاکتور فقط یک‌بار در وضعیت آمادهٔ تحویل مجاز است.");

        var now = clock.GetUtcNow().UtcDateTime;
        repair.Invoice = new Invoice
        {
            CustomerName = repair.Device.Customer.FullName,
            CustomerMobile = repair.Device.Customer.Mobile,
            DeviceDescription = $"{repair.Device.Category} {repair.Device.Brand} {repair.Device.Model}",
            LaborAmount = laborAmount,
            PartsAmount = repair.Parts.Sum(usage => usage.Total),
            IssuedAtUtc = now,
            IssuedBy = actor
        };
        await SaveAsync(repair, now, ct);
    }

    public async Task PayAsync(int id, long amount, PaymentMethod method, string? reference, string? version,
        string actor, CancellationToken ct)
    {
        if (amount <= 0 || !Enum.IsDefined(method) || reference?.Length > 80)
            throw new ShopRuleException("مبلغ، روش پرداخت یا شمارهٔ پیگیری معتبر نیست.");

        var repair = await LoadAsync(id, version, ct);
        var invoice = repair.Invoice;
        if (repair.Status != RepairStatus.Ready || invoice is null || invoice.Balance == 0)
            throw new ShopRuleException("پرونده فاکتور قابل پرداخت ندارد.");
        if (amount > invoice.Balance)
            throw new ShopRuleException("مبلغ پرداخت نمی‌تواند بیش از ماندهٔ فاکتور باشد.");

        var now = clock.GetUtcNow().UtcDateTime;
        invoice.Payments.Add(new Payment
        {
            Amount = amount,
            Method = method,
            Reference = reference?.Trim(),
            PaidAtUtc = now,
            ReceivedBy = actor
        });
        await SaveAsync(repair, now, ct);
    }

    private async Task<RepairOrder> LoadAsync(int id, string? version, CancellationToken ct)
    {
        var repair = await db.RepairOrders.Include(order => order.Invoice).ThenInclude(invoice => invoice!.Payments)
            .Include(order => order.Device).ThenInclude(device => device.Customer)
            .Include(order => order.Parts).ThenInclude(usage => usage.Part)
            .AsSplitQuery().SingleOrDefaultAsync(order => order.Id == id, ct)
            ?? throw new ShopRuleException("پروندهٔ تعمیر پیدا نشد.");
        if (version != Convert.ToBase64String(repair.RowVersion))
            throw new ShopRuleException("پرونده تغییر کرده است. قبل از ثبت دوباره، مقادیر تازه را بررسی کنید.");
        return repair;
    }

    private static void RequireEditableParts(RepairOrder repair)
    {
        if (repair.Status != RepairStatus.InProgress || repair.Invoice is not null)
            throw new ShopRuleException("تغییر قطعات فقط هنگام تعمیر و پیش از صدور فاکتور مجاز است.");
    }

    private async Task SaveAsync(RepairOrder repair, DateTime now, CancellationToken ct)
    {
        // Updating the root makes its rowversion guard payments and other child-only changes too.
        repair.UpdatedAtUtc = now;
        db.Entry(repair).Property(order => order.UpdatedAtUtc).IsModified = true;
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ShopRuleException("پرونده یا موجودی هم‌زمان تغییر کرد. پس از بررسی مقدار جدید دوباره اقدام کنید.");
        }
        catch (DbUpdateException error) when (error.InnerException is SqlException { Number: 2601 or 2627 })
        {
            throw new ShopRuleException("عملیات هم‌زمان ثبت شد. وضعیت جدید پرونده را بررسی کنید.");
        }
    }
}
