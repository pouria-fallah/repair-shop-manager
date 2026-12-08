using RepairShop.Domain;

namespace RepairShop.Application;

public sealed class CatalogService(IWorkshopStore store, TimeProvider clock)
{
    public static bool IsValidMobile(string mobile) => mobile.Length == 11 &&
        mobile.StartsWith("09", StringComparison.Ordinal) && mobile.All(char.IsAsciiDigit);

    public async Task<CatalogResult> SaveCustomerAsync(int? id, string name, string mobile, string? note, CancellationToken ct)
    {
        name = name.Trim();
        note = note?.Trim();
        if (name.Length is 0 or > 120 || note?.Length > 500 || !IsValidMobile(mobile))
            throw new ShopRuleException("اطلاعات مشتری را بررسی کنید.");

        var customer = id.HasValue ? await store.FindCustomerAsync(id.Value, ct)
            : new Customer { CreatedAtUtc = clock.GetUtcNow().UtcDateTime };
        if (customer is null)
            return CatalogResult.NotFound;

        customer.FullName = name;
        customer.Mobile = mobile;
        customer.Note = note;
        if (!id.HasValue)
            store.AddCustomer(customer);

        var result = await store.SaveAsync(null, ct);
        return CatalogResult.FromWrite(result, customer.Id);
    }

    public async Task<CatalogResult> SaveDeviceAsync(int? id, int customerId, string category, string brand,
        string model, string? serial, CancellationToken ct)
    {
        category = category.Trim();
        brand = brand.Trim();
        model = model.Trim();
        serial = serial?.Trim();
        if (category.Length is 0 or > 60 || brand.Length is 0 or > 60 || model.Length is 0 or > 80 || serial?.Length > 80)
            throw new ShopRuleException("اطلاعات دستگاه را بررسی کنید.");

        if (!id.HasValue && await store.FindCustomerAsync(customerId, ct) is null)
            return CatalogResult.NotFound;

        var device = id.HasValue ? await store.FindDeviceAsync(id.Value, ct) : new Device { CustomerId = customerId };
        if (device is null)
            return CatalogResult.NotFound;

        device.Category = category;
        device.Brand = brand;
        device.Model = model;
        device.SerialNumber = serial;
        if (!id.HasValue)
            store.AddDevice(device);

        var result = await store.SaveAsync(null, ct);
        return CatalogResult.FromWrite(result, device.CustomerId);
    }

    public async Task<CatalogResult> SavePartAsync(int? id, string sku, string name, long unitPrice,
        int reorderLevel, bool isActive, string? version, CancellationToken ct)
    {
        name = name.Trim();
        if (!IsValidSku(sku) || name.Length is 0 or > 120 || unitPrice is < 0 or > RepairRules.MaximumUnitPrice ||
            reorderLevel is < 0 or > RepairRules.MaximumStock)
        {
            throw new ShopRuleException("اطلاعات قطعه را بررسی کنید.");
        }

        var part = id.HasValue ? await store.FindPartAsync(id.Value, ct) : new Part();
        if (part is null)
            return CatalogResult.NotFound;
        if (id.HasValue && version != Convert.ToBase64String(part.RowVersion))
            return CatalogResult.Changed;

        part.Sku = sku.ToUpperInvariant();
        part.Name = name;
        part.UnitPrice = unitPrice;
        part.ReorderLevel = reorderLevel;
        part.IsActive = isActive;
        if (!id.HasValue)
            store.AddPart(part);

        var result = await store.SaveAsync(null, ct);
        return CatalogResult.FromWrite(result, part.Id);
    }

    private static bool IsValidSku(string sku) => sku.Length is >= 1 and <= 40 && char.IsAsciiLetterOrDigit(sku[0]) &&
        sku.All(character => char.IsAsciiLetterOrDigit(character) || character is '.' or '_' or '-');
}

public enum CatalogStatus
{
    Saved,
    NotFound,
    Changed,
    Duplicate
}

public readonly record struct CatalogResult(CatalogStatus Status, int ReferenceId)
{
    public static CatalogResult NotFound => new(CatalogStatus.NotFound, 0);
    public static CatalogResult Changed => new(CatalogStatus.Changed, 0);

    internal static CatalogResult FromWrite(WorkshopWriteResult write, int id) => write switch
    {
        WorkshopWriteResult.Saved => new(CatalogStatus.Saved, id),
        WorkshopWriteResult.ConcurrentUpdate => Changed,
        WorkshopWriteResult.Duplicate => new(CatalogStatus.Duplicate, 0),
        _ => throw new ArgumentOutOfRangeException(nameof(write), write, null)
    };
}
