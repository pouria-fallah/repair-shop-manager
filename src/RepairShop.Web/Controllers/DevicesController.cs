using Microsoft.AspNetCore.Mvc;
using RepairShop.Application;
using RepairShop.Domain;
using RepairShop.Web.Models;

namespace RepairShop.Web.Controllers;

public sealed class DevicesController(IWorkshopQueries queries, CatalogService catalog) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Create(int customerId, CancellationToken ct)
    {
        var customer = await queries.FindCustomerAsync(customerId, ct);
        return customer is null ? NotFound() : Form(customer, null, new DeviceInput());
    }

    [HttpPost]
    public Task<IActionResult> Create(int customerId, DeviceInput input, CancellationToken ct) =>
        SaveAsync(null, customerId, input, ct);

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var device = await queries.FindDeviceAsync(id, ct);
        return device is null ? NotFound() : Form(device.Customer, device.Id, new DeviceInput
        {
            Category = device.Category, Brand = device.Brand, Model = device.Model, SerialNumber = device.SerialNumber
        });
    }

    [HttpPost]
    public Task<IActionResult> Edit(int id, DeviceInput input, CancellationToken ct) => SaveAsync(id, 0, input, ct);

    private async Task<IActionResult> SaveAsync(int? id, int customerId, DeviceInput input, CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            try
            {
                var result = await catalog.SaveDeviceAsync(id, customerId, input.Category, input.Brand, input.Model,
                    input.SerialNumber, ct);
                if (result.Status == CatalogStatus.NotFound)
                    return NotFound();
                if (result.Status == CatalogStatus.Saved)
                {
                    TempData["Success"] = id.HasValue ? "مشخصات دستگاه ذخیره شد." : "دستگاه به پروندهٔ مشتری اضافه شد.";
                    return RedirectToAction("Details", "Customers", new { id = result.ReferenceId });
                }

                ModelState.AddModelError("", "اطلاعات دستگاه تغییر کرد. صفحه را دوباره باز کنید.");
            }
            catch (ShopRuleException error)
            {
                ModelState.AddModelError("", error.Message);
            }
        }

        var customer = id.HasValue ? (await queries.FindDeviceAsync(id.Value, ct))?.Customer
            : await queries.FindCustomerAsync(customerId, ct);
        return customer is null ? NotFound() : Form(customer, id, input);
    }

    private ViewResult Form(Customer customer, int? id, DeviceInput input)
    {
        ViewData["Customer"] = customer;
        ViewData["Id"] = id;
        return View("Form", input);
    }
}
