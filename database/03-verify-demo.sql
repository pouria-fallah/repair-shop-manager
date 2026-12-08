-- Run against the migrated database with the unchanged 02-demo-data.sql dataset.
SET NOCOUNT ON;

IF (SELECT COUNT(*) FROM dbo.Customers WHERE Mobile IN ('09000000001', '09000000002', '09000000003', '09000000004')) <> 4
    THROW 51003, 'Expected four demo customers.', 1;

IF (SELECT COUNT(*) FROM dbo.Devices WHERE SerialNumber LIKE N'DEMO-DEVICE-0[1-4]') <> 4
    THROW 51004, 'Expected four demo devices.', 1;

IF EXISTS (
    SELECT expected.SerialNumber, expected.Status
    FROM (VALUES (N'DEMO-DEVICE-01', 5), (N'DEMO-DEVICE-02', 4), (N'DEMO-DEVICE-03', 3), (N'DEMO-DEVICE-04', 1))
        AS expected(SerialNumber, Status)
    EXCEPT
    SELECT device.SerialNumber, repair.Status
    FROM dbo.RepairOrders AS repair
    INNER JOIN dbo.Devices AS device ON device.Id = repair.DeviceId
)
    THROW 51005, 'A demo repair is missing or has an unexpected status.', 1;

IF EXISTS (
    SELECT expected.SerialNumber, expected.Total, expected.Paid
    FROM (VALUES (N'DEMO-DEVICE-01', 650000, 650000), (N'DEMO-DEVICE-02', 1050000, 400000))
        AS expected(SerialNumber, Total, Paid)
    EXCEPT
    SELECT device.SerialNumber, invoice.LaborAmount + invoice.PartsAmount, SUM(COALESCE(payment.Amount, 0))
    FROM dbo.Invoices AS invoice
    INNER JOIN dbo.RepairOrders AS repair ON repair.Id = invoice.RepairOrderId
    INNER JOIN dbo.Devices AS device ON device.Id = repair.DeviceId
    LEFT JOIN dbo.Payments AS payment ON payment.InvoiceId = invoice.Id
    GROUP BY device.SerialNumber, invoice.Id, invoice.LaborAmount, invoice.PartsAmount
)
    THROW 51006, 'A demo invoice total or payment differs from the seed.', 1;

IF EXISTS (
    SELECT expected.Sku, expected.Quantity, expected.MovementTotal
    FROM (VALUES ('DEMO-BAT-A1', 7, 7), ('DEMO-USB-C', 2, 2), ('DEMO-FAN-14', 3, 3), ('DEMO-TEMP-01', 0, 0))
        AS expected(Sku, Quantity, MovementTotal)
    EXCEPT
    SELECT part.Sku, part.Quantity, SUM(COALESCE(movement.QuantityDelta, 0))
    FROM dbo.Parts AS part
    LEFT JOIN dbo.StockMovements AS movement ON movement.PartId = part.Id
    GROUP BY part.Id, part.Sku, part.Quantity
)
    THROW 51007, 'A demo part balance differs from its stock movements.', 1;

PRINT 'Verified demo customers, devices, repair statuses, invoices, payments and stock.';
