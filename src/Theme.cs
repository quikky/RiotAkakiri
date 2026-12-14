using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace RiotKirikae
{
    public static class Theme
    {
        public static Color BgWindow = Color.FromArgb(13, 15, 20);        // #0d0f14
        public static Color BgElevated = Color.FromArgb(19, 22, 30);      // #13161e
        public static Color BgSurface = Color.FromArgb(24, 28, 38);       // #181c26
        public static Color BgSurfaceHover = Color.FromArgb(34, 40, 54);  // #222836
        public static Color BgInput = Color.FromArgb(16, 19, 26);         // #10131a
        public static Color Border = Color.FromArgb(44, 51, 68);          // #2c3344
        public static Color BorderFocus = Color.FromArgb(244, 63, 94);    // #f43f5e
        public static Color Accent = Color.FromArgb(225, 29, 72);         // #e11d48
        public static Color AccentHover = Color.FromArgb(244, 63, 94);    // #f43f5e
        public static Color ActiveGreen = Color.FromArgb(34, 197, 94);    // #22c55e
        public static Color ActiveGreenBg = Color.FromArgb(19, 44, 34);
        public static Color TextPrimary = Color.FromArgb(241, 245, 249);  // #f1f5f9
        public static Color TextSecondary = Color.FromArgb(186, 197, 214);// #bac5d6
        public static Color TextMuted = Color.FromArgb(130, 145, 168);    // #8291a8
        public static Color Danger = Color.FromArgb(239, 68, 68);         // #ef4444
        public static Color Divider = Color.FromArgb(33, 38, 52);         // #212634
        public static Color Switching = Color.FromArgb(245, 158, 11);     // #f59e0b (amber: switching in progress)
        public static bool IsLightTheme = false;
        public static string CurrentThemeMode = "black";

        public static void ApplyTheme(string mode)
        {
            string m = string.IsNullOrWhiteSpace(mode) ? "black" : mode.Trim().ToLowerInvariant();
            CurrentThemeMode = m;
            if (m == "white")
            {
                IsLightTheme = true;
                BgWindow = Color.FromArgb(244, 246, 250);
                BgElevated = Color.FromArgb(255, 255, 255);
                BgSurface = Color.FromArgb(255, 255, 255);
                BgSurfaceHover = Color.FromArgb(238, 242, 247);
                BgInput = Color.FromArgb(255, 255, 255);
                Border = Color.FromArgb(203, 213, 225);
                BorderFocus = Color.FromArgb(225, 29, 72);
                Accent = Color.FromArgb(225, 29, 72);
                AccentHover = Color.FromArgb(244, 63, 94);
                ActiveGreen = Color.FromArgb(22, 163, 74);
                ActiveGreenBg = Color.FromArgb(220, 252, 231);
                TextPrimary = Color.FromArgb(15, 23, 42);
                TextSecondary = Color.FromArgb(51, 65, 85);
                TextMuted = Color.FromArgb(100, 116, 139);
                Danger = Color.FromArgb(220, 38, 38);
                Divider = Color.FromArgb(226, 232, 240);
                Switching = Color.FromArgb(180, 83, 9);
            }
            else if (m == "pop")
            {
                IsLightTheme = false;
                BgWindow = Color.FromArgb(20, 14, 38);
                BgElevated = Color.FromArgb(28, 20, 51);
                BgSurface = Color.FromArgb(36, 26, 66);
                BgSurfaceHover = Color.FromArgb(49, 35, 88);
                BgInput = Color.FromArgb(25, 17, 46);
                Border = Color.FromArgb(74, 53, 122);
                BorderFocus = Color.FromArgb(255, 77, 166);
                Accent = Color.FromArgb(255, 61, 154);
                AccentHover = Color.FromArgb(255, 102, 178);
                ActiveGreen = Color.FromArgb(34, 211, 238);
                ActiveGreenBg = Color.FromArgb(22, 56, 75);
                TextPrimary = Color.FromArgb(250, 245, 255);
                TextSecondary = Color.FromArgb(233, 213, 255);
                TextMuted = Color.FromArgb(183, 148, 244);
                Danger = Color.FromArgb(251, 113, 133);
                Divider = Color.FromArgb(51, 36, 89);
                Switching = Color.FromArgb(251, 146, 60);
            }
            else if (m == "color")
            {
                IsLightTheme = false;
                BgWindow = Color.FromArgb(7, 23, 34);
                BgElevated = Color.FromArgb(12, 34, 51);
                BgSurface = Color.FromArgb(17, 45, 66);
                BgSurfaceHover = Color.FromArgb(24, 59, 86);
                BgInput = Color.FromArgb(10, 29, 43);
                Border = Color.FromArgb(30, 73, 104);
                BorderFocus = Color.FromArgb(34, 211, 238);
                Accent = Color.FromArgb(6, 182, 212);
                AccentHover = Color.FromArgb(34, 211, 238);
                ActiveGreen = Color.FromArgb(52, 211, 153);
                ActiveGreenBg = Color.FromArgb(15, 61, 52);
                TextPrimary = Color.FromArgb(236, 254, 255);
                TextSecondary = Color.FromArgb(165, 243, 252);
                TextMuted = Color.FromArgb(103, 184, 206);
                Danger = Color.FromArgb(248, 113, 113);
                Divider = Color.FromArgb(21, 54, 79);
                Switching = Color.FromArgb(251, 191, 36);
            }
            else
            {
                IsLightTheme = false;
                BgWindow = Color.FromArgb(13, 15, 20);
                BgElevated = Color.FromArgb(19, 22, 30);
                BgSurface = Color.FromArgb(24, 28, 38);
                BgSurfaceHover = Color.FromArgb(34, 40, 54);
                BgInput = Color.FromArgb(16, 19, 26);
                Border = Color.FromArgb(44, 51, 68);
                BorderFocus = Color.FromArgb(244, 63, 94);
                Accent = Color.FromArgb(225, 29, 72);
                AccentHover = Color.FromArgb(244, 63, 94);
                ActiveGreen = Color.FromArgb(34, 197, 94);
                ActiveGreenBg = Color.FromArgb(19, 44, 34);
                TextPrimary = Color.FromArgb(241, 245, 249);
                TextSecondary = Color.FromArgb(186, 197, 214);
                TextMuted = Color.FromArgb(130, 145, 168);
                Danger = Color.FromArgb(239, 68, 68);
                Divider = Color.FromArgb(33, 38, 52);
                Switching = Color.FromArgb(245, 158, 11);
            }
        }

        public static readonly Font FontTitle = new Font("Yu Gothic UI", 11.25f, FontStyle.Bold);
        public static readonly Font FontSubtitle = new Font("Yu Gothic UI", 9.5f, FontStyle.Bold);
        public static readonly Font FontBody = new Font("Yu Gothic UI", 9.25f, FontStyle.Regular);
        public static readonly Font FontBodyBold = new Font("Yu Gothic UI", 9.25f, FontStyle.Bold);
        public static readonly Font FontSmall = new Font("Yu Gothic UI", 8.25f, FontStyle.Regular);
        public static readonly Font FontBadge = new Font("Yu Gothic UI", 7.5f, FontStyle.Bold);

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hWnd, string pszSubAppName, string pszSubIdList);

        public static void RefreshScrollBarTheme(Control control)
        {
            if (control == null || !control.IsHandleCreated) return;
            try { SetWindowTheme(control.Handle, IsLightTheme ? "Explorer" : "DarkMode_Explorer", null); } catch { }
        }

        public static void ApplyDarkScrollBar(Control control)
        {
            if (control == null) return;
            Action apply = delegate
            {
                try
                {
                    if (control.IsHandleCreated)
                    {
                        SetWindowTheme(control.Handle, IsLightTheme ? "Explorer" : "DarkMode_Explorer", null);
                    }
                }
                catch { }
            };
            control.HandleCreated += delegate { apply(); };
            if (control.IsHandleCreated) apply();
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SystemParametersInfo(uint uiAction, uint uiParam, ref bool pvParam, uint fWinIni);

        private const uint SPI_GETCLIENTAREAANIMATION = 0x1042;

        // Respects Windows "Show animations in Windows" (reduced motion) setting
        public static bool AnimationsEnabled()
        {
            try
            {
                bool enabled = true;
                if (SystemParametersInfo(SPI_GETCLIENTAREAANIMATION, 0, ref enabled, 0)) return enabled;
            }
            catch { }
            return true;
        }

        public static Color Mix(Color a, Color b, float t)
        {
            if (t < 0f) t = 0f;
            if (t > 1f) t = 1f;
            return Color.FromArgb(
                (int)(a.R + (b.R - a.R) * t),
                (int)(a.G + (b.G - a.G) * t),
                (int)(a.B + (b.B - a.B) * t));
        }

        [DllImport("user32.dll")]
        public static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        public static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);

        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        private const int DWMWA_BORDER_COLOR = 34;
        private const int DWMWA_CAPTION_COLOR = 35;
        private const int DWMWCP_ROUND = 2;
        private const int DWMWCP_ROUNDSMALL = 3;

        public const int WM_NCLBUTTONDOWN = 0xA1;
        public const int HTCAPTION = 0x2;

        public static void ApplyModernWindowFrame(IntPtr hwnd, bool smallRadius)
        {
            try
            {
                if (hwnd == IntPtr.Zero) return;
                int useDark = 1;
                DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref useDark, sizeof(int));
                int corner = smallRadius ? DWMWCP_ROUNDSMALL : DWMWCP_ROUND;
                DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref corner, sizeof(int));
                int borderColorRef = ColorTranslator.ToWin32(Border);
                DwmSetWindowAttribute(hwnd, DWMWA_BORDER_COLOR, ref borderColorRef, sizeof(int));
                int captionColorRef = ColorTranslator.ToWin32(BgWindow);
                DwmSetWindowAttribute(hwnd, DWMWA_CAPTION_COLOR, ref captionColorRef, sizeof(int));
            }
            catch { }
        }

        public static void ApplyModernWindowFrame(Form form)
        {
            if (form != null && form.IsHandleCreated) ApplyModernWindowFrame(form.Handle, false);
        }

        public static void EnableDragMove(Form form, Control dragTarget)
        {
            dragTarget.MouseDown += delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left)
                {
                    ReleaseCapture();
                    SendMessage(form.Handle, WM_NCLBUTTONDOWN, HTCAPTION, 0);
                }
            };
        }

        public static GraphicsPath RoundedRect(Rectangle bounds, int radius)
        {
            int d = Math.Max(2, radius * 2);
            GraphicsPath path = new GraphicsPath();
            if (bounds.Width <= 0 || bounds.Height <= 0) { path.AddRectangle(bounds); return path; }
            if (d > bounds.Width) d = bounds.Width;
            if (d > bounds.Height) d = bounds.Height;
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private static Image _brandImage;
        private static bool _brandImageLoaded = false;

        private static Image GetBrandImage()
        {
            if (!_brandImageLoaded)
            {
                _brandImageLoaded = true;
                try
                {
                    Assembly asm = Assembly.GetExecutingAssembly();
                    using (Stream s = asm.GetManifestResourceStream("RiotAkakiri.app_icon.png"))
                    {
                        if (s != null)
                        {
                            using (Image tmp = Image.FromStream(s))
                            {
                                _brandImage = new Bitmap(tmp);
                            }
                        }
                    }
                }
                catch { }
            }
            return _brandImage;
        }

        public static void DrawBrandMark(Graphics g, Rectangle rect)
        {
            Image img = GetBrandImage();
            if (img != null)
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(img, rect);
                return;
            }

            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath path = RoundedRect(rect, Math.Max(4, rect.Width / 4)))
            using (LinearGradientBrush brush = new LinearGradientBrush(
                rect, Color.FromArgb(244, 63, 94), Color.FromArgb(190, 18, 60), 45f))
            {
                g.FillPath(brush, path);
            }
            float s = rect.Width / 32f, ox = rect.X, oy = rect.Y;
            using (Pen pen = new Pen(Color.White, Math.Max(1.6f, 2.3f * s)))
            {
                pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round; pen.LineJoin = LineJoin.Round;
                g.DrawLine(pen, ox + 9 * s, oy + 12 * s, ox + 22 * s, oy + 12 * s);
                g.DrawLines(pen, new[] { new PointF(ox + 18 * s, oy + 8 * s), new PointF(ox + 22 * s, oy + 12 * s), new PointF(ox + 18 * s, oy + 16 * s) });
                g.DrawLine(pen, ox + 23 * s, oy + 20 * s, ox + 10 * s, oy + 20 * s);
                g.DrawLines(pen, new[] { new PointF(ox + 14 * s, oy + 16 * s), new PointF(ox + 10 * s, oy + 20 * s), new PointF(ox + 14 * s, oy + 24 * s) });
            }
        }

        public static Icon CreateTrayIcon()
        {
            try
            {
                Assembly asm = Assembly.GetExecutingAssembly();
                using (Stream s = asm.GetManifestResourceStream("RiotAkakiri.app.ico"))
                {
                    if (s != null)
                    {
                        return new Icon(s);
                    }
                }
            }
            catch { }

            try
            {
                Icon assoc = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (assoc != null) return assoc;
            }
            catch { }

            using (Bitmap bmp = new Bitmap(32, 32))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                DrawBrandMark(g, new Rectangle(2, 2, 28, 28));
                return Icon.FromHandle(bmp.GetHicon());
            }
        }

        public static ContextMenuStrip CreateModernContextMenu()
        {
            ContextMenuStrip cms = new ContextMenuStrip
            {
                BackColor = BgElevated,
                ForeColor = TextPrimary,
                Font = FontBody,
                ShowImageMargin = true,
                ShowCheckMargin = false,
                Padding = new Padding(5, 6, 5, 6),
                DropShadowEnabled = true,
                Renderer = new ModernMenuRenderer()
            };
            cms.HandleCreated += delegate { ApplyModernWindowFrame(cms.Handle, true); };
            cms.Opened += delegate { ApplyModernWindowFrame(cms.Handle, true); };
            return cms;
        }
    }
}
