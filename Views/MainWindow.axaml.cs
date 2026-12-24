// Views/MainWindow.axaml.cs
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using DatabaseApp;
using DatabaseApp.Models;
using DatabaseApp.Services;

namespace DatabaseApp.Views;

public partial class MainWindow : Window
{
    // The ONLY object that talks to data. Every SQL call lives inside DataService.
    private readonly DataService _db = new();
    private readonly ObservableCollection<CartLine> _cart = new();
    private readonly Dictionary<string, (Control page, string title, string subtitle)> _pages;
    private readonly string[] _ownerOnly = { "Purchases", "Suppliers", "Reports", "Users", "Settings" };
    private bool _ready;
    private static readonly Customer WalkIn = new() { Id = 0, Name = "Walk-in customer", Phone = "no details saved" };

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
            ["Users"]     = (PageUsers,     "Staff",     "Add employees and control who can sign in"),
            ["Settings"]  = (PageSettings,  "Settings",  "Store and application settings"),
        };

        ProdCategory.ItemsSource = Lookups.Categories;
        SalePayment.ItemsSource = Lookups.PaymentMethods;
        SalePayment.SelectedIndex = 0;
        RepStatus.ItemsSource = Lookups.RepairStatuses;
        NewUserPosition.ItemsSource = Lookups.Positions;
        CartGrid.ItemsSource = _cart;

        ApplyRole();
        ApplyStoreName();
        _ready = true;
        ShowPage("Dashboard");
    }

    // ============================== role and sign-out ==============================
    private void ApplyRole()
    {
        var user = Session.User;
        var initial = string.IsNullOrWhiteSpace(user?.DisplayName) ? "?" : user!.DisplayName.Substring(0, 1).ToUpperInvariant();
        AvatarText.Text = initial;
        RailAvatarText.Text = initial;

        bool owner = Session.IsOwner;

        // employees do not see owner-only pages
        foreach (var b in NavPanel.Children.OfType<Button>())
        {
            var tag = b.Tag as string;
            b.IsVisible = owner || !_ownerOnly.Contains(tag);
        }

        // employees can view products and customers but not change or delete them
        PurchasesCard.IsVisible = owner;
        ProdAddBtn.IsEnabled = owner;
        ProdUpdateBtn.IsEnabled = owner;
        ProdDeleteBtn.IsEnabled = owner;
        CusDeleteBtn.IsEnabled = owner;
    }

    private void Logout_Click(object? s, RoutedEventArgs e)
    {
        Session.User = null;
        WindowHost.SwitchTo(new LoginWindow(), this);
    }

    // ============================== navigation ==============================
    private void Nav_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is Button b && b.Tag is string name) ShowPage(name);
    }

    private void ShowPage(string name)
    {
        if (!Session.IsOwner && _ownerOnly.Contains(name)) name = "Dashboard";

        foreach (var kv in _pages) kv.Value.page.IsVisible = kv.Key == name;
        PageTitle.Text = _pages[name].title;
        PageSubtitle.Text = _pages[name].subtitle;
        StatusBar.IsVisible = false;

        foreach (var b in NavPanel.Children.OfType<Button>())
            b.Background = (b.Tag as string) == name ? Brush.Parse("#334566") : Brushes.Transparent;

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
            case "Users":     RefreshUsers(); break;
            case "Settings":  SetStoreName.Text = _db.GetSetting("StoreName", "ElectroStore"); break;
        }
    }

    // ============================== refresh helpers ==============================
    private void RefreshDashboard()
    {
        var s = _db.GetDashboardStats();
        StatSales.Text = $"Rs. {s.TotalSales:N0}";
        StatProducts.Text = s.StockItems.ToString("N0");
        StatRepairs.Text = s.PendingRepairs.ToString("00");
        StatPurchases.Text = $"Rs. {s.PurchasesTotal:N0}";
        RecentList.ItemsSource = _db.GetRecentRepairs(5);
    }
    private void RefreshProducts()  => ProductsGrid.ItemsSource = _db.GetProducts(ProdSearch.Text);
    private void RefreshSales()     => SalesGrid.ItemsSource = _db.GetSales();
    private void RefreshPurchases() => PurchasesGrid.ItemsSource = _db.GetPurchases();
    private void RefreshRepairs()   => RepairsGrid.ItemsSource = _db.GetRepairs();
    private void RefreshCustomers() => CustomersGrid.ItemsSource = _db.GetCustomers(CusSearch.Text);
    private void RefreshSuppliers() => SuppliersGrid.ItemsSource = _db.GetSuppliers();
    private void RefreshUsers()     => UsersGrid.ItemsSource = _db.GetUsers();
    private void RefreshReports()
    {
        ProductReportGrid.ItemsSource = _db.GetProductSalesReport();
        TechReportGrid.ItemsSource = _db.GetTechnicianReport();
        if (!_printersLoaded) LoadPrinters();
    }

    // ============================== PDF and printing ==============================
    private bool _printersLoaded;

    private async void SavePdf_Click(object? sender, RoutedEventArgs e)
    {
        try
        {
            var products = _db.GetProductSalesReport();
            var techs = _db.GetTechnicianReport();
            string store = _db.GetSetting("StoreName", "ElectroStore");
            var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "Save report as PDF",
                SuggestedFileName = $"Report-{DateTime.Today:yyyyMMdd}.pdf",
                FileTypeChoices = new[] { new FilePickerFileType("PDF document") { Patterns = new[] { "*.pdf" } } }
            });
            if (file == null) return;
            await using var stream = await file.OpenWriteAsync();
            stream.SetLength(0);
            await Task.Run(() => ReportPdf.Create(store, products, techs, stream));
            Notify(null, "PDF saved.");
        }
        catch (Exception ex) { Fail("PDF failed: " + ex.Message); }
    }

    // makes the PDF in a temporary file and hands it to the printer
    private async void PrintReport_Click(object? sender, RoutedEventArgs e)
    {
        try
        {
            var products = _db.GetProductSalesReport();
            var techs = _db.GetTechnicianReport();
            string store = _db.GetSetting("StoreName", "ElectroStore");
            string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"report-{DateTime.Now:yyyyMMdd-HHmmss}.pdf");
            await Task.Run(() => { using var fs = File.Create(path); ReportPdf.Create(store, products, techs, fs); });
            string? printer = PrinterBox.SelectedIndex > 0 ? PrinterBox.SelectedItem as string : null;
            Notify(null, "Sending to the printer...");
            Notify(null, await Task.Run(() => SendToPrinter(path, printer)));
        }
        catch (Exception ex) { Fail("Printing failed: " + ex.Message); }
    }

    private static string SendToPrinter(string file, string? printer)
    {
        if (OperatingSystem.IsWindows())
        {
            using var p = Process.Start(new ProcessStartInfo(file) { Verb = "print", UseShellExecute = true, CreateNoWindow = true });
            return "Sent to the default printer.";
        }
        // Linux and macOS print through CUPS with the "lp" command
        var psi = new ProcessStartInfo("lp") { RedirectStandardError = true, RedirectStandardOutput = true, UseShellExecute = false };
        if (printer != null) { psi.ArgumentList.Add("-d"); psi.ArgumentList.Add(printer); }
        psi.ArgumentList.Add(file);
        try
        {
            using var proc = Process.Start(psi)!;
            string err = proc.StandardError.ReadToEnd();
            if (!proc.WaitForExit(15000)) return "The printer did not answer in time.";
            if (proc.ExitCode == 0) return printer == null ? "Sent to the default printer." : $"Sent to {printer}.";
            return "Printing failed: " + err.Trim();
        }
        catch (Win32Exception)
        {
            // no print system installed: open the PDF so it can be printed from the viewer
            Process.Start(new ProcessStartInfo(file) { UseShellExecute = true });
            return "No print system found. The report opened in your PDF viewer; print it from there.";
        }
    }

    private static List<string> ListPrinters()
    {
        var names = new List<string>();
        if (OperatingSystem.IsWindows()) return names;
        try
        {
            var psi = new ProcessStartInfo("lpstat") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
            psi.ArgumentList.Add("-e");
            using var proc = Process.Start(psi)!;
            string output = proc.StandardOutput.ReadToEnd();
            proc.WaitForExit(5000);
            names.AddRange(output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        }
        catch (Exception) { /* CUPS is not installed: the list stays empty */ }
        return names;
    }

    private async void LoadPrinters()
    {
        _printersLoaded = true;
        var names = await Task.Run(ListPrinters);
        var items = new List<string> { "Default printer" };
        items.AddRange(names);
        PrinterBox.ItemsSource = items;
        PrinterBox.SelectedIndex = 0;
        PrinterNote.Text = names.Count == 0
            ? "No printers found. Print will use the default printer, or open the PDF if the system has no print service."
            : $"{names.Count} printer(s) found. Choose one, or keep the default.";
    }
    private void RefreshPrinters_Click(object? sender, RoutedEventArgs e) => LoadPrinters();

    // fills every drop-down from the database
    private void LoadLookups()
    {
        // first entry = walk-in buyer (Id 0), then the registered customers
        var buyers = new List<Customer> { WalkIn };
        buyers.AddRange(_db.GetCustomers(null).Where(c => c.Name != DataService.WalkInName));
        SaleCustomer.ItemsSource = buyers;
        SaleProduct.ItemsSource = _db.GetProducts(null);
        PurSupplier.ItemsSource = _db.GetSuppliers();
        PurProduct.ItemsSource = _db.GetProducts(null);
        RepCustomer.ItemsSource = _db.GetCustomers(null);

        var techs = _db.GetTechnicians();
        var withNone = new List<Technician> { new() { Id = 0, Name = "(Unassigned)" } };
        withNone.AddRange(techs);
        RepTechnician.ItemsSource = withNone;
        RepTechnician.SelectedIndex = 0;
        RepAssign.ItemsSource = techs;
    }

    private void ApplyStoreName()
    {
        var name = _db.GetSetting("StoreName", "ElectroStore");
        StoreTitle.Text = "⚡ " + name;
        Title = name + " Management System";
    }

    // ============================== messages and parsing ==============================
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
        if (!TryInt(ProdStock.Text, out var stock)) { Fail("Stock must be a whole number."); return false; }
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
        var err = _db.AddProduct(p);
        Notify(err, "Product added.");
        if (err == null) { ClearProduct_Click(null, e); RefreshProducts(); }
    }

    private void UpdateProduct_Click(object? s, RoutedEventArgs e)
    {
        if (ProductsGrid.SelectedItem is not Product sel) { Fail("Select a product in the table first."); return; }
        if (!ReadProductForm(out var p)) return;
        p.Id = sel.Id;
        var err = _db.UpdateProduct(p);
        Notify(err, "Product updated.");
        if (err == null) RefreshProducts();
    }

    private void DeleteProduct_Click(object? s, RoutedEventArgs e)
    {
        if (ProductsGrid.SelectedItem is not Product sel) { Fail("Select a product in the table first."); return; }
        var err = _db.DeleteProduct(sel.Id);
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
        ProdSku.Text = p.Sku; ProdName.Text = p.Name; ProdCategory.SelectedItem = p.Category;
        ProdPrice.Text = p.Price.ToString("0.##", CultureInfo.InvariantCulture);
        ProdStock.Text = p.Stock.ToString(); ProdWarranty.Text = p.WarrantyMonths.ToString();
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
        if (SaleCustomer.SelectedItem is not Customer c) { Fail("Choose a customer or Walk-in customer."); return; }
        var pay = SalePayment.SelectedItem as string ?? "";

        int customerId = c.Id;
        if (customerId == 0)                       // walk-in: use the shared walk-in record
        {
            var (walkId, walkErr) = _db.GetWalkInCustomerId();
            if (walkErr != null) { Fail(walkErr); return; }
            customerId = walkId;
        }
        var (id, err) = _db.CreateSale(customerId, pay, _cart.ToList());
        Notify(err, $"Sale #{id} saved.");
        if (err != null) return;
        _cart.Clear(); UpdateCartTotal();
        LoadLookups(); RefreshSales();
    }

    // ============================== PURCHASES ==============================
    private void AddPurchase_Click(object? s, RoutedEventArgs e)
    {
        if (PurSupplier.SelectedItem is not Supplier sup) { Fail("Choose a supplier."); return; }
        if (PurProduct.SelectedItem is not Product prod) { Fail("Choose a product."); return; }
        if (!TryInt(PurQty.Text, out var qty)) { Fail("Quantity must be a whole number."); return; }
        if (!TryMoney(PurCost.Text, out var cost)) { Fail("Unit cost must be a number."); return; }
        var err = _db.CreatePurchase(sup.Id, prod.Id, qty, cost);
        Notify(err, "Purchase saved and stock increased.");
        if (err != null) return;
        PurQty.Text = PurCost.Text = "";
        LoadLookups(); RefreshPurchases();
    }

    // ============================== REPAIRS ==============================
    private void AddRepair_Click(object? s, RoutedEventArgs e)
    {
        if (RepCustomer.SelectedItem is not Customer c) { Fail("Choose a customer."); return; }
        var tech = RepTechnician.SelectedItem as Technician;
        int? techId = tech == null || tech.Id == 0 ? null : tech.Id;
        var err = _db.AddRepair(c.Id, techId, RepAppliance.Text ?? "", RepFault.Text ?? "");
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
        if (RepStatus.SelectedItem is not string status) { Fail("Choose a status."); return; }
        decimal? charge = null;
        if (!string.IsNullOrWhiteSpace(RepCharge.Text))
        {
            if (!TryMoney(RepCharge.Text, out var ch)) { Fail("Charge must be a number."); return; }
            charge = ch;
        }
        int? techId = (RepAssign.SelectedItem as Technician)?.Id;
        var err = _db.UpdateRepair(r.Id, status, charge, techId);
        Notify(err, "Repair updated.");
        if (err == null) RefreshRepairs();
    }

    // ============================== CUSTOMERS ==============================
    private void AddCustomer_Click(object? s, RoutedEventArgs e)
    {
        var c = new Customer
        {
            Name = CusName.Text?.Trim() ?? "", Phone = CusPhone.Text?.Trim() ?? "", Email = CusEmail.Text?.Trim() ?? "",
            Street = CusStreet.Text?.Trim() ?? "", Area = CusArea.Text?.Trim() ?? "", City = CusCity.Text?.Trim() ?? ""
        };
        var err = _db.AddCustomer(c);
        Notify(err, "Customer added.");
        if (err != null) return;
        CusName.Text = CusPhone.Text = CusEmail.Text = CusStreet.Text = CusArea.Text = CusCity.Text = "";
        RefreshCustomers();
    }

    private void DeleteCustomer_Click(object? s, RoutedEventArgs e)
    {
        if (CustomersGrid.SelectedItem is not Customer c) { Fail("Select a customer in the table first."); return; }
        var err = _db.DeleteCustomer(c.Id);
        Notify(err, "Customer deleted.");
        if (err == null) RefreshCustomers();
    }

    private void CusSearch_TextChanged(object? s, TextChangedEventArgs e) { if (_ready) RefreshCustomers(); }

    // ============================== SUPPLIERS ==============================
    private void AddSupplier_Click(object? s, RoutedEventArgs e)
    {
        var err = _db.AddSupplier(new Supplier
        {
            Name = SupName.Text?.Trim() ?? "", Phone = SupPhone.Text?.Trim() ?? "", City = SupCity.Text?.Trim() ?? ""
        });
        Notify(err, "Supplier added.");
        if (err != null) return;
        SupName.Text = SupPhone.Text = SupCity.Text = "";
        RefreshSuppliers();
    }

    private void DeleteSupplier_Click(object? s, RoutedEventArgs e)
    {
        if (SuppliersGrid.SelectedItem is not Supplier sup) { Fail("Select a supplier in the table first."); return; }
        var err = _db.DeleteSupplier(sup.Id);
        Notify(err, "Supplier deleted.");
        if (err == null) RefreshSuppliers();
    }

    // ============================== STAFF (owner only) ==============================
    private void AddUser_Click(object? s, RoutedEventArgs e)
    {
        var err = _db.CreateUser(NewUserName.Text ?? "", NewUserPassword.Text ?? "",
                                 NewUserDisplay.Text ?? "", NewUserPosition.SelectedItem as string ?? "");
        Notify(err, "Employee account created.");
        if (err != null) return;
        NewUserName.Text = NewUserDisplay.Text = NewUserPassword.Text = "";
        NewUserPosition.SelectedItem = null;
        RefreshUsers();
    }

    private void DeactivateUser_Click(object? s, RoutedEventArgs e) => ChangeUserStatus(false);
    private void ReactivateUser_Click(object? s, RoutedEventArgs e) => ChangeUserStatus(true);

    private void ChangeUserStatus(bool active)
    {
        if (UsersGrid.SelectedItem is not AppUser u) { Fail("Select an account in the table first."); return; }
        var err = _db.SetUserActive(u.Id, active);
        Notify(err, active ? "Account reactivated." : "Account deactivated.");
        if (err == null) RefreshUsers();
    }

    // ============================== SETTINGS ==============================
    private void SaveSettings_Click(object? s, RoutedEventArgs e)
    {
        var name = SetStoreName.Text?.Trim() ?? "";
        if (name.Length == 0) { Fail("Store name cannot be empty."); return; }
        _db.SetSetting("StoreName", name);
        ApplyStoreName();
        Notify(null, "Settings saved.");
    }
}