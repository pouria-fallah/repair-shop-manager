using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using RepairShop.Application;
using RepairShop.Infrastructure.Identity;

namespace RepairShop.Infrastructure.Data;

public sealed class EfStaffDirectory(UserManager<ShopUser> users, RepairDbContext db) : IStaffDirectory
{
    public async Task<IReadOnlyList<StaffMember>> ListAsync()
    {
        var managers = await users.GetUsersInRoleAsync(Roles.Manager);
        var managerIds = managers.Select(user => user.Id).ToHashSet(StringComparer.Ordinal);
        var staff = await users.GetUsersInRoleAsync(Roles.Staff);

        return managers.Select(user => new StaffMember(user.FullName, user.Email ?? "", IsManager: true))
            .Concat(staff.Where(user => !managerIds.Contains(user.Id))
                .Select(user => new StaffMember(user.FullName, user.Email ?? "", IsManager: false)))
            .OrderBy(user => user.FullName).ToList();
    }

    public async Task<StaffRegistration> CreateAsync(string fullName, string email, string password, CancellationToken ct)
    {
        email = email.Trim();
        var staff = new ShopUser { Email = email, UserName = email, FullName = fullName.Trim() };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        try
        {
            var result = await users.CreateAsync(staff, password);
            if (result.Succeeded)
                result = await users.AddToRoleAsync(staff, Roles.Staff);
            if (!result.Succeeded)
                return new StaffRegistration(false, false, result.Errors.Select(error => error.Description).ToList());

            await tx.CommitAsync(ct);
            return new StaffRegistration(true, false, []);
        }
        catch (DbUpdateException error) when (error.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return new StaffRegistration(false, true, []);
        }
    }
}
