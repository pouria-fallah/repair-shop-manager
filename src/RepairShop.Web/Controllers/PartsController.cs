using RepairShop.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RepairShop.Application;
using RepairShop.Domain;
using RepairShop.Web.Models;

namespace RepairShop.Web.Controllers;

public sealed class PartsController(IWorkshopQueries queries, CatalogService catalog, InventoryService inventory) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(string? q, bool lowStock, int page, CancellationToken ct)
    {
        var search = q?.Trim() ?? "";
        return View(new PartListPage(await queries.SearchPartsAsync(search, lowStock, page, ct), search, lowStock));
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, int page, CancellationToken ct)
    {
        var part = await queries.FindPartAsync(id, ct);
        if (part is null)
            return NotFound();

        var history = await queries.ListStockMovementsAsync(id, page, ct);
        return View(new InventoryPage(part, history));
    }

    [Authorize(Roles = Roles.Manager), HttpGet]
    public IActionResult Create() => View("Form", new PartInput());

    [Authorize(Roles = Roles.Manager), HttpPost]
    public Task<IActionResult> Create(PartInput input, CancellationToken ct) => SaveAsync(null, input, ct);

    [Authorize(Roles = Roles.Manager), HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var part = await queries.FindPartAsync(id, ct);
        if (part is null)
            return NotFound();

        ViewData["Id"] = id;
        return View("Form", new PartInput
        {
            Sku = part.Sku, Name = part.Name, UnitPrice = part.UnitPrice,
            ReorderLevel = part.ReorderLevel, IsActive = part.IsActive, Version = Convert.ToBase64String(part.RowVersion)
        });
    }

    [Authorize(Roles = Roles.Manager), HttpPost]
    public Task<IActionResult> Edit(int id, PartInput input, CancellationToken ct) => SaveAsync(id, input, ct);

    [Authorize(Roles = Roles.Manager), HttpPost]
    public async Task<IActionResult> Adjust(int id, MovementKind kind, int delta, string? note, string? version, CancellationToken ct)
    {
        try
        {
            if (!ModelState.IsValid)
                throw new ShopRuleException("اطلاعات گردش انبار معتبر نیست.");
            await inventory.AdjustAsync(id, kind, delta, note, version, Ui.UserName(User), ct);
            TempData["Success"] = "گردش موجودی ثبت شد.";
        }
        catch (ShopRuleException error)
        {
            TempData["Error"] = error.Message;
        }
        return RedirectToAction(nameof(Details), new { id });
    }

    private async Task<IActionResult> SaveAsync(int? id, PartInput input, CancellationToken ct)
    {
        ViewData["Id"] = id;
        if (!ModelState.IsValid)
            return View("Form", input);

        CatalogResult result;
        try
        {
            result = await catalog.SavePartAsync(id, input.Sku, input.Name, input.UnitPrice, input.ReorderLevel,
                input.IsActive, input.Version, ct);
        }
        catch (ShopRuleException error)
        {
            ModelState.AddModelError("", error.Message);
            return View("Form", input);
        }

        if (result.Status == CatalogStatus.NotFound)
            return NotFound();
        if (result.Status == CatalogStatus.Changed)
        {
            if (!id.HasValue)
            {
                ModelState.AddModelError("", "اطلاعات انبار هم‌زمان تغییر کرد. دوباره تلاش کنید.");
                return View("Form", input);
            }

            TempData["Error"] = "قطعه تغییر کرده است. مقادیر تازه را بررسی کنید.";
            return RedirectToAction(nameof(Edit), new { id });
        }
        if (result.Status == CatalogStatus.Duplicate)
        {
            ModelState.AddModelError(nameof(input.Sku), "این کد برای قطعهٔ دیگری ثبت شده است.");
            return View("Form", input);
        }
        TempData["Success"] = "مشخصات قطعه ذخیره شد.";
        return RedirectToAction(nameof(Details), new { id = result.ReferenceId });
    }
}
