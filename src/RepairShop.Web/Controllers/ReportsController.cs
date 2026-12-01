using RepairShop.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RepairShop.Infrastructure.Data;
using RepairShop.Domain;
using RepairShop.Web.Models;

namespace RepairShop.Web.Controllers;

[Authorize(Roles = Roles.Manager)]
public sealed class ReportsController(RepairDbContext db, TimeProvider clock) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(string? from, string? to, CancellationToken ct)
    {
        var today = Ui.Today(clock.GetUtcNow().UtcDateTime);
        var monthStart = Ui.MonthStart(today);
        from = string.IsNullOrWhiteSpace(from) ? Ui.PersianDate(monthStart) : from;
        to = string.IsNullOrWhiteSpace(to) ? Ui.PersianDate(today) : to;
        if (!Ui.TryParsePersianDate(from, out var start) || !Ui.TryParsePersianDate(to, out var end) || start > end)
        {
            ViewData["RangeError"] = "بازهٔ تاریخ را به شکل سال/ماه/روز وارد کنید. تاریخ پایان باید از شروع قدیمی‌تر نباشد.";
            return View(new ReportPage(from, to, 0, 0, 0, 0, 0, 0, 0, []));
        }

        var startUtc = Ui.ToUtc(start);
        var endUtc = Ui.ToUtc(end.AddDays(1));
        var received = await db.RepairOrders.CountAsync(order => order.ReceivedAtUtc >= startUtc && order.ReceivedAtUtc < endUtc, ct);
        var delivered = await db.RepairOrders.CountAsync(order => order.DeliveredAtUtc >= startUtc && order.DeliveredAtUtc < endUtc, ct);
        var cancelled = await db.RepairStatusEvents.CountAsync(item => item.ToStatus == RepairStatus.Cancelled &&
            item.OccurredAtUtc >= startUtc && item.OccurredAtUtc < endUtc, ct);
        var invoices = db.Invoices.Where(invoice => invoice.IssuedAtUtc >= startUtc && invoice.IssuedAtUtc < endUtc);
        var count = await invoices.CountAsync(ct);
        var billed = await invoices.SumAsync(invoice => (long?)(invoice.LaborAmount + invoice.PartsAmount), ct) ?? 0;
        var payments = db.Payments.AsNoTracking().Where(payment => payment.PaidAtUtc >= startUtc && payment.PaidAtUtc < endUtc);
        var paid = await payments.SumAsync(payment => (long?)payment.Amount, ct) ?? 0;
        var invoicesTotal = await db.Invoices.SumAsync(invoice => (long?)(invoice.LaborAmount + invoice.PartsAmount), ct) ?? 0;
        var paymentsTotal = await db.Payments.SumAsync(payment => (long?)payment.Amount, ct) ?? 0;
        var recent = await payments.Include(payment => payment.Invoice).OrderByDescending(payment => payment.PaidAtUtc)
            .ThenByDescending(payment => payment.Id).Take(25).ToListAsync(ct);
        return View(new ReportPage(from, to, received, delivered, cancelled, count, billed, paid, invoicesTotal - paymentsTotal, recent));
    }
}
