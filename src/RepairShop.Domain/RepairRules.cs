namespace RepairShop.Domain;

public static class RepairRules
{
    public const int MaximumStock = 1_000_000;
    public const int MaximumUsageQuantity = 10_000;
    public const long MaximumUnitPrice = 10_000_000_000;

    public static IReadOnlyList<RepairStatus> NextStatuses(RepairStatus current, bool invoiced) => current switch
    {
        RepairStatus.Received => [RepairStatus.Diagnosing, RepairStatus.Cancelled],
        RepairStatus.Diagnosing => [RepairStatus.InProgress, RepairStatus.Cancelled],
        RepairStatus.InProgress => [RepairStatus.Ready, RepairStatus.Cancelled],
        RepairStatus.Ready when invoiced => [RepairStatus.Delivered],
        RepairStatus.Ready => [RepairStatus.InProgress],
        _ => []
    };

    public static bool CanDeliver(Invoice? invoice) => invoice?.Balance == 0;

    public static int StockAfterChange(Part part, long delta)
    {
        if (delta < -(long)part.Quantity)
            throw new ShopRuleException($"موجودی «{part.Name}» برای این تعداد کافی نیست.");
        if (delta > MaximumStock - (long)part.Quantity)
            throw new ShopRuleException($"موجودی «{part.Name}» از سقف مجاز عبور می‌کند.");
        return (int)(part.Quantity + delta);
    }
}

public sealed class ShopRuleException(string message) : Exception(message);
