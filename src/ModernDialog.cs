using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace RiotKirikae
{
    public class ModernDialog : Form
    {
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_SHOWWINDOW = 0x0040;

        private ModernDialog(string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon, MessageBoxDefaultButton defaultButton)
        {
            Text = caption ?? "Riot Akakiri";
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            BackColor = Theme.BgWindow;
            ForeColor = Theme.TextPrimary;
            Font = Theme.FontBody;
            DoubleBuffered = true;
            Width = 420;

            Color accentColor = Theme.Accent;
            string badgeText = "i";
            if (icon == MessageBoxIcon.Error)
            {
                accentColor = Theme.Danger;
                badgeText = "!";
            }
            else if (icon == MessageBoxIcon.Warning)
            {
                accentColor = Color.FromArgb(245, 158, 11);
                badgeText = "!";
            }
            else if (icon == MessageBoxIcon.Question)
            {
                accentColor = Color.FromArgb(59, 130, 246);
                badgeText = "?";
            }
            else if (icon == MessageBoxIcon.Information)
            {
                accentColor = Theme.ActiveGreen;
                badgeText = "i";
            }

            ModernTitleBar titleBar = new ModernTitleBar(this, caption ?? "Riot Akakiri", false, delegate
            {
                DialogResult = (buttons == MessageBoxButtons.YesNo) ? DialogResult.No : DialogResult.OK;
                Close();
            });
            Controls.Add(titleBar);

            int pad = 22;
            int iconSize = 32;
            int textX = pad + iconSize + 14;
            int textW = Width - textX - pad;

            Size measured = TextRenderer.MeasureText(
                text ?? "",
                Theme.FontBody,
                new Size(textW, 600),
                TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl);
            int textH = Math.Max(iconSize, measured.Height + 6);

            Panel body = new Panel
            {
                Location = new Point(0, titleBar.Height),
                Size = new Size(Width, textH + 36),
                BackColor = Theme.BgWindow
            };
            body.Paint += delegate(object s, PaintEventArgs pe)
            {
                Graphics g = pe.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle badgeRect = new Rectangle(pad, 18, iconSize, iconSize);
                using (SolidBrush bg = new SolidBrush(Color.FromArgb(40, accentColor.R, accentColor.G, accentColor.B)))
                using (Pen pen = new Pen(accentColor, 1.5f))
                {
                    g.FillEllipse(bg, badgeRect);
                    g.DrawEllipse(pen, badgeRect);
                }
                TextRenderer.DrawText(g, badgeText, Theme.FontTitle, badgeRect, accentColor,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            };

            Label lblMessage = new Label
            {
                Text = text ?? "",
                Font = Theme.FontBody,
                ForeColor = Theme.TextPrimary,
                BackColor = Color.Transparent,
                Location = new Point(textX, 18),
                Size = new Size(textW, textH)
            };
            body.Controls.Add(lblMessage);
            Controls.Add(body);

            int btnY = titleBar.Height + body.Height + 4;
            if (buttons == MessageBoxButtons.YesNo)
            {
                int btnW = (Width - pad * 2 - 10) / 2;
                ModernButton btnNo = new ModernButton
                {
                    Text = "いいえ",
                    IsPrimary = (defaultButton == MessageBoxDefaultButton.Button2),
                    Location = new Point(pad, btnY),
                    Size = new Size(btnW, 36)
                };
                btnNo.Click += delegate { DialogResult = DialogResult.No; Close(); };

                ModernButton btnYes = new ModernButton
                {
                    Text = "はい",
                    IsPrimary = (defaultButton != MessageBoxDefaultButton.Button2),
                    IsDanger = (icon == MessageBoxIcon.Warning || icon == MessageBoxIcon.Error),
                    Location = new Point(pad + btnW + 10, btnY),
                    Size = new Size(btnW, 36)
                };
                btnYes.Click += delegate { DialogResult = DialogResult.Yes; Close(); };

                Controls.Add(btnNo);
                Controls.Add(btnYes);
            }
            else
            {
                int btnW = 120;
                ModernButton btnOk = new ModernButton
                {
                    Text = "OK",
                    IsPrimary = true,
                    Location = new Point(Width - pad - btnW, btnY),
                    Size = new Size(btnW, 36)
                };
                btnOk.Click += delegate { DialogResult = DialogResult.OK; Close(); };
                Controls.Add(btnOk);
            }

            Height = btnY + 54;

            KeyPreview = true;
            KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape)
                {
                    DialogResult = (buttons == MessageBoxButtons.YesNo) ? DialogResult.No : DialogResult.OK;
                    Close();
                }
                else if (e.KeyCode == Keys.Enter)
                {
                    if (buttons == MessageBoxButtons.YesNo)
                    {
                        DialogResult = (defaultButton == MessageBoxDefaultButton.Button2) ? DialogResult.No : DialogResult.Yes;
                    }
                    else
                    {
                        DialogResult = DialogResult.OK;
                    }
                    Close();
                }
            };

            Paint += delegate(object s, PaintEventArgs pe)
            {
                using (Pen p = new Pen(Theme.Border, 1f))
                {
                    pe.Graphics.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
                }
            };

            HandleCreated += delegate { Theme.ApplyModernWindowFrame(this); };
            Shown += delegate
            {
                TopMost = true;
                try { SetWindowPos(Handle, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_SHOWWINDOW); } catch { }
                BringToFront();
                Activate();
            };
        }

        public static DialogResult Show(
            IWin32Window owner,
            string text,
            string caption,
            MessageBoxButtons buttons,
            MessageBoxIcon icon,
            MessageBoxDefaultButton defaultButton = MessageBoxDefaultButton.Button1)
        {
            Form ownerForm = owner as Form;
            bool ownerWasTopMost = false;
            bool grandOwnerWasTopMost = false;
            Form grandOwner = (ownerForm != null) ? ownerForm.Owner : null;

            try
            {
                if (ownerForm != null && !ownerForm.IsDisposed && ownerForm.TopMost)
                {
                    ownerWasTopMost = true;
                    ownerForm.TopMost = false;
                }
                if (grandOwner != null && !grandOwner.IsDisposed && grandOwner.TopMost)
                {
                    grandOwnerWasTopMost = true;
                    grandOwner.TopMost = false;
                }

                using (ModernDialog dlg = new ModernDialog(text, caption, buttons, icon, defaultButton))
                {
                    if (ownerForm != null && !ownerForm.IsDisposed && ownerForm.Visible)
                    {
                        dlg.StartPosition = FormStartPosition.CenterParent;
                        return dlg.ShowDialog(ownerForm);
                    }
                    else
                    {
                        dlg.StartPosition = FormStartPosition.CenterScreen;
                        return dlg.ShowDialog();
                    }
                }
            }
            finally
            {
                if (grandOwnerWasTopMost && grandOwner != null && !grandOwner.IsDisposed)
                {
                    grandOwner.TopMost = true;
                }
                if (ownerWasTopMost && ownerForm != null && !ownerForm.IsDisposed)
                {
                    ownerForm.TopMost = true;
                }
            }
        }
    }
}
