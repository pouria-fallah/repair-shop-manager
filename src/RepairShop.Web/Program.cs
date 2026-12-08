using RepairShop.Application;
using RepairShop.Web.Data;
using RepairShop.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RepairShop.Infrastructure.Data;
using RepairShop.Domain;
using RepairShop.Web.Services;

var setupDatabase = args.Contains("--setup-db", StringComparer.Ordinal);
var builder = WebApplication.CreateBuilder(args.Where(arg => arg != "--setup-db").ToArray());
var connection = builder.Configuration.GetConnectionString("RepairShop")
    ?? throw new InvalidOperationException("Configure the RepairShop SQL Server connection string.");

builder.Services.AddDbContext<RepairDbContext>(options =>
    options.UseSqlServer(connection, sql => sql.UseCompatibilityLevel(150)));
builder.Services.AddIdentity<ShopUser, IdentityRole>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.Password.RequiredLength = 10;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(10);
    })
    .AddEntityFrameworkStores<RepairDbContext>()
    .AddClaimsPrincipalFactory<ShopClaimsFactory>()
    .AddErrorDescriber<PersianIdentityErrors>();
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/account/login";
    options.AccessDeniedPath = "/account/denied";
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
});
builder.Services.AddAuthorizationBuilder().SetFallbackPolicy(
    new AuthorizationPolicyBuilder().RequireAuthenticatedUser().RequireRole(Roles.Manager, Roles.Staff).Build());
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
    var messages = options.ModelBindingMessageProvider;
    messages.SetAttemptedValueIsInvalidAccessor((_, field) => $"مقدار واردشده برای «{field}» معتبر نیست.");
    messages.SetValueMustBeANumberAccessor(field => $"«{field}» باید عدد باشد.");
    messages.SetValueMustNotBeNullAccessor(_ => "وارد کردن این مقدار الزامی است.");
});
builder.Services.AddRouting(options => options.LowercaseUrls = true);
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<IWorkshopStore, EfWorkshopStore>();
builder.Services.AddScoped<IWorkshopQueries, EfWorkshopQueries>();
builder.Services.AddScoped<IStaffDirectory, EfStaffDirectory>();
builder.Services.AddScoped<CatalogService>();
builder.Services.AddScoped<RepairWorkflow>();
builder.Services.AddScoped<InventoryService>();

await using var app = builder.Build();
if (setupDatabase)
{
    await DatabaseSetup.RunAsync(app);
    return;
}

app.UseExceptionHandler("/home/error");
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapStaticAssets().AllowAnonymous();
app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");
await app.RunAsync();

public partial class Program { }
