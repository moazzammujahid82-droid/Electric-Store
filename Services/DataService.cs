using System.Text.RegularExpressions;
using DatabaseApp.Models;

namespace DatabaseApp.Services;

/// <summary>
/// ALL database access lives in this one class.
///
/// The app currently runs on in-memory sample data so it works immediately.
/// Search for  ">>> SQL QUERY HERE"  (Ctrl+F) to find every place where you replace the
/// in-memory code with a real SQL query. The suggested SQL uses the table names from
/// Assignments 1-3 (Customer, Product, Sale, SaleItem, RepairOrder, Technician).
/// Methods return  string?  = an error message, or null when everything worked.
/// </summary>
public class DataService
{
    // >>> SQL QUERY HERE (0): CONNECTION
    // Create your connection string and open connections with "using var con = new XxxConnection(...)".
    // Example (SQL Server): "Server=localhost;Database=ElectroStore;Trusted_Connection=True;TrustServerCertificate=True;"
    // Example (MySQL)     : "Server=localhost;Database=electrostore;User=root;Password=...;"
    public const string ConnectionString = "";

    // ----- in-memory sample data (DELETE these lists once every method uses SQL) -----
    private readonly List<Product> _products = new()
    {
        new() { Id = 101, Sku = "FAN-56-AC",   Name = "Ceiling Fan 56 inch", Category = "Fan",       Price = 14500, Stock = 12,  WarrantyMonths = 24 },
        new() { Id = 102, Sku = "LED-12W-B22", Name = "LED Bulb 12W",        Category = "Lighting",  Price = 350,   Stock = 200, WarrantyMonths = 12 },
        new() { Id = 103, Sku = "IRN-1200",    Name = "Electric Iron 1200W", Category = "Appliance", Price = 3200,  Stock = 25,  WarrantyMonths = 12 },
        new() { Id = 104, Sku = "SW-2WAY",     Name = "Two-way Switch",      Category = "Switch",    Price = 120,   Stock = 150, WarrantyMonths = 0  },
    };
    private readonly List<Customer> _customers = new()
    {
        new() { Id = 1, Name = "Ahmed Raza", Phone = "03001234567", Email = "ahmed.raza@example.com", Street = "12 Main Blvd", Area = "Gulberg",    City = "Lahore" },
        new() { Id = 2, Name = "Sana Iqbal", Phone = "03219876543", Email = "",                       Street = "45 Block C",   Area = "Model Town", City = "Lahore" },
        new() { Id = 3, Name = "Ali Ahmed",  Phone = "03451112233", Email = "",                       Street = "7 Canal Rd",   Area = "Johar Town", City = "Lahore" },
        new() { Id = 4, Name = "Usman Khan", Phone = "03124445566", Email = "",                       Street = "88 Mall Rd",   Area = "Cantt",      City = "Lahore" },
    };
    private readonly List<Supplier> _suppliers = new()
    {
        new() { Id = 1, Name = "Lahore Electric Traders", Phone = "04235001122", City = "Lahore" },
        new() { Id = 2, Name = "Pak Fans Wholesale",      Phone = "04237003344", City = "Gujranwala" },
    };
    private readonly List<Technician> _technicians = new()
    {
        new() { Id = 1, Name = "Imran Ali",  Phone = "03111234567" },
        new() { Id = 2, Name = "Bilal Khan", Phone = "03331239876" },
    };
    private readonly List<Sale> _sales = new();
    private readonly List<Purchase> _purchases = new();
    private readonly List<RepairOrder> _repairs = new();
    private readonly Dictionary<string, string> _settings = new() { ["StoreName"] = "ElectroStore" };
    private int _nextProduct = 105, _nextCustomer = 5, _nextSupplier = 3, _nextSale = 5001, _nextPurchase = 1, _nextRepair = 9001;

    public DataService()
    {
        // sample history so the dashboard and reports are not empty
        CreateSale(1, "Cash", new() { Line(101, 1), Line(102, 4) });
        CreateSale(2, "Card", new() { Line(102, 10) });
        CreatePurchase(1, 102, 100, 280);
        AddRepair(3, 1, "Ceiling Fan", "Motor problem");
        AddRepair(4, 2, "Electric Iron", "Heating issue");
        UpdateRepair(_repairs[1].Id, "Completed", 1500, 2);
        AddRepair(1, null, "Water Pump", "Not starting");
        UpdateRepair(_repairs[2].Id, "In Repair", null, 1);
    }
    private CartLine Line(int productId, int qty)
    {
        var p = _products.First(x => x.Id == productId);
        return new CartLine { ProductId = p.Id, ProductName = p.Name, Quantity = qty, UnitPrice = p.Price };
    }

    // =====================================================================================
    //  PRODUCTS
    // =====================================================================================
    public List<Product> GetProducts(string? search)
    {
        // >>> SQL QUERY HERE (1): LOAD PRODUCTS (with optional search box text)
        // SELECT ProductID, SKU, ProductName, Category, UnitPrice, StockQty, WarrantyMonths
        // FROM Product
        // WHERE @search IS NULL OR ProductName LIKE '%' + @search + '%' OR SKU LIKE '%' + @search + '%'
        // ORDER BY ProductName;
        // -> read each row into a new Product { Id = ..., Sku = ..., ... } and return the list.
        var q = _products.AsEnumerable();
        if (!string.IsNullOrWhiteSpace(search))
            q = q.Where(p => p.Name.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                             p.Sku.Contains(search, StringComparison.OrdinalIgnoreCase));
        return q.OrderBy(p => p.Name).ToList();
    }

    public string? AddProduct(Product p)
    {
        var err = ValidateProduct(p);
        if (err != null) return err;
        // >>> SQL QUERY HERE (2): INSERT PRODUCT
        // INSERT INTO Product (SKU, ProductName, Category, UnitPrice, StockQty, WarrantyMonths)
        // VALUES (@sku, @name, @category, @price, @stock, @warranty);
        // SKU is UNIQUE: catch the duplicate-key exception and return "SKU already exists."
        if (_products.Any(x => x.Sku.Equals(p.Sku, StringComparison.OrdinalIgnoreCase))) return "SKU already exists.";
        p.Id = _nextProduct++;
        _products.Add(p);
        return null;
    }

    public string? UpdateProduct(Product p)
    {
        var err = ValidateProduct(p);
        if (err != null) return err;
        // >>> SQL QUERY HERE (3): UPDATE PRODUCT
        // UPDATE Product SET SKU=@sku, ProductName=@name, Category=@category, UnitPrice=@price,
        //                    StockQty=@stock, WarrantyMonths=@warranty
        // WHERE ProductID=@id;
        var old = _products.FirstOrDefault(x => x.Id == p.Id);
        if (old == null) return "Product not found.";
        if (_products.Any(x => x.Id != p.Id && x.Sku.Equals(p.Sku, StringComparison.OrdinalIgnoreCase))) return "SKU already exists.";
        old.Sku = p.Sku; old.Name = p.Name; old.Category = p.Category;
        old.Price = p.Price; old.Stock = p.Stock; old.WarrantyMonths = p.WarrantyMonths;
        return null;
    }

    public string? DeleteProduct(int id)
    {
        // >>> SQL QUERY HERE (4): DELETE PRODUCT (delete rule = RESTRICT)
        // DELETE FROM Product WHERE ProductID=@id;
        // If the product is on a SaleItem the DBMS raises a foreign-key error:
        // catch it and return "This product has sales and cannot be deleted."
        if (_sales.Any(s => s.Items.Any(i => i.ProductId == id)) || _purchases.Any(x => x.ProductId == id))
            return "This product has sales or purchases and cannot be deleted.";
        _products.RemoveAll(x => x.Id == id);
        return null;
    }

    private static string? ValidateProduct(Product p)
    {
        if (string.IsNullOrWhiteSpace(p.Sku)) return "SKU is required.";
        if (string.IsNullOrWhiteSpace(p.Name)) return "Product name is required.";
        if (!Lookups.Categories.Contains(p.Category)) return "Choose a category.";
        if (p.Price < 0) return "Price must be 0 or more.";
        if (p.Stock < 0) return "Stock must be 0 or more.";
        if (p.WarrantyMonths < 0 || p.WarrantyMonths > 36) return "Warranty must be 0 to 36 months.";
        return null;
    }

    // =====================================================================================
    //  CUSTOMERS
    // =====================================================================================
    public List<Customer> GetCustomers(string? search)
    {
        // >>> SQL QUERY HERE (5): LOAD CUSTOMERS
        // SELECT CustomerID, Name, Phone, Email, Street, Area, City
        // FROM Customer
        // WHERE @search IS NULL OR Name LIKE '%' + @search + '%' OR Phone LIKE '%' + @search + '%'
        //       OR Area LIKE '%' + @search + '%'
        // ORDER BY Name;
        var q = _customers.AsEnumerable();
        if (!string.IsNullOrWhiteSpace(search))
            q = q.Where(c => c.Name.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                             c.Phone.Contains(search) ||
                             c.Area.Contains(search, StringComparison.OrdinalIgnoreCase));
        return q.OrderBy(c => c.Name).ToList();
    }

    public string? AddCustomer(Customer c)
    {
        if (c.Name.Trim().Length < 2) return "Name must be at least 2 characters.";
        if (!Regex.IsMatch(c.Phone, @"^03\d{9}$")) return "Phone must be 11 digits starting with 03.";
        if (c.Email.Length > 0 && !Regex.IsMatch(c.Email, @"^[^@\s]+@[^@\s]+\.[^@\s]+$")) return "Email is not valid.";
        // >>> SQL QUERY HERE (6): INSERT CUSTOMER
        // INSERT INTO Customer (Name, Phone, Email, Street, Area, City)
        // VALUES (@name, @phone, NULLIF(@email,''), @street, @area, @city);
        // Phone is UNIQUE: catch the duplicate-key exception and return "Phone already registered."
        if (_customers.Any(x => x.Phone == c.Phone)) return "Phone already registered.";
        c.Id = _nextCustomer++;
        _customers.Add(c);
        return null;
    }

    public string? DeleteCustomer(int id)
    {
        // >>> SQL QUERY HERE (7): DELETE CUSTOMER (delete rule = RESTRICT)
        // DELETE FROM Customer WHERE CustomerID=@id;
        // Foreign keys from Sale and RepairOrder block the delete: catch the error and return
        // "Customer has sales or repairs and cannot be deleted."
        if (_sales.Any(s => s.CustomerId == id) || _repairs.Any(r => r.CustomerId == id))
            return "Customer has sales or repairs and cannot be deleted.";
        _customers.RemoveAll(x => x.Id == id);
        return null;
    }

    // =====================================================================================
    //  SUPPLIERS  (not in Assignment 1-3; create this table, see DDL below)
    // =====================================================================================
    public List<Supplier> GetSuppliers()
    {
        // >>> SQL QUERY HERE (8): LOAD SUPPLIERS
        // New table needed:
        //   CREATE TABLE Supplier (SupplierID INT PRIMARY KEY AUTO_INCREMENT, Name VARCHAR(80) NOT NULL,
        //                          Phone VARCHAR(15), City VARCHAR(40));
        // SELECT SupplierID, Name, Phone, City FROM Supplier ORDER BY Name;
        return _suppliers.OrderBy(s => s.Name).ToList();
    }

    public string? AddSupplier(Supplier s)
    {
        if (s.Name.Trim().Length < 2) return "Supplier name is required.";
        // >>> SQL QUERY HERE (9): INSERT SUPPLIER
        // INSERT INTO Supplier (Name, Phone, City) VALUES (@name, @phone, @city);
        s.Id = _nextSupplier++;
        _suppliers.Add(s);
        return null;
    }

    public string? DeleteSupplier(int id)
    {
        // >>> SQL QUERY HERE (10): DELETE SUPPLIER (RESTRICT if it has purchases)
        // DELETE FROM Supplier WHERE SupplierID=@id;
        if (_purchases.Any(p => p.SupplierId == id)) return "Supplier has purchases and cannot be deleted.";
        _suppliers.RemoveAll(x => x.Id == id);
        return null;
    }

    // =====================================================================================
    //  TECHNICIANS
    // =====================================================================================
    public List<Technician> GetTechnicians()
    {
        // >>> SQL QUERY HERE (11): LOAD TECHNICIANS (for the repair drop-down)
        // SELECT TechnicianID, Name, Phone FROM Technician ORDER BY Name;
        return _technicians.ToList();
    }

    // =====================================================================================
    //  SALES
    // =====================================================================================
    public List<Sale> GetSales()
    {
        // >>> SQL QUERY HERE (12): LOAD SALES WITH TOTALS
        // SELECT s.SaleID, s.SaleDate, s.PaymentMethod, c.CustomerID, c.Name AS CustomerName,
        //        SUM(si.Quantity) AS ItemCount, SUM(si.Quantity * si.SalePrice) AS Total
        // FROM Sale s
        // JOIN Customer c  ON c.CustomerID = s.CustomerID
        // JOIN SaleItem si ON si.SaleID    = s.SaleID
        // GROUP BY s.SaleID, s.SaleDate, s.PaymentMethod, c.CustomerID, c.Name
        // ORDER BY s.SaleDate DESC, s.SaleID DESC;
        // (Sale.Total / ItemCount are computed from Items here; for SQL, add settable properties or
        //  load the items with a second query: SELECT ... FROM SaleItem WHERE SaleID=@id)
        return _sales.OrderByDescending(s => s.SaleDate).ThenByDescending(s => s.Id).ToList();
    }

    public (int id, string? error) CreateSale(int customerId, string payment, List<CartLine> lines)
    {
        if (lines.Count == 0) return (0, "The cart is empty.");
        var customer = _customers.FirstOrDefault(c => c.Id == customerId);
        if (customer == null) return (0, "Choose a customer.");
        if (!Lookups.PaymentMethods.Contains(payment)) return (0, "Choose a payment method.");

        // >>> SQL QUERY HERE (13): SAVE A SALE  - run ALL statements inside ONE TRANSACTION
        //   BEGIN TRANSACTION;
        //   -- 1) header
        //   INSERT INTO Sale (CustomerID, SaleDate, PaymentMethod) VALUES (@customerId, CURRENT_DATE, @payment);
        //   -- get the new id: SELECT SCOPE_IDENTITY();  /  SELECT LAST_INSERT_ID();
        //   -- 2) for EACH cart line:
        //   UPDATE Product SET StockQty = StockQty - @qty
        //   WHERE ProductID=@productId AND StockQty >= @qty;      -- business rule BR7
        //   -- if 0 rows were affected -> ROLLBACK and return "Not enough stock for <product>."
        //   INSERT INTO SaleItem (SaleID, ProductID, Quantity, SalePrice) VALUES (@saleId, @productId, @qty, @price);
        //   COMMIT;
        foreach (var l in lines)
        {
            var p = _products.FirstOrDefault(x => x.Id == l.ProductId);
            if (p == null) return (0, $"Product {l.ProductName} no longer exists.");
            if (l.Quantity <= 0) return (0, "Quantity must be more than 0.");
            if (l.Quantity > p.Stock) return (0, $"Not enough stock for {p.Name} (only {p.Stock} left).");
        }
        foreach (var l in lines) _products.First(x => x.Id == l.ProductId).Stock -= l.Quantity;
        var sale = new Sale
        {
            Id = _nextSale++, CustomerId = customerId, CustomerName = customer.Name,
            SaleDate = DateTime.Today, PaymentMethod = payment,
            Items = lines.Select(l => new CartLine { ProductId = l.ProductId, ProductName = l.ProductName, Quantity = l.Quantity, UnitPrice = l.UnitPrice }).ToList()
        };
        _sales.Add(sale);
        return (sale.Id, null);
    }

    // =====================================================================================
    //  PURCHASES (stock coming IN from suppliers; new table needed)
    // =====================================================================================
    public List<Purchase> GetPurchases()
    {
        // >>> SQL QUERY HERE (14): LOAD PURCHASES
        // New table needed:
        //   CREATE TABLE Purchase (PurchaseID INT PRIMARY KEY AUTO_INCREMENT,
        //     SupplierID INT NOT NULL REFERENCES Supplier(SupplierID),
        //     ProductID  INT NOT NULL REFERENCES Product(ProductID),
        //     Quantity INT NOT NULL CHECK (Quantity > 0), UnitCost DECIMAL(10,2) NOT NULL CHECK (UnitCost >= 0),
        //     PurchaseDate DATE NOT NULL);
        // SELECT pu.PurchaseID, pu.PurchaseDate, s.Name AS SupplierName, p.ProductName, pu.Quantity, pu.UnitCost
        // FROM Purchase pu JOIN Supplier s ON s.SupplierID=pu.SupplierID JOIN Product p ON p.ProductID=pu.ProductID
        // ORDER BY pu.PurchaseDate DESC, pu.PurchaseID DESC;
        return _purchases.OrderByDescending(p => p.PurchaseDate).ThenByDescending(p => p.Id).ToList();
    }

    public string? CreatePurchase(int supplierId, int productId, int qty, decimal unitCost)
    {
        var s = _suppliers.FirstOrDefault(x => x.Id == supplierId);
        var p = _products.FirstOrDefault(x => x.Id == productId);
        if (s == null) return "Choose a supplier.";
        if (p == null) return "Choose a product.";
        if (qty <= 0) return "Quantity must be more than 0.";
        if (unitCost < 0) return "Unit cost must be 0 or more.";
        // >>> SQL QUERY HERE (15): SAVE A PURCHASE AND ADD STOCK (one transaction)
        //   BEGIN TRANSACTION;
        //   INSERT INTO Purchase (SupplierID, ProductID, Quantity, UnitCost, PurchaseDate)
        //   VALUES (@supplierId, @productId, @qty, @unitCost, CURRENT_DATE);
        //   UPDATE Product SET StockQty = StockQty + @qty WHERE ProductID=@productId;
        //   COMMIT;
        p.Stock += qty;
        _purchases.Add(new Purchase
        {
            Id = _nextPurchase++, SupplierId = s.Id, SupplierName = s.Name, ProductId = p.Id, ProductName = p.Name,
            Quantity = qty, UnitCost = unitCost, PurchaseDate = DateTime.Today
        });
        return null;
    }

    // =====================================================================================
    //  REPAIRS
    // =====================================================================================
    public List<RepairOrder> GetRepairs()
    {
        // >>> SQL QUERY HERE (16): LOAD REPAIR ORDERS
        // SELECT r.RepairID, r.ApplianceType, r.FaultDescription, r.ReceivedDate, r.CompletedDate,
        //        r.Status, r.RepairCharge, c.CustomerID, c.Name AS CustomerName,
        //        t.TechnicianID, t.Name AS TechnicianName
        // FROM RepairOrder r
        // JOIN Customer c         ON c.CustomerID   = r.CustomerID
        // LEFT JOIN Technician t  ON t.TechnicianID = r.TechnicianID      -- technician may be NULL
        // ORDER BY r.ReceivedDate DESC, r.RepairID DESC;
        return _repairs.OrderByDescending(r => r.ReceivedDate).ThenByDescending(r => r.Id).ToList();
    }

    public List<RepairOrder> GetRecentRepairs(int count)
    {
        // >>> SQL QUERY HERE (17): DASHBOARD - LATEST REPAIRS
        // Same SELECT as (16) with:  ORDER BY r.ReceivedDate DESC, r.RepairID DESC  LIMIT @count;
        // (SQL Server: SELECT TOP (@count) ... )
        return GetRepairs().Take(count).ToList();
    }

    public string? AddRepair(int customerId, int? technicianId, string appliance, string fault)
    {
        var c = _customers.FirstOrDefault(x => x.Id == customerId);
        if (c == null) return "Choose a customer.";
        if (string.IsNullOrWhiteSpace(appliance)) return "Appliance type is required.";
        if (string.IsNullOrWhiteSpace(fault)) return "Describe the fault.";
        var t = technicianId == null ? null : _technicians.FirstOrDefault(x => x.Id == technicianId);
        // >>> SQL QUERY HERE (18): INSERT REPAIR ORDER
        // INSERT INTO RepairOrder (CustomerID, TechnicianID, ApplianceType, FaultDescription,
        //                          ReceivedDate, CompletedDate, Status, RepairCharge)
        // VALUES (@customerId, @technicianId /* NULL if unassigned */, @appliance, @fault,
        //         CURRENT_DATE, NULL, 'Received', 0);
        _repairs.Add(new RepairOrder
        {
            Id = _nextRepair++, CustomerId = c.Id, CustomerName = c.Name,
            TechnicianId = t?.Id, TechnicianName = t?.Name ?? "",
            Appliance = appliance.Trim(), Fault = fault.Trim(), ReceivedDate = DateTime.Today, Status = "Received"
        });
        return null;
    }

    public string? UpdateRepair(int repairId, string status, decimal? charge, int? technicianId)
    {
        var r = _repairs.FirstOrDefault(x => x.Id == repairId);
        if (r == null) return "Repair not found.";
        if (!Lookups.RepairStatuses.Contains(status)) return "Choose a status.";
        if (charge is < 0) return "Charge must be 0 or more.";
        // >>> SQL QUERY HERE (19): UPDATE REPAIR STATUS / CHARGE / TECHNICIAN
        // UPDATE RepairOrder
        // SET Status=@status,
        //     RepairCharge = COALESCE(@charge, RepairCharge),
        //     TechnicianID = COALESCE(@technicianId, TechnicianID),
        //     CompletedDate = CASE WHEN @status IN ('Completed','Delivered')
        //                          THEN COALESCE(CompletedDate, CURRENT_DATE) ELSE CompletedDate END
        // WHERE RepairID=@repairId;
        // (rule BR8: Completed/Delivered must have a CompletedDate and it may not be before ReceivedDate)
        r.Status = status;
        if (charge != null) r.Charge = charge.Value;
        if (technicianId != null)
        {
            var t = _technicians.FirstOrDefault(x => x.Id == technicianId);
            r.TechnicianId = t?.Id; r.TechnicianName = t?.Name ?? "";
        }
        if (status is "Completed" or "Delivered") r.CompletedDate ??= DateTime.Today;
        return null;
    }

    // =====================================================================================
    //  DASHBOARD + REPORTS
    // =====================================================================================
    public DashboardStats GetDashboardStats()
    {
        // >>> SQL QUERY HERE (20): DASHBOARD NUMBERS (run four scalar queries)
        // SELECT COALESCE(SUM(Quantity * SalePrice),0)  FROM SaleItem;                      -- TOTAL SALES
        // SELECT COALESCE(SUM(StockQty),0)              FROM Product;                       -- items in stock
        // SELECT COUNT(*) FROM RepairOrder WHERE Status IN ('Received','Diagnosing','In Repair');   -- pending repairs
        // SELECT COALESCE(SUM(Quantity * UnitCost),0)   FROM Purchase;                      -- PURCHASES
        return new DashboardStats(
            _sales.Sum(s => s.Total),
            _products.Sum(p => p.Stock),
            _repairs.Count(r => r.IsPending),
            _purchases.Sum(p => p.Total));
    }

    public List<ProductSalesRow> GetProductSalesReport()
    {
        // >>> SQL QUERY HERE (21): REPORT - SALES PER PRODUCT
        // SELECT p.ProductName, SUM(si.Quantity) AS UnitsSold, SUM(si.Quantity * si.SalePrice) AS Revenue
        // FROM SaleItem si JOIN Product p ON p.ProductID = si.ProductID
        // GROUP BY p.ProductID, p.ProductName
        // ORDER BY Revenue DESC;
        return _sales.SelectMany(s => s.Items)
            .GroupBy(i => i.ProductName)
            .Select(g => new ProductSalesRow(g.Key, g.Sum(i => i.Quantity), g.Sum(i => i.LineTotal)))
            .OrderByDescending(r => r.Revenue).ToList();
    }

    public List<TechnicianRow> GetTechnicianReport()
    {
        // >>> SQL QUERY HERE (22): REPORT - WORKLOAD PER TECHNICIAN
        // SELECT t.Name, COUNT(r.RepairID) AS TotalJobs,
        //        SUM(CASE WHEN r.Status IN ('Received','Diagnosing','In Repair') THEN 1 ELSE 0 END) AS OpenJobs,
        //        COALESCE(SUM(r.RepairCharge),0) AS Revenue
        // FROM Technician t LEFT JOIN RepairOrder r ON r.TechnicianID = t.TechnicianID
        // GROUP BY t.TechnicianID, t.Name ORDER BY TotalJobs DESC;
        return _technicians.Select(t =>
        {
            var jobs = _repairs.Where(r => r.TechnicianId == t.Id).ToList();
            return new TechnicianRow(t.Name, jobs.Count, jobs.Count(j => j.IsPending), jobs.Sum(j => j.Charge));
        }).OrderByDescending(r => r.TotalJobs).ToList();
    }

    // =====================================================================================
    //  SETTINGS
    // =====================================================================================
    public string GetSetting(string key, string fallback = "")
    {
        // >>> SQL QUERY HERE (23): READ A SETTING
        // New table: CREATE TABLE Setting (SettingKey VARCHAR(40) PRIMARY KEY, SettingValue VARCHAR(200));
        // SELECT SettingValue FROM Setting WHERE SettingKey=@key;
        return _settings.TryGetValue(key, out var v) ? v : fallback;
    }

    public void SetSetting(string key, string value)
    {
        // >>> SQL QUERY HERE (24): SAVE A SETTING (insert or update)
        // MySQL     : INSERT INTO Setting (SettingKey, SettingValue) VALUES (@key,@value)
        //             ON DUPLICATE KEY UPDATE SettingValue=@value;
        // SQL Server: MERGE Setting ... or UPDATE first, INSERT if @@ROWCOUNT = 0.
        _settings[key] = value;
    }
}
