using RepairShop.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RepairShop.Application;
using RepairShop.Web.Models;

namespace RepairShop.Web.Controllers;

[Authorize(Roles = Roles.Manager)]
public sealed class StaffController(IStaffDirectory directory) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var staff = await directory.ListAsync();
        return View(staff.Select(user => new StaffEntry(user.FullName, user.Email, user.IsManager ? "مدیر" : "کارمند")).ToArray());
    }

    [HttpGet]
    public IActionResult Create() => View(new NewStaffInput());

    [HttpPost]
    public async Task<IActionResult> Create(NewStaffInput input, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return View(input);

        var result = await directory.CreateAsync(input.FullName, input.Email, input.Password, ct);
        if (!result.Succeeded)
        {
            if (result.DuplicateEmail)
                ModelState.AddModelError(nameof(input.Email), "حسابی با این ایمیل ثبت شده است.");
            foreach (var error in result.Errors)
                ModelState.AddModelError("", error);
            return View(input);
        }
        TempData["Success"] = "حساب کارمند ساخته شد.";
        return RedirectToAction(nameof(Index));
    }
}
