using Microsoft.AspNetCore.Mvc;
using RepairShop.Application;
using RepairShop.Domain;
using RepairShop.Web.Models;

namespace RepairShop.Web.Controllers;

public sealed class CustomersController(IWorkshopQueries queries, CatalogService catalog) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(string? q, int page, CancellationToken ct)
    {
        var search = q?.Trim() ?? "";
        ViewData["Search"] = search;
        return View(await queries.SearchCustomersAsync(search, Ui.LatinDigits(search), page, ct));
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var customer = await queries.FindCustomerAsync(id, ct);
        return customer is null ? NotFound() : View(customer);
    }

    [HttpGet]
    public IActionResult Create() => View("Form", new CustomerInput());

    [HttpPost]
    public Task<IActionResult> Create(CustomerInput input, CancellationToken ct) => SaveAsync(null, input, ct);

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var customer = await queries.FindCustomerAsync(id, ct);
        if (customer is null)
            return NotFound();

        ViewData["Id"] = id;
        return View("Form", new CustomerInput { FullName = customer.FullName, Mobile = customer.Mobile, Note = customer.Note });
    }

    [HttpPost]
    public Task<IActionResult> Edit(int id, CustomerInput input, CancellationToken ct) => SaveAsync(id, input, ct);

    private async Task<IActionResult> SaveAsync(int? id, CustomerInput input, CancellationToken ct)
    {
        ViewData["Id"] = id;
        var mobile = Ui.LatinDigits(input.Mobile?.Trim() ?? "");
        if (!CatalogService.IsValidMobile(mobile))
            ModelState.AddModelError(nameof(input.Mobile), "شمارهٔ همراه ۱۱ رقمی و با ۰۹ شروع می‌شود.");
        if (!ModelState.IsValid)
            return View("Form", input);

        CatalogResult result;
        try
        {
            result = await catalog.SaveCustomerAsync(id, input.FullName, mobile, input.Note, ct);
        }
        catch (ShopRuleException error)
        {
            ModelState.AddModelError("", error.Message);
            return View("Form", input);
        }

        if (result.Status == CatalogStatus.NotFound)
            return NotFound();
        if (result.Status == CatalogStatus.Duplicate)
        {
            ModelState.AddModelError(nameof(input.Mobile), "مشتری دیگری با این شماره ثبت شده است.");
            return View("Form", input);
        }
        if (result.Status == CatalogStatus.Changed)
        {
            ModelState.AddModelError("", "اطلاعات مشتری هم‌زمان تغییر کرد. صفحه را دوباره باز کنید.");
            return View("Form", input);
        }

        TempData["Success"] = "مشخصات مشتری ذخیره شد.";
        return RedirectToAction(nameof(Details), new { id = result.ReferenceId });
    }
}
