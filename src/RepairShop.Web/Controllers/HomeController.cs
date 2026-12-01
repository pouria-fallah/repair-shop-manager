using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RepairShop.Infrastructure.Data;
using RepairShop.Domain;
using RepairShop.Web.Models;

namespace RepairShop.Web.Controllers;

public sealed class HomeController(RepairDbContext db, TimeProvider clock) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var open = await db.RepairOrders.CountAsync(order =>
            order.Status != RepairStatus.Delivered && order.Status != RepairStatus.Cancelled, ct);
        var ready = await db.RepairOrders.CountAsync(order => order.Status == RepairStatus.Ready, ct);
        var low = db.Parts.AsNoTracking().Where(part => part.IsActive && part.Quantity <= part.ReorderLevel);
        var lowCount = await low.CountAsync(ct);
        var reorder = await low.OrderBy(part => part.Quantity).ThenBy(part => part.Id).Take(5).ToListAsync(ct);
        var latest = await db.RepairOrders.AsNoTracking().Include(order => order.Device).ThenInclude(device => device.Customer)
            .OrderByDescending(order => order.ReceivedAtUtc).ThenByDescending(order => order.Id).Take(7).ToListAsync(ct);
        var monthStart = Ui.MonthStart(Ui.Today(clock.GetUtcNow().UtcDateTime));
        var startUtc = Ui.ToUtc(monthStart);
        var nextUtc = Ui.ToUtc(Ui.NextMonth(monthStart));
        var paid = await db.Payments.Where(payment => payment.PaidAtUtc >= startUtc && payment.PaidAtUtc < nextUtc)
            .SumAsync(payment => (long?)payment.Amount, ct) ?? 0;
        return View(new DashboardPage(open, ready, lowCount, paid, latest, reorder));
    }

    [AllowAnonymous, IgnoreAntiforgeryToken]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        Response.StatusCode = StatusCodes.Status500InternalServerError;
        return View();
    }
}
