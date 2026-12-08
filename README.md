<div dir="rtl">

# تعمیرگاه‌یار

سامانهٔ فارسی مدیریت تعمیرگاه و انبار قطعات، از پذیرش دستگاه تا تحویل و تسویه. رابط با Razor Views در ASP.NET Core MVC نوشته شده و داده‌ها با EF Core در SQL Server نگهداری می‌شوند.

## امکانات

- ثبت و جست‌وجوی مشتری و دستگاه، پذیرش و پیگیری پرونده با کد یکتا و تاریخچهٔ وضعیت
- انبار قطعات با رسید، اصلاح، مصرف، برگشت و هشدار حد سفارش
- صدور فاکتور قابل چاپ، ثبت چند دریافت برای یک فاکتور و کنترل تسویه هنگام تحویل
- داشبورد عملیاتی، گزارش بازه‌ای با تاریخ شمسی و دسترسی مدیر و کارمند

## فایل‌های تحویل

| سند برای ارزیابی | HTML | PDF | Word |
|---|---|---|---|
| راهنمای استاد و کاربری | [مطالعه در مرورگر](docs/submission/instructor-guide.html) | [نسخهٔ چاپی](docs/submission/instructor-guide.pdf) | [نسخهٔ ویرایش‌پذیر](docs/submission/instructor-guide-fa.docx) |
| سند فنی تحلیل و طراحی | [مطالعه در مرورگر](docs/submission/technical-design.html) | [نسخهٔ چاپی](docs/submission/technical-design.pdf) | [نسخهٔ ویرایش‌پذیر](docs/submission/technical-design.docx) |

| مسیر | محتوا |
|---|---|
| [راهنمای راه‌اندازی و کاربری](docs/user-guide.md) | نصب، راه‌اندازی، افزودن دادهٔ نمایشی و سناریوی ارائه |
| [سند تحلیل و طراحی](docs/analysis-design.md) | نیازمندی، معماری، نمودار وضعیت، ERD و فرهنگ داده |
| [اسکریپت ساخت جداول](database/01-schema.sql) | ساخت نسخهٔ اولیهٔ ساختار SQL Server با اجرای تکرارپذیر |
| [دادهٔ نمایشی](database/02-demo-data.sql) | پرونده، فاکتور و گردش انبار با دادهٔ ساختگی برای ارائه |
| [بررسی دادهٔ نمایشی](database/03-verify-demo.sql) | کنترل وضعیت پرونده‌ها، فاکتور، دریافت و تراز موجودی |
| [پروژهٔ آزمون](tests/RepairShop.Tests) | آزمون قواعد دامنه، مسیرهای وب و گردش کامل روی پایگاه آزمون SQL Server |
| [گزارش راستی‌آزمایی](docs/verification.md) | نتایج ساخت، آزمون و بازیابی پشتیبان |

بستهٔ تحویل شامل کد، راهنماها و پشتیبان دادهٔ نمایشی SQL Server از صفحهٔ انتشار دریافت می‌شود. [انتشار نسخهٔ ۱٫۰](https://github.com/pouria-fallah/repair-shop-manager/releases/tag/v1.0.0)

## اجرای محلی در ویندوز

SDK نسخهٔ ‎.NET 11، SQL Server 2019 یا جدیدتر و برای وارد کردن داده با دستور زیر، ابزار `sqlcmd` را نصب کنید. پیکربندی پیش‌فرض با احراز هویت ویندوز به پایگاه `RepairShopDemo` روی `localhost` وصل می‌شود. اسکریپت نصب رمز مدیر اولیه را به‌صورت تعاملی می‌گیرد.

</div>

~~~powershell
dotnet build RepairShop.slnx -c Release
./scripts/Initialize-RepairShop.ps1 -ManagerEmail 'manager@example.test' -SeedDemo
dotnet run --project src/RepairShop.Web
~~~

<div dir="rtl">

پس از اجرا، سامانه در [نشانی محلی](http://localhost:5186) در دسترس است. برای تنظیم نمونهٔ دیگر SQL Server، اجرای تست‌ها و بازیابی فایل پشتیبان، [راهنمای کاربری](docs/user-guide.md) را ببینید.

## معماری

لایهٔ Domain مدل و قواعد کسب‌وکار را تعریف می‌کند. Application موارد کاربرد و قراردادهای خواندن و نوشتن را در اختیار Web می‌گذارد. Infrastructure قراردادها را با EF Core و SQL Server پیاده‌سازی می‌کند و Web رابط فارسی و احراز هویت را ارائه می‌دهد. [جزئیات طراحی و روابط داده](docs/analysis-design.md)

فونت وزیرمتن همراه با مجوز SIL Open Font License در پروژه قرار دارد. [منبع فونت](https://github.com/rastikerdar/vazirmatn)

</div>
