using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace RiotKirikae
{
    public class TrayAppContext : ApplicationContext
    {
        private readonly NotifyIcon _trayIcon;
        private TrayPopupForm _popup;
        private readonly List<AccountEntry> _accounts;
        private readonly AppSettings _settings;
        private bool _exiting = false;

        public TrayAppContext(bool startInTray)
        {
            UpdateService.CleanupOldUpdateFiles();
            _settings = CryptoStore.LoadSettings();
            Theme.ApplyTheme(_settings.ThemeMode);
            _accounts = CryptoStore.LoadAccounts();

            _trayIcon = new NotifyIcon
            {
                Icon = Theme.CreateTrayIcon(),
                Text = "Riot Akakiri - アカウント切替",
                Visible = true
            };

            _popup = new TrayPopupForm(_accounts, _settings, ShowBalloon, ExitApp);

            _trayIcon.MouseClick += OnTrayMouseClick;
            _trayIcon.ContextMenuStrip = BuildContextMenu();

            Logger.Info("Riot Akakiri started. Accounts loaded: " + _accounts.Count + ", startInTray=" + startInTray);

            if (!startInTray)
            {
                _popup.ShowCentered();
            }
        }

        private TrayPopupForm EnsurePopup()
        {
            if (_popup == null || _popup.IsDisposed)
            {
                Logger.Warn("TrayPopupForm was disposed; recreating instance.");
                _popup = new TrayPopupForm(_accounts, _settings, ShowBalloon, ExitApp);
            }
            return _popup;
        }

        private void OnTrayMouseClick(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                TrayPopupForm popup = EnsurePopup();
                if (popup.Visible)
                {
                    if (popup.WindowState == FormWindowState.Minimized) popup.WindowState = FormWindowState.Normal;
                    popup.BringToFront();
                    popup.Activate();
                }
                else
                {
                    popup.ShowAtTray();
                }
            }
            else if (e.Button == MouseButtons.Right)
            {
                _trayIcon.ContextMenuStrip = BuildContextMenu();
            }
        }

        private ContextMenuStrip BuildContextMenu()
        {
            ContextMenuStrip cms = Theme.CreateModernContextMenu();

            if (_accounts.Count > 0)
            {
                ToolStripMenuItem header = new ToolStripMenuItem("アカウント切り替え");
                header.Enabled = false;
                header.Tag = "header";
                header.Padding = new Padding(0, 2, 10, 2);
                cms.Items.Add(header);

                foreach (AccountEntry acc in _accounts)
                {
                    AccountEntry captured = acc;
                    ToolStripMenuItem item = new ToolStripMenuItem(captured.GetPrimaryTitle());
                    item.Padding = new Padding(0, 4, 12, 4);
                    if (string.Equals(_settings.LastActiveAccountId, captured.Id, StringComparison.OrdinalIgnoreCase))
                    {
                        item.Checked = true;
                    }
                    item.Click += delegate
                    {
                        TrayPopupForm popup = EnsurePopup();
                        popup.ShowAtTray();
                        popup.TriggerSwitchAccount(captured);
                    };
                    cms.Items.Add(item);
                }
                cms.Items.Add(new ToolStripSeparator());
            }

            cms.Items.Add(MakeMenuItem("ウィンドウを開く", false, delegate { EnsurePopup().ShowCentered(); }));
            cms.Items.Add(MakeMenuItem("アカウントを追加...", false, delegate
            {
                TrayPopupForm popup = EnsurePopup();
                popup.ShowCentered();
                popup.OpenAddAccountDialog(null);
            }));
            cms.Items.Add(MakeMenuItem("設定...", false, delegate
            {
                TrayPopupForm popup = EnsurePopup();
                popup.ShowCentered();
                popup.OpenSettingsDialog();
            }));
            UpdateInfo availUpdate = (_popup != null && !_popup.IsDisposed) ? _popup.AvailableUpdate : null;
            if (availUpdate != null && availUpdate.IsUpdateAvailable)
            {
                cms.Items.Add(MakeMenuItem("アップデート可能 (v" + availUpdate.LatestVersion + ")...", false, delegate
                {
                    TrayPopupForm popup = EnsurePopup();
                    popup.ShowCentered();
                    popup.PromptAndApplyUpdate(availUpdate);
                }));
            }
            else
            {
                cms.Items.Add(MakeMenuItem("アップデートを確認...", false, delegate
                {
                    TrayPopupForm popup = EnsurePopup();
                    popup.ShowCentered();
                    popup.TriggerManualUpdateCheck();
                }));
            }
            cms.Items.Add(MakeMenuItem("ログフォルダを開く", false, delegate
            {
                try { Process.Start("explorer.exe", Logger.LogDir); } catch { }
            }));
            cms.Items.Add(new ToolStripSeparator());
            cms.Items.Add(MakeMenuItem("終了", true, delegate { ExitApp(); }));

            return cms;
        }

        private ToolStripMenuItem MakeMenuItem(string text, bool isDanger, EventHandler onClick)
        {
            ToolStripMenuItem item = new ToolStripMenuItem(text);
            item.Padding = new Padding(0, 4, 12, 4);
            if (isDanger) item.Tag = "danger";
            item.Click += onClick;
            return item;
        }

        private void ShowBalloon(string title, string text, ToolTipIcon icon)
        {
            // Windows notifications intentionally disabled
        }

        private void ExitApp()
        {
            if (_exiting) return;
            _exiting = true;
            Logger.Info("Riot Akakiri exiting.");
            try
            {
                string verifiedSaveAccountId = RiotService.ResolveVerifiedAutoSaveAccountId(_accounts, _settings, null);
                if (!string.IsNullOrEmpty(verifiedSaveAccountId) && RiotService.HasValidLocalSessionFile())
                {
                    RiotService.SnapshotCurrentSession(verifiedSaveAccountId, _settings);
                }
            }
            catch { }
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            if (_popup != null && !_popup.IsDisposed)
            {
                _popup.ForceClose();
            }
            ExitThread();
        }
    }

    internal static class Program
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [STAThread]
        private static void Main(string[] args)
        {
            bool startInTray = false;
            if (args != null)
            {
                foreach (string arg in args)
                {
                    if (string.Equals(arg, "--tray", StringComparison.OrdinalIgnoreCase))
                    {
                        startInTray = true;
                        break;
                    }
                }
            }

            bool createdNew;
            using (Mutex mutex = new Mutex(true, "Local\\RiotKirikae_SingleInstance_Mutex", out createdNew))
            {
                if (!createdNew)
                {
                    try { SetProcessDPIAware(); } catch { }
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);
                    ModernDialog.Show(null, "Riot Akakiri はすでにタスクトレイで起動しています。", "Riot Akakiri",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                try { SetProcessDPIAware(); } catch { }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new TrayAppContext(startInTray));
            }
        }
    }
}
