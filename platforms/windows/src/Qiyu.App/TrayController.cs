using System.Drawing;
using Forms = System.Windows.Forms;

namespace Qiyu.Next;

internal sealed class TrayController : IDisposable
{
    private readonly Forms.NotifyIcon _notifyIcon;
    private readonly Forms.ToolStripMenuItem _visibilityItem;
    private readonly Action _onToggleVisibility;

    public TrayController(
        Action onToggleVisibility,
        Action onSettings,
        Action onThemeEditor,
        Action onCheckUpdates,
        Action onAbout,
        Action onExit)
    {
        _onToggleVisibility = onToggleVisibility;
        var menu = new Forms.ContextMenuStrip();
        _visibilityItem = new Forms.ToolStripMenuItem(
            L10n.T("Hide Island"),
            null,
            (_, _) => onToggleVisibility());
        menu.Items.Add(_visibilityItem);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(new Forms.ToolStripMenuItem(L10n.T("Settings…"), null, (_, _) => onSettings()));
        menu.Items.Add(new Forms.ToolStripMenuItem(
            L10n.T("Theme Editor…"),
            null,
            (_, _) => onThemeEditor()));
        menu.Items.Add(new Forms.ToolStripMenuItem(
            L10n.T("Check for Updates"),
            null,
            (_, _) => onCheckUpdates()));
        menu.Items.Add(new Forms.ToolStripMenuItem(
            L10n.T("About Qiyu Next"),
            null,
            (_, _) => onAbout()));
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(new Forms.ToolStripMenuItem(
            L10n.T("Quit Qiyu Next"),
            null,
            (_, _) => onExit()));

        _notifyIcon = new Forms.NotifyIcon
        {
            Icon = SystemIcons.Application,
            Text = "Qiyu Next",
            ContextMenuStrip = menu,
            Visible = true
        };
        _notifyIcon.DoubleClick += (_, _) => _onToggleVisibility();
    }

    public void UpdateVisibility(bool visible)
    {
        _visibilityItem.Text = L10n.T(visible ? "Hide Island" : "Show Island");
    }

    public void ShowNotification(string title, string body)
    {
        _notifyIcon.ShowBalloonTip(6000, title, body, Forms.ToolTipIcon.Info);
    }

    public void Dispose()
    {
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
    }
}
