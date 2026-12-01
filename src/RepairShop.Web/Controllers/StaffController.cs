using RepairShop.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using RepairShop.Infrastructure.Data;
using RepairShop.Domain;
using RepairShop.Web.Models;

namespace RepairShop.Web.Controllers;

[Authorize(Roles = Roles.Manager)]
public sealed class StaffController(UserManager<ShopUser> users, RepairDbContext db) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var managers = await users.GetUsersInRoleAsync(Roles.Manager);
        var staff = await users.GetUsersInRoleAsync(Roles.Staff);
        var rows = managers.Select(user => new StaffEntry(user.FullName, user.Email ?? "", "مدیر"))
            .Concat(staff.Where(user => managers.All(manager => manager.Id != user.Id))
                .Select(user => new StaffEntry(user.FullName, user.Email ?? "", "کارمند")));
        return View(rows.OrderBy(user => user.FullName).ToList());
    }

    [HttpGet]
    public IActionResult Create() => View(new NewStaffInput());

    [HttpPost]
    public async Task<IActionResult> Create(NewStaffInput input, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return View(input);

        var email = input.Email.Trim();
        var staff = new ShopUser { Email = email, UserName = email, FullName = input.FullName.Trim() };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        try
        {
            var result = await users.CreateAsync(staff, input.Password);
            if (result.Succeeded)
                result = await users.AddToRoleAsync(staff, Roles.Staff);
            if (!result.Succeeded)
            {
                foreach (var error in result.Errors)
                    ModelState.AddModelError("", error.Description);
                return View(input);
            }
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException error) when (error.InnerException is SqlException { Number: 2601 or 2627 })
        {
            ModelState.AddModelError(nameof(input.Email), "حسابی با این ایمیل ثبت شده است.");
            return View(input);
        }
        TempData["Success"] = "حساب کارمند ساخته شد.";
        return RedirectToAction(nameof(Index));
    }
}
