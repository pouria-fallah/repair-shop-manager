using RepairShop.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using RepairShop.Infrastructure.Data;
using RepairShop.Domain;
using RepairShop.Web.Models;
using RepairShop.Infrastructure.Services;

namespace RepairShop.Web.Controllers;

public sealed class PartsController(RepairDbContext db, InventoryService inventory) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(string? q, bool lowStock, int page, CancellationToken ct)
    {
        var search = q?.Trim() ?? "";
        var query = db.Parts.AsNoTracking();
        if (search.Length > 0)
            query = query.Where(part => part.Name.Contains(search) || part.Sku.Contains(search));
        if (lowStock)
            query = query.Where(part => part.IsActive && part.Quantity <= part.ReorderLevel);

        var ordered = query.OrderByDescending(x => x.IsActive).ThenBy(x => x.Name).ThenBy(x => x.Id);
        return View(new PartListPage(await Page<Part>.LoadAsync(ordered, page, ct), search, lowStock));
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, int page, CancellationToken ct)
    {
        var part = await db.Parts.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
        if (part is null)
            return NotFound();

        var history = await Page<StockMovement>.LoadAsync(db.StockMovements.AsNoTracking()
            .Where(item => item.PartId == id)
            .OrderByDescending(item => item.OccurredAtUtc).ThenByDescending(item => item.Id), page, ct);
        return View(new InventoryPage(part, history));
    }

    [Authorize(Roles = Roles.Manager), HttpGet]
    public IActionResult Create() => View("Form", new PartInput());

    [Authorize(Roles = Roles.Manager), HttpPost]
    public Task<IActionResult> Create(PartInput input, CancellationToken ct) => SaveAsync(null, input, ct);

    [Authorize(Roles = Roles.Manager), HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var part = await db.Parts.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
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

        var part = id is null ? new Part() : await db.Parts.FindAsync([id.Value], ct);
        if (part is null)
            return NotFound();
        if (id is not null && input.Version != Convert.ToBase64String(part.RowVersion))
            return Changed(id.Value);

        part.Sku = input.Sku.ToUpperInvariant();
        part.Name = input.Name.Trim();
        part.UnitPrice = input.UnitPrice;
        part.ReorderLevel = input.ReorderLevel;
        part.IsActive = input.IsActive;
        if (id is null)
            db.Parts.Add(part);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException) when (id is not null)
        {
            return Changed(id.Value);
        }
        catch (DbUpdateException error) when (error.InnerException is SqlException { Number: 2601 or 2627 })
        {
            ModelState.AddModelError(nameof(input.Sku), "این کد برای قطعهٔ دیگری ثبت شده است.");
            return View("Form", input);
        }
        TempData["Success"] = "مشخصات قطعه ذخیره شد.";
        return RedirectToAction(nameof(Details), new { part.Id });
    }

    private IActionResult Changed(int id)
    {
        TempData["Error"] = "قطعه تغییر کرده است. مقادیر تازه را بررسی کنید.";
        return RedirectToAction(nameof(Edit), new { id });
    }
}
