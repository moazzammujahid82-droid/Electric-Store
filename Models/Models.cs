using Avalonia.Media;

namespace DatabaseApp.Models;

// Fixed lists that match the domain rules from Assignment 1.
public static class Lookups
{
    public static readonly string[] Categories = { "Fan", "Lighting", "Wiring", "Switch", "Appliance", "Accessory" };
    public static readonly string[] PaymentMethods = { "Cash", "Card", "Online" };
    public static readonly string[] RepairStatuses = { "Received", "Diagnosing", "In Repair", "Completed", "Delivered", "Cancelled" };
    public static readonly string[] Positions = { "Technician", "Salesman", "Helper" };
}

public class Product
{
    public int Id { get; set; }
    public string Sku { get; set; } = "";
    public string Name { get; set; } = "";
    public string Category { get; set; } = "";
    public decimal Price { get; set; }
    public int Stock { get; set; }
    public int WarrantyMonths { get; set; }
    public override string ToString() => $"{Name}  (Rs. {Price:N0}, stock {Stock})";
}

public class Customer
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Email { get; set; } = "";
    public string Street { get; set; } = "";
    public string Area { get; set; } = "";
    public string City { get; set; } = "";
    public override string ToString() => $"{Name}  ({Phone})";
}

public class Supplier
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Phone { get; set; } = "";
    public string City { get; set; } = "";
    public override string ToString() => Name;
}

public class Technician
{
    public int Id { get; set; }          // 0 = "Unassigned" placeholder (stored as NULL)
    public string Name { get; set; } = "";
    public string Phone { get; set; } = "";
    public override string ToString() => Name;
}

public class CartLine
{
    public int ProductId { get; set; }
    public string ProductName { get; set; } = "";
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }       // copied into SaleItem.SalePrice
    public decimal LineTotal => Quantity * UnitPrice;
}

public class Sale
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public string CustomerName { get; set; } = "";
    public DateTime SaleDate { get; set; }
    public string PaymentMethod { get; set; } = "";
    public List<CartLine> Items { get; set; } = new();
    public decimal Total => Items.Sum(i => i.LineTotal);
    public int ItemCount => Items.Sum(i => i.Quantity);
    public string DateText => SaleDate.ToString("yyyy-MM-dd");
}

public class Purchase
{
    public int Id { get; set; }
    public int SupplierId { get; set; }
    public string SupplierName { get; set; } = "";
    public int ProductId { get; set; }
    public string ProductName { get; set; } = "";
    public int Quantity { get; set; }
    public decimal UnitCost { get; set; }
    public DateTime PurchaseDate { get; set; }
    public decimal Total => Quantity * UnitCost;
    public string DateText => PurchaseDate.ToString("yyyy-MM-dd");
}

public class RepairOrder
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public string CustomerName { get; set; } = "";
    public int? TechnicianId { get; set; }
    public string TechnicianName { get; set; } = "";
    public string Appliance { get; set; } = "";
    public string Fault { get; set; } = "";
    public DateTime ReceivedDate { get; set; }
    public DateTime? CompletedDate { get; set; }
    public string Status { get; set; } = "Received";
    public decimal Charge { get; set; }
    public string ReceivedText => ReceivedDate.ToString("yyyy-MM-dd");
    public string CompletedText => CompletedDate?.ToString("yyyy-MM-dd") ?? "";
    public bool IsPending => Status is "Received" or "Diagnosing" or "In Repair";
    public IBrush StatusBrush => Status switch
    {
        "Completed" or "Delivered" => Brush.Parse("#16A36A"),
        "In Repair" or "Diagnosing" => Brush.Parse("#3478DB"),
        "Cancelled" => Brush.Parse("#DC2626"),
        _ => Brush.Parse("#D97706"),
    };
}

public record DashboardStats(decimal TotalSales, int StockItems, int PendingRepairs, decimal PurchasesTotal);
public record ProductSalesRow(string ProductName, int UnitsSold, decimal Revenue);
public record TechnicianRow(string Technician, int TotalJobs, int OpenJobs, decimal Revenue);
