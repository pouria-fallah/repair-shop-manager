-- Optional presentation data. Select the migrated demo database before running.
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET QUOTED_IDENTIFIER ON;
SET NUMERIC_ROUNDABORT OFF;

IF OBJECT_ID(N'dbo.RepairOrders', N'U') IS NULL OR OBJECT_ID(N'dbo.Payments', N'U') IS NULL
    THROW 51000, N'ابتدا اسکریپت ساختار یا migration پایگاه را اجرا کنید.', 1;

BEGIN TRY
    BEGIN TRANSACTION;

    DECLARE @lockResult int;
    EXEC @lockResult = sys.sp_getapplock
        @Resource = N'RepairShop.DemoSeed.V1', @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 10000;
    IF @lockResult < 0
        THROW 51001, N'برای ثبت دادهٔ نمایشی دوباره تلاش کنید.', 1;

    IF EXISTS (SELECT 1 FROM dbo.Parts WHERE Sku = 'DEMO-BAT-A1')
    BEGIN
        COMMIT TRANSACTION;
        PRINT N'دادهٔ نمایشی قبلاً ثبت شده است.';
        RETURN;
    END;

    DECLARE @now datetime2 = SYSUTCDATETIME();
    DECLARE @firstArrival datetime2 = DATEADD(DAY, -4, @now);
    DECLARE @secondArrival datetime2 = DATEADD(DAY, -3, @now);
    DECLARE @thirdArrival datetime2 = DATEADD(DAY, -2, @now);
    DECLARE @newArrival datetime2 = DATEADD(HOUR, -2, @now);
    DECLARE @actor nvarchar(120) = N'کاربر نمایشی';

    INSERT INTO dbo.Customers (FullName, Mobile, Note, CreatedAtUtc)
    VALUES (N'سارا نمونه', '09000000001', NULL, @firstArrival),
           (N'نیما نمونه', '09000000002', NULL, @secondArrival),
           (N'آوا نمونه', '09000000003', NULL, @thirdArrival),
           (N'آرمان نمونه', '09000000004', NULL, @newArrival);

    DECLARE @devices TABLE (SerialNumber nvarchar(80) PRIMARY KEY, Id int NOT NULL);
    INSERT INTO dbo.Devices (CustomerId, Category, Brand, Model, SerialNumber)
    OUTPUT inserted.SerialNumber, inserted.Id INTO @devices
    SELECT customer.Id, demo.Category, demo.Brand, demo.Model, demo.SerialNumber
    FROM (VALUES
        ('09000000001', N'لپ‌تاپ', N'Lenovo', N'IdeaPad 3', N'DEMO-DEVICE-01'),
        ('09000000002', N'موبایل', N'Samsung', N'Galaxy A54', N'DEMO-DEVICE-02'),
        ('09000000003', N'موبایل', N'Xiaomi', N'Redmi Note 12', N'DEMO-DEVICE-03'),
        ('09000000004', N'لپ‌تاپ', N'Asus', N'VivoBook 15', N'DEMO-DEVICE-04')
    ) AS demo(Mobile, Category, Brand, Model, SerialNumber)
    INNER JOIN dbo.Customers AS customer ON customer.Mobile = demo.Mobile;

    DECLARE @deliveredDevice int = (SELECT Id FROM @devices WHERE SerialNumber = N'DEMO-DEVICE-01');
    DECLARE @readyDevice int = (SELECT Id FROM @devices WHERE SerialNumber = N'DEMO-DEVICE-02');
    DECLARE @workingDevice int = (SELECT Id FROM @devices WHERE SerialNumber = N'DEMO-DEVICE-03');
    DECLARE @receivedDevice int = (SELECT Id FROM @devices WHERE SerialNumber = N'DEMO-DEVICE-04');
    DECLARE @orders TABLE (DeviceId int PRIMARY KEY, Id int NOT NULL);

    INSERT INTO dbo.RepairOrders (DeviceId, Problem, IntakeNote, Status, ReceivedAtUtc, UpdatedAtUtc, DeliveredAtUtc)
    OUTPUT inserted.DeviceId, inserted.Id INTO @orders
    VALUES
        (@deliveredDevice, N'صدای غیرعادی فن و افزایش دما', N'لپ‌تاپ همراه آداپتور', 5, @firstArrival, @now, @now),
        (@readyDevice, N'خاموش شدن دستگاه با شارژ باقی‌مانده', NULL, 4, @secondArrival, @now, NULL),
        (@workingDevice, N'قطع و وصل شدن درگاه شارژ', N'بدون کابل', 3, @thirdArrival, @now, NULL),
        (@receivedDevice, N'صفحه هنگام روشن شدن تصویر ندارد', N'لپ‌تاپ همراه آداپتور', 1, @newArrival, @newArrival, NULL);

    DECLARE @delivered int = (SELECT Id FROM @orders WHERE DeviceId = @deliveredDevice);
    DECLARE @ready int = (SELECT Id FROM @orders WHERE DeviceId = @readyDevice);
    DECLARE @working int = (SELECT Id FROM @orders WHERE DeviceId = @workingDevice);
    DECLARE @received int = (SELECT Id FROM @orders WHERE DeviceId = @receivedDevice);

    INSERT INTO dbo.RepairStatusEvents (RepairOrderId, FromStatus, ToStatus, Note, ActorName, OccurredAtUtc)
    VALUES
        (@delivered, NULL, 1, N'پذیرش دستگاه', @actor, @firstArrival),
        (@delivered, 1, 2, N'بررسی بخش خنک‌کننده', @actor, DATEADD(HOUR, 1, @firstArrival)),
        (@delivered, 2, 3, N'تعویض فن', @actor, DATEADD(HOUR, 3, @firstArrival)),
        (@delivered, 3, 4, N'آزمون دما انجام شد.', @actor, DATEADD(HOUR, -6, @now)),
        (@delivered, 4, 5, N'تحویل به مشتری پس از تسویه', @actor, @now),
        (@ready, NULL, 1, N'پذیرش دستگاه', @actor, @secondArrival),
        (@ready, 1, 2, N'بررسی سلامت باتری', @actor, DATEADD(HOUR, 1, @secondArrival)),
        (@ready, 2, 3, N'تعویض باتری', @actor, DATEADD(HOUR, 3, @secondArrival)),
        (@ready, 3, 4, N'آمادهٔ تحویل پس از آزمون شارژ', @actor, DATEADD(HOUR, -4, @now)),
        (@working, NULL, 1, N'پذیرش دستگاه', @actor, @thirdArrival),
        (@working, 1, 2, N'بررسی درگاه شارژ', @actor, DATEADD(HOUR, 1, @thirdArrival)),
        (@working, 2, 3, N'تعمیر درگاه شروع شد.', @actor, DATEADD(HOUR, 3, @thirdArrival)),
        (@received, NULL, 1, N'پذیرش دستگاه', @actor, @newArrival);

    DECLARE @parts TABLE (Sku varchar(40) PRIMARY KEY, Id int NOT NULL);
    INSERT INTO dbo.Parts (Sku, Name, UnitPrice, Quantity, ReorderLevel, IsActive)
    OUTPUT inserted.Sku, inserted.Id INTO @parts
    VALUES ('DEMO-BAT-A1', N'باتری موبایل A54', 850000, 7, 2, 1),
           ('DEMO-USB-C', N'سوکت شارژ USB-C', 110000, 2, 3, 1),
           ('DEMO-FAN-14', N'فن لپ‌تاپ ۱۴ اینچ', 480000, 3, 2, 1),
           ('DEMO-TEMP-01', N'خمیر حرارتی', 180000, 0, 3, 1);

    DECLARE @battery int = (SELECT Id FROM @parts WHERE Sku = 'DEMO-BAT-A1');
    DECLARE @socket int = (SELECT Id FROM @parts WHERE Sku = 'DEMO-USB-C');
    DECLARE @fan int = (SELECT Id FROM @parts WHERE Sku = 'DEMO-FAN-14');
    INSERT INTO dbo.RepairParts (RepairOrderId, PartId, Sku, Name, Quantity, UnitPrice)
    SELECT used.RepairOrderId, part.Id, part.Sku, part.Name, used.Quantity, part.UnitPrice
    FROM (VALUES (@ready, @battery, 1), (@working, @socket, 2), (@delivered, @fan, 1))
        AS used (RepairOrderId, PartId, Quantity)
    INNER JOIN dbo.Parts AS part ON part.Id = used.PartId;

    INSERT INTO dbo.StockMovements (PartId, RepairOrderId, Kind, QuantityDelta, BalanceAfter, Note, ActorName, OccurredAtUtc)
    VALUES
        (@battery, NULL, 1, 8, 8, N'رسید اولیهٔ نمایشی', @actor, DATEADD(DAY, -1, @firstArrival)),
        (@socket, NULL, 1, 4, 4, N'رسید اولیهٔ نمایشی', @actor, DATEADD(DAY, -1, @firstArrival)),
        (@fan, NULL, 1, 4, 4, N'رسید اولیهٔ نمایشی', @actor, DATEADD(DAY, -1, @firstArrival)),
        (@battery, @ready, 3, -1, 7, N'ثبت مصرف باتری', @actor, DATEADD(HOUR, 4, @secondArrival)),
        (@socket, @working, 3, -2, 2, N'ثبت مصرف سوکت', @actor, DATEADD(HOUR, 4, @thirdArrival)),
        (@fan, @delivered, 3, -1, 3, N'ثبت مصرف فن', @actor, DATEADD(HOUR, 4, @firstArrival));

    DECLARE @invoices TABLE (RepairOrderId int PRIMARY KEY, Id int NOT NULL);
    INSERT INTO dbo.Invoices (RepairOrderId, CustomerName, CustomerMobile, DeviceDescription, LaborAmount, PartsAmount, IssuedAtUtc, IssuedBy)
    OUTPUT inserted.RepairOrderId, inserted.Id INTO @invoices
    VALUES
        (@delivered, N'سارا نمونه', '09000000001', N'لپ‌تاپ Lenovo IdeaPad 3', 170000, 480000, DATEADD(HOUR, -5, @now), @actor),
        (@ready, N'نیما نمونه', '09000000002', N'موبایل Samsung Galaxy A54', 200000, 850000, DATEADD(HOUR, -3, @now), @actor);

    DECLARE @deliveredInvoice int = (SELECT Id FROM @invoices WHERE RepairOrderId = @delivered);
    DECLARE @readyInvoice int = (SELECT Id FROM @invoices WHERE RepairOrderId = @ready);
    INSERT INTO dbo.Payments (InvoiceId, Amount, Method, Reference, ReceivedBy, PaidAtUtc)
    VALUES (@deliveredInvoice, 650000, 2, N'DEMO-PAID-01', @actor, DATEADD(HOUR, -1, @now)),
           (@readyInvoice, 400000, 2, N'DEMO-PAID-02', @actor, DATEADD(HOUR, -1, @now));

    COMMIT TRANSACTION;
    PRINT N'داده‌های نمایشی ثبت شدند.';
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0
        ROLLBACK TRANSACTION;
    THROW;
END CATCH;
