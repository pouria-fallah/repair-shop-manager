using RepairShop.Infrastructure.Data;
using RepairShop.Infrastructure.Identity;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace RepairShop.Web.Data;

public static class DatabaseSetup
{
    public static async Task RunAsync(WebApplication app)
    {
        var email = app.Configuration["Bootstrap:Email"]?.Trim();
        var password = app.Configuration["Bootstrap:Password"];
        var fullName = app.Configuration["Bootstrap:FullName"]?.Trim() ?? "مدیر تعمیرگاه";
        if (string.IsNullOrEmpty(email) || email.Length > 256 || !new EmailAddressAttribute().IsValid(email) ||
            string.IsNullOrWhiteSpace(password) || password.Length > 128 || fullName.Length is 0 or > 120)
        {
            throw new InvalidOperationException("Set Bootstrap:Email and Bootstrap:Password before running database setup.");
        }

        await using var scope = app.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var users = services.GetRequiredService<UserManager<ShopUser>>();
        var roles = services.GetRequiredService<RoleManager<IdentityRole>>();
        var admin = new ShopUser { Email = email, UserName = email, FullName = fullName };
        foreach (var validator in users.PasswordValidators)
        {
            RequireSuccess(await validator.ValidateAsync(users, admin, password));
        }

        await services.GetRequiredService<RepairDbContext>().Database.MigrateAsync();
        foreach (var name in new[] { Roles.Manager, Roles.Staff })
        {
            if (!await roles.RoleExistsAsync(name))
                RequireSuccess(await roles.CreateAsync(new IdentityRole(name)));
        }

        var existing = await users.FindByEmailAsync(email);
        if (existing is null)
        {
            RequireSuccess(await users.CreateAsync(admin, password));
        }
        else
        {
            admin = existing;
        }

        if (!await users.IsInRoleAsync(admin, Roles.Manager))
            RequireSuccess(await users.AddToRoleAsync(admin, Roles.Manager));

        app.Logger.LogInformation("Database migrations and manager setup completed.");
    }

    private static void RequireSuccess(IdentityResult result)
    {
        if (!result.Succeeded)
            throw new InvalidOperationException(string.Join(" ", result.Errors.Select(error => error.Description)));
    }
}
