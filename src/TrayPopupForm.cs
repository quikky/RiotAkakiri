using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace RiotKirikae
{
    internal static class ResizeHitTestHelper
    {
        public const int WM_NCHITTEST = 0x0084;
        public const int HTTRANSPARENT = -1;
        public const int HTLEFT = 10;
        public const int HTRIGHT = 11;
        public const int HTTOP = 12;
        public const int HTTOPLEFT = 13;
        public const int HTTOPRIGHT = 14;
        public const int HTBOTTOM = 15;
        public const int HTBOTTOMLEFT = 16;
        public const int HTBOTTOMRIGHT = 17;

        public static int HitTestFormEdge(Form form, IntPtr lParam)
        {
            if (form == null) return 0;
            int lp = lParam.ToInt32();
            int x = (short)(lp & 0xFFFF);
            int y = (short)((lp >> 16) & 0xFFFF);
            Point pt = form.PointToClient(new Point(x, y));

            const int grip = 6;
            const int cornerGrip = 14;
            bool left = pt.X <= grip;
            bool right = pt.X >= form.ClientSize.Width - grip;
            bool top = pt.Y <= grip;
            bool bottom = pt.Y >= form.ClientSize.Height - grip;

            if (pt.X >= form.ClientSize.Width - cornerGrip && pt.Y >= form.ClientSize.Height - cornerGrip)
                return HTBOTTOMRIGHT;
            if (top && left) return HTTOPLEFT;
            if (top && right) return HTTOPRIGHT;
            if (bottom && left) return HTBOTTOMLEFT;
            if (bottom && right) return HTBOTTOMRIGHT;
            if (left) return HTLEFT;
            if (right) return HTRIGHT;
            if (top) return HTTOP;
            if (bottom) return HTBOTTOM;
            return 0;
        }
    }

    internal class ResizablePanel : Panel
    {
        public ResizablePanel()
        {
            SetStyle(ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            DoubleBuffered = true;
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == ResizeHitTestHelper.WM_NCHITTEST)
            {
                Form f = FindForm();
                if (f != null && ResizeHitTestHelper.HitTestFormEdge(f, m.LParam) != 0)
                {
                    m.Result = (IntPtr)ResizeHitTestHelper.HTTRANSPARENT;
                    return;
                }
            }
            base.WndProc(ref m);
        }
    }

    internal class CardPanel : Panel
    {
        public CardPanel()
        {
            SetStyle(ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            DoubleBuffered = true;
        }
    }

    internal class VerticalOnlyScrollPanel : Panel
    {
        [DllImport("user32.dll")]
        private static extern bool ShowScrollBar(IntPtr hWnd, int wBar, bool bShow);

        private const int SB_HORZ = 0;
        private const int WM_NCCALCSIZE = 0x0083;
        private const int WM_HSCROLL = 0x0114;

        public VerticalOnlyScrollPanel()
        {
            SetStyle(ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            DoubleBuffered = true;
            AutoScroll = true;
            AutoScrollMargin = new Size(0, 12);
            HorizontalScroll.Maximum = 0;
            HorizontalScroll.Enabled = false;
            HorizontalScroll.Visible = false;
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == ResizeHitTestHelper.WM_NCHITTEST)
            {
                Form f = FindForm();
                if (f != null && ResizeHitTestHelper.HitTestFormEdge(f, m.LParam) != 0)
                {
                    m.Result = (IntPtr)ResizeHitTestHelper.HTTRANSPARENT;
                    return;
                }
            }
            if (m.Msg == WM_HSCROLL) return;
            if (m.Msg == WM_NCCALCSIZE && IsHandleCreated)
            {
                try { ShowScrollBar(Handle, SB_HORZ, false); } catch { }
            }
            base.WndProc(ref m);
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            if (IsHandleCreated)
            {
                try { ShowScrollBar(Handle, SB_HORZ, false); } catch { }
            }
        }
    }

    public class TrayPopupForm : Form
    {
        private readonly Action _onExitRequested;
        private readonly Action<string, string, ToolTipIcon> _showBalloon;

        private List<AccountEntry> _accounts;
        private AppSettings _settings;
        private string _detectedRiotId = "";
        private bool _isSwitching = false;
        private string _switchingAccountId = "";
        private Panel _switchingCard = null;
        private Label _switchingSubLabel = null;
        private System.Windows.Forms.Timer _switchAnimTimer;
        private bool _isFetchingRanks = false;
        private bool _isSettingsView = false;
        private bool _loadFailNoticeShown = false;
        private bool _suppressDeactivate = false;
        private bool _autoHideOnDeactivate = false;
        private bool _allowClose = false;
        private bool _hasPositioned = false;
        private bool _gameBarShown = false;
        private bool _statusShown = false;
        private readonly List<Panel> _accountCards = new List<Panel>();
        private int _dragSourceIndex = -1;
        private int _dragCurrentIndex = -1;
        private bool _dragActive = false;
        private Point _dragPressScreen = Point.Empty;
        private System.Windows.Forms.Timer _dragHoldTimer;
        private Panel _updateBarPanel;
        private Label _lblUpdateText;
        private ModernButton _btnUpdateNow;
        private ModernButton _btnUpdateDismiss;
        private bool _updateBarShown = false;
        private bool _isCheckingUpdate = false;
        private bool _isUpdating = false;
        private UpdateInfo _availableUpdate = null;
        private System.Windows.Forms.Timer _startupUpdateTimer;
        private System.Windows.Forms.Timer _periodicUpdateTimer;

        public UpdateInfo AvailableUpdate
        {
            get { return _availableUpdate; }
        }

        private Label _lblHeaderTitle;
        private ModernButton _btnRefreshRanks;
        private ModernButton _btnAdd;
        private ModernButton _btnSettings;
        private ModernButton _btnClose;
        private Panel _gameBarPanel;
        private Panel _listPanel;
        private Panel _settingsPanel;
        private Panel _settingsActionBar;
        private Label _lblUnsaved;
        private ModernButton _btnBarCancel;
        private ModernButton _btnBarSave;
        private Action _saveSettingsAction;
        private bool _settingsDirty = false;
        private string _origThemeMode = "black";
        private List<string> _origGameOrder = null;
        private List<string> _origRankOrder = null;
        private Label _lblStatus;
        private Label _lblFooterGame;
        private ToolTip _toolTip;
        private readonly Dictionary<string, Image> _gameIconCache = new Dictionary<string, Image>(StringComparer.OrdinalIgnoreCase);

        public TrayPopupForm(
            List<AccountEntry> accounts,
            AppSettings settings,
            Action<string, string, ToolTipIcon> showBalloon,
            Action onExitRequested)
        {
            _accounts = accounts;
            _settings = settings;
            _showBalloon = showBalloon;
            _onExitRequested = onExitRequested;
            InitializeUi();
        }

        private void InitializeUi()
        {
            Text = "Riot Akakiri";
            Icon = Theme.CreateTrayIcon();
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = true;
            TopMost = false;
            BackColor = Theme.BgWindow;
            ForeColor = Theme.TextPrimary;
            Font = Theme.FontBody;
            Width = (_settings != null && _settings.WindowWidth >= 340) ? _settings.WindowWidth : 386;
            Height = (_settings != null && _settings.WindowHeight >= 240) ? _settings.WindowHeight : 360;
            MinimumSize = new Size(340, 240);
            SetStyle(ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            DoubleBuffered = true;

            // Modern unified header
            Panel header = new ResizablePanel
            {
                Dock = DockStyle.Top,
                Size = new Size(Width, 54),
                BackColor = Theme.BgWindow
            };
            header.Paint += delegate(object s, PaintEventArgs pe)
            {
                Theme.DrawBrandMark(pe.Graphics, new Rectangle(16, 14, 24, 24));
                using (Pen div = new Pen(Theme.Divider, 1f))
                {
                    pe.Graphics.DrawLine(div, 0, header.Height - 1, header.Width, header.Height - 1);
                }
            };

            _lblHeaderTitle = new Label
            {
                Text = "Riot Akakiri",
                Font = Theme.FontTitle,
                ForeColor = Theme.TextPrimary,
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(48, 16)
            };
            header.Controls.Add(_lblHeaderTitle);

            Label lblVersion = new Label
            {
                Text = "v" + UpdateService.GetCurrentVersionString(),
                Font = Theme.FontSmall,
                ForeColor = Theme.TextMuted,
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(_lblHeaderTitle.Right + 6, 20)
            };
            header.Controls.Add(lblVersion);
            _lblHeaderTitle.TextChanged += delegate
            {
                lblVersion.Visible = !_isSettingsView;
            };

            _toolTip = new ToolTip();
            ToolTip tt = _toolTip;

            _btnRefreshRanks = new ModernButton
            {
                GlyphType = "refresh",
                CornerRadius = 8,
                Size = new Size(32, 32),
                Location = new Point(Width - 152, 11)
            };
            tt.SetToolTip(_btnRefreshRanks, "全アカウントのランク情報を取得");
            _btnRefreshRanks.Click += delegate { TriggerFetchAllRanks(); };
            header.Controls.Add(_btnRefreshRanks);

            _btnAdd = new ModernButton
            {
                GlyphType = "plus",
                CornerRadius = 8,
                Size = new Size(32, 32),
                Location = new Point(Width - 116, 11)
            };
            tt.SetToolTip(_btnAdd, "アカウントを追加");
            _btnAdd.Click += delegate { OpenAddAccountDialog(null); };
            header.Controls.Add(_btnAdd);

            _btnSettings = new ModernButton
            {
                GlyphType = "gear",
                CornerRadius = 8,
                Size = new Size(32, 32),
                Location = new Point(Width - 80, 11)
            };
            tt.SetToolTip(_btnSettings, "設定");
            _btnSettings.Click += delegate { ToggleSettingsView(); };
            header.Controls.Add(_btnSettings);

            _btnClose = new ModernButton
            {
                GlyphType = "close",
                IsDanger = true,
                CornerRadius = 8,
                Size = new Size(32, 32),
                Location = new Point(Width - 44, 11)
            };
            tt.SetToolTip(_btnClose, "トレイに格納");
            _btnClose.Click += delegate { Hide(); };
            header.Controls.Add(_btnClose);

            header.SizeChanged += delegate
            {
                _btnClose.Location = new Point(header.Width - 44, 11);
                _btnSettings.Location = new Point(header.Width - 80, 11);
                _btnAdd.Location = new Point(header.Width - 116, 11);
                _btnRefreshRanks.Location = new Point(header.Width - 152, 11);
                header.Invalidate();
            };

            Theme.EnableDragMove(this, header);
            Theme.EnableDragMove(this, _lblHeaderTitle);

            // Game selector bar (Body top header)
            _gameBarPanel = new ResizablePanel
            {
                Dock = DockStyle.Top,
                Height = 50,
                BackColor = Theme.BgElevated,
                Visible = false
            };
            _gameBarPanel.Paint += delegate(object s, PaintEventArgs pe)
            {
                using (Pen div = new Pen(Theme.Divider, 1f))
                {
                    pe.Graphics.DrawLine(div, 0, _gameBarPanel.Height - 1, _gameBarPanel.Width, _gameBarPanel.Height - 1);
                }
            };

            // Update notification banner (shown only when a newer GitHub Release exists)
            _updateBarPanel = new ResizablePanel
            {
                Dock = DockStyle.Top,
                Height = 40,
                BackColor = Theme.ActiveGreenBg,
                Visible = false
            };
            _updateBarPanel.Paint += delegate(object s, PaintEventArgs pe)
            {
                using (Pen accent = new Pen(Theme.ActiveGreen, 1.5f))
                {
                    pe.Graphics.DrawLine(accent, 0, _updateBarPanel.Height - 1, _updateBarPanel.Width, _updateBarPanel.Height - 1);
                }
            };
            _lblUpdateText = new Label
            {
                Text = "",
                Font = Theme.FontSmall,
                ForeColor = Theme.TextPrimary,
                BackColor = Color.Transparent,
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleLeft,
                Location = new Point(14, 0),
                Size = new Size(Math.Max(80, Width - 118), 39),
                AutoEllipsis = true
            };
            _btnUpdateNow = new ModernButton
            {
                Text = "更新",
                IsPrimary = true,
                Font = Theme.FontSmall,
                CornerRadius = 6,
                Size = new Size(56, 26),
                Location = new Point(Width - 98, 7)
            };
            _btnUpdateNow.Click += delegate { PromptAndApplyUpdate(_availableUpdate); };
            _btnUpdateDismiss = new ModernButton
            {
                GlyphType = "close",
                CornerRadius = 6,
                Size = new Size(26, 26),
                Location = new Point(Width - 36, 7)
            };
            tt.SetToolTip(_btnUpdateDismiss, "あとで");
            _btnUpdateDismiss.Click += delegate { HideUpdateBanner(); };
            _updateBarPanel.Controls.Add(_lblUpdateText);
            _updateBarPanel.Controls.Add(_btnUpdateNow);
            _updateBarPanel.Controls.Add(_btnUpdateDismiss);
            _updateBarPanel.SizeChanged += delegate
            {
                _btnUpdateDismiss.Location = new Point(_updateBarPanel.Width - 36, 7);
                _btnUpdateNow.Location = new Point(_updateBarPanel.Width - 98, 7);
                _lblUpdateText.Size = new Size(Math.Max(80, _updateBarPanel.Width - 118), 39);
                _updateBarPanel.Invalidate();
            };

            // Status strip
            _lblStatus = new Label
            {
                Dock = DockStyle.Top,
                Height = 0,
                BackColor = Color.FromArgb(45, 22, 32),
                ForeColor = Theme.TextPrimary,
                Font = Theme.FontSmall,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(16, 0, 12, 0),
                Visible = false
            };

            // Footer
            Panel footer = new ResizablePanel
            {
                Dock = DockStyle.Bottom,
                Size = new Size(Width, 44),
                BackColor = Theme.BgElevated
            };
            footer.Paint += delegate(object s, PaintEventArgs pe)
            {
                using (Pen div = new Pen(Theme.Divider, 1f))
                {
                    pe.Graphics.DrawLine(div, 0, 0, footer.Width, 0);
                }
                // Subtle resize grip in bottom-right corner
                using (Pen gripPen = new Pen(Color.FromArgb(85, 96, 120), 1.2f))
                {
                    int w = footer.Width;
                    int h = footer.Height;
                    pe.Graphics.DrawLine(gripPen, w - 5, h - 2, w - 2, h - 5);
                    pe.Graphics.DrawLine(gripPen, w - 9, h - 2, w - 2, h - 9);
                    pe.Graphics.DrawLine(gripPen, w - 13, h - 2, w - 2, h - 13);
                }
            };

            _lblFooterGame = new Label
            {
                Text = "",
                Font = Theme.FontSmall,
                ForeColor = Theme.TextMuted,
                BackColor = Color.Transparent,
                AutoSize = false,
                Location = new Point(16, 13),
                Size = new Size(Width - 102, 20),
                AutoEllipsis = true
            };
            footer.Controls.Add(_lblFooterGame);

            ModernButton btnQuit = new ModernButton
            {
                Text = "終了",
                IsDanger = true,
                Font = Theme.FontSmall,
                CornerRadius = 6,
                Location = new Point(Width - 74, 9),
                Size = new Size(54, 26)
            };
            btnQuit.Click += delegate { if (_onExitRequested != null) _onExitRequested(); };
            footer.Controls.Add(btnQuit);

            footer.SizeChanged += delegate
            {
                btnQuit.Location = new Point(footer.Width - 74, 9);
                _lblFooterGame.Size = new Size(Math.Max(100, footer.Width - 102), 20);
                footer.Invalidate();
            };

            // Scrollable account list (vertical-only, never horizontal)
            _listPanel = new VerticalOnlyScrollPanel
            {
                Dock = DockStyle.Fill,
                BackColor = Theme.BgWindow,
                Padding = Padding.Empty
            };
            _listPanel.SizeChanged += delegate { UpdateCardWidths(); };
            Theme.ApplyDarkScrollBar(_listPanel);

            // Inline settings view (shown inside main window instead of separate popup)
            _settingsPanel = new VerticalOnlyScrollPanel
            {
                Dock = DockStyle.Fill,
                BackColor = Theme.BgWindow,
                Padding = Padding.Empty,
                Visible = false
            };
            _settingsPanel.SizeChanged += delegate { if (_isSettingsView) LayoutInlineSettingsControls(); };
            Theme.ApplyDarkScrollBar(_settingsPanel);

            _settingsActionBar = new Panel { Dock = DockStyle.Bottom, Height = 46, BackColor = Theme.BgElevated, Visible = false };
            _settingsActionBar.Paint += delegate(object s, PaintEventArgs pe) { using (Pen div = new Pen(Theme.Accent, 1.5f)) pe.Graphics.DrawLine(div, 0, 0, _settingsActionBar.Width, 0); };
            _lblUnsaved = new Label { Text = "\u672A\u4FDD\u5B58\u306E\u5909\u66F4\u304C\u3042\u308A\u307E\u3059", Font = Theme.FontSmall, ForeColor = Theme.Accent, BackColor = Color.Transparent, AutoSize = true, Location = new Point(16, 15) };
            _btnBarCancel = new ModernButton { Text = "\u30AD\u30E3\u30F3\u30BB\u30EB", Font = Theme.FontSmall, CornerRadius = 7, Size = new Size(84, 30), Location = new Point(Width - 184, 8) };
            _btnBarCancel.Click += delegate { CancelSettingsChanges(); };
            _btnBarSave = new ModernButton { Text = "\u4FDD\u5B58", IsPrimary = true, Font = Theme.FontSmall, CornerRadius = 7, Size = new Size(78, 30), Location = new Point(Width - 94, 8) };
            _btnBarSave.Click += delegate { if (_saveSettingsAction != null) _saveSettingsAction(); };
            _settingsActionBar.Controls.Add(_lblUnsaved);
            _settingsActionBar.Controls.Add(_btnBarCancel);
            _settingsActionBar.Controls.Add(_btnBarSave);
            _settingsActionBar.SizeChanged += delegate { _btnBarSave.Location = new Point(_settingsActionBar.Width - 94, 8); _btnBarCancel.Location = new Point(_settingsActionBar.Width - 184, 8); _settingsActionBar.Invalidate(); };

            Controls.Add(_settingsPanel);
            Controls.Add(_listPanel);
            Controls.Add(_lblStatus);
            Controls.Add(_updateBarPanel);
            Controls.Add(_gameBarPanel);
            Controls.Add(header);
            Controls.Add(_settingsActionBar);
            Controls.Add(footer);

            Paint += delegate(object s, PaintEventArgs pe)
            {
                using (Pen p = new Pen(Theme.Border, 1f))
                {
                    pe.Graphics.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
                }
            };

            SizeChanged += delegate { Invalidate(); };
            ResizeEnd += delegate { SaveWindowSize(); };
            VisibleChanged += delegate { if (!Visible) TrimWorkingSet(); };

            Deactivate += delegate
            {
                if (_autoHideOnDeactivate && !_suppressDeactivate && !_isSwitching)
                {
                    Hide();
                }
            };

            HandleCreated += delegate { Theme.ApplyModernWindowFrame(this); };
            _dragHoldTimer = new System.Windows.Forms.Timer { Interval = 220 };
            _dragHoldTimer.Tick += delegate { _dragHoldTimer.Stop(); if (_dragSourceIndex >= 0 && !_dragActive && (Control.MouseButtons & MouseButtons.Left) == MouseButtons.Left) BeginCardDrag(); };

            _startupUpdateTimer = new System.Windows.Forms.Timer { Interval = 2500 };
            _startupUpdateTimer.Tick += delegate
            {
                _startupUpdateTimer.Stop();
                if (!IsDisposed && _settings != null && _settings.AutoCheckUpdates)
                {
                    CheckForUpdatesAsync(false);
                }
            };
            _startupUpdateTimer.Start();

            _periodicUpdateTimer = new System.Windows.Forms.Timer { Interval = 6 * 60 * 60 * 1000 };
            _periodicUpdateTimer.Tick += delegate
            {
                if (!IsDisposed && _settings != null && _settings.AutoCheckUpdates)
                {
                    CheckForUpdatesAsync(false);
                }
            };
            _periodicUpdateTimer.Start();

            FormClosed += delegate
            {
                if (_dragHoldTimer != null) { _dragHoldTimer.Stop(); _dragHoldTimer.Dispose(); }
                if (_startupUpdateTimer != null) { _startupUpdateTimer.Stop(); _startupUpdateTimer.Dispose(); }
                if (_periodicUpdateTimer != null) { _periodicUpdateTimer.Stop(); _periodicUpdateTimer.Dispose(); }
                if (_switchAnimTimer != null) { _switchAnimTimer.Stop(); _switchAnimTimer.Dispose(); }
            };
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == ResizeHitTestHelper.WM_NCHITTEST)
            {
                int hit = ResizeHitTestHelper.HitTestFormEdge(this, m.LParam);
                if (hit != 0)
                {
                    m.Result = (IntPtr)hit;
                    return;
                }
            }
            base.WndProc(ref m);
        }

        public void ForceClose()
        {
            _allowClose = true;
            if (!IsDisposed)
            {
                Close();
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_allowClose && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                return;
            }
            base.OnFormClosing(e);
        }

        [DllImport("kernel32.dll")]
        private static extern bool SetProcessWorkingSetSize(IntPtr proc, IntPtr min, IntPtr max);

        private static void TrimWorkingSet()
        {
            try
            {
                GC.Collect(GC.MaxGeneration, GCCollectionMode.Optimized, false);
                GC.WaitForPendingFinalizers();
                SetProcessWorkingSetSize(Process.GetCurrentProcess().Handle, (IntPtr)(-1), (IntPtr)(-1));
            }
            catch { }
        }

        private void SaveWindowSize()
        {
            if (_settings == null) return;
            if (Width >= MinimumSize.Width && Height >= MinimumSize.Height)
            {
                _settings.WindowWidth = Width;
                _settings.WindowHeight = Height;
                CryptoStore.SaveSettings(_settings);
            }
        }

        private int GetCardWidth()
        {
            int clientW = (_listPanel != null && _listPanel.ClientSize.Width > 100)
                ? _listPanel.ClientSize.Width
                : Width;
            return Math.Max(260, clientW - 32);
        }

        private void UpdateCardWidths()
        {
            if (_listPanel == null || _listPanel.Controls.Count == 0) return;
            int targetW = GetCardWidth();
            _listPanel.SuspendLayout();
            foreach (Control c in _listPanel.Controls)
            {
                if (c is Panel && string.Equals(c.Tag as string, "account_card", StringComparison.Ordinal))
                {
                    if (c.Width != targetW)
                    {
                        c.Width = targetW;
                        c.Invalidate();
                    }
                }
                else if (c is Label && string.Equals(c.Tag as string, "empty_label", StringComparison.Ordinal))
                {
                    c.Width = Math.Max(240, _listPanel.ClientSize.Width - 40);
                }
                else if (c is ModernButton && string.Equals(c.Tag as string, "empty_add_btn", StringComparison.Ordinal))
                {
                    c.Left = Math.Max(16, (_listPanel.ClientSize.Width - c.Width) / 2);
                }
            }
            _listPanel.ResumeLayout();
        }

        public void ShowCentered()
        {
            if (IsDisposed) return;
            _autoHideOnDeactivate = false;
            _detectedRiotId = RiotService.GetCurrentLoggedInRiotId();
            RefreshList();
            AdjustHeight();
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            if (!_hasPositioned) { Location = new Point(wa.Left + (wa.Width - Width) / 2, wa.Top + (wa.Height - Height) / 2); _hasPositioned = true; }
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Show();
            Activate();
            ShowLoadFailureWarningIfNeeded();
        }

        public void ShowAtTray()
        {
            if (IsDisposed) return;
            _autoHideOnDeactivate = false;
            _detectedRiotId = RiotService.GetCurrentLoggedInRiotId();
            RefreshList();
            AdjustHeight(); if (!_hasPositioned) { Rectangle wa = Screen.PrimaryScreen.WorkingArea; Location = new Point(wa.Left + (wa.Width - Width) / 2, wa.Top + (wa.Height - Height) / 2); _hasPositioned = true; }
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Show();
            Activate();
            ShowLoadFailureWarningIfNeeded();
        }

        private void ShowLoadFailureWarningIfNeeded()
        {
            if (!CryptoStore.AccountsLoadFailed) return;

            ShowStatusBanner("アカウント読込失敗: .bak に退避済（保存停止中）");

            if (_loadFailNoticeShown) return;
            _loadFailNoticeShown = true;

            string msg = "アカウント一覧ファイル (accounts.dat) の読み込みまたは復号に失敗しました。\n元のデータ保護のため、このセッション中は一覧の上書き保存を停止しています。";
            if (!string.IsNullOrEmpty(CryptoStore.AccountsBackupPath))
            {
                msg += "\n\n元のファイルは次の場所に退避しました:\n" + CryptoStore.AccountsBackupPath;
            }
            if (!string.IsNullOrEmpty(CryptoStore.AccountsLoadError))
            {
                msg += "\n\n詳細: " + CryptoStore.AccountsLoadError;
            }

            _suppressDeactivate = true;
            try
            {
                ModernDialog.Show(this, msg, "アカウントデータの読み込みエラー", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally { _suppressDeactivate = false; }
        }

        private bool SaveAccountsSafe(bool notifyIfBlocked)
        {
            if (CryptoStore.AccountsLoadFailed)
            {
                Logger.Warn("Blocked saving accounts in UI because accounts.dat failed to load.");
                if (notifyIfBlocked)
                {
                    string msg = "起動時に accounts.dat の読み込みに失敗したため、データ保護のため保存を停止しています。\nアプリを再起動して元のファイルを確認してください。";
                    if (!string.IsNullOrEmpty(CryptoStore.AccountsBackupPath))
                    {
                        msg += "\n\n退避ファイル:\n" + CryptoStore.AccountsBackupPath;
                    }
                    _suppressDeactivate = true;
                    try
                    {
                        ModernDialog.Show(this, msg, "保存を停止しました", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                    finally { _suppressDeactivate = false; }
                }
                return false;
            }

            try
            {
                return CryptoStore.SaveAccounts(_accounts);
            }
            catch (Exception ex)
            {
                Logger.Error("SaveAccountsSafe failed", ex);
                if (notifyIfBlocked)
                {
                    _suppressDeactivate = true;
                    try
                    {
                        ModernDialog.Show(this, "アカウント情報の保存に失敗しました:\n" + ex.Message, "保存エラー", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                    finally { _suppressDeactivate = false; }
                }
                return false;
            }
        }

        private void AdjustHeight()
        {
            int gameBarH = (!_isSettingsView && _gameBarShown) ? 50 : 0;
            int updateBarH = (!_isSettingsView && _updateBarShown) ? 40 : 0;
            int statusH = _statusShown ? 30 : 0;
            int newH;
            if (_settings != null && _settings.WindowHeight >= MinimumSize.Height)
            {
                int maxH = Math.Max(MinimumSize.Height, Screen.PrimaryScreen.WorkingArea.Height - 40);
                newH = Math.Min(maxH, _settings.WindowHeight + updateBarH + statusH);
            }
            else if (_isSettingsView)
            {
                newH = Math.Max(Height, 520);
            }
            else
            {
                int cardsTotal = 0;
                foreach (AccountEntry acc in _accounts)
                {
                    bool hasRank = HasVisibleRank(acc);
                    cardsTotal += (hasRank ? 82 : 62) + 8;
                }
                int contentHeight = (_accounts.Count == 0)
                    ? (250 + gameBarH + updateBarH + statusH)
                    : (54 + 44 + gameBarH + updateBarH + statusH + cardsTotal + 22);
                newH = Math.Min(680, Math.Max(240, contentHeight));
            }
            if (Height != newH)
            {
                if (_autoHideOnDeactivate && Visible)
                {
                    int delta = newH - Height;
                    Top = Math.Max(Screen.PrimaryScreen.WorkingArea.Top + 12, Top - delta);
                }
                Height = newH;
            }
            UpdateCardWidths();
        }

        private void PositionNearTray()
        {
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            AdjustHeight();
            Location = new Point(wa.Right - Width - 12, wa.Bottom - Height - 12);
        }

        private Image GetCachedGameIcon(GameOption game)
        {
            if (game == null) return null;
            if (_gameIconCache.ContainsKey(game.Id)) return _gameIconCache[game.Id];
            Image img = RiotService.LoadGameIcon(game, _settings, 24);
            _gameIconCache[game.Id] = img;
            return img;
        }

        private void RefreshGameBar()
        {
            if (_isSettingsView) { _gameBarPanel.Visible = false; return; }
            if (_gameBarPanel == null) return;

            _gameBarPanel.SuspendLayout();
            _gameBarPanel.Controls.Clear();

            if (!_settings.ShowGameBar)
            {
                _gameBarShown = false;
                _gameBarPanel.Visible = false;
                _gameBarPanel.ResumeLayout();
                return;
            }

            List<GameOption> installed = _settings.SortGames(RiotService.GetInstalledGames(_settings));
            List<GameOption> visibleGames = new List<GameOption>();
            foreach (GameOption opt in installed)
            {
                if (!_settings.IsGameHidden(opt.Id))
                {
                    visibleGames.Add(opt);
                }
            }

            if (visibleGames.Count == 0)
            {
                _gameBarShown = false;
                _gameBarPanel.Visible = false;
                _gameBarPanel.ResumeLayout();
                return;
            }

            Label lblCap = new Label
            {
                Text = "起動",
                Font = Theme.FontSmall,
                ForeColor = Theme.TextMuted,
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(16, 17)
            };
            _gameBarPanel.Controls.Add(lblCap);

            int x = 52;
            int btnSize = 34;
            int gap = 8;

            foreach (GameOption opt in visibleGames)
            {
                GameOption captured = opt;
                bool isSelected = string.Equals(_settings.LaunchGameId, captured.Id, StringComparison.OrdinalIgnoreCase);
                bool isHovered = false;
                Image iconImg = GetCachedGameIcon(captured);

                Panel btn = new Panel
                {
                    Location = new Point(x, 8),
                    Size = new Size(btnSize, btnSize),
                    BackColor = Theme.BgElevated,
                    Cursor = Cursors.Hand
                };
                btn.Paint += delegate(object s, PaintEventArgs pe)
                {
                    Graphics g = pe.Graphics;
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    Rectangle r = new Rectangle(0, 0, btn.Width - 1, btn.Height - 1);

                    Color bg = isSelected
                        ? Color.FromArgb(46, 225, 29, 72)
                        : (isHovered ? Theme.BgSurfaceHover : Theme.BgSurface);
                    Color borderCol = isSelected
                        ? Theme.BorderFocus
                        : (isHovered ? Color.FromArgb(72, 82, 108) : Theme.Border);

                    using (GraphicsPath path = Theme.RoundedRect(r, 8))
                    using (SolidBrush fill = new SolidBrush(bg))
                    using (Pen pen = new Pen(borderCol, isSelected ? 1.5f : 1f))
                    {
                        g.FillPath(fill, path);
                        g.DrawPath(pen, path);
                    }

                    if (iconImg != null)
                    {
                        int pad = 6;
                        g.DrawImage(iconImg, new Rectangle(pad, pad, btn.Width - pad * 2, btn.Height - pad * 2));
                    }
                    else
                    {
                        TextRenderer.DrawText(g, captured.ShortLabel, Theme.FontBadge, r,
                            isSelected ? Theme.TextPrimary : Theme.TextSecondary,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                    }
                };
                btn.MouseEnter += delegate { isHovered = true; btn.Invalidate(); };
                btn.MouseLeave += delegate { isHovered = false; btn.Invalidate(); };
                btn.Click += delegate
                {
                    if (string.Equals(_settings.LaunchGameId, captured.Id, StringComparison.OrdinalIgnoreCase) &&
                        !string.Equals(captured.Id, "none", StringComparison.OrdinalIgnoreCase))
                    {
                        _settings.LaunchGameId = "none";
                    }
                    else
                    {
                        _settings.LaunchGameId = captured.Id;
                    }
                    CryptoStore.SaveSettings(_settings);
                    GameOption current = GameOption.FindById(_settings.LaunchGameId);
                    _lblFooterGame.Text = "自動起動: " + current.Label;
                    RefreshGameBar();
                };

                if (_toolTip != null)
                {
                    _toolTip.SetToolTip(btn, captured.Label);
                }

                _gameBarPanel.Controls.Add(btn);
                x += btnSize + gap;
            }

            _gameBarShown = true;
            _gameBarPanel.Visible = true;
            _gameBarPanel.ResumeLayout();
        }

        private static int BeginScrollPanelRebuild(Panel panel)
        {
            if (panel == null) return 0;
            int savedScrollY = -panel.AutoScrollPosition.Y;
            panel.SuspendLayout();
            panel.AutoScroll = false;
            panel.Controls.Clear();
            panel.AutoScrollPosition = new Point(0, 0);
            return savedScrollY;
        }

        private static void EndScrollPanelRebuild(Panel panel, int restoreScrollY, Action afterLayout)
        {
            if (panel == null) return;
            panel.AutoScroll = true;
            panel.HorizontalScroll.Maximum = 0;
            panel.HorizontalScroll.Enabled = false;
            panel.HorizontalScroll.Visible = false;
            Theme.RefreshScrollBarTheme(panel);
            panel.ResumeLayout(true);
            panel.PerformLayout();
            if (afterLayout != null) afterLayout();
            if (restoreScrollY > 0 && panel.Visible)
            {
                panel.AutoScrollPosition = new Point(0, restoreScrollY);
            }
        }

        public void RefreshList()
        {
            RefreshGameBar();
            int savedScrollY = BeginScrollPanelRebuild(_listPanel);
            _accountCards.Clear();
            _switchingCard = null;
            _switchingSubLabel = null;

            GameOption game = GameOption.FindById(_settings.LaunchGameId);
            _lblFooterGame.Text = "自動起動: " + game.Label;

            if (_accounts.Count == 0)
            {
                Label empty = new Label
                {
                    Tag = "empty_label",
                    Text = "登録されたアカウントがありません。\n右上の「＋」から追加するか、現在ログイン中の\nアカウントを取り込んでください。",
                    Font = Theme.FontBody,
                    ForeColor = Theme.TextMuted,
                    TextAlign = ContentAlignment.MiddleCenter,
                    Location = new Point(20, 26),
                    Size = new Size(Math.Max(240, _listPanel.ClientSize.Width - 40), 72)
                };
                _listPanel.Controls.Add(empty);

                ModernButton btnFirstAdd = new ModernButton
                {
                    Tag = "empty_add_btn",
                    Text = "アカウントを追加する",
                    IsPrimary = true,
                    Location = new Point(Math.Max(16, (_listPanel.ClientSize.Width - 220) / 2), 110),
                    Size = new Size(220, 38)
                };
                btnFirstAdd.Click += delegate { OpenAddAccountDialog(null); };
                _listPanel.Controls.Add(btnFirstAdd);
            }
            else
            {
                int y = 10;
                for (int i = 0; i < _accounts.Count; i++)
                {
                    AccountEntry acc = _accounts[i];
                    bool isActive = IsAccountActive(acc);
                    Panel card = BuildAccountCard(acc, i, isActive, y);
                    _listPanel.Controls.Add(card);
                    _accountCards.Add(card);
                    y += card.Height + 8;
                }
            }

            EndScrollPanelRebuild(_listPanel, _accounts.Count > 0 ? savedScrollY : 0, UpdateCardWidths);
        }

        private bool IsAccountActive(AccountEntry acc)
        {
            // While switching, no card is "logged in": the old account is being closed
            if (_isSwitching && !string.IsNullOrEmpty(_switchingAccountId)) return false;
            if (!string.IsNullOrEmpty(_detectedRiotId) && !string.IsNullOrEmpty(acc.RiotId))
            {
                return string.Equals(_detectedRiotId, acc.RiotId, StringComparison.OrdinalIgnoreCase);
            }
            return string.Equals(_settings.LastActiveAccountId, acc.Id, StringComparison.OrdinalIgnoreCase);
        }

        private void BeginCardDrag()
        {
            if (_dragSourceIndex < 0 || _dragSourceIndex >= _accountCards.Count) return;
            _dragActive = true;
            _dragCurrentIndex = _dragSourceIndex;
            Panel dragged = _accountCards[_dragCurrentIndex];
            dragged.BringToFront();
            dragged.Cursor = Cursors.SizeAll; foreach (Control ch in dragged.Controls) ch.Cursor = Cursors.SizeAll; _listPanel.Cursor = Cursors.SizeAll;
            dragged.Invalidate();
        }

        private void RepositionAccountCards()
        {
            int y = 10 + _listPanel.AutoScrollPosition.Y;
            for (int i = 0; i < _accountCards.Count; i++)
            {
                Panel c = _accountCards[i];
                c.Location = new Point(16, y);
                y += c.Height + 8;
            }
        }

        private void HandleCardMouseMove(Control src, MouseEventArgs me)
        {
            if (_dragSourceIndex < 0) return;
            if (!_dragActive)
            {
                if ((Control.MouseButtons & MouseButtons.Left) == MouseButtons.Left &&
                    Math.Abs(Cursor.Position.Y - _dragPressScreen.Y) >= 10)
                {
                    if (_dragHoldTimer != null) _dragHoldTimer.Stop();
                    BeginCardDrag();
                }
                else
                {
                    return;
                }
            }

            if (_dragCurrentIndex < 0 || _dragCurrentIndex >= _accountCards.Count) return;
            int cy = _listPanel.PointToClient(Cursor.Position).Y;
            int targetIdx = _dragCurrentIndex;
            for (int i = 0; i < _accountCards.Count; i++)
            {
                Panel c = _accountCards[i];
                int mid = c.Top + c.Height / 2;
                if (i < _dragCurrentIndex && cy < mid)
                {
                    targetIdx = i;
                    break;
                }
                if (i > _dragCurrentIndex && cy > mid)
                {
                    targetIdx = i;
                }
            }

            if (targetIdx != _dragCurrentIndex)
            {
                Panel movedCard = _accountCards[_dragCurrentIndex];
                _accountCards.RemoveAt(_dragCurrentIndex);
                _accountCards.Insert(targetIdx, movedCard);

                AccountEntry movedAcc = _accounts[_dragCurrentIndex];
                _accounts.RemoveAt(_dragCurrentIndex);
                _accounts.Insert(targetIdx, movedAcc);

                _dragCurrentIndex = targetIdx;
                RepositionAccountCards();
                movedCard.BringToFront();
                movedCard.Invalidate();
            }
        }

        private void HandleCardMouseUp(Panel card, AccountEntry acc, MouseEventArgs me)
        {
            if (_dragHoldTimer != null) _dragHoldTimer.Stop();

            if (me.Button == MouseButtons.Right)
            {
                _dragActive = false;
                _dragSourceIndex = -1;
                _dragCurrentIndex = -1;
                _listPanel.Cursor = Cursors.Default;
                // Editing/deleting accounts mid-switch could corrupt the switch; block the menu
                if (_isSwitching) return;
                int curIdx = _accounts.IndexOf(acc);
                ShowAccountContextMenu(acc, curIdx >= 0 ? curIdx : 0, null);
                return;
            }

            if (me.Button == MouseButtons.Left)
            {
                if (_dragActive)
                {
                    _dragActive = false;
                    _dragSourceIndex = -1;
                    _dragCurrentIndex = -1;
                    _listPanel.Cursor = Cursors.Default;
                    SaveAccountsSafe(true);
                    RefreshList();
                    return;
                }

                bool wasPressed = (_dragSourceIndex >= 0);
                _dragSourceIndex = -1;
                _dragCurrentIndex = -1;
                if (wasPressed && card.ClientRectangle.Contains(card.PointToClient(Cursor.Position)))
                {
                    TriggerSwitchAccount(acc);
                }
            }
        }

        private Panel BuildAccountCard(AccountEntry acc, int index, bool isActive, int y)
        {
            int cardW = GetCardWidth();
            bool hasRank = HasVisibleRank(acc);
            int cardH = hasRank ? 82 : 62;
            bool isHovered = false;
            bool isSwitchingTarget = _isSwitching &&
                string.Equals(_switchingAccountId, acc.Id, StringComparison.OrdinalIgnoreCase);
            Cursor cardCursor = !_isSwitching ? Cursors.Hand : (isSwitchingTarget ? Cursors.AppStarting : Cursors.Default);

            Panel card = new CardPanel
            {
                Tag = "account_card",
                Location = new Point(16, y),
                Size = new Size(cardW, cardH),
                BackColor = Theme.BgWindow,
                Cursor = cardCursor
            };

            card.Paint += delegate(object s, PaintEventArgs pe)
            {
                Graphics g = pe.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle r = new Rectangle(0, 0, card.Width - 1, card.Height - 1);

                if (isSwitchingTarget)
                {
                    PaintSwitchingCard(g, card, r);
                    if (hasRank)
                    {
                        DrawRankBadges(g, acc, 36, 53, Math.Max(80, card.Width - 52));
                    }
                    return;
                }

                bool isDragged = (_dragActive && _dragCurrentIndex >= 0 && _dragCurrentIndex < _accountCards.Count && _accountCards[_dragCurrentIndex] == card);
                Color bg = isDragged ? Color.FromArgb(36, 42, 58) : (isHovered ? Theme.BgSurfaceHover : Theme.BgSurface);
                Color borderCol = isDragged ? Theme.Accent : (isActive ? Theme.ActiveGreen : (isHovered ? Color.FromArgb(62, 70, 94) : Theme.Border));

                using (GraphicsPath path = Theme.RoundedRect(r, 10))
                using (SolidBrush fill = new SolidBrush(bg))
                using (Pen pen = new Pen(borderCol, (isDragged || isActive) ? 1.6f : 1f))
                {
                    g.FillPath(fill, path);
                    g.DrawPath(pen, path);
                }

                // Status indicator dot
                int dotY = (card.Height - 10) / 2;
                if (isActive)
                {
                    using (SolidBrush glow = new SolidBrush(Color.FromArgb(55, 34, 197, 94)))
                        g.FillEllipse(glow, 11, dotY - 4, 18, 18);
                }
                using (SolidBrush dot = new SolidBrush(isActive ? Theme.ActiveGreen : Color.FromArgb(71, 85, 105)))
                {
                    g.FillEllipse(dot, 15, dotY, 10, 10);
                }

                if (hasRank)
                {
                    DrawRankBadges(g, acc, 36, 53, Math.Max(80, card.Width - 52));
                }
            };

            Label lblPrimary = new Label
            {
                Text = acc.GetPrimaryTitle(),
                Font = Theme.FontBodyBold,
                ForeColor = Theme.TextPrimary,
                BackColor = Color.Transparent,
                Location = new Point(36, hasRank ? 10 : 12),
                Size = new Size(cardW - 52, 20),
                AutoEllipsis = true,
                Cursor = cardCursor
            };

            string subText = acc.GetSubTitle();
            if (isSwitchingTarget)
            {
                subText = "切り替え中...";
            }
            if (isActive)
            {
                string loginPrefix = "\u30ED\u30B0\u30A4\u30F3\u4E2D";
                subText = string.IsNullOrEmpty(subText) ? loginPrefix : (loginPrefix + " \u00B7 " + subText);
            }
            Label lblSub = new Label
            {
                Text = subText,
                Font = Theme.FontSmall,
                ForeColor = isSwitchingTarget ? Theme.Switching : (isActive ? Theme.ActiveGreen : Theme.TextMuted),
                BackColor = Color.Transparent,
                Location = new Point(36, hasRank ? 32 : 34),
                Size = new Size(cardW - 52, 18),
                AutoEllipsis = true,
                Cursor = cardCursor
            };
            if (isSwitchingTarget)
            {
                _switchingCard = card;
                _switchingSubLabel = lblSub;
            }

            card.SizeChanged += delegate
            {
                int textW = Math.Max(80, card.Width - 52);
                lblPrimary.Width = textW;
                lblSub.Width = textW;
                card.Invalidate();
            };

            MouseEventHandler onDown = delegate(object s, MouseEventArgs me)
            {
                if (me.Button == MouseButtons.Left && !_isSwitching)
                {
                    int curIdx = _accountCards.IndexOf(card);
                    if (curIdx >= 0)
                    {
                        _dragSourceIndex = curIdx;
                        _dragCurrentIndex = curIdx;
                        _dragActive = false;
                        _dragPressScreen = Cursor.Position;
                        if (_dragHoldTimer != null)
                        {
                            _dragHoldTimer.Stop();
                            _dragHoldTimer.Start();
                        }
                    }
                }
            };
            MouseEventHandler onMove = delegate(object s, MouseEventArgs me) { HandleCardMouseMove(s as Control, me); };
            MouseEventHandler onUp = delegate(object s, MouseEventArgs me) { HandleCardMouseUp(card, acc, me); };

            card.MouseDown += onDown;
            lblPrimary.MouseDown += onDown;
            lblSub.MouseDown += onDown;
            card.MouseMove += onMove;
            lblPrimary.MouseMove += onMove;
            lblSub.MouseMove += onMove;
            card.MouseUp += onUp;
            lblPrimary.MouseUp += onUp;
            lblSub.MouseUp += onUp;

            EventHandler hoverEnter = delegate { if (_isSwitching) return; isHovered = true; card.Invalidate(); };
            EventHandler hoverLeave = delegate { isHovered = false; card.Invalidate(); };
            card.MouseEnter += hoverEnter;
            lblPrimary.MouseEnter += hoverEnter;
            lblSub.MouseEnter += hoverEnter;
            card.MouseLeave += hoverLeave;

            card.Controls.Add(lblPrimary);
            card.Controls.Add(lblSub);
            return card;
        }

        // Amber "switching in progress" card: pulsing border + light sweep + breathing status dot
        private void PaintSwitchingCard(Graphics g, Panel card, Rectangle r)
        {
            Color sw = Theme.Switching;
            bool animate = _switchAnimTimer != null && _switchAnimTimer.Enabled;
            double t = (Environment.TickCount & int.MaxValue) / 1000.0;
            float pulse = animate ? (float)((Math.Sin(t * Math.PI * 2.0 / 1.4) + 1.0) / 2.0) : 1f;

            using (GraphicsPath path = Theme.RoundedRect(r, 10))
            {
                using (SolidBrush fill = new SolidBrush(Theme.Mix(Theme.BgSurface, sw, Theme.IsLightTheme ? 0.08f : 0.07f)))
                {
                    g.FillPath(fill, path);
                }

                int borderAlpha = animate ? (int)(120 + 100 * pulse) : 220;
                using (Pen pen = new Pen(Color.FromArgb(borderAlpha, sw), 1.6f))
                {
                    g.DrawPath(pen, path);
                }

                if (animate && card.Width > 0 && card.Height > 0)
                {
                    int period = Math.Max(2, card.Width * 2);
                    float offset = (float)((t / 1.6) % 1.0) * period;
                    Color bright = Theme.IsLightTheme ? sw : Theme.Mix(sw, Color.White, 0.35f);
                    using (LinearGradientBrush lg = new LinearGradientBrush(
                        new Rectangle(0, 0, period, card.Height), Color.Transparent, Color.Transparent, 0f))
                    {
                        ColorBlend cb = new ColorBlend(5);
                        cb.Colors = new Color[]
                        {
                            Color.FromArgb(0, sw), Color.FromArgb(0, sw), Color.FromArgb(255, bright),
                            Color.FromArgb(0, sw), Color.FromArgb(0, sw)
                        };
                        cb.Positions = new float[] { 0f, 0.38f, 0.5f, 0.62f, 1f };
                        lg.InterpolationColors = cb;
                        lg.WrapMode = WrapMode.Tile;
                        lg.TranslateTransform(offset - card.Width, 0f);
                        using (Pen shimmer = new Pen(lg, 2.2f))
                        {
                            g.DrawPath(shimmer, path);
                        }
                    }
                }
            }

            int dotY = (card.Height - 10) / 2;
            float glowR = 7f + 3f * pulse;
            using (SolidBrush glow = new SolidBrush(Color.FromArgb((int)(35 + 55 * pulse), sw)))
            {
                g.FillEllipse(glow, 20f - glowR, dotY + 5f - glowR, glowR * 2f, glowR * 2f);
            }
            using (SolidBrush dot = new SolidBrush(sw))
            {
                g.FillEllipse(dot, 15, dotY, 10, 10);
            }
        }

        private void StartSwitchAnimation()
        {
            if (!Theme.AnimationsEnabled()) return;
            if (_switchAnimTimer == null)
            {
                _switchAnimTimer = new System.Windows.Forms.Timer { Interval = 33 };
                _switchAnimTimer.Tick += delegate
                {
                    if (Visible && _switchingCard != null && !_switchingCard.IsDisposed)
                    {
                        _switchingCard.Invalidate();
                    }
                };
            }
            _switchAnimTimer.Start();
        }

        private void StopSwitchAnimation()
        {
            if (_switchAnimTimer != null) _switchAnimTimer.Stop();
        }
        private static Color GetRankTierColor(string rank)
        {
            if (string.IsNullOrWhiteSpace(rank)) return Theme.TextMuted;
            string r = rank.ToLowerInvariant();
            if (r.Contains("unranked")) return Color.FromArgb(100, 116, 139);
            if (r.Contains("challenger")) return Color.FromArgb(253, 224, 71);
            if (r.Contains("grandmaster")) return Color.FromArgb(248, 113, 113);
            if (r.Contains("master")) return Color.FromArgb(192, 132, 252);
            if (r.Contains("radiant")) return Color.FromArgb(254, 240, 138);
            if (r.Contains("immortal")) return Color.FromArgb(244, 63, 94);
            if (r.Contains("ascendant")) return Color.FromArgb(52, 211, 153);
            if (r.Contains("diamond")) return Color.FromArgb(96, 165, 250);
            if (r.Contains("emerald")) return Color.FromArgb(52, 211, 153);
            if (r.Contains("platinum")) return Color.FromArgb(79, 209, 197);
            if (r.Contains("gold")) return Color.FromArgb(245, 196, 81);
            if (r.Contains("silver")) return Color.FromArgb(203, 213, 225);
            if (r.Contains("bronze")) return Color.FromArgb(212, 138, 90);
            if (r.Contains("iron")) return Color.FromArgb(148, 163, 184);
            return Color.FromArgb(148, 197, 255);
        }

        private bool HasVisibleRank(AccountEntry acc)
        {
            if (acc == null) return false;
            if ((_settings == null || _settings.ShowLolRank) && !string.IsNullOrWhiteSpace(acc.LolRank)) return true;
            if ((_settings == null || _settings.ShowTftRank) && !string.IsNullOrWhiteSpace(acc.TftRank)) return true;
            if ((_settings == null || _settings.ShowValorantRank) && !string.IsNullOrWhiteSpace(acc.ValorantRank)) return true;
            return false;
        }

        private void DrawRankBadges(Graphics g, AccountEntry acc, int startX, int y, int maxWidth)
        {
            bool showLol = (_settings == null || _settings.ShowLolRank);
            bool showTft = (_settings == null || _settings.ShowTftRank);
            bool showVal = (_settings == null || _settings.ShowValorantRank);
            bool anyLol = false, anyTft = false, anyVal = false;
            foreach (AccountEntry a in _accounts)
            {
                if (showLol && !string.IsNullOrWhiteSpace(a.LolRank)) anyLol = true;
                if (showTft && !string.IsNullOrWhiteSpace(a.TftRank)) anyTft = true;
                if (showVal && !string.IsNullOrWhiteSpace(a.ValorantRank)) anyVal = true;
            }

            List<string> order = _settings != null ? _settings.GetNormalizedRankOrder() : new List<string> { "lol", "tft", "val" };
            List<string> activeKeys = new List<string>();
            foreach (string k in order)
            {
                if (k == "lol" && anyLol) activeKeys.Add(k);
                else if (k == "tft" && anyTft) activeKeys.Add(k);
                else if (k == "val" && anyVal) activeKeys.Add(k);
            }

            int colCount = activeKeys.Count;
            if (colCount == 0) return;
            int colW = colCount <= 1 ? maxWidth : (maxWidth / colCount);
            int pillW = 30, pillH = 16, gap = 6;

            Color pillBg = Theme.IsLightTheme ? Color.FromArgb(241, 245, 249) : Color.FromArgb(30, 36, 52);
            Color pillBorder = Theme.IsLightTheme ? Color.FromArgb(203, 213, 225) : Color.FromArgb(54, 63, 88);

            for (int slot = 0; slot < colCount; slot++)
            {
                string key = activeKeys[slot];
                string tag = key == "lol" ? "LoL" : (key == "tft" ? "TFT" : "VAL");
                string val = key == "lol" ? acc.LolRank : (key == "tft" ? acc.TftRank : acc.ValorantRank);
                Color tagCol = key == "lol"
                    ? (Theme.IsLightTheme ? Color.FromArgb(180, 130, 10) : Color.FromArgb(212, 175, 55))
                    : (key == "tft"
                        ? (Theme.IsLightTheme ? Color.FromArgb(2, 132, 199) : Color.FromArgb(56, 189, 248))
                        : (Theme.IsLightTheme ? Color.FromArgb(225, 29, 72) : Color.FromArgb(251, 113, 133)));

                int colX = startX + (slot * colW);
                int availColW = (slot == colCount - 1) ? (startX + maxWidth - colX) : (colW - 6);
                if (string.IsNullOrWhiteSpace(val) || availColW < pillW + 16) continue;

                Rectangle pillRect = new Rectangle(colX, y + 1, pillW, pillH);
                using (GraphicsPath path = Theme.RoundedRect(pillRect, 4))
                using (SolidBrush pbg = new SolidBrush(pillBg))
                using (Pen ppen = new Pen(pillBorder, 1f))
                {
                    g.FillPath(pbg, path);
                    g.DrawPath(ppen, path);
                }
                TextRenderer.DrawText(g, tag, Theme.FontBadge, pillRect, tagCol,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

                int textX = colX + pillW + gap;
                int textW = availColW - pillW - gap;
                if (textW > 8)
                {
                    Color tierCol = GetRankTierColor(val);
                    if (Theme.IsLightTheme)
                    {
                        tierCol = Color.FromArgb(
                            Math.Max(0, (int)(tierCol.R * 0.72)),
                            Math.Max(0, (int)(tierCol.G * 0.72)),
                            Math.Max(0, (int)(tierCol.B * 0.72)));
                    }
                    TextRenderer.DrawText(g, val, Theme.FontSmall, new Rectangle(textX, y, textW, 18), tierCol,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
                }
            }
        }
        private void ShowAccountContextMenu(AccountEntry acc, int index, Control anchor)
        {
            ContextMenuStrip cms = Theme.CreateModernContextMenu();
            cms.Items.Add(MakeMenuItem("編集...", false, delegate { OpenAddAccountDialog(acc); }));
            cms.Items.Add(MakeMenuItem("現在のセッションを上書き保存", false, delegate
            {
                if (RiotService.SnapshotCurrentSession(acc.Id, _settings))
                {
                    acc.HasSavedSession = true;
                    string id = RiotService.GetCurrentLoggedInRiotId();
                    if (!string.IsNullOrEmpty(id)) acc.RiotId = id;
                    SaveAccountsSafe(true);
                    RefreshList();
                    if (_showBalloon != null) _showBalloon("Riot Akakiri", acc.GetPrimaryTitle() + " のセッションを更新しました。", ToolTipIcon.Info);
                }
                else
                {
                    _suppressDeactivate = true;
                    try
                    {
                        ModernDialog.Show(this,
                            "保存できるログインセッションが見つかりませんでした。\nRiot Client で「ログイン状態を維持する」にチェックを入れてログインしてからお試しください。",
                            "保存失敗", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                    finally { _suppressDeactivate = false; }
                }
            }));
            cms.Items.Add(new ToolStripSeparator());
            if (index > 0)
            {
                cms.Items.Add(MakeMenuItem("上へ移動", false, delegate
                {
                    _accounts.RemoveAt(index);
                    _accounts.Insert(index - 1, acc);
                    SaveAccountsSafe(true);
                    RefreshList();
                }));
            }
            if (index < _accounts.Count - 1)
            {
                cms.Items.Add(MakeMenuItem("下へ移動", false, delegate
                {
                    _accounts.RemoveAt(index);
                    _accounts.Insert(index + 1, acc);
                    SaveAccountsSafe(true);
                    RefreshList();
                }));
            }
            cms.Items.Add(new ToolStripSeparator());
            cms.Items.Add(MakeMenuItem("削除", true, delegate
            {
                _suppressDeactivate = true;
                try
                {
                    DialogResult dr = ModernDialog.Show(
                        this,
                        acc.GetPrimaryTitle() + " を一覧から削除しますか？",
                        "アカウント削除",
                        MessageBoxButtons.YesNo,
                        MessageBoxIcon.Question);
                    if (dr == DialogResult.Yes)
                    {
                        CryptoStore.DeleteSession(acc.Id);
                        _accounts.Remove(acc);
                        SaveAccountsSafe(true);
                        RefreshList();
                        AdjustHeight();
                    }
                }
                finally { _suppressDeactivate = false; }
            }));

            _suppressDeactivate = true;
            cms.Closed += delegate { _suppressDeactivate = false; };
            if (anchor != null) cms.Show(anchor, new Point(0, anchor.Height + 4)); else cms.Show(Cursor.Position);
        }

        private ToolStripMenuItem MakeMenuItem(string text, bool isDanger, EventHandler onClick)
        {
            ToolStripMenuItem item = new ToolStripMenuItem(text);
            item.Padding = new Padding(0, 4, 10, 4);
            if (isDanger) item.Tag = "danger";
            item.Click += onClick;
            return item;
        }

        public void TriggerSwitchAccount(AccountEntry acc)
        {
            if (_isSwitching) return;

            string liveRiotId = RiotService.GetCurrentLoggedInRiotId();
            if (!string.IsNullOrEmpty(liveRiotId))
            {
                _detectedRiotId = liveRiotId;
            }
            bool isSameAccountLaunch = RiotService.CanLaunchWithoutSwitching(acc, liveRiotId);

            if (!isSameAccountLaunch && _settings.ConfirmInGame)
            {
                GameStateCheckResult check = RiotService.CheckActiveGameState(_settings);
                if (check.IsBusy)
                {
                    _suppressDeactivate = true;
                    try
                    {
                        DialogResult dr = ModernDialog.Show(
                            this,
                            check.Reason + "\n\n今アカウントを切り替えるとゲームが強制終了されます。\n本当に " + acc.GetPrimaryTitle() + " へ切り替えますか？",
                            "試合中・マッチング中の確認",
                            MessageBoxButtons.YesNo,
                            MessageBoxIcon.Warning,
                            MessageBoxDefaultButton.Button2);
                        if (dr != DialogResult.Yes) return;
                    }
                    finally { _suppressDeactivate = false; }
                }
            }

            _isSwitching = true;
            if (isSameAccountLaunch)
            {
                _switchingAccountId = "";
                GameOption game = GameOption.FindById(_settings != null ? _settings.LaunchGameId : "none");
                ShowStatusBanner((game != null && !string.IsNullOrEmpty(game.LaunchProduct))
                    ? (game.Label + " を起動中...")
                    : "Riot Client を起動中...");
            }
            else
            {
                _switchingAccountId = acc.Id;
                StartSwitchAnimation();
                RefreshList();
                ShowStatusBanner("切り替え準備中...");
            }

            Thread worker = new Thread(delegate()
            {
                SwitchResult res = isSameAccountLaunch
                    ? RiotService.LaunchGameForCurrentAccount(acc, _settings, liveRiotId, UpdateStatusBannerSafe)
                    : RiotService.SwitchToAccount(acc, _accounts, _settings, UpdateStatusBannerSafe, delegate { return false; });
                if (IsDisposed) return;
                BeginInvoke((Action)delegate
                {
                    _isSwitching = false;
                    _switchingAccountId = "";
                    StopSwitchAnimation();
                    HideStatusBanner();

                    if (res.Success)
                    {
                        _settings.LastActiveAccountId = acc.Id;
                        // If the Riot ID could not be detected yet, clear the stale (previous account) ID
                        // so the card falls back to LastActiveAccountId instead of re-highlighting the old account.
                        _detectedRiotId = !string.IsNullOrEmpty(res.DetectedRiotId) ? res.DetectedRiotId : "";
                        SaveAccountsSafe(true);
                        CryptoStore.SaveSettings(_settings);
                        RefreshList();
                        if (_showBalloon != null) _showBalloon("Riot Akakiri", res.Message, ToolTipIcon.Info);

                        if (isSameAccountLaunch && !string.IsNullOrEmpty(res.Message))
                        {
                            ShowStatusBanner(res.Message);
                            System.Windows.Forms.Timer hideTimer = new System.Windows.Forms.Timer { Interval = 2400 };
                            hideTimer.Tick += delegate
                            {
                                hideTimer.Stop();
                                hideTimer.Dispose();
                                if (!IsDisposed && !_isSwitching && !_isFetchingRanks && !_isUpdating)
                                {
                                    HideStatusBanner();
                                }
                            };
                            hideTimer.Start();
                        }
                    }
                    else
                    {
                        RefreshList();
                    }

                    if (!res.Success && !res.Cancelled)
                    {
                        _suppressDeactivate = true;
                        try { ModernDialog.Show(this, res.Message, isSameAccountLaunch ? "起動エラー" : "切り替えエラー", MessageBoxButtons.OK, MessageBoxIcon.Error); }
                        finally { _suppressDeactivate = false; }
                    }
                });
            });
            worker.IsBackground = true;
            worker.Start();
        }

        public void OpenAddAccountDialog(AccountEntry editing)
        {
            _suppressDeactivate = true;
            try
            {
                using (AddAccountForm dlg = new AddAccountForm(_settings, _accounts, editing))
                {
                    if (dlg.ShowDialog(this) == DialogResult.OK && dlg.ResultAccount != null)
                    {
                        if (editing == null)
                        {
                            _accounts.Add(dlg.ResultAccount);
                            if (dlg.ResultAccount.HasSavedSession)
                            {
                                _settings.LastActiveAccountId = dlg.ResultAccount.Id;
                                CryptoStore.SaveSettings(_settings);
                            }
                        }
                        SaveAccountsSafe(true);
                        _detectedRiotId = RiotService.GetCurrentLoggedInRiotId();
                        RefreshList();
                        AdjustHeight();
                    }
                }
            }
            finally { _suppressDeactivate = false; }
        }

        public void OpenSettingsDialog()
        {
            if (!Visible)
            {
                ShowCentered();
            }
            ShowSettingsView();
        }

        private void ToggleSettingsView()
        {
            if (_isSettingsView) CancelSettingsChanges();
            else ShowSettingsView();
        }

        private void MarkSettingsDirty()
        {
            _settingsDirty = true;
            if (_settingsActionBar != null && _isSettingsView)
            {
                _settingsActionBar.BackColor = Theme.BgElevated;
                if (_lblUnsaved != null) _lblUnsaved.ForeColor = Theme.Accent;
                _settingsActionBar.Visible = true;
                _settingsActionBar.Invalidate(true);
            }
        }

        private void CancelSettingsChanges()
        {
            if (_settingsDirty)
            {
                _settings.ThemeMode = _origThemeMode;
                _settings.GameOrder = _origGameOrder != null ? new List<string>(_origGameOrder) : new List<string>();
                _settings.RankOrder = _origRankOrder != null ? new List<string>(_origRankOrder) : new List<string> { "lol", "tft", "val" };
                Theme.ApplyTheme(_settings.ThemeMode);
                ApplyCurrentThemeToUi();
            }
            _settingsDirty = false;
            if (_settingsActionBar != null) _settingsActionBar.Visible = false;
            CloseSettingsView();
        }

        private void ShowSettingsView()
        {
            _origThemeMode = string.IsNullOrWhiteSpace(_settings.ThemeMode) ? "black" : _settings.ThemeMode;
            _origGameOrder = _settings.GameOrder != null ? new List<string>(_settings.GameOrder) : new List<string>();
            _origRankOrder = _settings.RankOrder != null ? new List<string>(_settings.RankOrder) : new List<string> { "lol", "tft", "val" };
            _settingsDirty = false;
            if (_settingsActionBar != null) _settingsActionBar.Visible = false;
            _isSettingsView = true;
            _lblHeaderTitle.Text = "\u8A2D\u5B9A";
            _btnSettings.GlyphType = "back";
            _btnSettings.Invalidate();
            _btnAdd.Visible = false; _btnRefreshRanks.Visible = false; _listPanel.Visible = false; _gameBarPanel.Visible = false; if (_updateBarPanel != null) _updateBarPanel.Visible = false; _settingsPanel.Visible = true;
            BuildInlineSettingsPanel(0);
            AdjustHeight();
        }
        private void CloseSettingsView()
        {
            _isSettingsView = false; _settingsDirty = false;
            if (_settingsActionBar != null) _settingsActionBar.Visible = false;
            _lblHeaderTitle.Text = "Riot Akakiri";
            _btnSettings.GlyphType = "gear"; _btnSettings.Invalidate();
            _btnAdd.Visible = true; _btnRefreshRanks.Visible = true; _settingsPanel.Visible = false; _listPanel.Visible = true; if (_updateBarPanel != null) _updateBarPanel.Visible = _updateBarShown;
            RefreshGameBar(); RefreshList(); AdjustHeight();
        }
        private void ApplyCurrentThemeToUi()
        {
            BackColor = Theme.BgWindow;
            ForeColor = Theme.TextPrimary;
            if (_listPanel != null) _listPanel.BackColor = Theme.BgWindow;
            if (_settingsPanel != null) _settingsPanel.BackColor = Theme.BgWindow;
            if (_gameBarPanel != null) _gameBarPanel.BackColor = Theme.BgElevated;
            if (_updateBarPanel != null) _updateBarPanel.BackColor = Theme.ActiveGreenBg;
            if (_lblUpdateText != null) _lblUpdateText.ForeColor = Theme.TextPrimary;
            if (_lblHeaderTitle != null) _lblHeaderTitle.ForeColor = Theme.TextPrimary;
            if (_lblFooterGame != null) _lblFooterGame.ForeColor = Theme.TextMuted;
            if (_settingsActionBar != null) _settingsActionBar.BackColor = Theme.BgElevated;
            if (_lblUnsaved != null) _lblUnsaved.ForeColor = Theme.Accent;
            Theme.RefreshScrollBarTheme(_listPanel);
            Theme.RefreshScrollBarTheme(_settingsPanel);
            foreach (Control c in Controls)
            {
                if (c != _listPanel && c != _settingsPanel && c != _gameBarPanel && c != _updateBarPanel && c != _lblStatus)
                {
                    c.BackColor = (c.Dock == DockStyle.Bottom) ? Theme.BgElevated : Theme.BgWindow;
                    foreach (Control ch in c.Controls)
                    {
                        if (ch is Label && ch != _lblHeaderTitle)
                        {
                            ch.ForeColor = Theme.TextMuted;
                        }
                    }
                }
            }
            RefreshGameBar();
            RefreshList();
            Invalidate(true);
        }

        private class ThemeChoice
        {
            public string Id;
            public string Label;
            public ThemeChoice(string id, string label) { Id = id; Label = label; }
            public override string ToString() { return Label; }
        }

        private void BuildInlineSettingsPanel(int preserveScrollY = -1)
        {
            int currentScrollY = BeginScrollPanelRebuild(_settingsPanel);
            int savedScrollY = preserveScrollY >= 0 ? preserveScrollY : currentScrollY;
            _settingsPanel.BackColor = Theme.BgWindow;

            int cw = Math.Max(260, (_settingsPanel.ClientSize.Width > 100 ? _settingsPanel.ClientSize.Width : Width) - 36);
            int y = 14;

            Func<string, Label> addSection = delegate(string title)
            {
                Label lbl = new Label
                {
                    Tag = "settings_full",
                    Text = title,
                    Font = Theme.FontSubtitle,
                    ForeColor = Theme.TextSecondary,
                    BackColor = Color.Transparent,
                    Location = new Point(16, y),
                    Size = new Size(cw, 20)
                };
                _settingsPanel.Controls.Add(lbl);
                y += 24;
                return lbl;
            };

            // 0. Theme color selector
            addSection("\u30C6\u30FC\u30DE\u30AB\u30E9\u30FC");
            ModernDropdown selTheme = new ModernDropdown
            {
                Tag = "settings_full",
                Location = new Point(16, y),
                Size = new Size(cw, 34)
            };
            ThemeChoice[] themes = new ThemeChoice[]
            {
                new ThemeChoice("black", "Black Theme (\u30C0\u30FC\u30AF)"),
                new ThemeChoice("white", "White Theme (\u30E9\u30A4\u30C8)"),
                new ThemeChoice("pop", "Pop Theme (\u30DD\u30C3\u30D7)"),
                new ThemeChoice("color", "Color Theme (\u30AB\u30E9\u30FC)")
            };
            string curTheme = string.IsNullOrWhiteSpace(_settings.ThemeMode) ? "black" : _settings.ThemeMode.Trim().ToLowerInvariant();
            int selThemeIdx = 0;
            for (int i = 0; i < themes.Length; i++)
            {
                selTheme.Items.Add(themes[i]);
                if (themes[i].Id == curTheme) selThemeIdx = i;
            }
            selTheme.SelectedIndex = selThemeIdx;
            selTheme.SelectedIndexChanged += delegate
            {
                ThemeChoice tc = selTheme.SelectedItem as ThemeChoice;
                if (tc != null)
                {
                    _settings.ThemeMode = tc.Id;
                    Theme.ApplyTheme(tc.Id);
                    ApplyCurrentThemeToUi();
                    MarkSettingsDirty(); BuildInlineSettingsPanel();
                }
            };
            _settingsPanel.Controls.Add(selTheme);
            y += 44;

            // 1. Game bar visibility & ordering
            addSection("\u8D77\u52D5\u30B2\u30FC\u30E0\u30D0\u30FC (\u8868\u793A / \u9806\u756A)");
            ModernToggle chkShowGameBar = new ModernToggle
            {
                Tag = "settings_full",
                Text = "\u4E0A\u90E8\u306B\u30A4\u30F3\u30B9\u30C8\u30FC\u30EB\u6E08\u307F\u30B2\u30FC\u30E0\u30D0\u30FC\u3092\u8868\u793A",
                Checked = _settings.ShowGameBar,
                Location = new Point(16, y),
                Size = new Size(cw, 28)
            };
            _settingsPanel.Controls.Add(chkShowGameBar);
            y += 32;

            Dictionary<string, ModernToggle> gameToggles = new Dictionary<string, ModernToggle>(StringComparer.OrdinalIgnoreCase);
            List<GameOption> installed = _settings.SortGames(RiotService.GetInstalledGames(_settings));
            List<string> curGameOrder = new List<string>();
            foreach (GameOption g in installed) curGameOrder.Add(g.Id);

            for (int i = 0; i < installed.Count; i++)
            {
                GameOption opt = installed[i];
                int rowIdx = i;
                ModernToggle gt = new ModernToggle
                {
                    Tag = "settings_order_toggle",
                    Text = opt.Label,
                    Checked = !_settings.IsGameHidden(opt.Id),
                    Enabled = _settings.ShowGameBar,
                    Location = new Point(28, y),
                    Size = new Size(Math.Max(140, cw - 72), 26)
                };
                gt.CheckedChanged += delegate { MarkSettingsDirty(); }; gameToggles[opt.Id] = gt;
                _settingsPanel.Controls.Add(gt);

                ModernButton btnUp = new ModernButton
                {
                    Tag = "settings_order_up",
                    Text = "\u25B2",
                    Font = Theme.FontBadge,
                    CornerRadius = 5,
                    Enabled = (rowIdx > 0),
                    Location = new Point(16 + cw - 54, y + 2),
                    Size = new Size(24, 22)
                };
                btnUp.Click += delegate
                {
                    if (rowIdx <= 0) return;
                    string tmp = curGameOrder[rowIdx - 1];
                    curGameOrder[rowIdx - 1] = curGameOrder[rowIdx];
                    curGameOrder[rowIdx] = tmp;
                    _settings.GameOrder = new List<string>(curGameOrder);
                    RefreshGameBar();
                    MarkSettingsDirty(); BuildInlineSettingsPanel();
                };
                _settingsPanel.Controls.Add(btnUp);

                ModernButton btnDown = new ModernButton
                {
                    Tag = "settings_order_down",
                    Text = "\u25BC",
                    Font = Theme.FontBadge,
                    CornerRadius = 5,
                    Enabled = (rowIdx < installed.Count - 1),
                    Location = new Point(16 + cw - 26, y + 2),
                    Size = new Size(24, 22)
                };
                btnDown.Click += delegate
                {
                    if (rowIdx >= curGameOrder.Count - 1) return;
                    string tmp = curGameOrder[rowIdx + 1];
                    curGameOrder[rowIdx + 1] = curGameOrder[rowIdx];
                    curGameOrder[rowIdx] = tmp;
                    _settings.GameOrder = new List<string>(curGameOrder);
                    RefreshGameBar();
                    MarkSettingsDirty(); BuildInlineSettingsPanel();
                };
                _settingsPanel.Controls.Add(btnDown);

                y += 28;
            }
            chkShowGameBar.CheckedChanged += delegate { MarkSettingsDirty(); }; chkShowGameBar.CheckedChanged += delegate
            {
                foreach (ModernToggle t in gameToggles.Values) t.Enabled = chkShowGameBar.Checked;
            };
            y += 10;

            // 2. Default auto-launch game (ModernDropdown - no wheel misfire)
            addSection("\u5207\u308A\u66FF\u3048\u5F8C\u306E\u81EA\u52D5\u8D77\u52D5");
            ModernDropdown selGame = new ModernDropdown
            {
                Tag = "settings_full",
                Location = new Point(16, y),
                Size = new Size(cw, 34)
            };
            int selGameIdx = 0;
            for (int i = 0; i < installed.Count; i++)
            {
                selGame.Items.Add(installed[i]);
                if (string.Equals(installed[i].Id, _settings.LaunchGameId, StringComparison.OrdinalIgnoreCase))
                    selGameIdx = i;
            }
            if (selGame.Items.Count > 0) selGame.SelectedIndex = selGameIdx; selGame.SelectedIndexChanged += delegate { MarkSettingsDirty(); };
            _settingsPanel.Controls.Add(selGame);
            y += 44;

            // 3. Rank lookup settings
            addSection("\u30E9\u30F3\u30AF\u60C5\u5831\u53D6\u5F97");
            Label lblReg = new Label
            {
                Text = "\u30EA\u30FC\u30B8\u30E7\u30F3",
                Font = Theme.FontSmall,
                ForeColor = Theme.TextMuted,
                BackColor = Color.Transparent,
                Location = new Point(16, y + 8),
                Size = new Size(76, 18)
            };
            _settingsPanel.Controls.Add(lblReg);

            ModernDropdown selRegion = new ModernDropdown
            {
                Tag = "settings_region",
                Location = new Point(96, y),
                Size = new Size(Math.Max(120, cw - 80), 34)
            };
            string[] regions = new[] { "JP", "KR", "NA", "EUW", "EUNE", "OCE", "TW", "SG", "VN", "BR", "LAN", "LAS", "TR", "RU" };
            int selRegIdx = 0;
            string curReg = string.IsNullOrWhiteSpace(_settings.RankRegion) ? "JP" : _settings.RankRegion.Trim().ToUpperInvariant();
            for (int i = 0; i < regions.Length; i++)
            {
                selRegion.Items.Add(regions[i]);
                if (regions[i] == curReg) selRegIdx = i;
            }
            selRegion.SelectedIndex = selRegIdx; selRegion.SelectedIndexChanged += delegate { MarkSettingsDirty(); };
            _settingsPanel.Controls.Add(selRegion);
            y += 42;

            Label lblValKey = new Label
            {
                Tag = "settings_full",
                Text = "VALORANT API\u30AD\u30FC (\u4EFB\u610F\u30FBHenrikDev / \u7A7A\u6B04\u3067\u3082LoL\u30FBTFT\u306F\u53D6\u5F97\u53EF)",
                Font = Theme.FontSmall,
                ForeColor = Theme.TextMuted,
                BackColor = Color.Transparent,
                Location = new Point(16, y),
                Size = new Size(cw, 18),
                AutoEllipsis = true
            };
            _settingsPanel.Controls.Add(lblValKey);
            y += 20;

            ModernTextBox txtHenrikKey = new ModernTextBox
            {
                Tag = "settings_full",
                Text = _settings.HenrikApiKey ?? "",
                UseSystemPasswordChar = true,
                Location = new Point(16, y),
                Size = new Size(cw, 34)
            };
            txtHenrikKey.TextChanged += delegate { MarkSettingsDirty(); }; _settingsPanel.Controls.Add(txtHenrikKey);
            y += 42;

            Label lblRankVis = new Label
            {
                Tag = "settings_full",
                Text = "\u30AB\u30FC\u30C9\u306B\u8868\u793A\u3059\u308B\u30E9\u30F3\u30AF (\u8868\u793A / \u9806\u756A)",
                Font = Theme.FontSmall,
                ForeColor = Theme.TextMuted,
                BackColor = Color.Transparent,
                Location = new Point(16, y),
                Size = new Size(cw, 18)
            };
            _settingsPanel.Controls.Add(lblRankVis);
            y += 22;

            List<string> curRankOrder = _settings.GetNormalizedRankOrder();
            Dictionary<string, ModernToggle> rankToggles = new Dictionary<string, ModernToggle>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < curRankOrder.Count; i++)
            {
                string rk = curRankOrder[i];
                int rIdx = i;
                string rLabel = rk == "lol" ? "LoL \u30E9\u30F3\u30AF\u3092\u8868\u793A"
                    : (rk == "tft" ? "TFT \u30E9\u30F3\u30AF\u3092\u8868\u793A" : "VALORANT \u30E9\u30F3\u30AF\u3092\u8868\u793A");
                bool rChecked = rk == "lol" ? _settings.ShowLolRank : (rk == "tft" ? _settings.ShowTftRank : _settings.ShowValorantRank);

                ModernToggle rt = new ModernToggle
                {
                    Tag = "settings_order_toggle",
                    Text = rLabel,
                    Checked = rChecked,
                    Location = new Point(28, y),
                    Size = new Size(Math.Max(140, cw - 72), 26)
                };
                rt.CheckedChanged += delegate { MarkSettingsDirty(); }; rankToggles[rk] = rt;
                _settingsPanel.Controls.Add(rt);

                ModernButton btnRUp = new ModernButton
                {
                    Tag = "settings_order_up",
                    Text = "\u25B2",
                    Font = Theme.FontBadge,
                    CornerRadius = 5,
                    Enabled = (rIdx > 0),
                    Location = new Point(16 + cw - 54, y + 2),
                    Size = new Size(24, 22)
                };
                btnRUp.Click += delegate
                {
                    if (rIdx <= 0) return;
                    string tmp = curRankOrder[rIdx - 1];
                    curRankOrder[rIdx - 1] = curRankOrder[rIdx];
                    curRankOrder[rIdx] = tmp;
                    _settings.RankOrder = new List<string>(curRankOrder);
                    RefreshList();
                    MarkSettingsDirty(); BuildInlineSettingsPanel();
                };
                _settingsPanel.Controls.Add(btnRUp);

                ModernButton btnRDown = new ModernButton
                {
                    Tag = "settings_order_down",
                    Text = "\u25BC",
                    Font = Theme.FontBadge,
                    CornerRadius = 5,
                    Enabled = (rIdx < curRankOrder.Count - 1),
                    Location = new Point(16 + cw - 26, y + 2),
                    Size = new Size(24, 22)
                };
                btnRDown.Click += delegate
                {
                    if (rIdx >= curRankOrder.Count - 1) return;
                    string tmp = curRankOrder[rIdx + 1];
                    curRankOrder[rIdx + 1] = curRankOrder[rIdx];
                    curRankOrder[rIdx] = tmp;
                    _settings.RankOrder = new List<string>(curRankOrder);
                    RefreshList();
                    MarkSettingsDirty(); BuildInlineSettingsPanel();
                };
                _settingsPanel.Controls.Add(btnRDown);

                y += 28;
            }
            y += 10;

            // 4. General toggles
            addSection("\u4E00\u822C");
            ModernToggle chkConfirmInGame = new ModernToggle
            {
                Tag = "settings_full",
                Text = "\u8A66\u5408\u4E2D\u30FB\u30DE\u30C3\u30C1\u30F3\u30B0\u4E2D\u306E\u5207\u308A\u66FF\u3048\u524D\u306B\u78BA\u8A8D\u3059\u308B",
                Checked = _settings.ConfirmInGame,
                Location = new Point(16, y),
                Size = new Size(cw, 28)
            };
            chkConfirmInGame.CheckedChanged += delegate { MarkSettingsDirty(); }; _settingsPanel.Controls.Add(chkConfirmInGame);
            y += 32;

            ModernToggle chkAutoStart = new ModernToggle
            {
                Tag = "settings_full",
                Text = "Windows \u8D77\u52D5\u6642\u306B\u81EA\u52D5\u8D77\u52D5\u3059\u308B",
                Checked = _settings.StartWithWindows,
                Location = new Point(16, y),
                Size = new Size(cw, 28)
            };
            chkAutoStart.CheckedChanged += delegate { MarkSettingsDirty(); }; _settingsPanel.Controls.Add(chkAutoStart);
            y += 32;

            ModernToggle chkAutoUpdate = new ModernToggle
            {
                Tag = "settings_full",
                Text = "起動時にアップデートを自動確認する",
                Checked = _settings.AutoCheckUpdates,
                Location = new Point(16, y),
                Size = new Size(cw, 28)
            };
            chkAutoUpdate.CheckedChanged += delegate { MarkSettingsDirty(); };
            _settingsPanel.Controls.Add(chkAutoUpdate);
            y += 38;

            // 5. Riot Client path
            addSection("RiotClientServices.exe \u30D1\u30B9\uFF08\u7A7A\u6B04\u3067\u81EA\u52D5\u691C\u51FA\uFF09");
            ModernTextBox txtRiotPath = new ModernTextBox
            {
                Tag = "settings_path",
                Text = _settings.RiotClientPath ?? "",
                Location = new Point(16, y),
                Size = new Size(Math.Max(140, cw - 72), 34)
            };
            txtRiotPath.TextChanged += delegate { MarkSettingsDirty(); }; _settingsPanel.Controls.Add(txtRiotPath);

            ModernButton btnBrowse = new ModernButton
            {
                Tag = "settings_browse",
                Text = "\u53C2\u7167",
                Font = Theme.FontSmall,
                CornerRadius = 7,
                Location = new Point(16 + txtRiotPath.Width + 8, y + 1),
                Size = new Size(64, 32)
            };
            btnBrowse.Click += delegate
            {
                using (OpenFileDialog ofd = new OpenFileDialog())
                {
                    ofd.Filter = "RiotClientServices.exe|RiotClientServices.exe|\u5B9F\u884C\u30D5\u30A1\u30A4\u30EB (*.exe)|*.exe";
                    ofd.Title = "RiotClientServices.exe \u3092\u9078\u629E";
                    if (ofd.ShowDialog(this) == DialogResult.OK)
                    {
                        txtRiotPath.Text = ofd.FileName;
                    }
                }
            };
            _settingsPanel.Controls.Add(btnBrowse);
            y += 44;

            // Folder links
            ModernButton btnDataDir = new ModernButton
            {
                Text = "\u30C7\u30FC\u30BF\u30D5\u30A9\u30EB\u30C0\u3092\u958B\u304F",
                Font = Theme.FontSmall,
                CornerRadius = 6,
                Location = new Point(16, y),
                Size = new Size(134, 28)
            };
            btnDataDir.Click += delegate { try { Process.Start("explorer.exe", Logger.AppDataDir); } catch { } };
            _settingsPanel.Controls.Add(btnDataDir);

            ModernButton btnLogDir = new ModernButton
            {
                Text = "\u30ED\u30B0\u30D5\u30A9\u30EB\u30C0\u3092\u958B\u304F",
                Font = Theme.FontSmall,
                CornerRadius = 6,
                Location = new Point(158, y),
                Size = new Size(124, 28)
            };
            btnLogDir.Click += delegate { try { Process.Start("explorer.exe", Logger.LogDir); } catch { } };
            _settingsPanel.Controls.Add(btnLogDir);
            y += 36;

            ModernButton btnCheckUpdate = new ModernButton
            {
                Text = "アップデートを確認",
                Font = Theme.FontSmall,
                CornerRadius = 6,
                Location = new Point(16, y),
                Size = new Size(148, 28)
            };
            btnCheckUpdate.Click += delegate { TriggerManualUpdateCheck(); };
            _settingsPanel.Controls.Add(btnCheckUpdate);
            y += 40;

            // Save action invoked by footer action bar
            _saveSettingsAction = delegate
            {
                ThemeChoice tc = selTheme.SelectedItem as ThemeChoice;
                if (tc != null) _settings.ThemeMode = tc.Id;
                GameOption selected = selGame.SelectedItem as GameOption;
                if (selected != null) _settings.LaunchGameId = selected.Id;
                _settings.ShowGameBar = chkShowGameBar.Checked;
                _settings.GameOrder = new List<string>(curGameOrder);

                List<string> hidden = new List<string>();
                foreach (KeyValuePair<string, ModernToggle> kv in gameToggles)
                {
                    if (!kv.Value.Checked) hidden.Add(kv.Key);
                }
                _settings.HiddenGameIds = hidden;

                if (selRegion.SelectedItem != null) _settings.RankRegion = selRegion.SelectedItem.ToString();
                _settings.HenrikApiKey = txtHenrikKey.Text.Trim();
                if (rankToggles.ContainsKey("lol")) _settings.ShowLolRank = rankToggles["lol"].Checked;
                if (rankToggles.ContainsKey("tft")) _settings.ShowTftRank = rankToggles["tft"].Checked;
                if (rankToggles.ContainsKey("val")) _settings.ShowValorantRank = rankToggles["val"].Checked;
                _settings.RankOrder = new List<string>(curRankOrder);
                _settings.ConfirmInGame = chkConfirmInGame.Checked;
                _settings.StartWithWindows = chkAutoStart.Checked;
                _settings.AutoCheckUpdates = chkAutoUpdate.Checked;
                _settings.RiotClientPath = txtRiotPath.Text.Trim();

                CryptoStore.SaveSettings(_settings);
                Theme.ApplyTheme(_settings.ThemeMode);
                ApplyCurrentThemeToUi();
                CloseSettingsView();
            };
            

            Label lblVerFoot = new Label
            {
                Text = "Riot Akakiri v" + UpdateService.GetCurrentVersionString(),
                Font = Theme.FontSmall,
                ForeColor = Theme.TextMuted,
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(16, y)
            };
            _settingsPanel.Controls.Add(lblVerFoot);

            EndScrollPanelRebuild(_settingsPanel, savedScrollY, LayoutInlineSettingsControls);
        }

        private void LayoutInlineSettingsControls()
        {
            if (_settingsPanel == null || _settingsPanel.Controls.Count == 0) return;
            int cw = Math.Max(260, _settingsPanel.ClientSize.Width - 32);
            _settingsPanel.SuspendLayout();
            foreach (Control c in _settingsPanel.Controls)
            {
                string tag = c.Tag as string;
                if (tag == "settings_full") c.Width = cw;
                else if (tag == "settings_indent") c.Width = Math.Max(200, cw - 12);
                else if (tag == "settings_order_toggle") c.Width = Math.Max(140, cw - 72);
                else if (tag == "settings_order_up") c.Left = 16 + cw - 54;
                else if (tag == "settings_order_down") c.Left = 16 + cw - 26;
                else if (tag == "settings_region") c.Width = Math.Max(120, cw - 80);
                else if (tag == "settings_path") c.Width = Math.Max(140, cw - 72);
                else if (tag == "settings_browse") c.Left = 16 + Math.Max(140, cw - 72) + 8;
                else if (tag == "settings_back") c.Left = 16 + cw - 178;
                else if (tag == "settings_save") c.Left = 16 + cw - 90;
            }
            _settingsPanel.ResumeLayout();
        }
        public void TriggerFetchAllRanks()
        {
            if (_isFetchingRanks || _isSwitching) return;
            if (_accounts == null || _accounts.Count == 0)
            {
                ModernDialog.Show(this, "ランクを取得するアカウントが登録されていません。", "ランク取得", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            _isFetchingRanks = true;
            _btnRefreshRanks.Enabled = false;
            List<AccountEntry> snapshot = new List<AccountEntry>(_accounts);
            ShowStatusBanner("ランク情報を取得中... (0/" + snapshot.Count + ")");

            Thread worker = new Thread(delegate()
            {
                int done = 0;
                int updated = 0;
                foreach (AccountEntry acc in snapshot)
                {
                    done++;
                    string title = acc.GetPrimaryTitle();
                    UpdateStatusBannerSafe(string.Format("ランク取得中 ({0}/{1}): {2}", done, snapshot.Count, title));

                    if (RankService.FetchAccountRanks(acc, _settings))
                    {
                        updated++;
                        if (!IsDisposed)
                        {
                            try
                            {
                                BeginInvoke((Action)delegate
                                {
                                    SaveAccountsSafe(false);
                                    if (!_isSettingsView)
                                    {
                                        RefreshList();
                                        AdjustHeight();
                                    }
                                });
                            }
                            catch { }
                        }
                    }
                }

                if (IsDisposed) return;
                BeginInvoke((Action)delegate
                {
                    _isFetchingRanks = false;
                    _btnRefreshRanks.Enabled = true;
                    SaveAccountsSafe(false);
                    if (!_isSettingsView)
                    {
                        RefreshList();
                        AdjustHeight();
                    }
                    ShowStatusBanner(string.Format("ランク情報を更新しました ({0}/{1})", updated, snapshot.Count));
                    System.Windows.Forms.Timer hideTimer = new System.Windows.Forms.Timer { Interval = 2600 };
                    hideTimer.Tick += delegate
                    {
                        hideTimer.Stop();
                        hideTimer.Dispose();
                        if (!IsDisposed && !_isSwitching && !_isFetchingRanks)
                        {
                            HideStatusBanner();
                        }
                    };
                    hideTimer.Start();
                });
            });
            worker.IsBackground = true;
            worker.Start();
        }

        private void ShowUpdateBanner(UpdateInfo info)
        {
            if (info == null || !info.IsUpdateAvailable || _updateBarPanel == null) return;
            _availableUpdate = info;
            _updateBarShown = true;
            _lblUpdateText.Text = "新しいバージョン v" + info.LatestVersion + " が利用可能です";
            _updateBarPanel.Visible = !_isSettingsView;
            AdjustHeight();
        }

        private void HideUpdateBanner()
        {
            _updateBarShown = false;
            if (_updateBarPanel != null)
            {
                _updateBarPanel.Visible = false;
            }
            AdjustHeight();
        }

        public void TriggerManualUpdateCheck()
        {
            CheckForUpdatesAsync(true);
        }

        private void CheckForUpdatesAsync(bool isManual)
        {
            if (_isCheckingUpdate || _isUpdating) return;
            _isCheckingUpdate = true;
            if (isManual)
            {
                ShowStatusBanner("アップデートを確認中...");
            }

            Thread worker = new Thread(delegate()
            {
                UpdateCheckResult res = UpdateService.CheckForUpdate();
                if (IsDisposed) return;
                try
                {
                    BeginInvoke((Action)delegate
                    {
                        _isCheckingUpdate = false;
                        if (isManual && !_isUpdating && !_isSwitching)
                        {
                            HideStatusBanner();
                        }

                        if (res != null && res.Success && res.Update != null && res.Update.IsUpdateAvailable)
                        {
                            ShowUpdateBanner(res.Update);
                            if (isManual)
                            {
                                PromptAndApplyUpdate(res.Update);
                            }
                        }
                        else if (isManual)
                        {
                            _suppressDeactivate = true;
                            try
                            {
                                if (res != null && res.Success)
                                {
                                    ModernDialog.Show(
                                        this,
                                        "現在のバージョン (v" + UpdateService.GetCurrentVersionString() + ") は最新です。",
                                        "アップデート確認",
                                        MessageBoxButtons.OK,
                                        MessageBoxIcon.Information);
                                }
                                else
                                {
                                    string err = (res != null && !string.IsNullOrEmpty(res.ErrorMessage))
                                        ? res.ErrorMessage
                                        : "GitHub へ接続できませんでした。";
                                    ModernDialog.Show(
                                        this,
                                        "アップデートの確認に失敗しました:\n" + err,
                                        "アップデート確認エラー",
                                        MessageBoxButtons.OK,
                                        MessageBoxIcon.Warning);
                                }
                            }
                            finally { _suppressDeactivate = false; }
                        }
                    });
                }
                catch { }
            });
            worker.IsBackground = true;
            worker.Start();
        }

        public void PromptAndApplyUpdate(UpdateInfo info)
        {
            if (info == null || !info.IsUpdateAvailable || _isUpdating || _isSwitching) return;

            StringBuilder sb = new StringBuilder();
            sb.Append("新しいバージョンが見つかりました。\n\n");
            sb.Append("現在: v").Append(info.CurrentVersion).Append("\n");
            sb.Append("最新: v").Append(info.LatestVersion);

            if (!string.IsNullOrWhiteSpace(info.ReleaseNotes))
            {
                string notes = info.ReleaseNotes.Trim().Replace("\r\n", "\n");
                if (notes.Length > 240)
                {
                    notes = notes.Substring(0, 240) + "...";
                }
                sb.Append("\n\n更新内容:\n").Append(notes);
            }

            sb.Append("\n\n今すぐダウンロードしてアップデートしますか？\n（完了後に自動で再起動します）");

            _suppressDeactivate = true;
            DialogResult dr;
            try
            {
                dr = ModernDialog.Show(
                    this,
                    sb.ToString(),
                    "アップデートの確認",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);
            }
            finally { _suppressDeactivate = false; }

            if (dr != DialogResult.Yes) return;

            if (!UpdateService.CanWriteToExecutableDirectory(Application.ExecutablePath))
            {
                _suppressDeactivate = true;
                try
                {
                    DialogResult openDr = ModernDialog.Show(
                        this,
                        "現在のインストール先フォルダへの書き込み権限がないため、自動更新できません。\nGitHub のダウンロードページをブラウザで開きますか？",
                        "書き込み権限エラー",
                        MessageBoxButtons.YesNo,
                        MessageBoxIcon.Warning);
                    if (openDr == DialogResult.Yes)
                    {
                        try { Process.Start(info.ReleasePageUrl); } catch { }
                    }
                }
                finally { _suppressDeactivate = false; }
                return;
            }

            _isUpdating = true;
            HideUpdateBanner();
            ShowStatusBanner("アップデートをダウンロード中...");

            Thread worker = new Thread(delegate()
            {
                try
                {
                    string verifiedExe = UpdateService.DownloadAndVerifyUpdate(info, delegate(int pct, long read, long total)
                    {
                        if (pct >= 0)
                        {
                            UpdateStatusBannerSafe("アップデートをダウンロード中... " + pct + "%");
                        }
                        else
                        {
                            UpdateStatusBannerSafe("アップデートをダウンロード中... (" + (read / 1024) + " KB)");
                        }
                    });

                    UpdateStatusBannerSafe("アップデートを適用して再起動中...");
                    UpdateService.LaunchUpdateHelper(verifiedExe);

                    if (IsDisposed) return;
                    BeginInvoke((Action)delegate
                    {
                        if (_onExitRequested != null) _onExitRequested();
                        else Application.Exit();
                    });
                }
                catch (Exception ex)
                {
                    Logger.Error("Apply update failed", ex);
                    if (IsDisposed) return;
                    try
                    {
                        BeginInvoke((Action)delegate
                        {
                            _isUpdating = false;
                            HideStatusBanner();
                            ShowUpdateBanner(info);
                            _suppressDeactivate = true;
                            try
                            {
                                ModernDialog.Show(
                                    this,
                                    "アップデートのダウンロードまたは適用に失敗しました:\n" + ex.Message,
                                    "アップデートエラー",
                                    MessageBoxButtons.OK,
                                    MessageBoxIcon.Error);
                            }
                            finally { _suppressDeactivate = false; }
                        });
                    }
                    catch { }
                }
            });
            worker.IsBackground = true;
            worker.Start();
        }

        private void ShowStatusBanner(string text)
        {
            _statusShown = true;
            _lblStatus.Text = text;
            if (_isSwitching && _switchingSubLabel != null && !_switchingSubLabel.IsDisposed)
            {
                _switchingSubLabel.Text = text;
            }
            _lblStatus.Height = 30;
            _lblStatus.Visible = true;
            AdjustHeight();
        }

        private void HideStatusBanner()
        {
            _statusShown = false;
            _lblStatus.Visible = false;
            _lblStatus.Height = 0;
            AdjustHeight();
        }

        private void UpdateStatusBannerSafe(string text)
        {
            if (IsDisposed) return;
            try { BeginInvoke((Action)delegate { ShowStatusBanner(text); }); } catch { }
        }
    }
}
