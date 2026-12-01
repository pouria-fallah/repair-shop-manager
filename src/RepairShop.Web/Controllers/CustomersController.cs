using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using RepairShop.Infrastructure.Data;
using RepairShop.Domain;
using RepairShop.Web.Models;

namespace RepairShop.Web.Controllers;

public sealed class CustomersController(RepairDbContext db, TimeProvider clock) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(string? q, int page, CancellationToken ct)
    {
        var search = q?.Trim() ?? "";
        var query = db.Customers.AsNoTracking();
        if (search.Length > 0)
        {
            var phone = Ui.LatinDigits(search);
            query = query.Where(customer => customer.FullName.Contains(search) || customer.Mobile.Contains(phone));
        }
        ViewData["Search"] = search;
        return View(await Page<Customer>.LoadAsync(query.OrderBy(customer => customer.FullName).ThenBy(customer => customer.Id), page, ct));
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var customer = await db.Customers.AsNoTracking().Include(x => x.Devices).SingleOrDefaultAsync(x => x.Id == id, ct);
        return customer is null ? NotFound() : View(customer);
    }

    [HttpGet]
    public IActionResult Create() => View("Form", new CustomerInput());

    [HttpPost]
    public Task<IActionResult> Create(CustomerInput input, CancellationToken ct) => SaveAsync(null, input, ct);

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var customer = await db.Customers.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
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
        if (mobile.Length != 11 || !mobile.StartsWith("09", StringComparison.Ordinal) || !mobile.All(char.IsAsciiDigit))
            ModelState.AddModelError(nameof(input.Mobile), "شمارهٔ همراه ۱۱ رقمی و با ۰۹ شروع می‌شود.");
        if (!ModelState.IsValid)
            return View("Form", input);

        var customer = id is null
            ? new Customer { CreatedAtUtc = clock.GetUtcNow().UtcDateTime }
            : await db.Customers.FindAsync([id.Value], ct);
        if (customer is null)
            return NotFound();

        customer.FullName = input.FullName.Trim();
        customer.Mobile = mobile;
        customer.Note = input.Note?.Trim();
        if (id is null)
            db.Customers.Add(customer);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException error) when (error.InnerException is SqlException { Number: 2601 or 2627 })
        {
            ModelState.AddModelError(nameof(input.Mobile), "مشتری دیگری با این شماره ثبت شده است.");
            return View("Form", input);
        }

        TempData["Success"] = "مشخصات مشتری ذخیره شد.";
        return RedirectToAction(nameof(Details), new { customer.Id });
    }
}
