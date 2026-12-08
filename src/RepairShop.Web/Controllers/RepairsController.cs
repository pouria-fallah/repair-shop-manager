using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using RepairShop.Application;
using RepairShop.Domain;
using RepairShop.Web.Models;

namespace RepairShop.Web.Controllers;

public sealed class RepairsController(IWorkshopQueries queries, RepairWorkflow workflow) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(string? q, RepairStatus? status, bool openOnly, int page, CancellationToken ct)
    {
        var search = q?.Trim() ?? "";
        var phone = Ui.LatinDigits(search);
        var code = phone.StartsWith("R-", StringComparison.OrdinalIgnoreCase) ? phone[2..] : phone;
        int? ticket = int.TryParse(code, out var number) ? number : null;
        var validStatus = status.HasValue && Enum.IsDefined(status.Value) ? status : null;
        var orders = await queries.SearchRepairsAsync(search, phone, ticket, validStatus, openOnly, page, ct);
        return View(new RepairListPage(orders, search, validStatus, openOnly));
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
        var order = await queries.FindRepairDetailsAsync(id, ct);
        if (order is null)
            return NotFound();

        IReadOnlyList<Part> parts = order.Status == RepairStatus.InProgress
            ? await queries.ListAvailablePartsAsync(ct)
            : [];
        return View(new RepairDetailsPage(order, parts));
    }

    [HttpGet]
    public async Task<IActionResult> Invoice(int id, CancellationToken ct)
    {
        var invoice = await queries.FindInvoiceAsync(id, ct);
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
        var devices = await queries.FindIntakeDevicesAsync(input.DeviceId, search, Ui.LatinDigits(search), ct);
        ViewData["DeviceOptions"] = devices.Select(device => new SelectListItem(
            $"{Ui.Title(device)} · {device.Customer.FullName} · {device.SerialNumber ?? device.Customer.Mobile}", device.Id.ToString()));
        ViewData["Search"] = search;
        return View("Create", input);
    }
}
