-- Initial SQL Server schema. Run against the selected application database.
-- The EF model defines the DDL. The wrapper records the matching EF migration.
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET QUOTED_IDENTIFIER ON;
SET NUMERIC_ROUNDABORT OFF;
GO

BEGIN TRY
    BEGIN TRANSACTION;

    DECLARE @lockResult int;
    EXEC @lockResult = sys.sp_getapplock
        @Resource = N'__EFMigrationsLock', @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 30000;
    IF @lockResult < 0
        THROW 51002, N'Could not lock the database schema for migration.', 1;

    IF OBJECT_ID(N'[__EFMigrationsHistory]', N'U') IS NULL
    BEGIN
        CREATE TABLE [__EFMigrationsHistory] (
            [MigrationId] nvarchar(150) NOT NULL,
            [ProductVersion] nvarchar(32) NOT NULL,
            CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
        );
    END;

    IF NOT EXISTS (SELECT 1 FROM [__EFMigrationsHistory] WHERE [MigrationId] = N'20261201084403_InitialSchema')
    BEGIN
        CREATE TABLE [AspNetRoles] (
            [Id] nvarchar(450) NOT NULL,
            [Name] nvarchar(256) NULL,
            [NormalizedName] nvarchar(256) NULL,
            [ConcurrencyStamp] nvarchar(max) NULL,
            CONSTRAINT [PK_AspNetRoles] PRIMARY KEY ([Id])
        );

        CREATE TABLE [AspNetUsers] (
            [Id] nvarchar(450) NOT NULL,
            [FullName] nvarchar(120) NOT NULL,
            [UserName] nvarchar(256) NULL,
            [NormalizedUserName] nvarchar(256) NULL,
            [Email] nvarchar(256) NULL,
            [NormalizedEmail] nvarchar(256) NULL,
            [EmailConfirmed] bit NOT NULL,
            [PasswordHash] nvarchar(max) NULL,
            [SecurityStamp] nvarchar(max) NULL,
            [ConcurrencyStamp] nvarchar(max) NULL,
            [PhoneNumber] nvarchar(max) NULL,
            [PhoneNumberConfirmed] bit NOT NULL,
            [TwoFactorEnabled] bit NOT NULL,
            [LockoutEnd] datetimeoffset NULL,
            [LockoutEnabled] bit NOT NULL,
            [AccessFailedCount] int NOT NULL,
            CONSTRAINT [PK_AspNetUsers] PRIMARY KEY ([Id])
        );

        CREATE TABLE [Customers] (
            [Id] int NOT NULL IDENTITY,
            [FullName] nvarchar(120) NOT NULL,
            [Mobile] varchar(11) NOT NULL,
            [Note] nvarchar(500) NULL,
            [CreatedAtUtc] datetime2 NOT NULL,
            CONSTRAINT [PK_Customers] PRIMARY KEY ([Id]),
            CONSTRAINT [CK_Customers_Mobile] CHECK (LEN([Mobile]) = 11 AND [Mobile] LIKE '09%' AND [Mobile] NOT LIKE '%[^0-9]%')
        );

        CREATE TABLE [Parts] (
            [Id] int NOT NULL IDENTITY,
            [Sku] varchar(40) NOT NULL,
            [Name] nvarchar(120) NOT NULL,
            [UnitPrice] bigint NOT NULL,
            [Quantity] int NOT NULL,
            [ReorderLevel] int NOT NULL,
            [IsActive] bit NOT NULL,
            [RowVersion] rowversion NOT NULL,
            CONSTRAINT [PK_Parts] PRIMARY KEY ([Id]),
            CONSTRAINT [CK_Parts_Quantity] CHECK ([Quantity] BETWEEN 0 AND 1000000),
            CONSTRAINT [CK_Parts_ReorderLevel] CHECK ([ReorderLevel] BETWEEN 0 AND 1000000),
            CONSTRAINT [CK_Parts_UnitPrice] CHECK ([UnitPrice] BETWEEN 0 AND 10000000000)
        );

        CREATE TABLE [AspNetRoleClaims] (
            [Id] int NOT NULL IDENTITY,
            [RoleId] nvarchar(450) NOT NULL,
            [ClaimType] nvarchar(max) NULL,
            [ClaimValue] nvarchar(max) NULL,
            CONSTRAINT [PK_AspNetRoleClaims] PRIMARY KEY ([Id]),
            CONSTRAINT [FK_AspNetRoleClaims_AspNetRoles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [AspNetRoles] ([Id]) ON DELETE CASCADE
        );

        CREATE TABLE [AspNetUserClaims] (
            [Id] int NOT NULL IDENTITY,
            [UserId] nvarchar(450) NOT NULL,
            [ClaimType] nvarchar(max) NULL,
            [ClaimValue] nvarchar(max) NULL,
            CONSTRAINT [PK_AspNetUserClaims] PRIMARY KEY ([Id]),
            CONSTRAINT [FK_AspNetUserClaims_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
        );

        CREATE TABLE [AspNetUserLogins] (
            [LoginProvider] nvarchar(450) NOT NULL,
            [ProviderKey] nvarchar(450) NOT NULL,
            [ProviderDisplayName] nvarchar(max) NULL,
            [UserId] nvarchar(450) NOT NULL,
            CONSTRAINT [PK_AspNetUserLogins] PRIMARY KEY ([LoginProvider], [ProviderKey]),
            CONSTRAINT [FK_AspNetUserLogins_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
        );

        CREATE TABLE [AspNetUserRoles] (
            [UserId] nvarchar(450) NOT NULL,
            [RoleId] nvarchar(450) NOT NULL,
            CONSTRAINT [PK_AspNetUserRoles] PRIMARY KEY ([UserId], [RoleId]),
            CONSTRAINT [FK_AspNetUserRoles_AspNetRoles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [AspNetRoles] ([Id]) ON DELETE CASCADE,
            CONSTRAINT [FK_AspNetUserRoles_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
        );

        CREATE TABLE [AspNetUserTokens] (
            [UserId] nvarchar(450) NOT NULL,
            [LoginProvider] nvarchar(450) NOT NULL,
            [Name] nvarchar(450) NOT NULL,
            [Value] nvarchar(max) NULL,
            CONSTRAINT [PK_AspNetUserTokens] PRIMARY KEY ([UserId], [LoginProvider], [Name]),
            CONSTRAINT [FK_AspNetUserTokens_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
        );

        CREATE TABLE [Devices] (
            [Id] int NOT NULL IDENTITY,
            [CustomerId] int NOT NULL,
            [Category] nvarchar(60) NOT NULL,
            [Brand] nvarchar(60) NOT NULL,
            [Model] nvarchar(80) NOT NULL,
            [SerialNumber] nvarchar(80) NULL,
            CONSTRAINT [PK_Devices] PRIMARY KEY ([Id]),
            CONSTRAINT [FK_Devices_Customers_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [Customers] ([Id]) ON DELETE NO ACTION
        );

        CREATE TABLE [RepairOrders] (
            [Id] int NOT NULL IDENTITY,
            [DeviceId] int NOT NULL,
            [Problem] nvarchar(1000) NOT NULL,
            [IntakeNote] nvarchar(1000) NULL,
            [Status] int NOT NULL,
            [ReceivedAtUtc] datetime2 NOT NULL,
            [UpdatedAtUtc] datetime2 NOT NULL,
            [DeliveredAtUtc] datetime2 NULL,
            [RowVersion] rowversion NOT NULL,
            CONSTRAINT [PK_RepairOrders] PRIMARY KEY ([Id]),
            CONSTRAINT [CK_RepairOrders_Delivery] CHECK (([Status] = 5 AND [DeliveredAtUtc] IS NOT NULL) OR ([Status] <> 5 AND [DeliveredAtUtc] IS NULL)),
            CONSTRAINT [CK_RepairOrders_Status] CHECK ([Status] BETWEEN 1 AND 6),
            CONSTRAINT [FK_RepairOrders_Devices_DeviceId] FOREIGN KEY ([DeviceId]) REFERENCES [Devices] ([Id]) ON DELETE NO ACTION
        );

        CREATE TABLE [Invoices] (
            [Id] int NOT NULL IDENTITY,
            [RepairOrderId] int NOT NULL,
            [CustomerName] nvarchar(120) NOT NULL,
            [CustomerMobile] varchar(11) NOT NULL,
            [DeviceDescription] nvarchar(220) NOT NULL,
            [LaborAmount] bigint NOT NULL,
            [PartsAmount] bigint NOT NULL,
            [IssuedAtUtc] datetime2 NOT NULL,
            [IssuedBy] nvarchar(120) NOT NULL,
            CONSTRAINT [PK_Invoices] PRIMARY KEY ([Id]),
            CONSTRAINT [CK_Invoices_Amounts] CHECK ([LaborAmount] BETWEEN 0 AND 10000000000 AND [PartsAmount] >= 0),
            CONSTRAINT [FK_Invoices_RepairOrders_RepairOrderId] FOREIGN KEY ([RepairOrderId]) REFERENCES [RepairOrders] ([Id]) ON DELETE NO ACTION
        );

        CREATE TABLE [RepairParts] (
            [Id] int NOT NULL IDENTITY,
            [RepairOrderId] int NOT NULL,
            [PartId] int NOT NULL,
            [Sku] varchar(40) NOT NULL,
            [Name] nvarchar(120) NOT NULL,
            [Quantity] int NOT NULL,
            [UnitPrice] bigint NOT NULL,
            CONSTRAINT [PK_RepairParts] PRIMARY KEY ([Id]),
            CONSTRAINT [CK_RepairParts_Quantity] CHECK ([Quantity] BETWEEN 1 AND 10000),
            CONSTRAINT [CK_RepairParts_UnitPrice] CHECK ([UnitPrice] BETWEEN 0 AND 10000000000),
            CONSTRAINT [FK_RepairParts_Parts_PartId] FOREIGN KEY ([PartId]) REFERENCES [Parts] ([Id]) ON DELETE NO ACTION,
            CONSTRAINT [FK_RepairParts_RepairOrders_RepairOrderId] FOREIGN KEY ([RepairOrderId]) REFERENCES [RepairOrders] ([Id]) ON DELETE NO ACTION
        );

        CREATE TABLE [RepairStatusEvents] (
            [Id] int NOT NULL IDENTITY,
            [RepairOrderId] int NOT NULL,
            [FromStatus] int NULL,
            [ToStatus] int NOT NULL,
            [Note] nvarchar(500) NOT NULL,
            [ActorName] nvarchar(120) NOT NULL,
            [OccurredAtUtc] datetime2 NOT NULL,
            CONSTRAINT [PK_RepairStatusEvents] PRIMARY KEY ([Id]),
            CONSTRAINT [CK_RepairStatusEvents_Status] CHECK (([FromStatus] IS NULL OR [FromStatus] BETWEEN 1 AND 6) AND [ToStatus] BETWEEN 1 AND 6),
            CONSTRAINT [FK_RepairStatusEvents_RepairOrders_RepairOrderId] FOREIGN KEY ([RepairOrderId]) REFERENCES [RepairOrders] ([Id]) ON DELETE NO ACTION
        );

        CREATE TABLE [StockMovements] (
            [Id] int NOT NULL IDENTITY,
            [PartId] int NOT NULL,
            [RepairOrderId] int NULL,
            [Kind] int NOT NULL,
            [QuantityDelta] int NOT NULL,
            [BalanceAfter] int NOT NULL,
            [Note] nvarchar(500) NOT NULL,
            [ActorName] nvarchar(120) NOT NULL,
            [OccurredAtUtc] datetime2 NOT NULL,
            CONSTRAINT [PK_StockMovements] PRIMARY KEY ([Id]),
            CONSTRAINT [CK_StockMovements_Balance] CHECK ([BalanceAfter] BETWEEN 0 AND 1000000),
            CONSTRAINT [CK_StockMovements_KindAndDelta] CHECK (([Kind] = 1 AND [QuantityDelta] > 0 AND [RepairOrderId] IS NULL) OR
        ([Kind] = 2 AND [QuantityDelta] <> 0 AND [RepairOrderId] IS NULL) OR
        ([Kind] = 3 AND [QuantityDelta] < 0 AND [RepairOrderId] IS NOT NULL) OR
        ([Kind] = 4 AND [QuantityDelta] > 0 AND [RepairOrderId] IS NOT NULL)),
            CONSTRAINT [FK_StockMovements_Parts_PartId] FOREIGN KEY ([PartId]) REFERENCES [Parts] ([Id]) ON DELETE NO ACTION,
            CONSTRAINT [FK_StockMovements_RepairOrders_RepairOrderId] FOREIGN KEY ([RepairOrderId]) REFERENCES [RepairOrders] ([Id]) ON DELETE NO ACTION
        );

        CREATE TABLE [Payments] (
            [Id] int NOT NULL IDENTITY,
            [InvoiceId] int NOT NULL,
            [Amount] bigint NOT NULL,
            [Method] int NOT NULL,
            [Reference] nvarchar(80) NULL,
            [ReceivedBy] nvarchar(120) NOT NULL,
            [PaidAtUtc] datetime2 NOT NULL,
            CONSTRAINT [PK_Payments] PRIMARY KEY ([Id]),
            CONSTRAINT [CK_Payments_Amount] CHECK ([Amount] > 0),
            CONSTRAINT [CK_Payments_Method] CHECK ([Method] BETWEEN 1 AND 3),
            CONSTRAINT [FK_Payments_Invoices_InvoiceId] FOREIGN KEY ([InvoiceId]) REFERENCES [Invoices] ([Id]) ON DELETE NO ACTION
        );

        CREATE INDEX [IX_AspNetRoleClaims_RoleId] ON [AspNetRoleClaims] ([RoleId]);

        CREATE UNIQUE INDEX [RoleNameIndex] ON [AspNetRoles] ([NormalizedName]) WHERE [NormalizedName] IS NOT NULL;

        CREATE INDEX [IX_AspNetUserClaims_UserId] ON [AspNetUserClaims] ([UserId]);

        CREATE INDEX [IX_AspNetUserLogins_UserId] ON [AspNetUserLogins] ([UserId]);

        CREATE INDEX [IX_AspNetUserRoles_RoleId] ON [AspNetUserRoles] ([RoleId]);

        CREATE INDEX [EmailIndex] ON [AspNetUsers] ([NormalizedEmail]);

        CREATE UNIQUE INDEX [UserNameIndex] ON [AspNetUsers] ([NormalizedUserName]) WHERE [NormalizedUserName] IS NOT NULL;

        CREATE UNIQUE INDEX [IX_Customers_Mobile] ON [Customers] ([Mobile]);

        CREATE INDEX [IX_Devices_CustomerId] ON [Devices] ([CustomerId]);

        CREATE INDEX [IX_Invoices_IssuedAtUtc] ON [Invoices] ([IssuedAtUtc]);

        CREATE UNIQUE INDEX [IX_Invoices_RepairOrderId] ON [Invoices] ([RepairOrderId]);

        CREATE UNIQUE INDEX [IX_Parts_Sku] ON [Parts] ([Sku]);

        CREATE INDEX [IX_Payments_InvoiceId] ON [Payments] ([InvoiceId]);

        CREATE INDEX [IX_Payments_PaidAtUtc] ON [Payments] ([PaidAtUtc]);

        CREATE INDEX [IX_RepairOrders_ReceivedAtUtc] ON [RepairOrders] ([ReceivedAtUtc]);

        CREATE INDEX [IX_RepairOrders_Status_ReceivedAtUtc] ON [RepairOrders] ([Status], [ReceivedAtUtc]);

        CREATE UNIQUE INDEX [UX_RepairOrders_OpenDevice] ON [RepairOrders] ([DeviceId]) WHERE [Status] IN (1, 2, 3, 4);

        CREATE INDEX [IX_RepairParts_PartId] ON [RepairParts] ([PartId]);

        CREATE INDEX [IX_RepairParts_RepairOrderId] ON [RepairParts] ([RepairOrderId]);

        CREATE INDEX [IX_RepairStatusEvents_RepairOrderId_OccurredAtUtc] ON [RepairStatusEvents] ([RepairOrderId], [OccurredAtUtc]);

        CREATE INDEX [IX_RepairStatusEvents_ToStatus_OccurredAtUtc] ON [RepairStatusEvents] ([ToStatus], [OccurredAtUtc]);

        CREATE INDEX [IX_StockMovements_PartId_OccurredAtUtc] ON [StockMovements] ([PartId], [OccurredAtUtc]);

        CREATE INDEX [IX_StockMovements_RepairOrderId] ON [StockMovements] ([RepairOrderId]);

        INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
        VALUES (N'20261201084403_InitialSchema', N'10.0.15');
    END;

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0
        ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO
