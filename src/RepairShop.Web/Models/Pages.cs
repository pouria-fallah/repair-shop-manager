using RepairShop.Application;
using RepairShop.Domain;

namespace RepairShop.Web.Models;

public sealed record RepairListPage(Page<RepairOrder> Orders, string Search, RepairStatus? Status, bool OpenOnly);

public sealed record RepairDetailsPage(RepairOrder Order, IReadOnlyList<Part> AvailableParts);

public sealed record PartListPage(Page<Part> Parts, string Search, bool LowStock);

public sealed record InventoryPage(Part Part, Page<StockMovement> Movements);

public sealed record StaffEntry(string FullName, string Email, string Role);

public sealed record ReportPage(string From, string To, WorkshopReport? Report);
