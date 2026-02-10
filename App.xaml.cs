using System.Windows;
using WinFluidScroll.Core;

namespace WinFluidScroll;

public partial class App : System.Windows.Application
{
    private TrayIcon? _trayIcon;
    private MouseHook? _mouseHook;
    private ScrollEngine? _scrollEngine;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Load settings
        var settings = Models.Settings.Load();

        // Initialize scroll engine
        _scrollEngine = new ScrollEngine(settings);

        // Initialize mouse hook
        _mouseHook = new MouseHook(_scrollEngine);
        _mouseHook.Install();

        // Initialize tray icon
        _trayIcon = new TrayIcon(this, settings);

        // Show settings on first run or if requested
        if (settings.ShowSettingsOnStartup)
        {
            ShowSettingsWindow();
            settings.ShowSettingsOnStartup = false;
            settings.Save();
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _mouseHook?.Uninstall();
        _scrollEngine?.Dispose();
        _trayIcon?.Dispose();
        base.OnExit(e);
    }

    public void ShowSettingsWindow()
    {
        var existingWindow = Current.Windows.OfType<Views.SettingsWindow>().FirstOrDefault();
        if (existingWindow != null)
        {
            existingWindow.Activate();
            return;
        }

        var settingsWindow = new Views.SettingsWindow(_scrollEngine!);
        settingsWindow.Show();
    }

    public void ToggleEnabled()
    {
        if (_mouseHook == null) return;

        if (_mouseHook.IsInstalled)
        {
            _mouseHook.Uninstall();
        }
        else
        {
            _mouseHook.Install();
        }
        _trayIcon?.UpdateState(_mouseHook.IsInstalled);
    }

    public bool IsEnabled => _mouseHook?.IsInstalled ?? false;
}
