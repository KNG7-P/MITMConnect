using System;
using System.Drawing;
using System.Windows.Forms;
using Application = System.Windows.Application;

namespace MITMConnect.Services
{
    public sealed class TrayIconService : ITrayIconService
    {
        private NotifyIcon? notifyIcon;
        private ToolStripMenuItem? toggleItem;
        private Icon? appIcon;
        private bool firstHideNotification = true;
        private bool disposed;

        public event EventHandler? RequestShow;
        public event EventHandler? RequestToggleConnection;
        public event EventHandler? RequestExit;

        public void Initialize()
        {
            if (notifyIcon != null || disposed) return;

            appIcon = LoadAppIcon() ?? SystemIcons.Shield;

            var menu = new ContextMenuStrip();
            var showItem = new ToolStripMenuItem("Show MITMConnect");
            showItem.Click += (_, _) => RequestShow?.Invoke(this, EventArgs.Empty);

            toggleItem = new ToolStripMenuItem("Connect");
            toggleItem.Click += (_, _) => RequestToggleConnection?.Invoke(this, EventArgs.Empty);

            var exitItem = new ToolStripMenuItem("Exit");
            exitItem.Click += (_, _) => RequestExit?.Invoke(this, EventArgs.Empty);

            menu.Items.Add(showItem);
            menu.Items.Add(toggleItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(exitItem);

            notifyIcon = new NotifyIcon
            {
                Icon = appIcon,
                Text = "MITMConnect — Disconnected",
                ContextMenuStrip = menu,
                Visible = true
            };

            notifyIcon.MouseClick += (_, e) =>
            {
                if (e.Button == MouseButtons.Left)
                {
                    RequestShow?.Invoke(this, EventArgs.Empty);
                }
            };
        }

        public void UpdateState(bool isConnected, bool isConnecting)
        {
            if (notifyIcon == null || disposed) return;

            if (isConnecting)
            {
                notifyIcon.Text = "MITMConnect — Connecting...";
                if (toggleItem != null)
                {
                    toggleItem.Text = "Connecting...";
                    toggleItem.Enabled = false;
                }
            }
            else if (isConnected)
            {
                notifyIcon.Text = "MITMConnect — Protected";
                if (toggleItem != null)
                {
                    toggleItem.Text = "Disconnect";
                    toggleItem.Enabled = true;
                }
            }
            else
            {
                notifyIcon.Text = "MITMConnect — Disconnected";
                if (toggleItem != null)
                {
                    toggleItem.Text = "Connect";
                    toggleItem.Enabled = true;
                }
            }
        }

        public void ShowMinimizedNotification()
        {
            if (!firstHideNotification || notifyIcon == null || disposed) return;
            firstHideNotification = false;

            try
            {
                notifyIcon.ShowBalloonTip(
                    2500,
                    "MITMConnect",
                    "Running in background. Right-click the tray icon to Exit.",
                    ToolTipIcon.Info);
            }
            catch
            {
            }
        }

        private static Icon? LoadAppIcon()
        {
            try
            {
                var resourceStream = Application.GetResourceStream(new Uri("pack://application:,,,/icon.ico"));
                if (resourceStream != null)
                {
                    return new Icon(resourceStream.Stream);
                }
            }
            catch
            {
            }
            return null;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;

            if (notifyIcon != null)
            {
                notifyIcon.Visible = false;
                notifyIcon.ContextMenuStrip?.Dispose();
                notifyIcon.Dispose();
                notifyIcon = null;
            }

            appIcon?.Dispose();
            appIcon = null;
        }
    }
}
