using Avalonia.Media;
using System.Collections.ObjectModel;
using System.Globalization;
using Avalonia.Controls;
using Avalonia.Interactivity;
using DatabaseApp.Models;
using DatabaseApp.Services;

namespace DatabaseApp.Views;

public partial class MainWindow : Window
{

    private readonly DataService _db = new();
    private readonly ObservableCollection<CartLine> _cart = new();
    private readonly Dictionary<string, (Control page, string title, string subtitle)> _pages;
    private bool _ready;

    public MainWindow()
    {
        InitializeComponent();

        _pages = new()
        {
            ["Dashboard"] = (PageDashboard, "Dashboard", "Welcome to ElectroStore Management System"),
            ["Products"]  = (PageProducts,  "Products",  "Manage the product catalogue and stock"),
            ["Sales"]     = (PageSales,     "Sales",     "Create invoices and view sales history"),
            ["Purchases"] = (PagePurchases, "Purchases", "Record stock bought from suppliers"),
            ["Repairs"]   = (PageRepairs,   "Repairs",   "Register repairs and track their status"),
            ["Customers"] = (PageCustomers, "Customers", "Customer contact details"),
            ["Suppliers"] = (PageSuppliers, "Suppliers", "People you buy stock from"),
            ["Reports"]   = (PageReports,   "Reports",   "Sales and technician summaries"),
            ["Settings"]  = (PageSettings,  "Settings",  "Store and application settings"),
        };

        ProdCategory.ItemsSource = Lookups.Categories;
        SalePayment.ItemsSource = Lookups.PaymentMethods;
        SalePayment.SelectedIndex = 0;
        RepStatus.ItemsSource = Lookups.RepairStatuses;
        CartGrid.ItemsSource = _cart;

        ApplyStoreName();
        _ready = true;
        ShowPage("Dashboard");
    }

    // ============================== NAVIGATION ==============================
    private void Nav_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is Button b && b.Tag is string name) ShowPage(name);
    }

    private void ShowPage(string name)
    {
        foreach (var kv in _pages) kv.Value.page.IsVisible = kv.Key == name;
        PageTitle.Text = _pages[name].title;
        PageSubtitle.Text = _pages[name].subtitle;
        StatusBar.IsVisible = false;

        // highlight the active nav button via the "active" class (styled in XAML)
        foreach (var b in NavPanel.Children.OfType<Button>())
            b.Classes.Set("active", (b.Tag as string) == name);

        switch (name)
        {
            case "Dashboard": RefreshDashboard(); break;
            case "Products":  RefreshProducts(); break;
            case "Sales":     LoadLookups(); RefreshSales(); break;
            case "Purchases": LoadLookups(); RefreshPurchases(); break;
            case "Repairs":   LoadLookups(); RefreshRepairs(); break;
            case "Customers": RefreshCustomers(); break;
            case "Suppliers": RefreshSuppliers(); break;
            case "Reports":   RefreshReports(); break;
            case "Settings":  SetStoreName.Text = _db.GetSetting("StoreName", "ElectroStore"); break;
        }
    }

    // ============================== REFRESH ==============================
    private void RefreshDashboard()
    {
        var s = _db.GetDashboardStats();                                      // ✏️ SQL: DataService.GetDashboardStats
        StatSales.Text     = $"Rs. {s.TotalSales:N0}";
        StatProducts.Text  = s.StockItems.ToString("N0");
        StatRepairs.Text   = s.PendingRepairs.ToString("00");
        StatPurchases.Text = $"Rs. {s.PurchasesTotal:N0}";
        RecentList.ItemsSource = _db.GetRecentRepairs(5);                     // ✏️ SQL: DataService.GetRecentRepairs
    }

    private void RefreshProducts()  => ProductsGrid.ItemsSource  = _db.GetProducts(ProdSearch.Text);   // ✏️ SQL
    private void RefreshSales()     => SalesGrid.ItemsSource     = _db.GetSales();                      // ✏️ SQL
    private void RefreshPurchases() => PurchasesGrid.ItemsSource = _db.GetPurchases();                  // ✏️ SQL
    private void RefreshRepairs()   => RepairsGrid.ItemsSource   = _db.GetRepairs();                    // ✏️ SQL
    private void RefreshCustomers() => CustomersGrid.ItemsSource = _db.GetCustomers(CusSearch.Text);    // ✏️ SQL
    private void RefreshSuppliers() => SuppliersGrid.ItemsSource = _db.GetSuppliers();                  // ✏️ SQL

    private void RefreshReports()
    {
        ProductReportGrid.ItemsSource = _db.GetProductSalesReport();                                     // ✏️ SQL
        TechReportGrid.ItemsSource    = _db.GetTechnicianReport();                                       // ✏️ SQL
    }

    // fills every drop-down from the database
    private void LoadLookups()
    {
        SaleCustomer.ItemsSource = _db.GetCustomers(null);                                               // ✏️ SQL
        SaleProduct.ItemsSource  = _db.GetProducts(null);                                                // ✏️ SQL
        PurSupplier.ItemsSource  = _db.GetSuppliers();                                                   // ✏️ SQL
        PurProduct.ItemsSource   = _db.GetProducts(null);                                                // ✏️ SQL
        RepCustomer.ItemsSource  = _db.GetCustomers(null);                                               // ✏️ SQL

        var techs = _db.GetTechnicians();                                                                // ✏️ SQL
        var withNone = new List<Technician> { new() { Id = 0, Name = "(Unassigned)" } };
        withNone.AddRange(techs);
        RepTechnician.ItemsSource = withNone;
        RepTechnician.SelectedIndex = 0;
        RepAssign.ItemsSource = techs;
    }

    private void ApplyStoreName()
    {
        var name = _db.GetSetting("StoreName", "ElectroStore");                                          // ✏️ SQL
        StoreTitle.Text = name;
        Title = name + " Management System";
    }

    // ============================== MESSAGES & PARSING ==============================
    private void Notify(string? error, string success)
    {
        var ok = error == null;
        StatusBar.Background = Brush.Parse(ok ? "#DCFCE7" : "#FEE2E2");
        StatusText.Foreground = Brush.Parse(ok ? "#166534" : "#991B1B");
        StatusText.Text = ok ? success : error;
        StatusBar.IsVisible = true;
    }

    private void Fail(string message) => Notify(message, "");

    private static bool TryMoney(string? s, out decimal v) =>
        decimal.TryParse(s?.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out v);

    private static bool TryInt(string? s, out int v) =>
        int.TryParse(s?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out v);

    // ============================== PRODUCTS ==============================
    private bool ReadProductForm(out Product p)
    {
        p = new Product();
        if (!TryMoney(ProdPrice.Text, out var price)) { Fail("Price must be a number."); return false; }
        if (!TryInt(ProdStock.Text, out var stock))   { Fail("Stock must be a whole number."); return false; }
        if (!TryInt(string.IsNullOrWhiteSpace(ProdWarranty.Text) ? "0" : ProdWarranty.Text, out var war))
        { Fail("Warranty must be a whole number."); return false; }

        p = new Product
        {
            Sku = ProdSku.Text?.Trim() ?? "",
            Name = ProdName.Text?.Trim() ?? "",
            Category = ProdCategory.SelectedItem as string ?? "",
            Price = price, Stock = stock, WarrantyMonths = war
        };
        return true;
    }

    private void AddProduct_Click(object? s, RoutedEventArgs e)
    {
        if (!ReadProductForm(out var p)) return;
        var err = _db.AddProduct(p);                                                                     // ✏️ SQL
        Notify(err, "Product added.");
        if (err == null) { ClearProduct_Click(null, e); RefreshProducts(); }
    }

    private void UpdateProduct_Click(object? s, RoutedEventArgs e)
    {
        if (ProductsGrid.SelectedItem is not Product sel) { Fail("Select a product in the table first."); return; }
        if (!ReadProductForm(out var p)) return;
        p.Id = sel.Id;
        var err = _db.UpdateProduct(p);                                                                  // ✏️ SQL
        Notify(err, "Product updated.");
        if (err == null) RefreshProducts();
    }

    private void DeleteProduct_Click(object? s, RoutedEventArgs e)
    {
        if (ProductsGrid.SelectedItem is not Product sel) { Fail("Select a product in the table first."); return; }
        var err = _db.DeleteProduct(sel.Id);                                                             // ✏️ SQL
        Notify(err, "Product deleted.");
        if (err == null) { ClearProduct_Click(null, e); RefreshProducts(); }
    }

    private void ClearProduct_Click(object? s, RoutedEventArgs e)
    {
        ProdSku.Text = ProdName.Text = ProdPrice.Text = ProdStock.Text = ProdWarranty.Text = "";
        ProdCategory.SelectedItem = null;
    }

    private void ProdSearch_TextChanged(object? s, TextChangedEventArgs e) { if (_ready) RefreshProducts(); }

    private void ProductsGrid_SelectionChanged(object? s, SelectionChangedEventArgs e)
    {
        if (ProductsGrid.SelectedItem is not Product p) return;
        ProdSku.Text = p.Sku;
        ProdName.Text = p.Name;
        ProdCategory.SelectedItem = p.Category;
        ProdPrice.Text = p.Price.ToString("0.##", CultureInfo.InvariantCulture);
        ProdStock.Text = p.Stock.ToString();
        ProdWarranty.Text = p.WarrantyMonths.ToString();
    }

    // ============================== SALES ==============================
    private void AddToCart_Click(object? s, RoutedEventArgs e)
    {
        if (SaleProduct.SelectedItem is not Product p) { Fail("Choose a product."); return; }
        if (!TryInt(SaleQty.Text, out var qty) || qty <= 0) { Fail("Quantity must be a whole number above 0."); return; }

        // a product appears at most once per sale: a bigger amount raises Quantity
        var line = _cart.FirstOrDefault(l => l.ProductId == p.Id);
        var already = line?.Quantity ?? 0;
        if (already + qty > p.Stock) { Fail($"Only {p.Stock} of {p.Name} in stock."); return; }

        if (line == null)
            _cart.Add(new CartLine { ProductId = p.Id, ProductName = p.Name, Quantity = qty, UnitPrice = p.Price });
        else
        {
            var i = _cart.IndexOf(line);
            _cart[i] = new CartLine { ProductId = p.Id, ProductName = p.Name, Quantity = already + qty, UnitPrice = line.UnitPrice };
        }
        UpdateCartTotal();
        StatusBar.IsVisible = false;
    }

    private void RemoveCartLine_Click(object? s, RoutedEventArgs e)
    {
        if (CartGrid.SelectedItem is CartLine l) { _cart.Remove(l); UpdateCartTotal(); }
        else Fail("Select a cart line first.");
    }

    private void UpdateCartTotal() => CartTotal.Text = $"Total: Rs. {_cart.Sum(l => l.LineTotal):N2}";

    private void SaveSale_Click(object? s, RoutedEventArgs e)
    {
        if (SaleCustomer.SelectedItem is not Customer c) { Fail("Choose a customer."); return; }
        var pay = SalePayment.SelectedItem as string ?? "";
        var (id, err) = _db.CreateSale(c.Id, pay, _cart.ToList());                                       // ✏️ SQL (transaction)
        Notify(err, $"Sale #{id} saved.");
        if (err != null) return;
        _cart.Clear();
        UpdateCartTotal();
        LoadLookups();
        RefreshSales();
    }

    // ============================== PURCHASES ==============================
    private void AddPurchase_Click(object? s, RoutedEventArgs e)
    {
        if (PurSupplier.SelectedItem is not Supplier sup) { Fail("Choose a supplier."); return; }
        if (PurProduct.SelectedItem is not Product prod)  { Fail("Choose a product."); return; }
        if (!TryInt(PurQty.Text, out var qty))            { Fail("Quantity must be a whole number."); return; }
        if (!TryMoney(PurCost.Text, out var cost))        { Fail("Unit cost must be a number."); return; }

        var err = _db.CreatePurchase(sup.Id, prod.Id, qty, cost);                                        // ✏️ SQL (transaction)
        Notify(err, "Purchase saved and stock increased.");
        if (err != null) return;
        PurQty.Text = PurCost.Text = "";
        LoadLookups();
        RefreshPurchases();
    }

    // ============================== REPAIRS ==============================
    private void AddRepair_Click(object? s, RoutedEventArgs e)
    {
        if (RepCustomer.SelectedItem is not Customer c) { Fail("Choose a customer."); return; }
        var tech = RepTechnician.SelectedItem as Technician;
        int? techId = tech == null || tech.Id == 0 ? null : tech.Id;

        var err = _db.AddRepair(c.Id, techId, RepAppliance.Text ?? "", RepFault.Text ?? "");             // ✏️ SQL
        Notify(err, "Repair registered.");
        if (err != null) return;
        RepAppliance.Text = RepFault.Text = "";
        RefreshRepairs();
    }

    private void RepairsGrid_SelectionChanged(object? s, SelectionChangedEventArgs e)
    {
        if (RepairsGrid.SelectedItem is not RepairOrder r) return;
        RepStatus.SelectedItem = r.Status;
        RepCharge.Text = r.Charge.ToString("0.##", CultureInfo.InvariantCulture);
    }

    private void UpdateRepair_Click(object? s, RoutedEventArgs e)
    {
        if (RepairsGrid.SelectedItem is not RepairOrder r) { Fail("Select a repair in the table first."); return; }
        if (RepStatus.SelectedItem is not string status)   { Fail("Choose a status."); return; }

        decimal? charge = null;
        if (!string.IsNullOrWhiteSpace(RepCharge.Text))
        {
            if (!TryMoney(RepCharge.Text, out var ch)) { Fail("Charge must be a number."); return; }
            charge = ch;
        }
        int? techId = (RepAssign.SelectedItem as Technician)?.Id;

        var err = _db.UpdateRepair(r.Id, status, charge, techId);                                        // ✏️ SQL
        Notify(err, "Repair updated.");
        if (err == null) RefreshRepairs();
    }

    // ============================== CUSTOMERS ==============================
    private void AddCustomer_Click(object? s, RoutedEventArgs e)
    {
        var c = new Customer
        {
            Name   = CusName.Text?.Trim() ?? "",
            Phone  = CusPhone.Text?.Trim() ?? "",
            Email  = CusEmail.Text?.Trim() ?? "",
            Street = CusStreet.Text?.Trim() ?? "",
            Area   = CusArea.Text?.Trim() ?? "",
            City   = CusCity.Text?.Trim() ?? ""
        };
        var err = _db.AddCustomer(c);                                                                    // ✏️ SQL
        Notify(err, "Customer added.");
        if (err != null) return;
        CusName.Text = CusPhone.Text = CusEmail.Text = CusStreet.Text = CusArea.Text = CusCity.Text = "";
        RefreshCustomers();
    }

    private void DeleteCustomer_Click(object? s, RoutedEventArgs e)
    {
        if (CustomersGrid.SelectedItem is not Customer c) { Fail("Select a customer in the table first."); return; }
        var err = _db.DeleteCustomer(c.Id);                                                              // ✏️ SQL
        Notify(err, "Customer deleted.");
        if (err == null) RefreshCustomers();
    }

    private void CusSearch_TextChanged(object? s, TextChangedEventArgs e) { if (_ready) RefreshCustomers(); }

    // ============================== SUPPLIERS ==============================
    private void AddSupplier_Click(object? s, RoutedEventArgs e)
    {
        var err = _db.AddSupplier(new Supplier
        {
            Name  = SupName.Text?.Trim() ?? "",
            Phone = SupPhone.Text?.Trim() ?? "",
            City  = SupCity.Text?.Trim() ?? ""
        });                                                                                              // ✏️ SQL
        Notify(err, "Supplier added.");
        if (err != null) return;
        SupName.Text = SupPhone.Text = SupCity.Text = "";
        RefreshSuppliers();
    }

    private void DeleteSupplier_Click(object? s, RoutedEventArgs e)
    {
        if (SuppliersGrid.SelectedItem is not Supplier sup) { Fail("Select a supplier in the table first."); return; }
        var err = _db.DeleteSupplier(sup.Id);                                                            // ✏️ SQL
        Notify(err, "Supplier deleted.");
        if (err == null) RefreshSuppliers();
    }

    // ============================== SETTINGS ==============================
    private void SaveSettings_Click(object? s, RoutedEventArgs e)
    {
        var name = SetStoreName.Text?.Trim() ?? "";
        if (name.Length == 0) { Fail("Store name cannot be empty."); return; }
        _db.SetSetting("StoreName", name);                                                               // ✏️ SQL
        ApplyStoreName();
        Notify(null, "Settings saved.");
    }
}
