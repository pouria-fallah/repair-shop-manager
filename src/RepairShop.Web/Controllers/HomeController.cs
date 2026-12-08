using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RepairShop.Application;
using RepairShop.Web.Models;

namespace RepairShop.Web.Controllers;

public sealed class HomeController(IWorkshopQueries queries, TimeProvider clock) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var monthStart = Ui.MonthStart(Ui.Today(clock.GetUtcNow().UtcDateTime));
        var startUtc = Ui.ToUtc(monthStart);
        var nextUtc = Ui.ToUtc(Ui.NextMonth(monthStart));
        return View(await queries.ReadDashboardAsync(startUtc, nextUtc, ct));
    }

    [AllowAnonymous, IgnoreAntiforgeryToken]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        Response.StatusCode = StatusCodes.Status500InternalServerError;
        return View();
    }
}
