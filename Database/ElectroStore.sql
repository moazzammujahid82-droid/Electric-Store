-- ============================================================
--  ElectroStore database: tables, stored procedures, seed data
--  Run once in VS Code (SQL Server extension) on localhost,1433.
--  Every error raised by a procedure uses THROW 50000 with a readable message.
-- ============================================================

IF DB_ID('ElectroStore') IS NULL CREATE DATABASE ElectroStore;
GO
USE ElectroStore;
GO

-- ---------- drop old tables so the script can be re-run ----------
IF OBJECT_ID('dbo.SaleItem', 'U')    IS NOT NULL DROP TABLE dbo.SaleItem;
IF OBJECT_ID('dbo.Sale', 'U')        IS NOT NULL DROP TABLE dbo.Sale;
IF OBJECT_ID('dbo.Purchase', 'U')    IS NOT NULL DROP TABLE dbo.Purchase;
IF OBJECT_ID('dbo.RepairOrder', 'U') IS NOT NULL DROP TABLE dbo.RepairOrder;
IF OBJECT_ID('dbo.Product', 'U')     IS NOT NULL DROP TABLE dbo.Product;
IF OBJECT_ID('dbo.Customer', 'U')    IS NOT NULL DROP TABLE dbo.Customer;
IF OBJECT_ID('dbo.Supplier', 'U')    IS NOT NULL DROP TABLE dbo.Supplier;
IF OBJECT_ID('dbo.Technician', 'U')  IS NOT NULL DROP TABLE dbo.Technician;
IF OBJECT_ID('dbo.Setting', 'U')     IS NOT NULL DROP TABLE dbo.Setting;
IF OBJECT_ID('dbo.AppUser', 'U')     IS NOT NULL DROP TABLE dbo.AppUser;
IF TYPE_ID('dbo.SaleLineType') IS NOT NULL DROP TYPE dbo.SaleLineType;
GO

-- ---------- tables ----------
CREATE TABLE dbo.Product (
    ProductID       INT IDENTITY(1,1) PRIMARY KEY,
    SKU             VARCHAR(30)   NOT NULL UNIQUE,
    ProductName     NVARCHAR(100) NOT NULL,
    Category        NVARCHAR(30)  NOT NULL,
    UnitPrice       DECIMAL(10,2) NOT NULL CHECK (UnitPrice >= 0),
    StockQty        INT           NOT NULL CHECK (StockQty >= 0),
    WarrantyMonths  INT           NOT NULL CHECK (WarrantyMonths BETWEEN 0 AND 36)
);

CREATE TABLE dbo.Customer (
    CustomerID  INT IDENTITY(1,1) PRIMARY KEY,
    Name        NVARCHAR(80)  NOT NULL,
    Phone       VARCHAR(11)   NOT NULL UNIQUE CHECK (LEN(Phone) = 11 AND Phone LIKE '03%'),
    Email       NVARCHAR(100) NULL,
    Street      NVARCHAR(100) NOT NULL DEFAULT '',
    Area        NVARCHAR(60)  NOT NULL DEFAULT '',
    City        NVARCHAR(60)  NOT NULL DEFAULT ''
);

CREATE TABLE dbo.Supplier (
    SupplierID  INT IDENTITY(1,1) PRIMARY KEY,
    Name        NVARCHAR(80)  NOT NULL,
    Phone       VARCHAR(15)   NOT NULL DEFAULT '',
    City        NVARCHAR(40)  NOT NULL DEFAULT ''
);

CREATE TABLE dbo.Technician (
    TechnicianID INT IDENTITY(1,1) PRIMARY KEY,
    Name         NVARCHAR(80) NOT NULL,
    Phone        VARCHAR(15)  NOT NULL DEFAULT ''
);

CREATE TABLE dbo.Sale (
    SaleID         INT IDENTITY(1,1) PRIMARY KEY,
    CustomerID     INT          NOT NULL REFERENCES dbo.Customer(CustomerID),
    SaleDate       DATE         NOT NULL DEFAULT CAST(GETDATE() AS DATE),
    PaymentMethod  NVARCHAR(20) NOT NULL
);

CREATE TABLE dbo.SaleItem (
    SaleID     INT           NOT NULL REFERENCES dbo.Sale(SaleID),
    ProductID  INT           NOT NULL REFERENCES dbo.Product(ProductID),
    Quantity   INT           NOT NULL CHECK (Quantity > 0),
    SalePrice  DECIMAL(10,2) NOT NULL CHECK (SalePrice >= 0),
    PRIMARY KEY (SaleID, ProductID)
);

CREATE TABLE dbo.Purchase (
    PurchaseID    INT IDENTITY(1,1) PRIMARY KEY,
    SupplierID    INT           NOT NULL REFERENCES dbo.Supplier(SupplierID),
    ProductID     INT           NOT NULL REFERENCES dbo.Product(ProductID),
    Quantity      INT           NOT NULL CHECK (Quantity > 0),
    UnitCost      DECIMAL(10,2) NOT NULL CHECK (UnitCost >= 0),
    PurchaseDate  DATE          NOT NULL DEFAULT CAST(GETDATE() AS DATE)
);

CREATE TABLE dbo.RepairOrder (
    RepairID         INT IDENTITY(1,1) PRIMARY KEY,
    CustomerID       INT           NOT NULL REFERENCES dbo.Customer(CustomerID),
    TechnicianID     INT           NULL REFERENCES dbo.Technician(TechnicianID),
    ApplianceType    NVARCHAR(60)  NOT NULL,
    FaultDescription NVARCHAR(200) NOT NULL,
    ReceivedDate     DATE          NOT NULL DEFAULT CAST(GETDATE() AS DATE),
    CompletedDate    DATE          NULL,
    Status           NVARCHAR(20)  NOT NULL DEFAULT 'Received',
    RepairCharge     DECIMAL(10,2) NOT NULL DEFAULT 0 CHECK (RepairCharge >= 0),
    CONSTRAINT CK_Repair_Dates CHECK (CompletedDate IS NULL OR CompletedDate >= ReceivedDate)
);

CREATE TABLE dbo.Setting (
    SettingKey    VARCHAR(40)  PRIMARY KEY,
    SettingValue  NVARCHAR(200) NOT NULL
);

CREATE TABLE dbo.AppUser (
    UserID        INT IDENTITY(1,1) PRIMARY KEY,
    Username      NVARCHAR(40)  NOT NULL UNIQUE,
    DisplayName   NVARCHAR(80)  NOT NULL,
    Role          NVARCHAR(10)  NOT NULL CHECK (Role IN ('Owner', 'Employee')),
    PasswordSalt  NVARCHAR(36)  NOT NULL,
    PasswordHash  VARBINARY(32) NOT NULL,
    IsActive      BIT           NOT NULL DEFAULT 1
);
GO

-- table type used to send a cart to usp_CreateSale
CREATE TYPE dbo.SaleLineType AS TABLE (
    ProductID  INT NOT NULL,
    Quantity   INT NOT NULL
);
GO

-- =====================================================================
--  LOGIN AND STAFF
-- =====================================================================
CREATE OR ALTER PROCEDURE dbo.usp_Login
    @Username NVARCHAR(40),
    @Password NVARCHAR(100)
AS
BEGIN
    SET NOCOUNT ON;
    SELECT UserID, Username, DisplayName, Role
    FROM dbo.AppUser
    WHERE Username = @Username
      AND IsActive = 1
      AND PasswordHash = HASHBYTES('SHA2_256', CAST(@Password + PasswordSalt AS VARBINARY(MAX)));
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_GetUsers
AS
BEGIN
    SET NOCOUNT ON;
    SELECT UserID, Username, DisplayName, Role, IsActive
    FROM dbo.AppUser
    ORDER BY Role, Username;
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_CreateUser
    @Username    NVARCHAR(40),
    @Password    NVARCHAR(100),
    @DisplayName NVARCHAR(80),
    @Role        NVARCHAR(10)
AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (SELECT 1 FROM dbo.AppUser WHERE Username = @Username)
        THROW 50000, 'Username already exists.', 1;

    DECLARE @Salt NVARCHAR(36) = CONVERT(NVARCHAR(36), NEWID());
    INSERT INTO dbo.AppUser (Username, DisplayName, Role, PasswordSalt, PasswordHash)
    VALUES (@Username, @DisplayName, @Role, @Salt,
            HASHBYTES('SHA2_256', CAST(@Password + @Salt AS VARBINARY(MAX))));
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_SetUserActive
    @UserID   INT,
    @IsActive BIT
AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM dbo.AppUser WHERE UserID = @UserID)
        THROW 50000, 'Account not found.', 1;
    IF EXISTS (SELECT 1 FROM dbo.AppUser WHERE UserID = @UserID AND Role = 'Owner')
        THROW 50000, 'The owner account cannot be deactivated.', 1;

    UPDATE dbo.AppUser SET IsActive = @IsActive WHERE UserID = @UserID;
END
GO

-- =====================================================================
--  SETTINGS
-- =====================================================================
CREATE OR ALTER PROCEDURE dbo.usp_GetSetting
    @SettingKey VARCHAR(40)
AS
BEGIN
    SET NOCOUNT ON;
    SELECT SettingValue FROM dbo.Setting WHERE SettingKey = @SettingKey;
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_SetSetting
    @SettingKey   VARCHAR(40),
    @SettingValue NVARCHAR(200)
AS
BEGIN
    SET NOCOUNT ON;
    MERGE dbo.Setting AS t
    USING (SELECT @SettingKey AS k, @SettingValue AS v) AS s
        ON t.SettingKey = s.k
    WHEN MATCHED THEN UPDATE SET SettingValue = s.v
    WHEN NOT MATCHED THEN INSERT (SettingKey, SettingValue) VALUES (s.k, s.v);
END
GO

-- =====================================================================
--  PRODUCTS
-- =====================================================================
CREATE OR ALTER PROCEDURE dbo.usp_GetProducts
    @Search NVARCHAR(100) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SELECT ProductID, SKU, ProductName, Category, UnitPrice, StockQty, WarrantyMonths
    FROM dbo.Product
    WHERE @Search IS NULL OR ProductName LIKE '%' + @Search + '%' OR SKU LIKE '%' + @Search + '%'
    ORDER BY ProductName;
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_AddProduct
    @SKU        VARCHAR(30),
    @Name       NVARCHAR(100),
    @Category   NVARCHAR(30),
    @Price      DECIMAL(10,2),
    @Stock      INT,
    @Warranty   INT
AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (SELECT 1 FROM dbo.Product WHERE SKU = @SKU)
        THROW 50000, 'SKU already exists.', 1;
    INSERT INTO dbo.Product (SKU, ProductName, Category, UnitPrice, StockQty, WarrantyMonths)
    VALUES (@SKU, @Name, @Category, @Price, @Stock, @Warranty);
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_UpdateProduct
    @ProductID  INT,
    @SKU        VARCHAR(30),
    @Name       NVARCHAR(100),
    @Category   NVARCHAR(30),
    @Price      DECIMAL(10,2),
    @Stock      INT,
    @Warranty   INT
AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM dbo.Product WHERE ProductID = @ProductID)
        THROW 50000, 'Product not found.', 1;
    IF EXISTS (SELECT 1 FROM dbo.Product WHERE SKU = @SKU AND ProductID <> @ProductID)
        THROW 50000, 'SKU already exists.', 1;

    UPDATE dbo.Product
    SET SKU = @SKU, ProductName = @Name, Category = @Category, UnitPrice = @Price,
        StockQty = @Stock, WarrantyMonths = @Warranty
    WHERE ProductID = @ProductID;
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_DeleteProduct
    @ProductID INT
AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (SELECT 1 FROM dbo.SaleItem WHERE ProductID = @ProductID)
       OR EXISTS (SELECT 1 FROM dbo.Purchase WHERE ProductID = @ProductID)
        THROW 50000, 'This product has sales or purchases and cannot be deleted.', 1;
    DELETE FROM dbo.Product WHERE ProductID = @ProductID;
END
GO

-- =====================================================================
--  CUSTOMERS
-- =====================================================================
CREATE OR ALTER PROCEDURE dbo.usp_GetCustomers
    @Search NVARCHAR(100) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SELECT CustomerID, Name, Phone, ISNULL(Email, '') AS Email, Street, Area, City
    FROM dbo.Customer
    WHERE @Search IS NULL OR Name LIKE '%' + @Search + '%'
       OR Phone LIKE '%' + @Search + '%' OR Area LIKE '%' + @Search + '%'
    ORDER BY Name;
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_AddCustomer
    @Name   NVARCHAR(80),
    @Phone  VARCHAR(11),
    @Email  NVARCHAR(100) = NULL,
    @Street NVARCHAR(100),
    @Area   NVARCHAR(60),
    @City   NVARCHAR(60)
AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (SELECT 1 FROM dbo.Customer WHERE Phone = @Phone)
        THROW 50000, 'Phone already registered.', 1;
    INSERT INTO dbo.Customer (Name, Phone, Email, Street, Area, City)
    VALUES (@Name, @Phone, NULLIF(@Email, ''), @Street, @Area, @City);
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_DeleteCustomer
    @CustomerID INT
AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (SELECT 1 FROM dbo.Sale WHERE CustomerID = @CustomerID)
       OR EXISTS (SELECT 1 FROM dbo.RepairOrder WHERE CustomerID = @CustomerID)
        THROW 50000, 'Customer has sales or repairs and cannot be deleted.', 1;
    DELETE FROM dbo.Customer WHERE CustomerID = @CustomerID;
END
GO

-- =====================================================================
--  SUPPLIERS AND TECHNICIANS
-- =====================================================================
CREATE OR ALTER PROCEDURE dbo.usp_GetSuppliers
AS
BEGIN
    SET NOCOUNT ON;
    SELECT SupplierID, Name, Phone, City FROM dbo.Supplier ORDER BY Name;
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_AddSupplier
    @Name  NVARCHAR(80),
    @Phone VARCHAR(15),
    @City  NVARCHAR(40)
AS
BEGIN
    SET NOCOUNT ON;
    INSERT INTO dbo.Supplier (Name, Phone, City) VALUES (@Name, @Phone, @City);
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_DeleteSupplier
    @SupplierID INT
AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (SELECT 1 FROM dbo.Purchase WHERE SupplierID = @SupplierID)
        THROW 50000, 'Supplier has purchases and cannot be deleted.', 1;
    DELETE FROM dbo.Supplier WHERE SupplierID = @SupplierID;
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_GetTechnicians
AS
BEGIN
    SET NOCOUNT ON;
    SELECT TechnicianID, Name, Phone FROM dbo.Technician ORDER BY Name;
END
GO

-- =====================================================================
--  SALES
-- =====================================================================
CREATE OR ALTER PROCEDURE dbo.usp_GetSales
AS
BEGIN
    SET NOCOUNT ON;
    SELECT s.SaleID, s.SaleDate, s.PaymentMethod, c.CustomerID, c.Name AS CustomerName
    FROM dbo.Sale s
    JOIN dbo.Customer c ON c.CustomerID = s.CustomerID
    ORDER BY s.SaleDate DESC, s.SaleID DESC;
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_GetSaleItems
AS
BEGIN
    SET NOCOUNT ON;
    SELECT si.SaleID, si.ProductID, p.ProductName, si.Quantity, si.SalePrice
    FROM dbo.SaleItem si
    JOIN dbo.Product p ON p.ProductID = si.ProductID
    ORDER BY si.SaleID, p.ProductName;
END
GO

-- Saves the sale, its lines and the stock reduction in ONE transaction.
-- The price is read from the Product table, never trusted from the app.
CREATE OR ALTER PROCEDURE dbo.usp_CreateSale
    @CustomerID    INT,
    @PaymentMethod NVARCHAR(20),
    @Lines         dbo.SaleLineType READONLY,
    @NewSaleID     INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    BEGIN TRY
        BEGIN TRANSACTION;

        IF NOT EXISTS (SELECT 1 FROM @Lines)
            THROW 50000, 'The cart is empty.', 1;
        IF NOT EXISTS (SELECT 1 FROM dbo.Customer WHERE CustomerID = @CustomerID)
            THROW 50000, 'Choose a customer.', 1;
        IF EXISTS (SELECT 1 FROM @Lines WHERE Quantity <= 0)
            THROW 50000, 'Quantity must be more than 0.', 1;

        -- business rule: stock can never go below zero
        DECLARE @Msg NVARCHAR(2048);
        SELECT TOP (1) @Msg = N'Not enough stock for ' + p.ProductName + N'.'
        FROM @Lines l
        JOIN dbo.Product p ON p.ProductID = l.ProductID
        WHERE p.StockQty < l.Quantity;
        IF @Msg IS NOT NULL THROW 50000, @Msg, 1;

        INSERT INTO dbo.Sale (CustomerID, PaymentMethod) VALUES (@CustomerID, @PaymentMethod);
        SET @NewSaleID = SCOPE_IDENTITY();

        INSERT INTO dbo.SaleItem (SaleID, ProductID, Quantity, SalePrice)
        SELECT @NewSaleID, p.ProductID, l.Quantity, p.UnitPrice
        FROM @Lines l
        JOIN dbo.Product p ON p.ProductID = l.ProductID;

        UPDATE p
        SET p.StockQty = p.StockQty - l.Quantity
        FROM dbo.Product p
        JOIN @Lines l ON l.ProductID = p.ProductID;

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_GetPurchases
AS
BEGIN
    SET NOCOUNT ON;
    SELECT pu.PurchaseID, pu.PurchaseDate, s.SupplierID, s.Name AS SupplierName,
           p.ProductID, p.ProductName, pu.Quantity, pu.UnitCost
    FROM dbo.Purchase pu
    JOIN dbo.Supplier s ON s.SupplierID = pu.SupplierID
    JOIN dbo.Product  p ON p.ProductID  = pu.ProductID
    ORDER BY pu.PurchaseDate DESC, pu.PurchaseID DESC;
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_CreatePurchase
    @SupplierID INT,
    @ProductID  INT,
    @Quantity   INT,
    @UnitCost   DECIMAL(10,2)
AS
BEGIN
    SET NOCOUNT ON;
    BEGIN TRY
        BEGIN TRANSACTION;
        IF NOT EXISTS (SELECT 1 FROM dbo.Supplier WHERE SupplierID = @SupplierID)
            THROW 50000, 'Choose a supplier.', 1;
        IF NOT EXISTS (SELECT 1 FROM dbo.Product WHERE ProductID = @ProductID)
            THROW 50000, 'Choose a product.', 1;

        INSERT INTO dbo.Purchase (SupplierID, ProductID, Quantity, UnitCost)
        VALUES (@SupplierID, @ProductID, @Quantity, @UnitCost);

        UPDATE dbo.Product SET StockQty = StockQty + @Quantity WHERE ProductID = @ProductID;

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END
GO

-- =====================================================================
--  REPAIRS
-- =====================================================================
-- @Top = 5 for the dashboard, a very large number for the full list
CREATE OR ALTER PROCEDURE dbo.usp_GetRepairs
    @Top INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT TOP (@Top)
           r.RepairID, c.CustomerID, c.Name AS CustomerName,
           t.TechnicianID, ISNULL(t.Name, '') AS TechnicianName,
           r.ApplianceType, r.FaultDescription, r.ReceivedDate, r.CompletedDate,
           r.Status, r.RepairCharge
    FROM dbo.RepairOrder r
    JOIN dbo.Customer c        ON c.CustomerID   = r.CustomerID
    LEFT JOIN dbo.Technician t ON t.TechnicianID = r.TechnicianID
    ORDER BY r.ReceivedDate DESC, r.RepairID DESC;
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_AddRepair
    @CustomerID   INT,
    @TechnicianID INT = NULL,
    @Appliance    NVARCHAR(60),
    @Fault        NVARCHAR(200)
AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM dbo.Customer WHERE CustomerID = @CustomerID)
        THROW 50000, 'Choose a customer.', 1;
    INSERT INTO dbo.RepairOrder (CustomerID, TechnicianID, ApplianceType, FaultDescription, Status, RepairCharge)
    VALUES (@CustomerID, @TechnicianID, @Appliance, @Fault, 'Received', 0);
END
GO

-- business rule BR8: Completed or Delivered gets a CompletedDate (the CHECK constraint stops dates before ReceivedDate)
CREATE OR ALTER PROCEDURE dbo.usp_UpdateRepair
    @RepairID     INT,
    @Status       NVARCHAR(20),
    @Charge       DECIMAL(10,2) = NULL,
    @TechnicianID INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM dbo.RepairOrder WHERE RepairID = @RepairID)
        THROW 50000, 'Repair not found.', 1;

    UPDATE dbo.RepairOrder
    SET Status        = @Status,
        RepairCharge  = COALESCE(@Charge, RepairCharge),
        TechnicianID  = COALESCE(@TechnicianID, TechnicianID),
        CompletedDate = CASE WHEN @Status IN ('Completed', 'Delivered')
                             THEN COALESCE(CompletedDate, CAST(GETDATE() AS DATE))
                             ELSE CompletedDate END
    WHERE RepairID = @RepairID;
END
GO

-- =====================================================================
--  DASHBOARD AND REPORTS
-- =====================================================================
CREATE OR ALTER PROCEDURE dbo.usp_GetDashboardStats
AS
BEGIN
    SET NOCOUNT ON;
    SELECT
        (SELECT COALESCE(SUM(Quantity * SalePrice), 0) FROM dbo.SaleItem)                                   AS TotalSales,
        (SELECT COALESCE(SUM(StockQty), 0)            FROM dbo.Product)                                     AS StockItems,
        (SELECT COUNT(*) FROM dbo.RepairOrder WHERE Status IN ('Received', 'Diagnosing', 'In Repair'))      AS PendingRepairs,
        (SELECT COALESCE(SUM(Quantity * UnitCost), 0) FROM dbo.Purchase)                                    AS PurchasesTotal;
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_GetProductSalesReport
AS
BEGIN
    SET NOCOUNT ON;
    SELECT p.ProductName, SUM(si.Quantity) AS UnitsSold, SUM(si.Quantity * si.SalePrice) AS Revenue
    FROM dbo.SaleItem si
    JOIN dbo.Product p ON p.ProductID = si.ProductID
    GROUP BY p.ProductID, p.ProductName
    ORDER BY Revenue DESC;
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_GetTechnicianReport
AS
BEGIN
    SET NOCOUNT ON;
    SELECT t.Name,
           COUNT(r.RepairID) AS TotalJobs,
           SUM(CASE WHEN r.Status IN ('Received', 'Diagnosing', 'In Repair') THEN 1 ELSE 0 END) AS OpenJobs,
           COALESCE(SUM(r.RepairCharge), 0) AS Revenue
    FROM dbo.Technician t
    LEFT JOIN dbo.RepairOrder r ON r.TechnicianID = t.TechnicianID
    GROUP BY t.TechnicianID, t.Name
    ORDER BY TotalJobs DESC;
END
GO

-- =====================================================================
--  SEED DATA
-- =====================================================================
INSERT INTO dbo.Setting (SettingKey, SettingValue) VALUES ('StoreName', 'ElectroStore');

INSERT INTO dbo.Product (SKU, ProductName, Category, UnitPrice, StockQty, WarrantyMonths) VALUES
    ('FAN-56-AC',   'Ceiling Fan 56 inch', 'Fan',       14500, 12,  24),
    ('LED-12W-B22', 'LED Bulb 12W',        'Lighting',  350,   200, 12),
    ('IRN-1200',    'Electric Iron 1200W', 'Appliance', 3200,  25,  12),
    ('SW-2WAY',     'Two-way Switch',      'Switch',    120,   150, 0);

INSERT INTO dbo.Customer (Name, Phone, Email, Street, Area, City) VALUES
    ('Ahmed Raza', '03001234567', 'ahmed.raza@example.com', '12 Main Blvd', 'Gulberg',    'Lahore'),
    ('Sana Iqbal', '03219876543', NULL,                     '45 Block C',   'Model Town', 'Lahore'),
    ('Ali Ahmed',  '03451112233', NULL,                     '7 Canal Rd',   'Johar Town', 'Lahore'),
    ('Usman Khan', '03124445566', NULL,                     '88 Mall Rd',   'Cantt',      'Lahore');

INSERT INTO dbo.Supplier (Name, Phone, City) VALUES
    ('Lahore Electric Traders', '04235001122', 'Lahore'),
    ('Pak Fans Wholesale',      '04237003344', 'Gujranwala');

INSERT INTO dbo.Technician (Name, Phone) VALUES
    ('Imran Ali',  '03111234567'),
    ('Bilal Khan', '03331239876');

-- owner account (employees are created later by the owner in the Staff page)
EXEC dbo.usp_CreateUser
    @Username    = N'Moazzam Mujahid',
    @Password    = N'qwerty',
    @DisplayName = N'Moazzam Mujahid',
    @Role        = N'Owner';
GO

PRINT 'ElectroStore is ready. Owner login: Moazzam Mujahid / qwerty';
GO


