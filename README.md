# ElectroStore (Avalonia 11 / .NET 8)

Run:  `dotnet run`   (needs the .NET 8 SDK and internet for the first NuGet restore)

All data access is in `Services/DataService.cs`. It runs on in-memory sample data now.
Press Ctrl+F and search `>>> SQL QUERY HERE` - there are 25 marked places (0 to 24).
Replace the in-memory lines under each marker with your SQL (a suggested query is in the comment).
Nothing outside DataService.cs needs to change.

Tables used: Customer, Product, Sale, SaleItem, RepairOrder, Technician (Assignments 1-3)
plus three new ones: Supplier, Purchase, Setting (DDL is in the comments).
