using RepairShop.Domain;

namespace RepairShop.Application;

public sealed class RepairWorkflow(IWorkshopStore store, InventoryService inventory, TimeProvider clock)
{
    public async Task<int> ReceiveAsync(int deviceId, string problem, string? note, string actor, CancellationToken ct)
    {
        problem = problem.Trim();
        note = note?.Trim();
        if (problem.Length is 0 or > 1000 || note?.Length > 1000)
            throw new ShopRuleException("شرح ایراد الزامی است و طول شرح و یادداشت حداکثر ۱۰۰۰ نویسه است.");

        if (!await store.DeviceExistsAsync(deviceId, ct))
            throw new ShopRuleException("دستگاه انتخاب‌شده پیدا نشد.");

        var now = clock.GetUtcNow().UtcDateTime;
        var repair = new RepairOrder
        {
            DeviceId = deviceId,
            Problem = problem,
            IntakeNote = note,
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
        store.AddRepair(repair);
        var result = await store.SaveAsync(null, ct);
        if (result == WorkshopWriteResult.Duplicate)
            throw new ShopRuleException("این دستگاه یک پروندهٔ باز دارد. وضعیت آن را در فهرست تعمیرها بررسی کنید.");
        RequireSuccessfulWrite(result);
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

            var returns = repair.Parts.GroupBy(usage => usage.Part)
                .Select(group => (Part: group.Key, Quantity: group.Sum(usage => (long)usage.Quantity)))
                .ToArray();
            foreach (var item in returns)
                RepairRules.StockAfterChange(item.Part, item.Quantity);

            foreach (var item in returns)
            {
                inventory.RecordMovement(item.Part, MovementKind.Return, (int)item.Quantity,
                    "برگشت قطعه در پی لغو پرونده", actor, repair.Id);
            }
            foreach (var usage in repair.Parts.ToArray())
                store.RemoveUsage(usage);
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
        var part = await store.FindPartAsync(partId, ct);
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
        store.RemoveUsage(usage);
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
        reference = reference?.Trim();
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
            Reference = reference,
            PaidAtUtc = now,
            ReceivedBy = actor
        });
        await SaveAsync(repair, now, ct);
    }

    private async Task<RepairOrder> LoadAsync(int id, string? version, CancellationToken ct)
    {
        var repair = await store.FindRepairAsync(id, ct)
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
        repair.UpdatedAtUtc = now;
        RequireSuccessfulWrite(await store.SaveAsync(repair, ct));
    }

    private static void RequireSuccessfulWrite(WorkshopWriteResult result)
    {
        if (result == WorkshopWriteResult.ConcurrentUpdate)
            throw new ShopRuleException("پرونده یا موجودی هم‌زمان تغییر کرد. پس از بررسی مقدار جدید دوباره اقدام کنید.");
        if (result == WorkshopWriteResult.Duplicate)
            throw new ShopRuleException("عملیات هم‌زمان ثبت شد. وضعیت جدید پرونده را بررسی کنید.");
    }
}
