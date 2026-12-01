namespace RepairShop.Domain;

public enum RepairStatus { Received = 1, Diagnosing, InProgress, Ready, Delivered, Cancelled }
public enum MovementKind { Receipt = 1, Adjustment, Consumption, Return }
public enum PaymentMethod { Cash = 1, Card, Transfer }

public sealed class Customer
{
    public int Id { get; set; }
    public string FullName { get; set; } = "";
    public string Mobile { get; set; } = "";
    public string? Note { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public ICollection<Device> Devices { get; set; } = [];
}

public sealed class Device
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public Customer Customer { get; set; } = null!;
    public string Category { get; set; } = "";
    public string Brand { get; set; } = "";
    public string Model { get; set; } = "";
    public string? SerialNumber { get; set; }
    public ICollection<RepairOrder> Repairs { get; set; } = [];
}

public sealed class RepairOrder
{
    public int Id { get; set; }
    public int DeviceId { get; set; }
    public Device Device { get; set; } = null!;
    public string Problem { get; set; } = "";
    public string? IntakeNote { get; set; }
    public RepairStatus Status { get; set; }
    public DateTime ReceivedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    public DateTime? DeliveredAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
    public Invoice? Invoice { get; set; }
    public ICollection<RepairPart> Parts { get; set; } = [];
    public ICollection<RepairStatusEvent> Events { get; set; } = [];
}

public sealed class Part
{
    public int Id { get; set; }
    public string Sku { get; set; } = "";
    public string Name { get; set; } = "";
    public long UnitPrice { get; set; }
    public int Quantity { get; set; }
    public int ReorderLevel { get; set; }
    public bool IsActive { get; set; } = true;
    public byte[] RowVersion { get; set; } = [];
}

public sealed class RepairPart
{
    public int Id { get; set; }
    public int RepairOrderId { get; set; }
    public RepairOrder RepairOrder { get; set; } = null!;
    public int PartId { get; set; }
    public Part Part { get; set; } = null!;
    public string Sku { get; set; } = "";
    public string Name { get; set; } = "";
    public int Quantity { get; set; }
    public long UnitPrice { get; set; }
    public long Total => Quantity * UnitPrice;
}

public sealed class StockMovement
{
    public int Id { get; set; }
    public int PartId { get; set; }
    public Part Part { get; set; } = null!;
    public int? RepairOrderId { get; set; }
    public RepairOrder? RepairOrder { get; set; }
    public MovementKind Kind { get; set; }
    public int QuantityDelta { get; set; }
    public int BalanceAfter { get; set; }
    public string Note { get; set; } = "";
    public string ActorName { get; set; } = "";
    public DateTime OccurredAtUtc { get; set; }
}

public sealed class RepairStatusEvent
{
    public int Id { get; set; }
    public int RepairOrderId { get; set; }
    public RepairOrder RepairOrder { get; set; } = null!;
    public RepairStatus? FromStatus { get; set; }
    public RepairStatus ToStatus { get; set; }
    public string Note { get; set; } = "";
    public string ActorName { get; set; } = "";
    public DateTime OccurredAtUtc { get; set; }
}

public sealed class Invoice
{
    public int Id { get; set; }
    public int RepairOrderId { get; set; }
    public RepairOrder RepairOrder { get; set; } = null!;
    public string CustomerName { get; set; } = "";
    public string CustomerMobile { get; set; } = "";
    public string DeviceDescription { get; set; } = "";
    public long LaborAmount { get; set; }
    public long PartsAmount { get; set; }
    public DateTime IssuedAtUtc { get; set; }
    public string IssuedBy { get; set; } = "";
    public ICollection<Payment> Payments { get; set; } = [];
    public long Total => LaborAmount + PartsAmount;
    public long Paid => Payments.Sum(payment => payment.Amount);
    public long Balance => Total - Paid;
}

public sealed class Payment
{
    public int Id { get; set; }
    public int InvoiceId { get; set; }
    public Invoice Invoice { get; set; } = null!;
    public long Amount { get; set; }
    public PaymentMethod Method { get; set; }
    public string? Reference { get; set; }
    public string ReceivedBy { get; set; } = "";
    public DateTime PaidAtUtc { get; set; }
}
