// Views/LoginWindow.axaml.cs
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using DatabaseApp.Models;
using DatabaseApp.Services;

namespace DatabaseApp.Views;

public partial class LoginWindow : Window
{
    private readonly DataService _db = new();
    private bool _connected;

    public LoginWindow()
    {
        InitializeComponent();
    }

    private void Connect_Click(object? sender, RoutedEventArgs e)
    {
        var error = Db.Test();
        _connected = error == null;

        if (_connected) ShowStatus("Connected to ElectroStore on localhost.", true);
        else ShowStatus("Cannot reach the database: " + error, false);

        UsernameBox.IsEnabled = _connected;
        PasswordBox.IsEnabled = _connected;
        LoginButton.IsEnabled = _connected;
        if (_connected) UsernameBox.Focus();
    }

    private void Login_Click(object? sender, RoutedEventArgs e) => TrySignIn();

    private void Field_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) TrySignIn();
    }

    private void TrySignIn()
    {
        if (!_connected) { ShowStatus("Connect to the database first.", false); return; }

        var username = UsernameBox.Text?.Trim() ?? "";
        var password = PasswordBox.Text ?? "";
        if (username.Length == 0 || password.Length == 0)
        {
            ShowStatus("Enter your username and password.", false);
            return;
        }

        AppUser? user;
        try
        {
            user = _db.Login(username, password);
        }
        catch (Exception ex)
        {
            ShowStatus("Database error: " + ex.Message, false);
            return;
        }

        if (user == null)
        {
            ShowStatus("Wrong username or password.", false);
            PasswordBox.Text = "";
            PasswordBox.Focus();
            return;
        }

        Session.User = user;
        WindowHost.SwitchTo(new MainWindow(), this);
    }

    private void ShowStatus(string text, bool ok)
    {
        StatusBar.Background = Brush.Parse(ok ? "#14532D" : "#3A1F22");
        StatusText.Foreground = Brush.Parse(ok ? "#BBF7D0" : "#FCA5A5");
        StatusText.Text = text;
    }
}