using System.Data;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using DatabaseApp.Models;

namespace DatabaseApp.Services;

public class DataService
{
    // ---------------- helpers ----------------
    private static object Val(object? v) => v ?? DBNull.Value;
    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    // The readable message from the THROW inside the procedure
    private static string? ErrorText(SqlException ex) =>
        ex.Errors.Count > 0 ? ex.Errors[0].Message : ex.Message;

    // Runs a procedure that changes data. Returns an error message, or null on success.
    private static string? Exec(string proc, params (string Name, object? Value)[] args)
    {
        try
        {
            using var con = Db.Open();
            using var cmd = new SqlCommand(proc, con) { CommandType = CommandType.StoredProcedure };
            foreach (var (name, value) in args) cmd.Parameters.AddWithValue(name, Val(value));
            cmd.ExecuteNonQuery();
            return null;
        }
        catch (SqlException ex) { return ErrorText(ex); }
    }

    // Runs a procedure that returns rows and maps each row to an object
    private static List<T> Query<T>(string proc, Func<SqlDataReader, T> map,
                                    params (string Name, object? Value)[] args)
    {
        using var con = Db.Open();
        using var cmd = new SqlCommand(proc, con) { CommandType = CommandType.StoredProcedure };
        foreach (var (name, value) in args) cmd.Parameters.AddWithValue(name, Val(value));
        using var reader = cmd.ExecuteReader();
        var list = new List<T>();
        while (reader.Read()) list.Add(map(reader));
        return list;
    }

    // =====================================================================================
    //  LOGIN AND STAFF
    // =====================================================================================
    public AppUser? Login(string username, string password) =>
        Query("dbo.usp_Login",
              r => new AppUser
              {
                  Id = r.GetInt32(0),
                  Username = r.GetString(1),
                  DisplayName = r.GetString(2),
                  Role = r.GetString(3)
              },
              ("@Username", username.Trim()), ("@Password", password))
        .FirstOrDefault();

    // usp_GetUsers returns: UserID, Username, DisplayName, Role, Position, IsActive
    public List<AppUser> GetUsers() =>
        Query("dbo.usp_GetUsers",
              r => new AppUser
              {
                  Id = r.GetInt32(0),
                  Username = r.GetString(1),
                  DisplayName = r.GetString(2),
                  Role = r.GetString(3),
                  Position = r.GetString(4),
                  IsActive = r.GetBoolean(5)
              });

    // Employees are always created with Role = 'Employee'
    public string? CreateUser(string username, string password, string displayName, string position)
    {
        if (username.Trim().Length < 3) return "Username must be at least 3 characters.";
        if (password.Length < 6) return "Password must be at least 6 characters.";
        if (displayName.Trim().Length < 2) return "Display name is required.";
        if (!Lookups.Positions.Contains(position)) return "Choose a position: Technician, Salesman or Helper.";

        return Exec("dbo.usp_CreateUser",
                    ("@Username", username.Trim()),
                    ("@Password", password),
                    ("@DisplayName", displayName.Trim()),
                    ("@Role", "Employee"),
                    ("@Position", position));
    }

    public string? SetUserActive(int userId, bool active) =>
        Exec("dbo.usp_SetUserActive", ("@UserID", userId), ("@IsActive", active));

    // =====================================================================================
    //  SETTINGS
    // =====================================================================================
    public string GetSetting(string key, string fallback = "")
    {
        var value = Query("dbo.usp_GetSetting", r => r.GetString(0), ("@SettingKey", key)).FirstOrDefault();
        return value ?? fallback;
    }

    public void SetSetting(string key, string value) =>
        Exec("dbo.usp_SetSetting", ("@SettingKey", key), ("@SettingValue", value));

    // =====================================================================================
    //  PRODUCTS
    // =====================================================================================
    public List<Product> GetProducts(string? search) =>
        Query("dbo.usp_GetProducts",
              r => new Product
              {
                  Id = r.GetInt32(0), Sku = r.GetString(1), Name = r.GetString(2), Category = r.GetString(3),
                  Price = r.GetDecimal(4), Stock = r.GetInt32(5), WarrantyMonths = r.GetInt32(6)
              },
              ("@Search", Clean(search)));

    public string? AddProduct(Product p)
    {
        var err = ValidateProduct(p);
        if (err != null) return err;
        return Exec("dbo.usp_AddProduct",
                    ("@SKU", p.Sku), ("@Name", p.Name), ("@Category", p.Category),
                    ("@Price", p.Price), ("@Stock", p.Stock), ("@Warranty", p.WarrantyMonths));
    }

    public string? UpdateProduct(Product p)
    {
        var err = ValidateProduct(p);
        if (err != null) return err;
        return Exec("dbo.usp_UpdateProduct",
                    ("@ProductID", p.Id), ("@SKU", p.Sku), ("@Name", p.Name), ("@Category", p.Category),
                    ("@Price", p.Price), ("@Stock", p.Stock), ("@Warranty", p.WarrantyMonths));
    }

    public string? DeleteProduct(int id) => Exec("dbo.usp_DeleteProduct", ("@ProductID", id));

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
    public List<Customer> GetCustomers(string? search) =>
        Query("dbo.usp_GetCustomers",
              r => new Customer
              {
                  Id = r.GetInt32(0), Name = r.GetString(1), Phone = r.GetString(2), Email = r.GetString(3),
                  Street = r.GetString(4), Area = r.GetString(5), City = r.GetString(6)
              },
              ("@Search", Clean(search)));

    public string? AddCustomer(Customer c)
    {
        if (c.Name.Trim().Length < 2) return "Name must be at least 2 characters.";
        if (!Regex.IsMatch(c.Phone, @"^03\d{9}$")) return "Phone must be 11 digits starting with 03.";
        if (c.Email.Length > 0 && !Regex.IsMatch(c.Email, @"^[^@\s]+@[^@\s]+\.[^@\s]+$")) return "Email is not valid.";
        return Exec("dbo.usp_AddCustomer",
                    ("@Name", c.Name.Trim()), ("@Phone", c.Phone), ("@Email", Clean(c.Email)),
                    ("@Street", c.Street.Trim()), ("@Area", c.Area.Trim()), ("@City", c.City.Trim()));
    }

    public string? DeleteCustomer(int id) => Exec("dbo.usp_DeleteCustomer", ("@CustomerID", id));

    // One shared customer row stands in for every walk-in buyer, so single-visit customers
    // never need their own record. The row is created automatically the first time it is needed.
    public const string WalkInName = "Walk-in customer";

    public (int id, string? error) GetWalkInCustomerId()
    {
        try
        {
            int? Find() => GetCustomers(null).FirstOrDefault(c => c.Name == WalkInName)?.Id;
            if (Find() is int existing) return (existing, null);

            var err = Exec("dbo.usp_AddCustomer",
                           ("@Name", WalkInName), ("@Phone", "03000000000"), ("@Email", null),
                           ("@Street", "Walk-in"), ("@Area", "Walk-in"), ("@City", "Lahore"));
            if (err != null) return (0, err);
            return Find() is int created ? (created, null) : (0, "Could not create the walk-in customer.");
        }
        catch (SqlException ex) { return (0, ErrorText(ex)); }
    }

    // =====================================================================================
    //  SUPPLIERS AND TECHNICIANS
    // =====================================================================================
    public List<Supplier> GetSuppliers() =>
        Query("dbo.usp_GetSuppliers",
              r => new Supplier { Id = r.GetInt32(0), Name = r.GetString(1), Phone = r.GetString(2), City = r.GetString(3) });

    public string? AddSupplier(Supplier s)
    {
        if (s.Name.Trim().Length < 2) return "Supplier name is required.";
        return Exec("dbo.usp_AddSupplier", ("@Name", s.Name.Trim()), ("@Phone", s.Phone.Trim()), ("@City", s.City.Trim()));
    }

    public string? DeleteSupplier(int id) => Exec("dbo.usp_DeleteSupplier", ("@SupplierID", id));

    // Active employees whose Position is Technician
    public List<Technician> GetTechnicians() =>
        Query("dbo.usp_GetTechnicians",
              r => new Technician { Id = r.GetInt32(0), Name = r.GetString(1), Phone = "" });

    // =====================================================================================
    //  SALES
    // =====================================================================================
    public List<Sale> GetSales()
    {
        var sales = Query("dbo.usp_GetSales",
            r => new Sale
            {
                Id = r.GetInt32(0), SaleDate = r.GetDateTime(1), PaymentMethod = r.GetString(2),
                CustomerId = r.GetInt32(3), CustomerName = r.GetString(4)
            });

        var items = Query("dbo.usp_GetSaleItems",
            r => (SaleId: r.GetInt32(0),
                  Line: new CartLine
                  {
                      ProductId = r.GetInt32(1), ProductName = r.GetString(2),
                      Quantity = r.GetInt32(3), UnitPrice = r.GetDecimal(4)
                  }));

        foreach (var s in sales)
            s.Items = items.Where(i => i.SaleId == s.Id).Select(i => i.Line).ToList();
        return sales;
    }

    public (int id, string? error) CreateSale(int customerId, string payment, List<CartLine> lines)
    {
        if (!Lookups.PaymentMethods.Contains(payment)) return (0, "Choose a payment method.");

        // send the cart as a table-valued parameter
        var table = new DataTable();
        table.Columns.Add("ProductID", typeof(int));
        table.Columns.Add("Quantity", typeof(int));
        foreach (var l in lines) table.Rows.Add(l.ProductId, l.Quantity);

        try
        {
            using var con = Db.Open();
            using var cmd = new SqlCommand("dbo.usp_CreateSale", con) { CommandType = CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@CustomerID", customerId);
            cmd.Parameters.AddWithValue("@PaymentMethod", payment);
            cmd.Parameters.Add(new SqlParameter("@Lines", SqlDbType.Structured) { TypeName = "dbo.SaleLineType", Value = table });
            var newId = new SqlParameter("@NewSaleID", SqlDbType.Int) { Direction = ParameterDirection.Output };
            cmd.Parameters.Add(newId);

            cmd.ExecuteNonQuery();
            return ((int)newId.Value, null);
        }
        catch (SqlException ex) { return (0, ErrorText(ex)); }
    }

    // =====================================================================================
    //  PURCHASES
    // =====================================================================================
    public List<Purchase> GetPurchases() =>
        Query("dbo.usp_GetPurchases",
              r => new Purchase
              {
                  Id = r.GetInt32(0), PurchaseDate = r.GetDateTime(1), SupplierId = r.GetInt32(2),
                  SupplierName = r.GetString(3), ProductId = r.GetInt32(4), ProductName = r.GetString(5),
                  Quantity = r.GetInt32(6), UnitCost = r.GetDecimal(7)
              });

    public string? CreatePurchase(int supplierId, int productId, int qty, decimal unitCost)
    {
        if (qty <= 0) return "Quantity must be more than 0.";
        if (unitCost < 0) return "Unit cost must be 0 or more.";
        return Exec("dbo.usp_CreatePurchase",
                    ("@SupplierID", supplierId), ("@ProductID", productId),
                    ("@Quantity", qty), ("@UnitCost", unitCost));
    }

    // =====================================================================================
    //  REPAIRS
    // =====================================================================================
    public List<RepairOrder> GetRepairs() => LoadRepairs(int.MaxValue);
    public List<RepairOrder> GetRecentRepairs(int count) => LoadRepairs(count);

    private static List<RepairOrder> LoadRepairs(int top) =>
        Query("dbo.usp_GetRepairs",
              r => new RepairOrder
              {
                  Id = r.GetInt32(0),
                  CustomerId = r.GetInt32(1),
                  CustomerName = r.GetString(2),
                  TechnicianId = r.IsDBNull(3) ? (int?)null : r.GetInt32(3),
                  TechnicianName = r.GetString(4),
                  Appliance = r.GetString(5),
                  Fault = r.GetString(6),
                  ReceivedDate = r.GetDateTime(7),
                  CompletedDate = r.IsDBNull(8) ? (DateTime?)null : r.GetDateTime(8),
                  Status = r.GetString(9),
                  Charge = r.GetDecimal(10)
              },
              ("@Top", top));

    public string? AddRepair(int customerId, int? technicianId, string appliance, string fault)
    {
        if (string.IsNullOrWhiteSpace(appliance)) return "Appliance type is required.";
        if (string.IsNullOrWhiteSpace(fault)) return "Describe the fault.";
        return Exec("dbo.usp_AddRepair",
                    ("@CustomerID", customerId), ("@TechnicianID", technicianId),
                    ("@Appliance", appliance.Trim()), ("@Fault", fault.Trim()));
    }

    public string? UpdateRepair(int repairId, string status, decimal? charge, int? technicianId)
    {
        if (!Lookups.RepairStatuses.Contains(status)) return "Choose a status.";
        if (charge is < 0) return "Charge must be 0 or more.";
        return Exec("dbo.usp_UpdateRepair",
                    ("@RepairID", repairId), ("@Status", status),
                    ("@Charge", charge), ("@TechnicianID", technicianId));
    }

    // =====================================================================================
    //  DASHBOARD AND REPORTS
    // =====================================================================================
    public DashboardStats GetDashboardStats() =>
        Query("dbo.usp_GetDashboardStats",
              r => new DashboardStats(r.GetDecimal(0), r.GetInt32(1), r.GetInt32(2), r.GetDecimal(3)))
        .First();

    public List<ProductSalesRow> GetProductSalesReport() =>
        Query("dbo.usp_GetProductSalesReport",
              r => new ProductSalesRow(r.GetString(0), r.GetInt32(1), r.GetDecimal(2)));

    public List<TechnicianRow> GetTechnicianReport() =>
        Query("dbo.usp_GetTechnicianReport",
              r => new TechnicianRow(r.GetString(0), r.GetInt32(1), r.GetInt32(2), r.GetDecimal(3)));
}