using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;

namespace DatabaseApp.Services;

/// <summary>
/// Replaces the visible window (login to main, or main back to login)
/// without closing the whole application.
/// </summary>
public static class WindowHost
{
    public static void SwitchTo(Window next, Window current)
    {
        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.MainWindow = next;
        next.Show();
        current.Close();
    }
}