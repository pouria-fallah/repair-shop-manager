using System.Globalization;
using RepairShop.Domain;

namespace RepairShop.Web.Models;

public static class Ui
{
    private static readonly PersianCalendar Calendar = new();
    private static readonly TimeZoneInfo Tehran = TimeZoneInfo.FindSystemTimeZoneById("Asia/Tehran");
    private const string PersianDigits = "۰۱۲۳۴۵۶۷۸۹";

    public static string Number(long value) => Persianize(value.ToString("N0", CultureInfo.InvariantCulture).Replace(',', '٬'));
    public static string Ticket(int id) => $"R-{id:D6}";
    public static string Invoice(int id) => $"I-{id:D6}";
    public static string Title(Device device) => $"{device.Brand} {device.Model}";
    public static string UserName(System.Security.Claims.ClaimsPrincipal user) =>
        user.FindFirst("full_name")?.Value ?? user.Identity?.Name ?? "کاربر";

    public static string Status(RepairStatus status) => status switch
    {
        RepairStatus.Received => "پذیرش‌شده",
        RepairStatus.Diagnosing => "در حال عیب‌یابی",
        RepairStatus.InProgress => "در حال تعمیر",
        RepairStatus.Ready => "آمادهٔ تحویل",
        RepairStatus.Delivered => "تحویل‌شده",
        RepairStatus.Cancelled => "لغوشده",
        _ => "نامشخص"
    };

    public static string Movement(MovementKind kind) => kind switch
    {
        MovementKind.Receipt => "ورود به انبار",
        MovementKind.Adjustment => "اصلاح موجودی",
        MovementKind.Consumption => "مصرف تعمیر",
        MovementKind.Return => "برگشت از تعمیر",
        _ => "نامشخص"
    };

    public static string Payment(PaymentMethod method) => method switch
    {
        PaymentMethod.Cash => "نقدی",
        PaymentMethod.Card => "کارت‌خوان",
        PaymentMethod.Transfer => "انتقال بانکی",
        _ => "نامشخص"
    };

    public static string Date(DateTime utc, bool time = false)
    {
        var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Tehran);
        return Persianize(PersianDate(local) + (time ? $"  {local:HH:mm}" : ""));
    }

    public static DateTime Today(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(utc, Tehran).Date;

    public static DateTime MonthStart(DateTime local) =>
        Calendar.ToDateTime(Calendar.GetYear(local), Calendar.GetMonth(local), 1, 0, 0, 0, 0);

    public static DateTime NextMonth(DateTime monthStart) => Calendar.AddMonths(monthStart, 1);

    public static string PersianDate(DateTime local) =>
        $"{Calendar.GetYear(local):0000}/{Calendar.GetMonth(local):00}/{Calendar.GetDayOfMonth(local):00}";

    public static DateTime ToUtc(DateTime tehranDate)
    {
        var local = DateTime.SpecifyKind(tehranDate, DateTimeKind.Unspecified);
        while (Tehran.IsInvalidTime(local))
            local = local.AddMinutes(1);
        if (Tehran.IsAmbiguousTime(local))
            return new DateTimeOffset(local, Tehran.GetAmbiguousTimeOffsets(local).Max()).UtcDateTime;
        return TimeZoneInfo.ConvertTimeToUtc(local, Tehran);
    }

    public static bool TryParsePersianDate(string text, out DateTime date)
    {
        date = default;
        var fields = LatinDigits(text.Trim()).Split('/', StringSplitOptions.TrimEntries);
        if (fields.Length != 3 || !int.TryParse(fields[0], out var year) || !int.TryParse(fields[1], out var month) ||
            !int.TryParse(fields[2], out var day) || year is < 1300 or > 1500)
        {
            return false;
        }

        try
        {
            date = Calendar.ToDateTime(year, month, day, 0, 0, 0, 0);
            return true;
        }
        catch (ArgumentOutOfRangeException)
        {
            return false;
        }
    }

    public static string LatinDigits(string text) => new(text.Select(character => character switch
    {
        >= '۰' and <= '۹' => (char)('0' + character - '۰'),
        >= '٠' and <= '٩' => (char)('0' + character - '٠'),
        _ => character
    }).ToArray());

    private static string Persianize(string text) => new(text.Select(character =>
        char.IsAsciiDigit(character) ? PersianDigits[character - '0'] : character).ToArray());
}
