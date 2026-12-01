using System.ComponentModel.DataAnnotations;
using RepairShop.Domain;

namespace RepairShop.Web.Models;

public sealed class CustomerInput
{
    [Display(Name = "نام و نام خانوادگی"), Required(ErrorMessage = "نام مشتری را وارد کنید.")]
    [StringLength(120, ErrorMessage = "نام مشتری باید حداکثر ۱۲۰ نویسه باشد.")]
    public string FullName { get; set; } = "";

    [Display(Name = "شمارهٔ همراه"), Required(ErrorMessage = "شمارهٔ همراه را وارد کنید.")]
    [StringLength(24, ErrorMessage = "شمارهٔ همراه معتبر نیست.")]
    public string Mobile { get; set; } = "";

    [Display(Name = "یادداشت"), StringLength(500, ErrorMessage = "یادداشت باید حداکثر ۵۰۰ نویسه باشد.")]
    public string? Note { get; set; }
}

public sealed class DeviceInput
{
    [Display(Name = "نوع دستگاه"), Required(ErrorMessage = "نوع دستگاه را وارد کنید.")]
    [StringLength(60, ErrorMessage = "نوع دستگاه باید حداکثر ۶۰ نویسه باشد.")]
    public string Category { get; set; } = "";

    [Display(Name = "برند"), Required(ErrorMessage = "برند را وارد کنید.")]
    [StringLength(60, ErrorMessage = "برند باید حداکثر ۶۰ نویسه باشد.")]
    public string Brand { get; set; } = "";

    [Display(Name = "مدل"), Required(ErrorMessage = "مدل را وارد کنید.")]
    [StringLength(80, ErrorMessage = "مدل باید حداکثر ۸۰ نویسه باشد.")]
    public string Model { get; set; } = "";

    [Display(Name = "شمارهٔ سریال"), StringLength(80, ErrorMessage = "شمارهٔ سریال باید حداکثر ۸۰ نویسه باشد.")]
    public string? SerialNumber { get; set; }
}

public sealed class ReceiveInput
{
    [Display(Name = "دستگاه"), Range(1, int.MaxValue, ErrorMessage = "یک دستگاه انتخاب کنید.")]
    public int DeviceId { get; set; }

    [Display(Name = "ایراد اعلام‌شده"), Required(ErrorMessage = "ایراد اعلام‌شده را بنویسید.")]
    [StringLength(1000, ErrorMessage = "شرح ایراد باید حداکثر ۱۰۰۰ نویسه باشد.")]
    public string Problem { get; set; } = "";

    [Display(Name = "یادداشت پذیرش"), StringLength(1000, ErrorMessage = "یادداشت باید حداکثر ۱۰۰۰ نویسه باشد.")]
    public string? IntakeNote { get; set; }
}

public sealed class PartInput
{
    [Display(Name = "کد قطعه"), Required(ErrorMessage = "کد قطعه را وارد کنید.")]
    [RegularExpression(@"[A-Za-z0-9][A-Za-z0-9._-]{0,39}", ErrorMessage = "کد قطعه باید ۱ تا ۴۰ نویسهٔ لاتین یا عدد باشد.")]
    public string Sku { get; set; } = "";

    [Display(Name = "نام قطعه"), Required(ErrorMessage = "نام قطعه را وارد کنید.")]
    [StringLength(120, ErrorMessage = "نام قطعه باید حداکثر ۱۲۰ نویسه باشد.")]
    public string Name { get; set; } = "";

    [Display(Name = "قیمت واحد (تومان)"), Range(typeof(long), "0", "10000000000", ErrorMessage = "قیمت واحد خارج از محدودهٔ مجاز است.")]
    public long UnitPrice { get; set; }

    [Display(Name = "حد سفارش"), Range(0, RepairRules.MaximumStock, ErrorMessage = "حد سفارش باید بین صفر و یک میلیون باشد.")]
    public int ReorderLevel { get; set; }

    [Display(Name = "فعال برای مصرف")]
    public bool IsActive { get; set; } = true;

    public string? Version { get; set; }
}

public sealed class LoginInput
{
    [Display(Name = "ایمیل"), Required(ErrorMessage = "ایمیل را وارد کنید.")]
    [EmailAddress(ErrorMessage = "ایمیل را به شکل معتبر وارد کنید."), StringLength(256)]
    public string Email { get; set; } = "";

    [Display(Name = "رمز عبور"), Required(ErrorMessage = "رمز عبور را وارد کنید.")]
    [DataType(DataType.Password), StringLength(128)]
    public string Password { get; set; } = "";
}

public sealed class NewStaffInput
{
    [Display(Name = "نام و نام خانوادگی"), Required(ErrorMessage = "نام کارمند را وارد کنید."), StringLength(120)]
    public string FullName { get; set; } = "";

    [Display(Name = "ایمیل"), Required(ErrorMessage = "ایمیل کارمند را وارد کنید.")]
    [EmailAddress(ErrorMessage = "ایمیل را به شکل معتبر وارد کنید."), StringLength(256)]
    public string Email { get; set; } = "";

    [Display(Name = "رمز اولیه"), Required(ErrorMessage = "رمز اولیه را وارد کنید.")]
    [DataType(DataType.Password), StringLength(128)]
    public string Password { get; set; } = "";
}

public sealed class ChangePasswordInput
{
    [Display(Name = "رمز فعلی"), Required(ErrorMessage = "رمز فعلی را وارد کنید.")]
    [DataType(DataType.Password), StringLength(128)]
    public string CurrentPassword { get; set; } = "";

    [Display(Name = "رمز تازه"), Required(ErrorMessage = "رمز تازه را وارد کنید.")]
    [DataType(DataType.Password), StringLength(128)]
    public string NewPassword { get; set; } = "";

    [Display(Name = "تکرار رمز تازه"), Required(ErrorMessage = "رمز تازه را تکرار کنید.")]
    [DataType(DataType.Password), Compare(nameof(NewPassword), ErrorMessage = "تکرار رمز تازه یکسان نیست."), StringLength(128)]
    public string ConfirmPassword { get; set; } = "";
}
