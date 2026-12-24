// Models/AppUser.cs
namespace DatabaseApp.Models;

public class AppUser
{
    public int Id { get; set; }
    public string Username { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string Role { get; set; } = "";  // "Owner" or "Employee"
    public string Position { get; set; } = "";    
    public bool IsActive { get; set; } = true;
}

/// <summary>The user who signed in. Set by LoginWindow, cleared on Log out.</summary>
public static class Session
{
    public static AppUser? User { get; set; }
    public static bool IsOwner => User?.Role == "Owner";
}