using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading;
using System.Windows.Forms;

namespace RiotKirikae
{
    public class AddAccountForm : Form
    {
        private readonly AccountEntry _editingAccount;
        private readonly AppSettings _settings;
        private readonly List<AccountEntry> _allAccounts;

        private ModernTextBox _txtDisplayName;
        private ModernTextBox _txtNote;
        private Label _lblStatus;
        private ModernButton _btnSave;
        private ModernButton _btnImportCurrent;
        private ModernButton _btnCancel;

        private volatile bool _cancelRequested;

        public AccountEntry ResultAccount { get; private set; }
        public bool IsBusy { get; private set; }

        public AddAccountForm(AppSettings settings, List<AccountEntry> allAccounts, AccountEntry editingAccount)
        {
            _settings = settings;
            _allAccounts = allAccounts;
            _editingAccount = editingAccount;
            InitializeUi();
        }

        private void InitializeUi()
        {
            bool isEdit = _editingAccount != null;
            Text = isEdit ? "アカウントを編集" : "アカウントを追加";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.BgWindow;
            ForeColor = Theme.TextPrimary;
            Font = Theme.FontBody;
            TopMost = true;
            DoubleBuffered = true;
            Width = 448;

            ModernTitleBar titleBar = new ModernTitleBar(this, isEdit ? "アカウントを編集" : "アカウントを追加", true, delegate
            {
                HandleCancelRequest();
            });
            Controls.Add(titleBar);

            int pad = 22;
            int w = Width - pad * 2;
            int y = 66;

            if (!isEdit)
            {
                Panel infoBox = new Panel
                {
                    Location = new Point(pad, y),
                    Size = new Size(w, 66),
                    BackColor = Theme.BgWindow
                };
                infoBox.Paint += delegate(object s, PaintEventArgs pe)
                {
                    Graphics g = pe.Graphics;
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    Rectangle r = new Rectangle(0, 0, infoBox.Width - 1, infoBox.Height - 1);
                    using (GraphicsPath path = Theme.RoundedRect(r, 8))
                    using (SolidBrush bg = new SolidBrush(Theme.BgSurface))
                    using (Pen pen = new Pen(Theme.Border, 1f))
                    {
                        g.FillPath(bg, path);
                        g.DrawPath(pen, path);
                    }
                };
                Label lblGuide = new Label
                {
                    Text = "Riot Client のセッションファイルを暗号化保存して切り替えます。\n初回のみ Riot Client で「ログイン状態を維持する」にチェックを\n入れてログインしてください（ID/PW の保存は不要です）。",
                    Font = Theme.FontSmall,
                    ForeColor = Theme.TextSecondary,
                    BackColor = Color.Transparent,
                    Location = new Point(12, 9),
                    Size = new Size(w - 24, 48)
                };
                infoBox.Controls.Add(lblGuide);
                Controls.Add(infoBox);
                y += 78;
            }

            Controls.Add(MakeLabel(isEdit ? "表示名（空にすると取得済み Riot ID に戻ります）" : "表示名 / Riot ID（任意・空ならログイン後の Riot ID を表示）", pad, y)); y += 20;
            _txtDisplayName = new ModernTextBox { Location = new Point(pad, y), Size = new Size(w, 36) };
            Controls.Add(_txtDisplayName); y += 46;

            Controls.Add(MakeLabel("メモ（任意：メイン、サブ、ランク帯など）", pad, y)); y += 20;
            _txtNote = new ModernTextBox { Location = new Point(pad, y), Size = new Size(w, 36) };
            Controls.Add(_txtNote); y += 44;

            _lblStatus = new Label
            {
                Text = "",
                Font = Theme.FontSmall,
                ForeColor = Theme.AccentHover,
                Location = new Point(pad, y),
                Size = new Size(w, 34)
            };
            Controls.Add(_lblStatus);
            y += 38;

            if (!isEdit)
            {
                _btnImportCurrent = new ModernButton
                {
                    Text = "現在ログイン中のアカウントを取り込む",
                    IsPrimary = false,
                    Location = new Point(pad, y),
                    Size = new Size(w, 36)
                };
                _btnImportCurrent.Click += OnImportCurrentClick;
                Controls.Add(_btnImportCurrent);
                y += 44;
            }

            int cancelW = isEdit ? (w - 10) / 2 : 120;
            int saveW = w - cancelW - 10;

            _btnCancel = new ModernButton
            {
                Text = "キャンセル",
                IsPrimary = false,
                Location = new Point(pad, y),
                Size = new Size(cancelW, 38)
            };
            _btnCancel.Click += delegate { HandleCancelRequest(); };
            Controls.Add(_btnCancel);

            _btnSave = new ModernButton
            {
                Text = isEdit ? "保存する" : "Riot Client でログインして追加",
                IsPrimary = true,
                Location = new Point(pad + cancelW + 10, y),
                Size = new Size(saveW, 38)
            };
            _btnSave.Click += OnSaveClick;
            Controls.Add(_btnSave);

            if (isEdit)
            {
                _txtDisplayName.Text = !string.IsNullOrWhiteSpace(_editingAccount.DisplayName)
                    ? _editingAccount.DisplayName : (_editingAccount.RiotId ?? "");
                _txtNote.Text = _editingAccount.Note ?? "";
            }

            Height = y + 58;
            Paint += delegate(object s, PaintEventArgs pe)
            {
                using (Pen p = new Pen(Theme.Border, 1f)) pe.Graphics.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
            };
            HandleCreated += delegate { Theme.ApplyModernWindowFrame(this); };
        }

        private Label MakeLabel(string text, int x, int y)
        {
            return new Label { Text = text, Font = Theme.FontSmall, ForeColor = Theme.TextMuted, Location = new Point(x, y), Size = new Size(400, 18) };
        }

        private void HandleCancelRequest()
        {
            if (IsBusy)
            {
                _cancelRequested = true;
                _lblStatus.Text = "キャンセル中...";
                _btnCancel.Enabled = false;
            }
            else
            {
                DialogResult = DialogResult.Cancel;
                Close();
            }
        }

        private void OnImportCurrentClick(object sender, EventArgs e)
        {
            if (IsBusy) return;
            string riotId = RiotService.GetCurrentLoggedInRiotId();
            bool hasSession = RiotService.HasValidLocalSessionFile();
            if (string.IsNullOrEmpty(riotId) && !hasSession)
            {
                ModernDialog.Show(this,
                    "現在 Riot Client にログイン済みのセッションが見つかりませんでした。\nRiot Client で「ログイン状態を維持する」にチェックを入れてログインしてからお試しください。",
                    "取り込み失敗", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            AccountEntry acc = new AccountEntry
            {
                RiotId = riotId,
                DisplayName = (!string.IsNullOrWhiteSpace(_txtDisplayName.Text) && !string.Equals(_txtDisplayName.Text.Trim(), riotId, StringComparison.Ordinal)) ? _txtDisplayName.Text.Trim() : "",
                Note = _txtNote.Text.Trim(),
                LastUsedUtc = DateTime.UtcNow.ToString("o")
            };
            if (string.IsNullOrWhiteSpace(acc.DisplayName) && string.IsNullOrWhiteSpace(acc.RiotId))
                acc.DisplayName = "取り込みアカウント " + DateTime.Now.ToString("MM/dd HH:mm");

            acc.HasSavedSession = RiotService.SnapshotCurrentSession(acc.Id, _settings);
            if (!acc.HasSavedSession)
            {
                ModernDialog.Show(this,
                    "セッションファイルの保存に失敗しました。\nRiot Client で「ログイン状態を維持する」にチェックを入れてログインしているか確認してください。",
                    "保存エラー", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            ResultAccount = acc;
            DialogResult = DialogResult.OK;
            Close();
        }

        private void OnSaveClick(object sender, EventArgs e)
        {
            if (IsBusy) return;
            string disp = _txtDisplayName.Text.Trim();
            string note = _txtNote.Text.Trim();

            if (_editingAccount != null)
            {
                if (string.IsNullOrWhiteSpace(disp) ||
                    (!string.IsNullOrWhiteSpace(_editingAccount.RiotId) && string.Equals(disp, _editingAccount.RiotId, StringComparison.Ordinal)))
                {
                    _editingAccount.DisplayName = "";
                }
                else
                {
                    _editingAccount.DisplayName = disp;
                    if (string.IsNullOrWhiteSpace(_editingAccount.RiotId) && disp.Contains("#"))
                    {
                        _editingAccount.RiotId = disp;
                    }
                }
                _editingAccount.Note = note;
                ResultAccount = _editingAccount;
                DialogResult = DialogResult.OK;
                Close();
                return;
            }

            AccountEntry acc = new AccountEntry
            {
                DisplayName = disp,
                RiotId = disp.Contains("#") ? disp : "",
                Note = note
            };

            _cancelRequested = false;
            SetBusy(true, "Riot Client を起動しています...");
            SetWindowsTopMost(false);

            Thread worker = new Thread(delegate()
            {
                SwitchResult res = RiotService.LoginAndCaptureNewAccount(
                    acc,
                    _allAccounts,
                    _settings,
                    UpdateStatusSafe,
                    delegate { return _cancelRequested; });

                if (IsDisposed) return;
                try
                {
                    BeginInvoke((Action)delegate
                    {
                        SetWindowsTopMost(true);
                        SetBusy(false, "");

                        if (res.Cancelled)
                        {
                            _lblStatus.Text = "キャンセルしました。";
                            return;
                        }

                        if (res.Success)
                        {
                            ResultAccount = acc;
                            DialogResult = DialogResult.OK;
                            Close();
                        }
                        else
                        {
                            ModernDialog.Show(this, res.Message, "ログイン未完了", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        }
                    });
                }
                catch { }
            });
            worker.IsBackground = true;
            worker.Start();
        }

        private void SetWindowsTopMost(bool topMost)
        {
            try
            {
                TopMost = topMost;
                if (Owner != null && !Owner.IsDisposed)
                {
                    Owner.TopMost = topMost;
                }
            }
            catch { }
        }

        private void SetBusy(bool busy, string status)
        {
            IsBusy = busy;
            _btnSave.Enabled = !busy;
            _btnCancel.Enabled = true;
            _btnCancel.Text = busy ? "待機を中止" : "キャンセル";
            if (_btnImportCurrent != null) _btnImportCurrent.Enabled = !busy;
            _txtDisplayName.Enabled = !busy;
            _txtNote.Enabled = !busy;
            _lblStatus.Text = status;
        }

        private void UpdateStatusSafe(string msg)
        {
            if (IsDisposed) return;
            try { BeginInvoke((Action)delegate { _lblStatus.Text = msg; }); } catch { }
        }
    }
}
