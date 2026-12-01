using Microsoft.EntityFrameworkCore;
using RepairShop.Domain;
using RepairShop.Infrastructure.Data;

namespace RepairShop.Infrastructure.Services;

public sealed class InventoryService(RepairDbContext db, TimeProvider clock)
{
    public async Task AdjustAsync(int partId, MovementKind kind, int delta, string? note, string? version,
        string actor, CancellationToken ct)
    {
        if (kind is not (MovementKind.Receipt or MovementKind.Adjustment) ||
            delta is 0 or < -RepairRules.MaximumStock or > RepairRules.MaximumStock ||
            (kind == MovementKind.Receipt && delta < 0))
        {
            throw new ShopRuleException("نوع گردش یا تعداد واردشده معتبر نیست.");
        }

        note = note?.Trim();
        if (string.IsNullOrEmpty(note) || note.Length > 500)
            throw new ShopRuleException("علت گردش را در حداکثر ۵۰۰ نویسه بنویسید.");

        var part = await db.Parts.FindAsync([partId], ct)
            ?? throw new ShopRuleException("قطعه پیدا نشد.");
        if (version != Convert.ToBase64String(part.RowVersion))
            throw new ShopRuleException("موجودی تغییر کرده است. با موجودی جدید دوباره بررسی کنید.");

        RecordMovement(part, kind, delta, note, actor);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ShopRuleException("موجودی هم‌زمان تغییر کرد. با موجودی جدید دوباره بررسی کنید.");
        }
    }

    internal void RecordMovement(Part part, MovementKind kind, int delta, string note, string actor, int? repairId = null)
    {
        part.Quantity = RepairRules.StockAfterChange(part, delta);
        db.StockMovements.Add(new StockMovement
        {
            Part = part,
            RepairOrderId = repairId,
            Kind = kind,
            QuantityDelta = delta,
            BalanceAfter = part.Quantity,
            Note = note,
            ActorName = actor,
            OccurredAtUtc = clock.GetUtcNow().UtcDateTime
        });
    }
}
