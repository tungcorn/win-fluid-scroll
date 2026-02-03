using System.Drawing;
using System.Windows.Forms;
using Application = System.Windows.Application;

namespace WinFluidScroll;

/// <summary>
/// System tray icon with context menu for quick access.
/// </summary>
public class TrayIcon : IDisposable
{
    private readonly NotifyIcon _notifyIcon;
    private readonly App _app;
    private readonly ToolStripMenuItem _enableMenuItem;

    public TrayIcon(App app, Models.Settings settings)
    {
        _app = app;

        _notifyIcon = new NotifyIcon
        {
            Icon = CreateIcon(),
            Visible = true,
            Text = "Win Fluid Scroll - Enabled"
        };

        // Create context menu
        var contextMenu = new ContextMenuStrip();

        _enableMenuItem = new ToolStripMenuItem("Enabled", null, OnToggleEnabled)
        {
            Checked = true,
            CheckOnClick = true
        };
        contextMenu.Items.Add(_enableMenuItem);
        contextMenu.Items.Add(new ToolStripSeparator());
        contextMenu.Items.Add("Settings...", null, OnOpenSettings);
        contextMenu.Items.Add(new ToolStripSeparator());
        contextMenu.Items.Add("Exit", null, OnExit);

        _notifyIcon.ContextMenuStrip = contextMenu;
        _notifyIcon.MouseClick += OnMouseClick;
    }

    private static Icon CreateIcon()
    {
        // Create a simple programmatic icon (16x16 with scroll wheel design)
        var bitmap = new Bitmap(16, 16);
        using var g = Graphics.FromImage(bitmap);
        
        // Background circle
        using var bgBrush = new SolidBrush(Color.FromArgb(64, 158, 255));
        g.FillEllipse(bgBrush, 1, 1, 14, 14);
        
        // Scroll arrows
        using var arrowPen = new Pen(Color.White, 2);
        // Up arrow
        g.DrawLine(arrowPen, 8, 3, 8, 6);
        g.DrawLine(arrowPen, 5, 5, 8, 3);
        g.DrawLine(arrowPen, 11, 5, 8, 3);
        // Down arrow
        g.DrawLine(arrowPen, 8, 13, 8, 10);
        g.DrawLine(arrowPen, 5, 11, 8, 13);
        g.DrawLine(arrowPen, 11, 11, 8, 13);

        return Icon.FromHandle(bitmap.GetHicon());
    }

    public void UpdateState(bool enabled)
    {
        _enableMenuItem.Checked = enabled;
        _notifyIcon.Text = enabled ? "Win Fluid Scroll - Enabled" : "Win Fluid Scroll - Disabled";
    }

    private void OnMouseClick(object? sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            _app.ShowSettingsWindow();
        }
    }

    private void OnToggleEnabled(object? sender, EventArgs e)
    {
        _app.ToggleEnabled();
    }

    private void OnOpenSettings(object? sender, EventArgs e)
    {
        _app.ShowSettingsWindow();
    }

    private void OnExit(object? sender, EventArgs e)
    {
        _notifyIcon.Visible = false;
        Application.Current.Shutdown();
    }

    public void Dispose()
    {
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
    }
}
