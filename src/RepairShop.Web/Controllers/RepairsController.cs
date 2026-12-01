using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using RepairShop.Infrastructure.Data;
using RepairShop.Domain;
using RepairShop.Web.Models;
using RepairShop.Infrastructure.Services;

namespace RepairShop.Web.Controllers;

public sealed class RepairsController(RepairDbContext db, RepairWorkflow workflow) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(string? q, RepairStatus? status, bool openOnly, int page, CancellationToken ct)
    {
        var search = q?.Trim() ?? "";
        var query = db.RepairOrders.AsNoTracking().Include(order => order.Device).ThenInclude(device => device.Customer).AsQueryable();
        if (search.Length > 0)
        {
            var phone = Ui.LatinDigits(search);
            var code = phone.StartsWith("R-", StringComparison.OrdinalIgnoreCase) ? phone[2..] : phone;
            var hasNumber = int.TryParse(code, out var number);
            query = query.Where(order => (hasNumber && order.Id == number) || order.Device.Customer.FullName.Contains(search) ||
                order.Device.Customer.Mobile.Contains(phone) || order.Device.Brand.Contains(search) || order.Device.Model.Contains(search) ||
                (order.Device.SerialNumber != null && order.Device.SerialNumber.Contains(search)));
        }
        if (status.HasValue && Enum.IsDefined(status.Value))
            query = query.Where(order => order.Status == status.Value);
        if (openOnly)
            query = query.Where(order => order.Status != RepairStatus.Delivered && order.Status != RepairStatus.Cancelled);

        var ordered = query.OrderByDescending(order => order.ReceivedAtUtc).ThenByDescending(order => order.Id);
        return View(new RepairListPage(await Page<RepairOrder>.LoadAsync(ordered, page, ct), search, status, openOnly));
    }

    [HttpGet]
    public Task<IActionResult> Create(int? deviceId, string? q, CancellationToken ct) =>
        ReceiveFormAsync(new ReceiveInput { DeviceId = deviceId ?? 0 }, q, ct);

    [HttpPost]
    public async Task<IActionResult> Create(ReceiveInput input, string? q, CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            try
            {
                var id = await workflow.ReceiveAsync(input.DeviceId, input.Problem, input.IntakeNote, Ui.UserName(User), ct);
                TempData["Success"] = "پذیرش دستگاه ثبت شد.";
                return RedirectToAction(nameof(Details), new { id });
            }
            catch (ShopRuleException error)
            {
                ModelState.AddModelError("", error.Message);
            }
        }
        return await ReceiveFormAsync(input, q, ct);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var order = await db.RepairOrders.AsNoTracking().Include(order => order.Device).ThenInclude(device => device.Customer)
            .Include(order => order.Parts).Include(order => order.Events)
            .Include(order => order.Invoice).ThenInclude(invoice => invoice!.Payments)
            .AsSplitQuery().SingleOrDefaultAsync(order => order.Id == id, ct);
        if (order is null)
            return NotFound();

        IReadOnlyList<Part> parts = order.Status == RepairStatus.InProgress
            ? await db.Parts.AsNoTracking().Where(part => part.IsActive && part.Quantity > 0)
                .OrderBy(part => part.Name).ThenBy(part => part.Id).ToListAsync(ct)
            : [];
        return View(new RepairDetailsPage(order, parts));
    }

    [HttpGet]
    public async Task<IActionResult> Invoice(int id, CancellationToken ct)
    {
        var invoice = await db.Invoices.AsNoTracking().Include(item => item.Payments)
            .Include(item => item.RepairOrder).ThenInclude(order => order.Parts)
            .AsSplitQuery().SingleOrDefaultAsync(item => item.RepairOrderId == id, ct);
        return invoice is null ? NotFound() : View(invoice);
    }

    [HttpPost]
    public Task<IActionResult> Status(int id, RepairStatus next, string? note, string? version, CancellationToken ct) =>
        ApplyAsync(id, () => workflow.ChangeStatusAsync(id, next, note, version, Ui.UserName(User), ct), "وضعیت پرونده به‌روزرسانی شد.");

    [HttpPost]
    public Task<IActionResult> UsePart(int id, int partId, int quantity, string? version, CancellationToken ct) =>
        ApplyAsync(id, () => workflow.UsePartAsync(id, partId, quantity, version, Ui.UserName(User), ct), "مصرف قطعه و خروج انبار ثبت شد.");

    [HttpPost]
    public Task<IActionResult> ReturnPart(int id, int usageId, string? version, CancellationToken ct) =>
        ApplyAsync(id, () => workflow.ReturnPartAsync(id, usageId, version, Ui.UserName(User), ct), "قطعه به انبار برگشت.");

    [HttpPost]
    public Task<IActionResult> IssueInvoice(int id, long? laborAmount, string? version, CancellationToken ct) =>
        ApplyAsync(id, () => workflow.IssueInvoiceAsync(id,
            laborAmount ?? throw new ShopRuleException("مبلغ اجرت را وارد کنید."), version, Ui.UserName(User), ct), "فاکتور صادر شد.");

    [HttpPost]
    public Task<IActionResult> Pay(int id, long amount, PaymentMethod method, string? reference, string? version, CancellationToken ct) =>
        ApplyAsync(id, () => workflow.PayAsync(id, amount, method, reference, version, Ui.UserName(User), ct), "دریافت وجه ثبت شد.");

    private async Task<IActionResult> ApplyAsync(int id, Func<Task> command, string success)
    {
        try
        {
            if (!ModelState.IsValid)
                throw new ShopRuleException("مقادیر فرم معتبر نیستند. ورودی‌ها را بررسی کنید.");
            await command();
            TempData["Success"] = success;
        }
        catch (ShopRuleException error)
        {
            TempData["Error"] = error.Message;
        }
        return RedirectToAction(nameof(Details), new { id });
    }

    private async Task<IActionResult> ReceiveFormAsync(ReceiveInput input, string? q, CancellationToken ct)
    {
        var search = q?.Trim() ?? "";
        var phone = Ui.LatinDigits(search);
        var query = db.Devices.AsNoTracking().Include(device => device.Customer).AsQueryable();
        if (search.Length > 0)
            query = query.Where(device => device.Id == input.DeviceId || device.Customer.FullName.Contains(search) ||
                device.Customer.Mobile.Contains(phone) || device.Brand.Contains(search) || device.Model.Contains(search) ||
                (device.SerialNumber != null && device.SerialNumber.Contains(search)));

        var devices = await query.OrderByDescending(device => device.Id == input.DeviceId)
            .ThenByDescending(device => device.Id).Take(50).ToListAsync(ct);
        ViewData["DeviceOptions"] = devices.Select(device => new SelectListItem(
            $"{Ui.Title(device)} · {device.Customer.FullName} · {device.SerialNumber ?? device.Customer.Mobile}", device.Id.ToString()));
        ViewData["Search"] = search;
        return View("Create", input);
    }
}
