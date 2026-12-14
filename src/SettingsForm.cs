using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace RiotKirikae
{
    public class SettingsForm : Form
    {
        private readonly AppSettings _settings;

        private ModernSelect _cmbGame;
        private ModernToggle _chkShowGameBar;
        private readonly Dictionary<string, ModernToggle> _gameVisibilityToggles = new Dictionary<string, ModernToggle>(StringComparer.OrdinalIgnoreCase);
        private ModernToggle _chkAutoStart;
        private ModernToggle _chkConfirmInGame;
        private ModernTextBox _txtRiotPath;

        public SettingsForm(AppSettings settings)
        {
            _settings = settings;
            InitializeUi();
        }

        private void InitializeUi()
        {
            Text = "設定 - Riot Akakiri";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.BgWindow;
            ForeColor = Theme.TextPrimary;
            Font = Theme.FontBody;
            TopMost = true;
            DoubleBuffered = true;
            Width = 460;

            ModernTitleBar titleBar = new ModernTitleBar(this, "設定", true, delegate
            {
                DialogResult = DialogResult.Cancel;
                Close();
            });
            Controls.Add(titleBar);

            int pad = 22;
            int w = Width - pad * 2;
            int y = 66;

            Label lblGame = new Label
            {
                Text = "アカウント切り替え後に自動起動するゲーム",
                Font = Theme.FontSmall,
                ForeColor = Theme.TextMuted,
                Location = new Point(pad, y),
                Size = new Size(w, 18)
            };
            Controls.Add(lblGame);
            y += 22;

            _cmbGame = new ModernSelect
            {
                Location = new Point(pad, y),
                Size = new Size(w, 36)
            };
            List<GameOption> games = GameOption.GetAll();
            int selectedIdx = 0;
            for (int i = 0; i < games.Count; i++)
            {
                _cmbGame.Items.Add(games[i]);
                if (string.Equals(games[i].Id, _settings.LaunchGameId, StringComparison.OrdinalIgnoreCase))
                {
                    selectedIdx = i;
                }
            }
            _cmbGame.SelectedIndex = selectedIdx;
            Controls.Add(_cmbGame);
            y += 44;

            _chkShowGameBar = new ModernToggle
            {
                Text = "メイン画面にゲーム選択アイコンバーを表示",
                Checked = _settings.ShowGameBar,
                Location = new Point(pad, y),
                Size = new Size(w, 28)
            };
            Controls.Add(_chkShowGameBar);
            y += 32;

            // Per-game visibility toggles for auto-detected installed games
            List<GameOption> installedGames = RiotService.GetInstalledGames(_settings);
            if (installedGames.Count > 0)
            {
                Label lblIcons = new Label
                {
                    Text = "バーに表示するアイコン（インストール済みを自動検出）",
                    Font = Theme.FontSmall,
                    ForeColor = Theme.TextMuted,
                    Location = new Point(pad + 8, y),
                    Size = new Size(w - 8, 18)
                };
                Controls.Add(lblIcons);
                y += 20;

                int colW = (w - 16) / 2;
                int idx = 0;
                foreach (GameOption opt in installedGames)
                {
                    int col = idx % 2;
                    int row = idx / 2;
                    ModernToggle tgl = new ModernToggle
                    {
                        Text = opt.Id == "none" ? "Riot Client のみ" : opt.Label,
                        Checked = !_settings.IsGameHidden(opt.Id),
                        Font = Theme.FontSmall,
                        Location = new Point(pad + 8 + col * (colW + 8), y + row * 28),
                        Size = new Size(colW, 26)
                    };
                    _gameVisibilityToggles[opt.Id] = tgl;
                    Controls.Add(tgl);
                    idx++;
                }
                int rows = (installedGames.Count + 1) / 2;
                y += rows * 28 + 10;
            }

            _chkAutoStart = new ModernToggle
            {
                Text = "Windows 起動時に自動で起動する（トレイ常駐）",
                Checked = _settings.StartWithWindows,
                Location = new Point(pad, y),
                Size = new Size(w, 28)
            };
            Controls.Add(_chkAutoStart);
            y += 34;

            _chkConfirmInGame = new ModernToggle
            {
                Text = "試合中・マッチング中・ピック中は切り替え前に確認",
                Checked = _settings.ConfirmInGame,
                Location = new Point(pad, y),
                Size = new Size(w, 28)
            };
            Controls.Add(_chkConfirmInGame);
            y += 40;

            Label lblPath = new Label
            {
                Text = "RiotClientServices.exe のパス（空欄で自動検出）",
                Font = Theme.FontSmall,
                ForeColor = Theme.TextMuted,
                Location = new Point(pad, y),
                Size = new Size(w, 18)
            };
            Controls.Add(lblPath);
            y += 22;

            _txtRiotPath = new ModernTextBox
            {
                Location = new Point(pad, y),
                Size = new Size(w - 84, 36),
                Text = !string.IsNullOrWhiteSpace(_settings.RiotClientPath)
                    ? _settings.RiotClientPath
                    : RiotService.ResolveRiotClientPath(null)
            };
            Controls.Add(_txtRiotPath);

            ModernButton btnBrowse = new ModernButton
            {
                Text = "参照",
                IsPrimary = false,
                Location = new Point(pad + w - 76, y),
                Size = new Size(76, 36)
            };
            btnBrowse.Click += OnBrowseClick;
            Controls.Add(btnBrowse);
            y += 48;

            int halfW = (w - 10) / 2;
            ModernButton btnLogDir = new ModernButton
            {
                Text = "ログフォルダを開く",
                IsPrimary = false,
                Font = Theme.FontSmall,
                Location = new Point(pad, y),
                Size = new Size(halfW, 34)
            };
            btnLogDir.Click += delegate { OpenFolder(Logger.LogDir); };
            Controls.Add(btnLogDir);

            ModernButton btnDataDir = new ModernButton
            {
                Text = "データフォルダを開く",
                IsPrimary = false,
                Font = Theme.FontSmall,
                Location = new Point(pad + halfW + 10, y),
                Size = new Size(halfW, 34)
            };
            btnDataDir.Click += delegate { OpenFolder(Logger.AppDataDir); };
            Controls.Add(btnDataDir);
            y += 48;

            ModernButton btnCancel = new ModernButton
            {
                Text = "キャンセル",
                IsPrimary = false,
                Location = new Point(pad, y),
                Size = new Size(halfW, 38)
            };
            btnCancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(btnCancel);

            ModernButton btnSave = new ModernButton
            {
                Text = "保存する",
                IsPrimary = true,
                Location = new Point(pad + halfW + 10, y),
                Size = new Size(halfW, 38)
            };
            btnSave.Click += OnSaveClick;
            Controls.Add(btnSave);

            Height = y + 56;
            Paint += delegate(object s, PaintEventArgs pe)
            {
                using (Pen p = new Pen(Theme.Border, 1f)) pe.Graphics.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
            };
            HandleCreated += delegate { Theme.ApplyModernWindowFrame(this); };
        }

        private void OnBrowseClick(object sender, EventArgs e)
        {
            using (OpenFileDialog ofd = new OpenFileDialog())
            {
                ofd.Filter = "RiotClientServices.exe|RiotClientServices.exe|実行ファイル (*.exe)|*.exe";
                ofd.Title = "RiotClientServices.exe を選択";
                if (ofd.ShowDialog(this) == DialogResult.OK)
                {
                    _txtRiotPath.Text = ofd.FileName;
                }
            }
        }

        private void OnSaveClick(object sender, EventArgs e)
        {
            GameOption selected = _cmbGame.SelectedItem as GameOption;
            if (selected != null) _settings.LaunchGameId = selected.Id;
            _settings.ShowGameBar = _chkShowGameBar.Checked;

            List<string> hidden = new List<string>();
            foreach (KeyValuePair<string, ModernToggle> kv in _gameVisibilityToggles)
            {
                if (!kv.Value.Checked)
                {
                    hidden.Add(kv.Key);
                }
            }
            _settings.HiddenGameIds = hidden;

            _settings.StartWithWindows = _chkAutoStart.Checked;
            _settings.ConfirmInGame = _chkConfirmInGame.Checked;
            _settings.RiotClientPath = _txtRiotPath.Text.Trim();

            CryptoStore.SaveSettings(_settings);
            DialogResult = DialogResult.OK;
            Close();
        }

        private void OpenFolder(string dir)
        {
            try { Process.Start("explorer.exe", dir); }
            catch (Exception ex) { Logger.Error("Failed to open folder " + dir, ex); }
        }
    }
}
