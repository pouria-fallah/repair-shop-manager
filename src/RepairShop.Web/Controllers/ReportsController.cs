using RepairShop.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RepairShop.Application;
using RepairShop.Web.Models;

namespace RepairShop.Web.Controllers;

[Authorize(Roles = Roles.Manager)]
public sealed class ReportsController(IWorkshopQueries queries, TimeProvider clock) : Controller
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
            return View(new ReportPage(from, to, null));
        }

        var startUtc = Ui.ToUtc(start);
        var endUtc = Ui.ToUtc(end.AddDays(1));
        return View(new ReportPage(from, to, await queries.ReadReportAsync(startUtc, endUtc, ct)));
    }
}
