using Microsoft.AspNetCore.Identity;

namespace RepairShop.Infrastructure.Identity;

public sealed class ShopUser : IdentityUser
{
    public string FullName { get; set; } = "";
}

public static class Roles
{
    public const string Manager = "Manager";
    public const string Staff = "Staff";
}
