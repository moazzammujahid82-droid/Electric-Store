using Microsoft.Data.SqlClient;

namespace DatabaseApp.Services;

/// <summary>
/// One place for the SQL Server connection. Every query in DataService.cs opens its connection with Db.Open().
/// </summary>
public static class Db
{
    // Each member can use their own password WITHOUT editing code:
    //   export ELECTROSTORE_CONN="Server=localhost,1433;Database=ElectroStore;User Id=sa;Password=...;TrustServerCertificate=True;Encrypt=False;"
    // If the variable is not set, the default below is used (matches the docker command in the instructions).
    public static readonly string ConnectionString =
        Environment.GetEnvironmentVariable("ELECTROSTORE_CONN")
        ?? "Server=localhost,1433;Database=ElectroStore;User Id=sa;Password=REPLACE_ME;TrustServerCertificate=True;Encrypt=False;";
    /// <summary>Opens a new connection. Always use it with:  using var con = Db.Open();</summary>
    public static SqlConnection Open()
    {
        var con = new SqlConnection(ConnectionString);
        con.Open();
        return con;
    }

    /// <summary>Returns null when the database is reachable, otherwise the error text.</summary>
    public static string? Test()
    {
        try { using var con = Open(); return null; }
        catch (Exception ex) { return ex.Message; }
    }
}
