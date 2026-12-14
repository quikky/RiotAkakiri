using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace RiotKirikae
{
    public class ModernSelect : Control
    {
        private bool _hovered;
        private int _selectedIndex = -1;
        public List<object> Items { get; private set; }

        public int SelectedIndex
        {
            get { return _selectedIndex; }
            set { if (value >= 0 && value < Items.Count) { _selectedIndex = value; Invalidate(); } }
        }

        public object SelectedItem
        {
            get { return (_selectedIndex >= 0 && _selectedIndex < Items.Count) ? Items[_selectedIndex] : null; }
        }

        public ModernSelect()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Items = new List<object>();
            Cursor = Cursors.Hand;
            Height = 36;
            Font = Theme.FontBody;
            ForeColor = Theme.TextPrimary;
        }

        protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hovered = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            ContextMenuStrip menu = Theme.CreateModernContextMenu();
            menu.MinimumSize = new Size(Width, 0);
            for (int i = 0; i < Items.Count; i++)
            {
                int idx = i;
                ToolStripMenuItem mi = new ToolStripMenuItem(Items[i].ToString());
                mi.Checked = (idx == _selectedIndex);
                mi.Padding = new Padding(0, 4, 12, 4);
                mi.Click += delegate { SelectedIndex = idx; };
                menu.Items.Add(mi);
            }
            menu.Show(this, new Point(0, Height + 4));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = Theme.RoundedRect(rect, 8))
            using (SolidBrush fill = new SolidBrush(_hovered ? Theme.BgSurfaceHover : Theme.BgInput))
            using (Pen border = new Pen(_hovered ? Color.FromArgb(66, 76, 102) : Theme.Border, 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(border, path);
            }
            string text = SelectedItem != null ? SelectedItem.ToString() : "";
            TextRenderer.DrawText(g, text, Font, new Rectangle(12, 0, Width - 36, Height),
                Theme.TextPrimary, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            int cx = Width - 18, cy = Height / 2;
            using (Pen pen = new Pen(Theme.TextMuted, 1.6f))
            {
                pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round; pen.LineJoin = LineJoin.Round;
                g.DrawLines(pen, new[] { new Point(cx - 4, cy - 2), new Point(cx, cy + 2), new Point(cx + 4, cy - 2) });
            }
        }
    }

    public class ModernMenuRenderer : ToolStripProfessionalRenderer
    {
        public ModernMenuRenderer() : base(new ModernMenuColorTable()) { RoundedEdges = false; }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            using (SolidBrush b = new SolidBrush(Theme.BgElevated)) e.Graphics.FillRectangle(b, e.AffectedBounds);
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            using (Pen p = new Pen(Theme.Border, 1f))
                e.Graphics.DrawRectangle(p, 0, 0, e.AffectedBounds.Width - 1, e.AffectedBounds.Height - 1);
        }

        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle rect = new Rectangle(4, 1, e.Item.Width - 8, e.Item.Height - 2);
            if (e.Item.Selected && e.Item.Enabled)
            {
                bool isDanger = (e.Item.Tag as string) == "danger";
                Color hoverBg = isDanger ? Color.FromArgb(65, 24, 30) : Theme.BgSurfaceHover;
                using (GraphicsPath path = Theme.RoundedRect(rect, 6))
                using (SolidBrush b = new SolidBrush(hoverBg)) g.FillPath(b, path);
            }
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            string tag = e.Item.Tag as string;
            if (tag == "header") { e.TextColor = Theme.TextMuted; e.TextFont = Theme.FontBadge; }
            else if (tag == "danger" && e.Item.Selected) { e.TextColor = Theme.Danger; }
            else { e.TextColor = e.Item.Enabled ? Theme.TextPrimary : Theme.TextMuted; }
            base.OnRenderItemText(e);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int cx = e.ImageRectangle.X + e.ImageRectangle.Width / 2;
            int cy = e.ImageRectangle.Y + e.ImageRectangle.Height / 2;
            using (SolidBrush b = new SolidBrush(Theme.ActiveGreen)) g.FillEllipse(b, cx - 4, cy - 4, 8, 8);
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            int y = e.Item.Height / 2;
            using (Pen p = new Pen(Theme.Divider, 1f)) e.Graphics.DrawLine(p, 10, y, e.Item.Width - 10, y);
        }
    }

    internal class ModernMenuColorTable : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground { get { return Theme.BgElevated; } }
        public override Color MenuBorder { get { return Theme.Border; } }
        public override Color MenuItemBorder { get { return Color.Transparent; } }
        public override Color MenuItemSelected { get { return Theme.BgSurfaceHover; } }
        public override Color ImageMarginGradientBegin { get { return Theme.BgElevated; } }
        public override Color ImageMarginGradientMiddle { get { return Theme.BgElevated; } }
        public override Color ImageMarginGradientEnd { get { return Theme.BgElevated; } }
        public override Color SeparatorDark { get { return Theme.Divider; } }
        public override Color SeparatorLight { get { return Theme.Divider; } }
    }

    public class ModernTitleBar : Panel
    {
        public ModernTitleBar(Form owner, string title, bool showBrandMark, Action onClose)
        {
            Dock = DockStyle.Top;
            Height = 52;
            BackColor = Theme.BgWindow;
            DoubleBuffered = true;

            int textX = showBrandMark ? 48 : 18;

            Paint += delegate(object s, PaintEventArgs pe)
            {
                if (showBrandMark)
                {
                    Theme.DrawBrandMark(pe.Graphics, new Rectangle(16, 13, 24, 24));
                }
                using (Pen div = new Pen(Theme.Divider, 1f))
                {
                    pe.Graphics.DrawLine(div, 0, Height - 1, Width, Height - 1);
                }
            };

            Label lblTitle = new Label
            {
                Text = title,
                Font = Theme.FontTitle,
                ForeColor = Theme.TextPrimary,
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(textX, 15)
            };
            Controls.Add(lblTitle);

            ModernButton btnClose = new ModernButton
            {
                GlyphType = "close",
                IsDanger = true,
                CornerRadius = 8,
                Size = new Size(32, 32),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(Width - 44, 10)
            };
            ToolTip tt = new ToolTip();
            tt.SetToolTip(btnClose, "閉じる");
            btnClose.Click += delegate { if (onClose != null) onClose(); else owner.Close(); };
            Controls.Add(btnClose);

            Theme.EnableDragMove(owner, this);
            Theme.EnableDragMove(owner, lblTitle);
        }
    }
}
