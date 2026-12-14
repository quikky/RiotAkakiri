using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace RiotKirikae
{
    public class ModernButton : Control
    {
        private bool _hovered;
        private bool _pressed;

        public bool IsPrimary { get; set; }
        public bool IsDanger { get; set; }
        public int CornerRadius { get; set; }
        public string GlyphType { get; set; }

        public ModernButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            CornerRadius = 8;
            Cursor = Cursors.Hand;
            Font = Theme.FontBodyBold;
            ForeColor = Theme.TextPrimary;
            Height = 36;
            GlyphType = "";
        }

        protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hovered = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _pressed = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _pressed = false; Invalidate(); base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            Color bg;
            Color borderColor = Color.Transparent;
            Color fg = !Enabled ? Theme.TextMuted : (IsPrimary ? Color.White : Theme.TextPrimary);

            if (!Enabled) { bg = Theme.BgSurface; borderColor = Theme.Divider; }
            else if (IsPrimary) { bg = _pressed ? Color.FromArgb(190, 18, 60) : (_hovered ? Theme.AccentHover : Theme.Accent); }
            else if (IsDanger) { bg = _hovered ? Color.FromArgb(65, 24, 30) : Color.Transparent; fg = _hovered ? Theme.Danger : Theme.TextMuted; }
            else if (!string.IsNullOrEmpty(GlyphType))
            {
                bg = _pressed ? Theme.BgSurface : (_hovered ? Theme.BgSurfaceHover : Color.Transparent);
                borderColor = _hovered ? Theme.Border : Color.Transparent;
            }
            else
            {
                bg = _pressed ? Theme.BgInput : (_hovered ? Theme.BgSurfaceHover : Theme.BgSurface);
                borderColor = _hovered ? Color.FromArgb(62, 70, 94) : Theme.Border;
            }

            using (GraphicsPath path = Theme.RoundedRect(rect, CornerRadius))
            {
                if (bg != Color.Transparent) using (SolidBrush brush = new SolidBrush(bg)) g.FillPath(brush, path);
                if (borderColor != Color.Transparent) using (Pen pen = new Pen(borderColor, 1f)) g.DrawPath(pen, path);
            }

            if (!string.IsNullOrEmpty(GlyphType)) DrawGlyph(g, GlyphType, fg);
            else TextRenderer.DrawText(g, Text, Font, rect, fg, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }

        private void DrawGlyph(Graphics g, string type, Color color)
        {
            float cx = Width / 2f, cy = Height / 2f;
            using (Pen pen = new Pen(color, 1.75f))
            {
                pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round;
                if (type == "plus") { g.DrawLine(pen, cx - 5, cy, cx + 5, cy); g.DrawLine(pen, cx, cy - 5, cx, cy + 5); }
                else if (type == "close") { g.DrawLine(pen, cx - 4.5f, cy - 4.5f, cx + 4.5f, cy + 4.5f); g.DrawLine(pen, cx + 4.5f, cy - 4.5f, cx - 4.5f, cy + 4.5f); }
                else if (type == "minimize") { g.DrawLine(pen, cx - 5, cy + 2, cx + 5, cy + 2); }
                else if (type == "gear")
                {
                    g.DrawEllipse(pen, cx - 3.2f, cy - 3.2f, 6.4f, 6.4f);
                    for (int i = 0; i < 8; i++)
                    {
                        double a = i * Math.PI / 4.0;
                        g.DrawLine(pen, cx + (float)(Math.Cos(a) * 4.8), cy + (float)(Math.Sin(a) * 4.8),
                            cx + (float)(Math.Cos(a) * 6.8), cy + (float)(Math.Sin(a) * 6.8));
                    }
                }
                else if (type == "dots")
                {
                    using (SolidBrush b = new SolidBrush(color))
                    {
                        g.FillEllipse(b, cx - 6.5f, cy - 1.5f, 3f, 3f);
                        g.FillEllipse(b, cx - 1.5f, cy - 1.5f, 3f, 3f);
                        g.FillEllipse(b, cx + 3.5f, cy - 1.5f, 3f, 3f);
                    }
                }
                else if (type == "refresh")
                {
                    g.DrawArc(pen, cx - 5.5f, cy - 5.5f, 11f, 11f, -65f, 290f);
                    g.DrawLine(pen, cx + 2.2f, cy - 5.8f, cx + 5.6f, cy - 4.8f);
                    g.DrawLine(pen, cx + 5.6f, cy - 4.8f, cx + 4.4f, cy - 1.4f);
                }
                else if (type == "back")
                {
                    g.DrawLine(pen, cx + 4.5f, cy, cx - 4.5f, cy);
                    g.DrawLine(pen, cx - 4.5f, cy, cx - 0.5f, cy - 4f);
                    g.DrawLine(pen, cx - 4.5f, cy, cx - 0.5f, cy + 4f);
                }
            }
        }
    }

    public class ModernTextBox : UserControl
    {
        private readonly TextBox _inner;
        private bool _focused;

        public override string Text { get { return _inner.Text; } set { _inner.Text = value; } }
        public bool UseSystemPasswordChar { get { return _inner.UseSystemPasswordChar; } set { _inner.UseSystemPasswordChar = value; } }

        public ModernTextBox()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.BgWindow;
            Height = 36;
            Padding = new Padding(11, 8, 11, 6);
            _inner = new TextBox { BorderStyle = BorderStyle.None, BackColor = Theme.BgInput, ForeColor = Theme.TextPrimary, Font = Theme.FontBody, Dock = DockStyle.Fill };
            _inner.Enter += delegate { _focused = true; Invalidate(); };
            _inner.Leave += delegate { _focused = false; Invalidate(); };
            Controls.Add(_inner);
        }

        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); _inner.Enabled = Enabled; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = Theme.RoundedRect(rect, 8))
            using (SolidBrush fill = new SolidBrush(Theme.BgInput))
            using (Pen border = new Pen(_focused ? Theme.BorderFocus : Theme.Border, _focused ? 1.4f : 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(border, path);
            }
        }
    }

    public class ModernToggle : Control
    {
        private bool _checked;
        private bool _hovered;

        public bool Checked
        {
            get { return _checked; }
            set { if (_checked != value) { _checked = value; Invalidate(); if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty); } }
        }
        public event EventHandler CheckedChanged;

        public ModernToggle()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand; Height = 30; Font = Theme.FontBody; ForeColor = Theme.TextPrimary;
        }

        protected override void OnClick(EventArgs e) { Checked = !Checked; base.OnClick(e); }
        protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hovered = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : Theme.BgWindow);
            int swW = 38, swH = 22, swY = (Height - swH) / 2;
            Color trackColor = _checked ? (_hovered ? Theme.AccentHover : Theme.Accent) : (Theme.IsLightTheme ? (_hovered ? Color.FromArgb(180, 192, 208) : Color.FromArgb(203, 213, 225)) : (_hovered ? Color.FromArgb(52, 60, 78) : Color.FromArgb(40, 46, 62)));
            using (GraphicsPath path = Theme.RoundedRect(new Rectangle(0, swY, swW, swH), swH / 2))
            using (SolidBrush b = new SolidBrush(trackColor)) g.FillPath(b, path);
            int knobSize = 16, knobX = _checked ? (swW - knobSize - 3) : 3;
            using (SolidBrush kb = new SolidBrush(Color.White)) g.FillEllipse(kb, knobX, swY + 3, knobSize, knobSize);
            TextRenderer.DrawText(g, Text, Font, new Rectangle(swW + 10, 0, Width - swW - 10, Height),
                Enabled ? Theme.TextPrimary : Theme.TextMuted, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }

    public class ModernDropdown : Control
    {
        private readonly List<object> _items = new List<object>();
        private int _selectedIndex = -1;
        private bool _hovered;
        private bool _menuOpen;

        public event EventHandler SelectedIndexChanged;

        public List<object> Items { get { return _items; } }

        public int SelectedIndex
        {
            get { return _selectedIndex; }
            set
            {
                if (value >= -1 && value < _items.Count && _selectedIndex != value)
                {
                    _selectedIndex = value;
                    Invalidate();
                    if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
                }
            }
        }

        public object SelectedItem
        {
            get { return (_selectedIndex >= 0 && _selectedIndex < _items.Count) ? _items[_selectedIndex] : null; }
        }

        public ModernDropdown()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
            Height = 34;
            Font = Theme.FontBody;
            ForeColor = Theme.TextPrimary;
        }

        protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hovered = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseWheel(MouseEventArgs e) { /* Ignore wheel so parent panel scrolls cleanly */ }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            if (_items.Count == 0) return;
            ContextMenuStrip cms = Theme.CreateModernContextMenu();
            cms.MinimumSize = new Size(Width, 0);
            for (int i = 0; i < _items.Count; i++)
            {
                int idx = i;
                object itemObj = _items[i];
                ToolStripMenuItem mi = new ToolStripMenuItem(itemObj != null ? itemObj.ToString() : "");
                mi.AutoSize = false; mi.Size = new Size(Math.Max(120, Width - 8), 30); mi.Padding = new Padding(4, 0, 12, 0);
                mi.Checked = (idx == _selectedIndex);
                mi.Click += delegate { SelectedIndex = idx; };
                cms.Items.Add(mi);
            }
            _menuOpen = true;
            Invalidate();
            cms.Closed += delegate { _menuOpen = false; Invalidate(); };
            cms.Show(this, new Point(0, Height + 3));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : Theme.BgWindow);
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            Color bg = _hovered || _menuOpen ? Theme.BgSurfaceHover : Theme.BgInput;
            Color bdr = _menuOpen ? Theme.BorderFocus : (_hovered ? Theme.AccentHover : Theme.Border);
            using (GraphicsPath path = Theme.RoundedRect(r, 8))
            using (SolidBrush fill = new SolidBrush(bg))
            using (Pen pen = new Pen(bdr, _menuOpen ? 1.4f : 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }
            string text = SelectedItem != null ? SelectedItem.ToString() : "";
            TextRenderer.DrawText(g, text, Font, new Rectangle(12, 0, Math.Max(10, Width - 36), Height),
                Theme.TextPrimary, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

            int cx = Width - 17;
            int cy = Height / 2;
            using (Pen cp = new Pen(_menuOpen ? Theme.Accent : Theme.TextMuted, 1.8f))
            {
                cp.StartCap = LineCap.Round;
                cp.EndCap = LineCap.Round;
                cp.LineJoin = LineJoin.Round;
                if (_menuOpen)
                {
                    g.DrawLines(cp, new Point[] { new Point(cx - 4, cy + 2), new Point(cx, cy - 2), new Point(cx + 4, cy + 2) });
                }
                else
                {
                    g.DrawLines(cp, new Point[] { new Point(cx - 4, cy - 2), new Point(cx, cy + 2), new Point(cx + 4, cy - 2) });
                }
            }
        }
    }
}