using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RepairShop.Infrastructure.Data;
using RepairShop.Domain;
using RepairShop.Web.Models;

namespace RepairShop.Web.Controllers;

public sealed class DevicesController(RepairDbContext db) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Create(int customerId, CancellationToken ct)
    {
        var customer = await db.Customers.AsNoTracking().SingleOrDefaultAsync(x => x.Id == customerId, ct);
        return customer is null ? NotFound() : Form(customer, null, new DeviceInput());
    }

    [HttpPost]
    public async Task<IActionResult> Create(int customerId, DeviceInput input, CancellationToken ct)
    {
        var customer = await db.Customers.FindAsync([customerId], ct);
        if (customer is null)
            return NotFound();
        if (!ModelState.IsValid)
            return Form(customer, null, input);

        var device = new Device { Customer = customer };
        Apply(device, input);
        db.Devices.Add(device);
        await db.SaveChangesAsync(ct);
        TempData["Success"] = "دستگاه به پروندهٔ مشتری اضافه شد.";
        return RedirectToAction("Details", "Customers", new { id = customerId });
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var device = await db.Devices.AsNoTracking().Include(x => x.Customer).SingleOrDefaultAsync(x => x.Id == id, ct);
        return device is null ? NotFound() : Form(device.Customer, device.Id, new DeviceInput
        {
            Category = device.Category, Brand = device.Brand, Model = device.Model, SerialNumber = device.SerialNumber
        });
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, DeviceInput input, CancellationToken ct)
    {
        var device = await db.Devices.Include(x => x.Customer).SingleOrDefaultAsync(x => x.Id == id, ct);
        if (device is null)
            return NotFound();
        if (!ModelState.IsValid)
            return Form(device.Customer, id, input);

        Apply(device, input);
        await db.SaveChangesAsync(ct);
        TempData["Success"] = "مشخصات دستگاه ذخیره شد.";
        return RedirectToAction("Details", "Customers", new { id = device.CustomerId });
    }

    private ViewResult Form(Customer customer, int? id, DeviceInput input)
    {
        ViewData["Customer"] = customer;
        ViewData["Id"] = id;
        return View("Form", input);
    }

    private static void Apply(Device device, DeviceInput input)
    {
        device.Category = input.Category.Trim();
        device.Brand = input.Brand.Trim();
        device.Model = input.Model.Trim();
        device.SerialNumber = input.SerialNumber?.Trim();
    }
}
