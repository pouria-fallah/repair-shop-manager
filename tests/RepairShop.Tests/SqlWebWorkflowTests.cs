using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using RepairShop.Domain;
using RepairShop.Infrastructure.Data;
using RepairShop.Infrastructure.Identity;
using RepairShop.Web.Models;
using Xunit;

namespace RepairShop.Tests;

public sealed class SqlWebWorkflowTests
{
    private const string ManagerEmail = "manager@example.test";
    private const string ManagerPassword = "TestManager!2040";
    private const string StaffEmail = "staff@example.test";
    private const string StaffPassword = "TestStaff!2040";
    private const string CustomerName = "مشتری آزمون وب";
    private const string UpdatedCustomerName = "نام ویرایش‌شده";
    private const string PartSku = "WEB-PART-01";
    private const string PartName = "قطعهٔ آزمون وب";
    private static readonly DateTimeOffset ShopTime = new(2026, 12, 8, 22, 30, 0, TimeSpan.Zero);

    [SqlServerFact]
    public Task ManagerCanCompleteARepairFromIntakeThroughSettlementAndDelivery() =>
        RunAsync(async (database, app, ct) =>
        {
            using var client = CreateClient(app);
            await SignInAsync(client, ManagerEmail, ManagerPassword, ct);

            var customerForm = await GetHtmlAsync(client, "/customers/create", ct);
            var customerFields = new (string, string)[] { ("FullName", CustomerName), ("Mobile", "۰۹۰۰۰۰۰۰۰۲۱") };
            var customerPath = await PostAndReadRedirectAsync(client, "/customers/create", customerForm, ct, customerFields);
            var customerId = ReadRouteId(customerPath);
            using (var duplicate = await PostFormAsync(client, "/customers/create", customerForm, ct, customerFields))
            {
                Assert.Equal(HttpStatusCode.OK, duplicate.StatusCode);
                Assert.Contains("مشتری دیگری با این شماره ثبت شده است", await ReadHtmlAsync(duplicate, ct));
            }
            var customerSearch = await GetHtmlAsync(client, "/customers?q=" + Uri.EscapeDataString("۰۹۰۰۰۰۰۰۰۲۱"), ct);
            Assert.Contains(CustomerName, customerSearch);

            var createDevicePath = $"/devices/create?customerId={customerId}";
            var deviceForm = await GetHtmlAsync(client, createDevicePath, ct);
            Assert.Equal(customerPath, await PostAndReadRedirectAsync(client, "/devices/create", deviceForm, ct,
                ("customerId", FormValue(deviceForm, "customerId")), ("Category", "لپ‌تاپ"), ("Brand", "Test"),
                ("Model", "A1"), ("SerialNumber", "WEB-SERIAL-01")));
            int deviceId;
            await using (var verify = database.CreateContext())
            {
                var customer = await verify.Customers.Include(item => item.Devices).SingleAsync(ct);
                Assert.Equal("09000000021", customer.Mobile);
                deviceId = Assert.Single(customer.Devices).Id;
            }
            var editDevicePath = $"/devices/edit/{deviceId}";
            var editDeviceForm = await GetHtmlAsync(client, editDevicePath, ct);
            Assert.Equal(customerPath, await PostAndReadRedirectAsync(client, editDevicePath, editDeviceForm, ct,
                ("Category", "لپ‌تاپ"), ("Brand", "Test"), ("Model", "A2"), ("SerialNumber", "WEB-SERIAL-01")));

            var partForm = await GetHtmlAsync(client, "/parts/create", ct);
            var partPath = await PostAndReadRedirectAsync(client, "/parts/create", partForm, ct,
                ("Sku", PartSku.ToLowerInvariant()), ("Name", PartName), ("UnitPrice", "100000"),
                ("ReorderLevel", "2"), ("IsActive", "true"));
            var partId = ReadRouteId(partPath);
            var partDetails = await GetHtmlAsync(client, partPath, ct);
            Assert.Equal(partPath, await PostAndReadRedirectAsync(client, $"/parts/adjust/{partId}", partDetails, ct,
                ("version", FormValue(partDetails, "version")), ("kind", "1"), ("delta", "3"), ("note", "WEB-RECEIPT")));
            Assert.DoesNotContain(PartSku, await GetHtmlAsync(client, "/parts?lowStock=true", ct));

            var intakeForm = await GetHtmlAsync(client, $"/repairs/create?deviceId={deviceId}", ct);
            Assert.Contains("Test A2", intakeForm);
            var intakeFields = new (string, string)[] { ("DeviceId", Invariant(deviceId)), ("Problem", "دستگاه شارژ نمی‌شود.") };
            var repairPath = await PostAndReadRedirectAsync(client, "/repairs/create", intakeForm, ct, intakeFields);
            var repairId = ReadRouteId(repairPath);
            using (var duplicate = await PostFormAsync(client, "/repairs/create", intakeForm, ct, intakeFields))
            {
                Assert.Equal(HttpStatusCode.OK, duplicate.StatusCode);
                Assert.Contains("پروندهٔ باز دارد", await ReadHtmlAsync(duplicate, ct));
            }
            await ApplyRepairAsync(client, repairPath, repairId, "status", ct, ("next", "2"));
            await ApplyRepairAsync(client, repairPath, repairId, "status", ct, ("next", "3"));
            await ApplyRepairAsync(client, repairPath, repairId, "usepart", ct, ("partId", Invariant(partId)), ("quantity", "2"));
            var inProgress = await GetHtmlAsync(client, repairPath, ct);
            Assert.Contains(PartName, inProgress);
            await ApplyRepairAsync(client, repairPath, repairId, "returnpart", ct, ("usageId", FormValue(inProgress, "usageId")));
            await ApplyRepairAsync(client, repairPath, repairId, "usepart", ct, ("partId", Invariant(partId)), ("quantity", "1"));
            Assert.Contains(PartSku, await GetHtmlAsync(client, "/parts?lowStock=true", ct));
            await ApplyRepairAsync(client, repairPath, repairId, "status", ct, ("next", "4"));
            await ApplyRepairAsync(client, repairPath, repairId, "issueinvoice", ct, ("laborAmount", "80000"));

            var editCustomerPath = $"/customers/edit/{customerId}";
            var editCustomerForm = await GetHtmlAsync(client, editCustomerPath, ct);
            Assert.Equal(customerPath, await PostAndReadRedirectAsync(client, editCustomerPath, editCustomerForm, ct,
                ("FullName", UpdatedCustomerName), ("Mobile", "09000000021")));
            var invoice = await GetHtmlAsync(client, $"/repairs/invoice/{repairId}", ct);
            Assert.Contains(CustomerName, invoice);
            Assert.DoesNotContain(UpdatedCustomerName, invoice);
            Assert.Contains(Ui.Number(180_000), invoice);

            await ApplyRepairAsync(client, repairPath, repairId, "pay", ct, ("amount", "70000"), ("method", "2"), ("reference", "WEB-PAYMENT-1"));
            await ApplyRepairAsync(client, repairPath, repairId, "status", ct, ("next", "5"));
            Assert.Contains("ابتدا فاکتور را کامل تسویه کنید", await GetHtmlAsync(client, repairPath, ct));
            var localDay = Ui.Today(ShopTime.UtcDateTime);
            var partialReport = await GetReportForDayAsync(client, localDay, ct);
            Assert.Contains($"مبلغ فاکتورهای بازه</span><strong>{Ui.Number(180_000)}", partialReport);
            Assert.Contains($"دریافتی واقعی در بازه</span><strong>{Ui.Number(70_000)}", partialReport);
            Assert.Contains($"ماندهٔ همهٔ فاکتورها</span><strong>{Ui.Number(110_000)}", partialReport);
            await ApplyRepairAsync(client, repairPath, repairId, "pay", ct, ("amount", "110000"), ("method", "1"));
            await ApplyRepairAsync(client, repairPath, repairId, "status", ct, ("next", "5"));
            Assert.Contains("تحویل‌شده", await GetHtmlAsync(client, repairPath, ct));

            var ticket = Ui.Ticket(repairId);
            var ticketLink = $">{ticket}</a>";
            Assert.Contains(ticketLink, await GetHtmlAsync(client, $"/repairs?q={ticket}", ct));
            Assert.DoesNotContain(ticketLink, await GetHtmlAsync(client, $"/repairs?q={ticket}&openOnly=true", ct));
            Assert.Contains("داشبورد تعمیرگاه", await GetHtmlAsync(client, "/", ct));

            var report = await GetReportForDayAsync(client, localDay, ct);
            Assert.Contains($"دریافتی واقعی در بازه</span><strong>{Ui.Number(180_000)}", report);
            Assert.Contains("پذیرش در بازه</span><strong>۱", report);
            Assert.Contains("تحویل در بازه</span><strong>۱", report);
            Assert.Contains("ماندهٔ همهٔ فاکتورها</span><strong>۰", report);
            var beforeReport = await GetReportForDayAsync(client, localDay.AddDays(-1), ct);
            Assert.Contains("دریافتی واقعی در بازه</span><strong>۰", beforeReport);
            Assert.Contains("بازهٔ تاریخ را به شکل", await GetHtmlAsync(client, "/reports?from=1405/13/01&to=1405/01/01", ct));

            await using var db = database.CreateContext();
            var order = await db.RepairOrders.Include(item => item.Events).Include(item => item.Parts)
                .Include(item => item.Invoice).ThenInclude(item => item!.Payments).AsSplitQuery().SingleAsync(ct);
            Assert.Equal(RepairStatus.Delivered, order.Status);
            Assert.Equal(ShopTime.UtcDateTime, order.DeliveredAtUtc);
            Assert.Equal(new[] { RepairStatus.Received, RepairStatus.Diagnosing, RepairStatus.InProgress, RepairStatus.Ready, RepairStatus.Delivered },
                order.Events.OrderBy(item => item.Id).Select(item => item.ToStatus));
            Assert.Equal(100_000, Assert.Single(order.Parts).Total);
            Assert.NotNull(order.Invoice);
            Assert.Equal(CustomerName, order.Invoice.CustomerName);
            Assert.Equal(180_000, order.Invoice.Paid);
            Assert.Equal(0, order.Invoice.Balance);
            Assert.Equal(2, order.Invoice.Payments.Count);
            Assert.Equal(2, (await db.Parts.SingleAsync(ct)).Quantity);
            Assert.Equal(new[] { 3, -2, 2, -1 }, await db.StockMovements.OrderBy(item => item.Id)
                .Select(item => item.QuantityDelta).ToArrayAsync(ct));
        });

    [SqlServerFact]
    public Task StaffRoleEnforcesManagerOnlyPagesAndWritesAndCanChangePassword() =>
        RunAsync(async (database, app, ct) =>
        {
            using var manager = CreateClient(app);
            await SignInAsync(manager, ManagerEmail, ManagerPassword, ct);
            var staffForm = await GetHtmlAsync(manager, "/staff/create", ct);
            var staffFields = new (string, string)[] { ("FullName", "کارمند آزمون وب"), ("Email", StaffEmail), ("Password", StaffPassword) };
            var staffPath = await PostAndReadRedirectAsync(manager, "/staff/create", staffForm, ct, staffFields);
            Assert.Contains(StaffEmail, await GetHtmlAsync(manager, staffPath, ct));
            using (var duplicate = await PostFormAsync(manager, "/staff/create", staffForm, ct, staffFields))
                Assert.Equal(HttpStatusCode.OK, duplicate.StatusCode);

            using var staff = CreateClient(app);
            await SignInAsync(staff, StaffEmail, StaffPassword, ct);
            var dashboard = await GetHtmlAsync(staff, "/", ct);
            Assert.Contains("کارمند آزمون وب", dashboard);
            Assert.DoesNotContain("href=\"/reports\"", dashboard);
            foreach (var route in new[] { "/reports", "/staff", "/staff/create", "/parts/create" })
            {
                using var denied = await staff.GetAsync(route, ct);
                AssertDenied(denied);
            }
            foreach (var route in new[] { "/staff/create", "/parts/create", "/parts/edit/1", "/parts/adjust/1" })
            {
                using var denied = await PostFormAsync(staff, route, dashboard, ct, staffFields);
                AssertDenied(denied);
            }
            using (var deniedPage = await staff.GetAsync("/account/denied", ct))
                Assert.Equal(HttpStatusCode.Forbidden, deniedPage.StatusCode);
            Assert.Contains("انبار قطعات", await GetHtmlAsync(staff, "/parts", ct));

            var passwordForm = await GetHtmlAsync(staff, "/account/password", ct);
            const string newPassword = "StaffChanged!2040";
            using (var invalidChange = await PostFormAsync(staff, "/account/password", passwordForm, ct,
                ("CurrentPassword", StaffPassword), ("NewPassword", newPassword), ("ConfirmPassword", "NotTheSame!2040")))
            {
                Assert.Equal(HttpStatusCode.OK, invalidChange.StatusCode);
                Assert.Contains("تکرار رمز تازه یکسان نیست", await ReadHtmlAsync(invalidChange, ct));
            }
            await PostAndReadRedirectAsync(staff, "/account/password", passwordForm, ct,
                ("CurrentPassword", StaffPassword), ("NewPassword", newPassword), ("ConfirmPassword", newPassword));

            var signedIn = await GetHtmlAsync(staff, "/", ct);
            Assert.Contains("رمز عبور تغییر کرد", signedIn);
            await PostAndReadRedirectAsync(staff, "/account/logout", signedIn, ct);
            using (var anonymous = await staff.GetAsync("/customers", ct))
                Assert.StartsWith("/account/login", ReadRedirect(anonymous), StringComparison.OrdinalIgnoreCase);
            var login = await GetHtmlAsync(staff, "/account/login", ct);
            using (var oldPassword = await PostFormAsync(staff, "/account/login", login, ct, ("Email", StaffEmail), ("Password", StaffPassword)))
            {
                Assert.Equal(HttpStatusCode.OK, oldPassword.StatusCode);
                Assert.Contains("ورود انجام نشد", await ReadHtmlAsync(oldPassword, ct));
            }
            await SignInAsync(staff, StaffEmail, newPassword, ct);
            Assert.Contains("مشتریان", await GetHtmlAsync(staff, "/customers", ct));

            await using var db = database.CreateContext();
            Assert.Equal(2, await db.Users.CountAsync(ct));
            Assert.Empty(await db.Parts.ToListAsync(ct));
            var user = await db.Users.SingleAsync(user => user.Email == StaffEmail, ct);
            var membership = await db.UserRoles.SingleAsync(role => role.UserId == user.Id, ct);
            Assert.Equal(Roles.Staff, (await db.Roles.SingleAsync(role => role.Id == membership.RoleId, ct)).Name);
        });

    [SqlServerFact]
    public Task SignInIgnoresExternalReturnUrlsAndLocksAfterRepeatedInvalidCredentials() =>
        RunAsync(async (database, app, ct) =>
        {
            using (var authenticated = CreateClient(app))
            {
                var login = await GetHtmlAsync(authenticated, "/account/login", ct);
                var landing = await PostAndReadRedirectAsync(authenticated, "/account/login", login, ct,
                    ("Email", ManagerEmail), ("Password", ManagerPassword), ("returnUrl", "https://external.example.test/"));
                Assert.StartsWith("/", landing, StringComparison.Ordinal);
                Assert.Contains("داشبورد تعمیرگاه", await GetHtmlAsync(authenticated, landing, ct));
            }

            using var lockedClient = CreateClient(app);
            var form = await GetHtmlAsync(lockedClient, "/account/login", ct);
            for (var attempt = 0; attempt < 5; attempt++)
            {
                using var failed = await PostFormAsync(lockedClient, "/account/login", form, ct,
                    ("Email", ManagerEmail), ("Password", "Incorrect!2040"));
                Assert.Equal(HttpStatusCode.OK, failed.StatusCode);
                Assert.Contains("ورود انجام نشد", await ReadHtmlAsync(failed, ct));
            }
            using var locked = await PostFormAsync(lockedClient, "/account/login", form, ct,
                ("Email", ManagerEmail), ("Password", ManagerPassword));
            Assert.Equal(HttpStatusCode.OK, locked.StatusCode);
            Assert.Contains("ورود انجام نشد", await ReadHtmlAsync(locked, ct));
            using var dashboard = await lockedClient.GetAsync("/", ct);
            Assert.StartsWith("/account/login", ReadRedirect(dashboard), StringComparison.OrdinalIgnoreCase);
            await using var db = database.CreateContext();
            Assert.NotNull((await db.Users.SingleAsync(ct)).LockoutEnd);
        });

    [SqlServerFact]
    public Task CustomerListPaginatesAndInvalidFormsDoNotWriteRows() =>
        RunAsync(async (database, app, ct) =>
        {
            await using (var db = database.CreateContext())
            {
                db.Customers.AddRange(Enumerable.Range(1, 21).Select(index => new Customer
                {
                    FullName = $"Page Customer {index:D2}",
                    Mobile = $"09123{index:D6}",
                    CreatedAtUtc = ShopTime.UtcDateTime
                }));
                await db.SaveChangesAsync(ct);
            }
            using var client = CreateClient(app);
            await SignInAsync(client, ManagerEmail, ManagerPassword, ct);
            var first = await GetHtmlAsync(client, "/customers?page=-1", ct);
            Assert.Contains("Page Customer 01", first);
            Assert.Contains("Page Customer 20", first);
            Assert.DoesNotContain("Page Customer 21", first);
            var last = await GetHtmlAsync(client, "/customers?page=99", ct);
            Assert.Contains("Page Customer 21", last);
            Assert.DoesNotContain("Page Customer 20", last);

            var customerForm = await GetHtmlAsync(client, "/customers/create", ct);
            using (var invalidCustomer = await PostFormAsync(client, "/customers/create", customerForm, ct,
                ("FullName", ""), ("Mobile", "123")))
            {
                Assert.Equal(HttpStatusCode.OK, invalidCustomer.StatusCode);
                var errors = await ReadHtmlAsync(invalidCustomer, ct);
                Assert.Contains("نام مشتری را وارد کنید", errors);
                Assert.Contains("شمارهٔ همراه ۱۱ رقمی", errors);
            }
            var partForm = await GetHtmlAsync(client, "/parts/create", ct);
            using (var invalidPart = await PostFormAsync(client, "/parts/create", partForm, ct,
                ("Sku", "INVALID SKU"), ("Name", PartName), ("UnitPrice", "1"), ("ReorderLevel", "0")))
            {
                Assert.Equal(HttpStatusCode.OK, invalidPart.StatusCode);
                Assert.Contains("کد قطعه باید", await ReadHtmlAsync(invalidPart, ct));
            }
            using (var invalidPrice = await PostFormAsync(client, "/parts/create", partForm, ct,
                ("Sku", PartSku), ("Name", PartName), ("UnitPrice", "-1"), ("ReorderLevel", "0")))
            {
                Assert.Equal(HttpStatusCode.OK, invalidPrice.StatusCode);
                var invalidHtml = await ReadHtmlAsync(invalidPrice, ct);
                var message = Regex.Match(invalidHtml, "<span[^>]*data-valmsg-for=\"UnitPrice\"[^>]*>([^<]*)</span>");
                Assert.Equal("قیمت واحد خارج از محدودهٔ مجاز است.", message.Groups[1].Value);
            }
            foreach (var route in new[] { "/customers/details/99", "/parts/details/99", "/repairs/details/99", "/repairs/invoice/99" })
            {
                using var missing = await client.GetAsync(route, ct);
                Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
            }
            await using var verify = database.CreateContext();
            Assert.Equal(21, await verify.Customers.CountAsync(ct));
            Assert.False(await verify.Parts.AnyAsync(ct));
        });

    private static async Task RunAsync(Func<SqlTestDatabase, WebApplicationFactory<Program>, CancellationToken, Task> test)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var database = new SqlTestDatabase();
        await database.MigrateAsync(ct);
        await using var app = new SqlWebApplicationFactory(database);
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
            foreach (var role in new[] { Roles.Manager, Roles.Staff })
                VerifyIdentity(await roles.CreateAsync(new IdentityRole(role)));

            var users = scope.ServiceProvider.GetRequiredService<UserManager<ShopUser>>();
            var manager = new ShopUser { Email = ManagerEmail, UserName = ManagerEmail, FullName = "مدیر آزمون وب" };
            VerifyIdentity(await users.CreateAsync(manager, ManagerPassword));
            VerifyIdentity(await users.AddToRoleAsync(manager, Roles.Manager));
        }
        await test(database, app, ct);
    }

    private static void VerifyIdentity(IdentityResult result)
    {
        Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(error => error.Description)));
    }

    private static HttpClient CreateClient(WebApplicationFactory<Program> app) => app.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        AllowAutoRedirect = false
    });

    private static async Task SignInAsync(HttpClient client, string email, string password, CancellationToken ct)
    {
        var login = await GetHtmlAsync(client, "/account/login?returnUrl=%2Fcustomers", ct);
        var location = await PostAndReadRedirectAsync(client, "/account/login", login, ct,
            ("Email", email), ("Password", password), ("returnUrl", FormValue(login, "returnUrl")));
        Assert.Equal("/customers", location);
    }

    private static async Task ApplyRepairAsync(HttpClient client, string detailsPath, int id, string action,
        CancellationToken ct, params (string Name, string Value)[] fields)
    {
        var form = await GetHtmlAsync(client, detailsPath, ct);
        Assert.Equal(detailsPath, await PostAndReadRedirectAsync(client, $"/repairs/{action}/{id}", form, ct,
            [("version", FormValue(form, "version")), .. fields]));
    }

    private static Task<string> GetReportForDayAsync(HttpClient client, DateTime localDay, CancellationToken ct)
    {
        var date = Uri.EscapeDataString(Ui.PersianDate(localDay));
        return GetHtmlAsync(client, $"/reports?from={date}&to={date}", ct);
    }

    private static async Task<HttpResponseMessage> PostFormAsync(HttpClient client, string path, string form,
        CancellationToken ct, params (string Name, string Value)[] fields)
    {
        const string token = "__RequestVerificationToken";
        var values = fields.Select(field => KeyValuePair.Create(field.Name, field.Value))
            .Append(KeyValuePair.Create(token, FormValue(form, token)));
        using var body = new FormUrlEncodedContent(values);
        return await client.PostAsync(path, body, ct);
    }

    private static async Task<string> PostAndReadRedirectAsync(HttpClient client, string path, string form,
        CancellationToken ct, params (string Name, string Value)[] fields)
    {
        using var response = await PostFormAsync(client, path, form, ct, fields);
        return ReadRedirect(response);
    }

    private static string ReadRedirect(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var location = response.Headers.Location;
        Assert.NotNull(location);
        var requestUri = response.RequestMessage?.RequestUri;
        if (location.IsAbsoluteUri && requestUri is not null &&
            Uri.Compare(location, requestUri, UriComponents.SchemeAndServer, UriFormat.Unescaped, StringComparison.OrdinalIgnoreCase) == 0)
        {
            return location.PathAndQuery;
        }
        return location.OriginalString;
    }

    private static void AssertDenied(HttpResponseMessage response) =>
        Assert.StartsWith("/account/denied", ReadRedirect(response), StringComparison.OrdinalIgnoreCase);

    private static async Task<string> GetHtmlAsync(HttpClient client, string path, CancellationToken ct)
    {
        using var response = await client.GetAsync(path, ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadHtmlAsync(response, ct);
    }

    private static async Task<string> ReadHtmlAsync(HttpResponseMessage response, CancellationToken ct) =>
        WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync(ct));

    private static string FormValue(string html, string name)
    {
        var input = Regex.Match(html, $"<input\\b[^>]*\\bname=\"{Regex.Escape(name)}\"[^>]*>");
        Assert.True(input.Success, $"Expected an input named '{name}'.");
        var value = Regex.Match(input.Value, "\\bvalue=\"([^\"]*)\"");
        Assert.True(value.Success, $"Expected a value for input '{name}'.");
        return value.Groups[1].Value;
    }

    private static int ReadRouteId(string path) => int.Parse(path[(path.LastIndexOf('/') + 1)..], CultureInfo.InvariantCulture);

    private static string Invariant(int number) => number.ToString(CultureInfo.InvariantCulture);

    private sealed class SqlWebApplicationFactory(SqlTestDatabase database) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder) => builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<RepairDbContext>>();
            services.AddSingleton(database.Options);
            services.Replace(ServiceDescriptor.Singleton<TimeProvider>(new FixedShopClock()));
        });
    }

    private sealed class FixedShopClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => ShopTime;
    }
}
