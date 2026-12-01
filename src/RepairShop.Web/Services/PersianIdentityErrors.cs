using Microsoft.AspNetCore.Identity;

namespace RepairShop.Web.Services;

public sealed class PersianIdentityErrors : IdentityErrorDescriber
{
    public override IdentityError DuplicateEmail(string email) => Error(nameof(DuplicateEmail), "این ایمیل قبلاً ثبت شده است.");
    public override IdentityError DuplicateUserName(string userName) => Error(nameof(DuplicateUserName), "این ایمیل قبلاً ثبت شده است.");
    public override IdentityError InvalidEmail(string? email) => Error(nameof(InvalidEmail), "نشانی ایمیل معتبر نیست.");
    public override IdentityError InvalidUserName(string? userName) => Error(nameof(InvalidUserName), "نشانی ایمیل معتبر نیست.");
    public override IdentityError PasswordMismatch() => Error(nameof(PasswordMismatch), "رمز فعلی درست نیست.");

    public override IdentityError PasswordTooShort(int length) =>
        Error(nameof(PasswordTooShort), $"رمز عبور باید حداقل {length} نویسه داشته باشد.");

    public override IdentityError PasswordRequiresDigit() => Error(nameof(PasswordRequiresDigit), "رمز عبور باید عدد لاتین داشته باشد.");
    public override IdentityError PasswordRequiresLower() => Error(nameof(PasswordRequiresLower), "رمز عبور باید حرف کوچک لاتین داشته باشد.");
    public override IdentityError PasswordRequiresUpper() => Error(nameof(PasswordRequiresUpper), "رمز عبور باید حرف بزرگ لاتین داشته باشد.");
    public override IdentityError PasswordRequiresNonAlphanumeric() =>
        Error(nameof(PasswordRequiresNonAlphanumeric), "رمز عبور باید نویسهٔ ویژه داشته باشد.");

    private static IdentityError Error(string code, string description) => new() { Code = code, Description = description };
}
