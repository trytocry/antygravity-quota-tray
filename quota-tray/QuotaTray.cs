using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace AntigravityQuotaTray
{
    public class QuotaItem
    {
        public string Kind;
        public string Label;
        public int Remaining;
        public string ResetText;
        public bool ResetActive;
    }

    public class QuotaGroup
    {
        public string Model;
        public List<QuotaItem> Items = new List<QuotaItem>();
    }

    public class QuotaSnapshot
    {
        public DateTime UpdatedAt;
        public List<QuotaGroup> Groups = new List<QuotaGroup>();
        public string Error;
    }

    // Палитра Windows 11 Fluent (светлая и тёмная темы).
    public class FluentPalette
    {
        public bool IsLight;
        public Color FlyoutBg;
        public Color FlyoutBorder;
        public Color CardBg;
        public Color CardBorder;
        public Color TextPrimary;
        public Color TextSecondary;
        public Color TextMuted;
        public Color TrackBg;
        public Color ButtonBg;
        public Color ButtonHover;
        public Color ButtonBorder;
        public Color ToneOk;
        public Color ToneWarn;
        public Color ToneDanger;

        public static FluentPalette FromWindowsTheme()
        {
            bool light = ThemeHelper.IsAppsLightTheme();
            FluentPalette p = new FluentPalette();
            p.IsLight = light;
            if (light)
            {
                p.FlyoutBg = Color.FromArgb(249, 249, 249);
                p.FlyoutBorder = Color.FromArgb(224, 224, 224);
                p.CardBg = Color.FromArgb(255, 255, 255);
                p.CardBorder = Color.FromArgb(232, 232, 232);
                p.TextPrimary = Color.FromArgb(26, 26, 26);
                p.TextSecondary = Color.FromArgb(95, 95, 95);
                p.TextMuted = Color.FromArgb(118, 118, 118);
                p.TrackBg = Color.FromArgb(232, 232, 232);
                p.ButtonBg = Color.FromArgb(255, 255, 255);
                p.ButtonHover = Color.FromArgb(243, 243, 243);
                p.ButtonBorder = Color.FromArgb(214, 214, 214);
                p.ToneOk = Color.FromArgb(16, 124, 16);
                p.ToneWarn = Color.FromArgb(157, 93, 0);
                p.ToneDanger = Color.FromArgb(196, 43, 28);
            }
            else
            {
                p.FlyoutBg = Color.FromArgb(32, 32, 32);
                p.FlyoutBorder = Color.FromArgb(56, 56, 56);
                p.CardBg = Color.FromArgb(43, 43, 43);
                p.CardBorder = Color.FromArgb(62, 62, 62);
                p.TextPrimary = Color.FromArgb(243, 243, 243);
                p.TextSecondary = Color.FromArgb(172, 172, 172);
                p.TextMuted = Color.FromArgb(142, 142, 142);
                p.TrackBg = Color.FromArgb(62, 62, 62);
                p.ButtonBg = Color.FromArgb(45, 45, 45);
                p.ButtonHover = Color.FromArgb(58, 58, 58);
                p.ButtonBorder = Color.FromArgb(74, 74, 74);
                p.ToneOk = Color.FromArgb(108, 203, 95);
                p.ToneWarn = Color.FromArgb(252, 225, 0);
                p.ToneDanger = Color.FromArgb(255, 153, 164);
            }
            return p;
        }

        public Color GetTone(int remaining)
        {
            if (remaining >= 50) return ToneOk;
            if (remaining >= 20) return ToneWarn;
            return ToneDanger;
        }
    }

    public static class ThemeHelper
    {
        private const string PersonalizePath = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

        public static bool IsSystemLightTheme()
        {
            return ReadRegistryBool("SystemUsesLightTheme", true);
        }

        public static bool IsAppsLightTheme()
        {
            return ReadRegistryBool("AppsUseLightTheme", IsSystemLightTheme());
        }

        private static bool ReadRegistryBool(string valueName, bool fallback)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(PersonalizePath, false))
                {
                    if (key == null) return fallback;
                    object val = key.GetValue(valueName);
                    if (val is int) return ((int)val) != 0;
                }
            }
            catch { }
            return fallback;
        }

        public static GraphicsPath CreateRoundedRect(Rectangle bounds, int radius)
        {
            int d = radius * 2;
            GraphicsPath path = new GraphicsPath();
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    internal static class Win32
    {
        public const int WS_EX_TOPMOST = 0x00000008;
        public const int WS_EX_TOOLWINDOW = 0x00000080;
        public const int WS_EX_LAYERED = 0x00080000;
        public const int WS_EX_NOACTIVATE = 0x08000000;

        public const int WM_MOUSEACTIVATE = 0x0021;
        public const int MA_NOACTIVATE = 3;

        public const uint SWP_NOSIZE = 0x0001;
        public const uint SWP_NOMOVE = 0x0002;
        public const uint SWP_NOACTIVATE = 0x0010;
        public const uint SWP_SHOWWINDOW = 0x0040;

        public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        public const uint GW_HWNDPREV = 3;
        public const uint MONITOR_DEFAULTTOPRIMARY = 1;

        public const byte AC_SRC_OVER = 0x00;
        public const byte AC_SRC_ALPHA = 0x01;
        public const int ULW_ALPHA = 0x00000002;

        public const int DT_CENTER = 0x0001;
        public const int DT_SINGLELINE = 0x0020;
        public const int DT_NOPREFIX = 0x0800;
        public const int DT_CALCRECT = 0x0400;

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT
        {
            public int X;
            public int Y;
            public POINT(int x, int y) { X = x; Y = y; }
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct SIZE
        {
            public int cx;
            public int cy;
            public SIZE(int w, int h) { cx = w; cy = h; }
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
            public int Width { get { return Right - Left; } }
            public int Height { get { return Bottom - Top; } }
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        public struct BLENDFUNCTION
        {
            public byte BlendOp;
            public byte BlendFlags;
            public byte SourceConstantAlpha;
            public byte AlphaFormat;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct BITMAPINFOHEADER
        {
            public uint biSize;
            public int biWidth;
            public int biHeight;
            public ushort biPlanes;
            public ushort biBitCount;
            public uint biCompression;
            public uint biSizeImage;
            public int biXPelsPerMeter;
            public int biYPelsPerMeter;
            public uint biClrUsed;
            public uint biClrImportant;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct LOGFONTW
        {
            public int lfHeight;
            public int lfWidth;
            public int lfEscapement;
            public int lfOrientation;
            public int lfWeight;
            public byte lfItalic;
            public byte lfUnderline;
            public byte lfStrikeOut;
            public byte lfCharSet;
            public byte lfOutPrecision;
            public byte lfClipPrecision;
            public byte lfQuality;
            public byte lfPitchAndFamily;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string lfFaceName;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct MONITORINFO
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern IntPtr FindWindowEx(IntPtr hwndParent, IntPtr hwndChildAfter, string lpszClass, string lpszWindow);

        [DllImport("user32.dll")]
        public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        public static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);

        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll")]
        public static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

        [DllImport("user32.dll")]
        public static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

        [DllImport("shell32.dll")]
        public static extern int SHQueryUserNotificationState(out int pquns);

        [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
        public static extern bool UpdateLayeredWindow(
            IntPtr hwnd,
            IntPtr hdcDst,
            ref POINT pptDst,
            ref SIZE psize,
            IntPtr hdcSrc,
            ref POINT pptSrc,
            int crKey,
            ref BLENDFUNCTION pblend,
            int dwFlags
        );

        [DllImport("user32.dll")]
        public static extern IntPtr GetDC(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [DllImport("gdi32.dll")]
        public static extern IntPtr CreateCompatibleDC(IntPtr hdc);

        [DllImport("gdi32.dll")]
        public static extern bool DeleteDC(IntPtr hdc);

        [DllImport("gdi32.dll")]
        public static extern IntPtr SelectObject(IntPtr hdc, IntPtr hgdiobj);

        [DllImport("gdi32.dll")]
        public static extern bool DeleteObject(IntPtr hObject);

        [DllImport("gdi32.dll")]
        public static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFOHEADER pbmi, uint iUsage, out IntPtr ppvBits, IntPtr hSection, uint dwOffset);

        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr CreateFontIndirectW(ref LOGFONTW lplf);

        [DllImport("gdi32.dll")]
        public static extern int SetBkMode(IntPtr hdc, int iBkMode);

        [DllImport("gdi32.dll")]
        public static extern uint SetTextColor(IntPtr hdc, uint crColor);

        [DllImport("gdi32.dll")]
        public static extern int GetDeviceCaps(IntPtr hdc, int nIndex);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int DrawTextW(IntPtr hdc, string lpchText, int cchText, ref RECT lprc, int format);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern uint PrivateExtractIconsW(
            string lpszFile,
            int nIconIndex,
            int cxIcon,
            int cyIcon,
            out IntPtr phicon,
            out uint piconid,
            uint nIcons,
            uint flags
        );

        [DllImport("user32.dll")]
        public static extern bool DrawIconEx(
            IntPtr hdc,
            int xLeft,
            int yTop,
            IntPtr hIcon,
            int cxWidth,
            int cyWidth,
            uint istepIfAniCur,
            IntPtr hbrFlickerFreeDraw,
            uint diFlags
        );

        [DllImport("user32.dll")]
        public static extern bool DestroyIcon(IntPtr hIcon);
    }

    public enum BadgeIconMode
    {
        Color = 0,
        Monochrome = 1,
        Hidden = 2
    }

    // Нативный прозрачный виджет прямо на панели задач Windows 11 (слева от стрелки "^").
    // Шрифт Segoe UI Variable Text (-13px при 96 DPI -> ровно 9px высота цифр на строках tb+19..tb+27, один в один с "РУС" и часами).
    public class TaskbarBadgeWindow : Form
    {
        private readonly ToolTip _toolTip;
        private readonly Action _onLeftClick;
        private readonly ContextMenuStrip _contextMenu;

        private string _text = "…";
        private int _pct = -1;
        private bool _isError;
        private bool _hovered;
        private bool _popupOpen;
        private string _fontFace;
        private BadgeIconMode _iconMode = BadgeIconMode.Monochrome;

        // Кэш исходной 256x256 ленты Antigravity (без белой подложки): un-whitened RGBA + bbox.
        private byte[] _rawRibbon256;
        private int _ribMinX, _ribMaxX, _ribMinY, _ribMaxY;
        private bool _ribbonLoaded;

        public bool IsDockedOnTaskbar { get; private set; }

        public TaskbarBadgeWindow(ContextMenuStrip menu, Action onLeftClick)
        {
            _contextMenu = menu;
            _onLeftClick = onLeftClick;
            _fontFace = ResolveTaskbarFontName();

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            Size = new Size(42, 48);
            Location = new Point(-2000, -2000);

            _toolTip = new ToolTip();
            _toolTip.InitialDelay = 250;
            _toolTip.ReshowDelay = 100;
            _toolTip.ShowAlways = true;

            MouseEnter += delegate
            {
                if (!_hovered)
                {
                    _hovered = true;
                    RedrawLayered();
                }
            };
            MouseLeave += delegate
            {
                if (_hovered)
                {
                    _hovered = false;
                    RedrawLayered();
                }
            };
            MouseClick += delegate(object sender, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left)
                {
                    _onLeftClick();
                }
                else if (e.Button == MouseButtons.Right)
                {
                    Win32.SetForegroundWindow(Handle);
                    _contextMenu.Show(Cursor.Position);
                }
            };
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= Win32.WS_EX_LAYERED | Win32.WS_EX_TOOLWINDOW | Win32.WS_EX_NOACTIVATE | Win32.WS_EX_TOPMOST;
                return cp;
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Win32.WM_MOUSEACTIVATE)
            {
                m.Result = new IntPtr(Win32.MA_NOACTIVATE);
                return;
            }
            base.WndProc(ref m);
        }

        public BadgeIconMode IconMode
        {
            get { return _iconMode; }
            set
            {
                if (_iconMode != value)
                {
                    _iconMode = value;
                    SyncWithTaskbar(true);
                }
            }
        }

        public void SetPopupOpen(bool open)
        {
            if (_popupOpen != open)
            {
                _popupOpen = open;
                RedrawLayered();
            }
        }

        public void SetTooltipText(string tip)
        {
            if (!IsDisposed)
            {
                _toolTip.SetToolTip(this, tip ?? "");
            }
        }

        public void SetBadgeState(string text, int pct, bool isError)
        {
            _text = string.IsNullOrEmpty(text) ? "…" : text;
            _pct = pct;
            _isError = isError;
            SyncWithTaskbar(true);
        }

        // Проверяет положение панели задач, полноэкранные окна и Z-порядок.
        public void SyncWithTaskbar(bool forceRedraw)
        {
            if (IsDisposed) return;

            IntPtr shellTray = Win32.FindWindow("Shell_TrayWnd", null);
            if (shellTray == IntPtr.Zero)
            {
                IsDockedOnTaskbar = false;
                if (Visible) Hide();
                return;
            }

            Win32.RECT shellRect;
            if (!Win32.GetWindowRect(shellTray, out shellRect) || shellRect.Height <= 0 || shellRect.Width <= 0)
            {
                IsDockedOnTaskbar = false;
                if (Visible) Hide();
                return;
            }

            if (IsFullscreenCoveringMonitor(shellTray, shellRect) || IsTaskbarAutoHidden(shellTray, shellRect))
            {
                IsDockedOnTaskbar = true;
                if (Visible) Hide();
                return;
            }

            IsDockedOnTaskbar = true;

            int dpi = GetSystemDpi();
            int targetH = shellRect.Height;
            int textW = MeasureNativeTextWidth(_text, dpi);
            int sidePad = (int)Math.Round(8.0 * dpi / 96.0);
            bool hasIcon = (_iconMode != BadgeIconMode.Hidden) && EnsureRibbonLoaded();
            int iconW = hasIcon ? (int)Math.Round(13.0 * dpi / 96.0) : 0;
            int iconGap = hasIcon ? (int)Math.Round(5.0 * dpi / 96.0) : 0;
            int targetW = Math.Max(
                (int)Math.Round(36.0 * dpi / 96.0),
                sidePad + iconW + iconGap + textW + sidePad
            );

            IntPtr trayNotify = Win32.FindWindowEx(shellTray, IntPtr.Zero, "TrayNotifyWnd", null);
            Win32.RECT notifyRect;
            int gap = (int)Math.Round(2.0 * dpi / 96.0);
            int targetX;
            if (trayNotify != IntPtr.Zero && Win32.GetWindowRect(trayNotify, out notifyRect) && notifyRect.Width > 0)
            {
                targetX = notifyRect.Left - targetW - gap;
            }
            else
            {
                targetX = shellRect.Right - targetW - (int)Math.Round(160.0 * dpi / 96.0);
            }
            int targetY = shellRect.Top;

            bool rectChanged = (Left != targetX || Top != targetY || Width != targetW || Height != targetH);
            bool sizeChanged = (Width != targetW || Height != targetH);

            if (!Visible)
            {
                Bounds = new Rectangle(targetX, targetY, targetW, targetH);
                Show();
                RedrawLayered();
                Win32.SetWindowPos(Handle, Win32.HWND_TOPMOST, targetX, targetY, targetW, targetH, Win32.SWP_NOACTIVATE | Win32.SWP_SHOWWINDOW);
                return;
            }

            if (rectChanged)
            {
                Bounds = new Rectangle(targetX, targetY, targetW, targetH);
                if (sizeChanged || forceRedraw)
                {
                    RedrawLayered();
                }
                else
                {
                    Win32.SetWindowPos(Handle, Win32.HWND_TOPMOST, targetX, targetY, targetW, targetH, Win32.SWP_NOACTIVATE);
                }
            }
            else if (forceRedraw)
            {
                RedrawLayered();
            }

            // Если пользователь кликнул по панели задач и Shell_TrayWnd поднялся выше нас в TOPMOST-слое — возвращаемся наверх.
            if (IsWindowAboveUs(shellTray))
            {
                Win32.SetWindowPos(Handle, Win32.HWND_TOPMOST, 0, 0, 0, 0, Win32.SWP_NOMOVE | Win32.SWP_NOSIZE | Win32.SWP_NOACTIVATE);
            }
        }

        private bool IsWindowAboveUs(IntPtr otherHwnd)
        {
            if (!IsHandleCreated || otherHwnd == IntPtr.Zero) return false;
            IntPtr cur = Handle;
            for (int i = 0; i < 40; i++)
            {
                cur = Win32.GetWindow(cur, Win32.GW_HWNDPREV);
                if (cur == IntPtr.Zero) break;
                if (cur == otherHwnd) return true;
            }
            return false;
        }

        private static bool IsTaskbarAutoHidden(IntPtr shellTray, Win32.RECT shellRect)
        {
            IntPtr mon = Win32.MonitorFromWindow(shellTray, Win32.MONITOR_DEFAULTTOPRIMARY);
            if (mon == IntPtr.Zero) return false;
            Win32.MONITORINFO mi = new Win32.MONITORINFO();
            mi.cbSize = Marshal.SizeOf(typeof(Win32.MONITORINFO));
            if (!Win32.GetMonitorInfo(mon, ref mi)) return false;
            // Если панель задач уехала за край монитора (видна только полоска 1-3px).
            if (shellRect.Top >= mi.rcMonitor.Bottom - 4) return true;
            if (shellRect.Bottom <= mi.rcMonitor.Top + 4) return true;
            return false;
        }

        private bool IsFullscreenCoveringMonitor(IntPtr shellTray, Win32.RECT shellRect)
        {
            int quns;
            if (Win32.SHQueryUserNotificationState(out quns) == 0)
            {
                // 3 = QUNS_RUNNING_D3D_FULL_SCREEN, 4 = QUNS_PRESENTATION_MODE
                if (quns == 3 || quns == 4) return true;
            }

            IntPtr fg = Win32.GetForegroundWindow();
            if (fg == IntPtr.Zero || fg == shellTray || fg == Handle) return false;

            StringBuilder sb = new StringBuilder(64);
            Win32.GetClassName(fg, sb, sb.Capacity);
            string cls = sb.ToString();
            if (cls == "Progman" || cls == "WorkerW" || cls == "Shell_TrayWnd" || cls == "Shell_SecondaryTrayWnd")
            {
                return false;
            }

            IntPtr mon = Win32.MonitorFromWindow(shellTray, Win32.MONITOR_DEFAULTTOPRIMARY);
            if (mon == IntPtr.Zero) return false;
            Win32.MONITORINFO mi = new Win32.MONITORINFO();
            mi.cbSize = Marshal.SizeOf(typeof(Win32.MONITORINFO));
            if (!Win32.GetMonitorInfo(mon, ref mi)) return false;

            Win32.RECT fgRect;
            if (!Win32.GetWindowRect(fg, out fgRect)) return false;

            return fgRect.Left <= mi.rcMonitor.Left &&
                   fgRect.Top <= mi.rcMonitor.Top &&
                   fgRect.Right >= mi.rcMonitor.Right &&
                   fgRect.Bottom >= mi.rcMonitor.Bottom;
        }

        private static int GetSystemDpi()
        {
            IntPtr hdc = Win32.GetDC(IntPtr.Zero);
            if (hdc == IntPtr.Zero) return 96;
            try
            {
                int dpi = Win32.GetDeviceCaps(hdc, 88);
                return dpi > 0 ? dpi : 96;
            }
            finally
            {
                Win32.ReleaseDC(IntPtr.Zero, hdc);
            }
        }

        private static string ResolveTaskbarFontName()
        {
            string[] candidates = new string[] { "Segoe UI Variable Text", "Segoe UI Variable Small", "Segoe UI" };
            using (InstalledFontCollection fonts = new InstalledFontCollection())
            {
                foreach (string c in candidates)
                {
                    foreach (FontFamily ff in fonts.Families)
                    {
                        if (string.Equals(ff.Name, c, StringComparison.OrdinalIgnoreCase))
                        {
                            return ff.Name;
                        }
                    }
                }
            }
            return "Segoe UI";
        }

        private static Win32.LOGFONTW CreateTaskbarLogFont(string faceName, int dpi)
        {
            Win32.LOGFONTW lf = new Win32.LOGFONTW();
            // При 96 DPI: -13 даёт ровно 9px высоты прописных/цифр — попиксельно совпадает с "РУС" и "23:11" в Windows 11.
            lf.lfHeight = -(int)Math.Round(13.0 * dpi / 96.0);
            lf.lfWeight = 400;
            lf.lfCharSet = 1;
            lf.lfQuality = 5; // CLEARTYPE_QUALITY — точное совпадение толщины штриха с системным рендером Windows 11
            lf.lfFaceName = faceName;
            return lf;
        }

        private int MeasureNativeTextWidth(string text, int dpi)
        {
            IntPtr screenDc = Win32.GetDC(IntPtr.Zero);
            IntPtr memDc = Win32.CreateCompatibleDC(screenDc);
            Win32.LOGFONTW lf = CreateTaskbarLogFont(_fontFace, dpi);
            IntPtr hFont = Win32.CreateFontIndirectW(ref lf);
            IntPtr oldFont = Win32.SelectObject(memDc, hFont);
            try
            {
                Win32.RECT rc = new Win32.RECT();
                rc.Left = 0; rc.Top = 0; rc.Right = 200; rc.Bottom = 60;
                Win32.DrawTextW(memDc, text, -1, ref rc, Win32.DT_CALCRECT | Win32.DT_SINGLELINE | Win32.DT_NOPREFIX);
                return Math.Max(14, rc.Width);
            }
            finally
            {
                Win32.SelectObject(memDc, oldFont);
                Win32.DeleteObject(hFont);
                Win32.DeleteDC(memDc);
                Win32.ReleaseDC(IntPtr.Zero, screenDc);
            }
        }

        // Извлекает 256x256 иконку из Antigravity.exe и вырезает чистую ленту "A" без белой подложки.
        private bool EnsureRibbonLoaded()
        {
            if (_ribbonLoaded) return _rawRibbon256 != null;
            _ribbonLoaded = true;

            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string progFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string[] candidates = new string[]
            {
                Path.Combine(localAppData ?? "", "Programs", "antigravity", "Antigravity.exe"),
                Path.Combine(progFiles ?? "", "Antigravity", "Antigravity.exe")
            };

            string exePath = null;
            foreach (string c in candidates)
            {
                if (!string.IsNullOrEmpty(c) && File.Exists(c))
                {
                    exePath = c;
                    break;
                }
            }
            if (exePath == null) return false;

            IntPtr hIcon;
            uint iconId;
            if (Win32.PrivateExtractIconsW(exePath, 0, 256, 256, out hIcon, out iconId, 1, 0) == 0 || hIcon == IntPtr.Zero)
            {
                return false;
            }

            const int W = 256;
            const int H = 256;
            IntPtr screenDc = Win32.GetDC(IntPtr.Zero);
            IntPtr memDc = Win32.CreateCompatibleDC(screenDc);
            Win32.BITMAPINFOHEADER bmi = new Win32.BITMAPINFOHEADER();
            bmi.biSize = (uint)Marshal.SizeOf(typeof(Win32.BITMAPINFOHEADER));
            bmi.biWidth = W;
            bmi.biHeight = -H;
            bmi.biPlanes = 1;
            bmi.biBitCount = 32;

            IntPtr bits;
            IntPtr hBmp = Win32.CreateDIBSection(memDc, ref bmi, 0, out bits, IntPtr.Zero, 0);
            IntPtr oldBmp = Win32.SelectObject(memDc, hBmp);

            try
            {
                byte[] buf = new byte[W * H * 4];
                Marshal.Copy(buf, 0, bits, buf.Length);
                Win32.DrawIconEx(memDc, 0, 0, hIcon, W, H, 0, IntPtr.Zero, 3);
                Marshal.Copy(bits, buf, 0, buf.Length);

                // Область [45..210, 45..210] целиком лежит внутри белого скруглённого квадрата вдали от его серой рамки.
                byte[] clean = new byte[W * H * 4];
                int minX = W, maxX = -1, minY = H, maxY = -1;

                for (int y = 45; y <= 210; y++)
                {
                    int row = y * W * 4;
                    for (int x = 45; x <= 210; x++)
                    {
                        int o = row + x * 4;
                        int b = buf[o];
                        int g = buf[o + 1];
                        int r = buf[o + 2];
                        int aOrig = buf[o + 3];
                        if (aOrig < 128) continue;

                        int dist = Math.Max(255 - r, Math.Max(255 - g, 255 - b));
                        if (dist <= 8) continue;

                        double a = dist >= 160 ? 1.0 : (dist - 8.0) / 152.0;
                        // Убираем белую подмесь с полупрозрачной кромки: pC = max(0, C - 255 * (1 - a)).
                        int pR = (int)Math.Round(Math.Max(0.0, r - 255.0 * (1.0 - a)));
                        int pG = (int)Math.Round(Math.Max(0.0, g - 255.0 * (1.0 - a)));
                        int pB = (int)Math.Round(Math.Max(0.0, b - 255.0 * (1.0 - a)));
                        int pA = (int)Math.Round(a * 255.0);

                        clean[o] = (byte)Math.Min(pA, pB);
                        clean[o + 1] = (byte)Math.Min(pA, pG);
                        clean[o + 2] = (byte)Math.Min(pA, pR);
                        clean[o + 3] = (byte)pA;

                        if (dist > 18)
                        {
                            if (x < minX) minX = x;
                            if (x > maxX) maxX = x;
                            if (y < minY) minY = y;
                            if (y > maxY) maxY = y;
                        }
                    }
                }

                if (maxX > minX && maxY > minY)
                {
                    _rawRibbon256 = clean;
                    _ribMinX = minX;
                    _ribMaxX = maxX;
                    _ribMinY = minY;
                    _ribMaxY = maxY;
                    return true;
                }
                return false;
            }
            finally
            {
                Win32.SelectObject(memDc, oldBmp);
                Win32.DeleteObject(hBmp);
                Win32.DeleteDC(memDc);
                Win32.ReleaseDC(IntPtr.Zero, screenDc);
                Win32.DestroyIcon(hIcon);
            }
        }

        // Суперсэмплирует ленту Antigravity в нужный размер (например 14x13 px) и накладывает поверх outPixels.
        private void CompositeAntigravityIcon(byte[] outPixels, int bufW, int bufH, int dstX, int dstY, int iconW, int iconH, Color monoCol, bool monochrome)
        {
            if (_rawRibbon256 == null || iconW <= 0 || iconH <= 0) return;

            int srcW = _ribMaxX - _ribMinX + 1;
            int srcH = _ribMaxY - _ribMinY + 1;

            for (int oy = 0; oy < iconH; oy++)
            {
                int ty = dstY + oy;
                if (ty < 0 || ty >= bufH) continue;

                int sy0 = _ribMinY + (oy * srcH) / iconH;
                int sy1 = _ribMinY + ((oy + 1) * srcH) / iconH;
                if (sy1 <= sy0) sy1 = sy0 + 1;

                int dRow = ty * bufW * 4;

                for (int ox = 0; ox < iconW; ox++)
                {
                    int tx = dstX + ox;
                    if (tx < 0 || tx >= bufW) continue;

                    int sx0 = _ribMinX + (ox * srcW) / iconW;
                    int sx1 = _ribMinX + ((ox + 1) * srcW) / iconW;
                    if (sx1 <= sx0) sx1 = sx0 + 1;

                    long sumB = 0, sumG = 0, sumR = 0, sumA = 0;
                    int count = 0;

                    for (int sy = sy0; sy < sy1; sy++)
                    {
                        int sRow = sy * 256 * 4;
                        for (int sx = sx0; sx < sx1; sx++)
                        {
                            int so = sRow + sx * 4;
                            sumB += _rawRibbon256[so];
                            sumG += _rawRibbon256[so + 1];
                            sumR += _rawRibbon256[so + 2];
                            sumA += _rawRibbon256[so + 3];
                            count++;
                        }
                    }

                    if (count == 0) continue;
                    int srcA = (int)((sumA + count / 2) / count);
                    if (srcA <= 0) continue;

                    int srcB, srcG, srcR;
                    if (monochrome)
                    {
                        // Коэффициент 0.90 выравнивает оптическую массу сплошного силуэта (total_ink ~45) под тонкие контурные значки звука (46.8) и Wi-Fi (48.9).
                        srcA = (srcA * 90 + 50) / 100;
                        if (srcA <= 0) continue;
                        srcR = (monoCol.R * srcA + 127) / 255;
                        srcG = (monoCol.G * srcA + 127) / 255;
                        srcB = (monoCol.B * srcA + 127) / 255;
                    }
                    else
                    {
                        srcB = (int)((sumB + count / 2) / count);
                        srcG = (int)((sumG + count / 2) / count);
                        srcR = (int)((sumR + count / 2) / count);
                    }

                    int dstO = dRow + tx * 4;
                    int invA = 255 - srcA;

                    int outB = srcB + (outPixels[dstO] * invA + 127) / 255;
                    int outG = srcG + (outPixels[dstO + 1] * invA + 127) / 255;
                    int outR = srcR + (outPixels[dstO + 2] * invA + 127) / 255;
                    int outA = srcA + (outPixels[dstO + 3] * invA + 127) / 255;

                    outPixels[dstO] = (byte)(outB > 255 ? 255 : outB);
                    outPixels[dstO + 1] = (byte)(outG > 255 ? 255 : outG);
                    outPixels[dstO + 2] = (byte)(outR > 255 ? 255 : outR);
                    outPixels[dstO + 3] = (byte)(outA > 255 ? 255 : outA);
                }
            }
        }

        // Отрисовывает попиксельный 32-битный буфер с premultiplied alpha и выводит через UpdateLayeredWindow.
        private void RedrawLayered()
        {
            if (!IsHandleCreated || Width <= 0 || Height <= 0) return;

            int w = Width;
            int h = Height;
            int dpi = GetSystemDpi();
            bool lightTaskbar = ThemeHelper.IsSystemLightTheme();

            Color textCol;
            if (_isError || (_pct >= 0 && _pct < 20))
            {
                textCol = lightTaskbar ? Color.FromArgb(196, 43, 28) : Color.FromArgb(255, 115, 115);
            }
            else
            {
                textCol = lightTaskbar ? Color.FromArgb(24, 24, 24) : Color.FromArgb(246, 246, 246);
            }

            byte[] outPixels = new byte[w * h * 4];

            // 1. Скруглённая область кнопки: при наведении/открытом попапе — нативная плашка Windows 11,
            // в покое — невидимый слой alpha=1, чтобы клики и наведение стабильно ловились по всей кнопке, а не только по штрихам букв.
            using (Bitmap pillBmp = new Bitmap(w, h, PixelFormat.Format32bppPArgb))
            {
                using (Graphics g = Graphics.FromImage(pillBmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.Clear(Color.Transparent);

                    int marginY = (int)Math.Round(4.0 * dpi / 96.0);
                    int radius = Math.Max(3, (int)Math.Round(4.0 * dpi / 96.0));
                    Rectangle pillRect = new Rectangle(1, marginY, Math.Max(4, w - 3), Math.Max(8, h - marginY * 2 - 1));

                    if (_hovered || _popupOpen)
                    {
                        Color fill = lightTaskbar
                            ? Color.FromArgb(_popupOpen ? 185 : 140, 255, 255, 255)
                            : Color.FromArgb(_popupOpen ? 36 : 24, 255, 255, 255);
                        Color border = lightTaskbar
                            ? Color.FromArgb(18, 0, 0, 0)
                            : Color.FromArgb(22, 255, 255, 255);

                        using (GraphicsPath path = ThemeHelper.CreateRoundedRect(pillRect, radius))
                        using (SolidBrush fb = new SolidBrush(fill))
                        using (Pen bp = new Pen(border, 1f))
                        {
                            g.FillPath(fb, path);
                            g.DrawPath(bp, path);
                        }
                    }
                    else
                    {
                        using (SolidBrush hitBrush = new SolidBrush(Color.FromArgb(1, 0, 0, 0)))
                        {
                            g.FillRectangle(hitBrush, pillRect);
                        }
                    }
                }

                BitmapData bd = pillBmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
                try
                {
                    Marshal.Copy(bd.Scan0, outPixels, 0, outPixels.Length);
                }
                finally
                {
                    pillBmp.UnlockBits(bd);
                }
            }

            int sidePad = (int)Math.Round(8.0 * dpi / 96.0);
            bool hasIcon = (_iconMode != BadgeIconMode.Hidden) && EnsureRibbonLoaded();
            int iconW = hasIcon ? (int)Math.Round(13.0 * dpi / 96.0) : 0;
            int iconH = hasIcon ? (int)Math.Round(11.0 * dpi / 96.0) : 0;
            int iconGap = hasIcon ? (int)Math.Round(5.0 * dpi / 96.0) : 0;

            if (hasIcon)
            {
                int iconX = sidePad;
                int iconY = (h - iconH) / 2;
                CompositeAntigravityIcon(
                    outPixels,
                    w,
                    h,
                    iconX,
                    iconY,
                    iconW,
                    iconH,
                    textCol,
                    _iconMode == BadgeIconMode.Monochrome
                );
            }

            // 2. Рендерим текст через нативный Win32 GDI, находим точные строки глифов и центрируем ровно в (h - gh) / 2.
            IntPtr screenDc = Win32.GetDC(IntPtr.Zero);
            IntPtr textDc = Win32.CreateCompatibleDC(screenDc);
            IntPtr outDc = Win32.CreateCompatibleDC(screenDc);

            Win32.BITMAPINFOHEADER bmi = new Win32.BITMAPINFOHEADER();
            bmi.biSize = (uint)Marshal.SizeOf(typeof(Win32.BITMAPINFOHEADER));
            bmi.biWidth = w;
            bmi.biHeight = -h; // top-down
            bmi.biPlanes = 1;
            bmi.biBitCount = 32;

            IntPtr textBits;
            IntPtr outBits;
            IntPtr hTextBmp = Win32.CreateDIBSection(textDc, ref bmi, 0, out textBits, IntPtr.Zero, 0);
            IntPtr hOutBmp = Win32.CreateDIBSection(outDc, ref bmi, 0, out outBits, IntPtr.Zero, 0);

            IntPtr oldTextBmp = Win32.SelectObject(textDc, hTextBmp);
            IntPtr oldOutBmp = Win32.SelectObject(outDc, hOutBmp);

            Win32.LOGFONTW lf = CreateTaskbarLogFont(_fontFace, dpi);
            IntPtr hFont = Win32.CreateFontIndirectW(ref lf);
            IntPtr oldFont = Win32.SelectObject(textDc, hFont);

            try
            {
                byte[] textPixels = new byte[w * h * 4];
                if (lightTaskbar)
                {
                    for (int i = 0; i < textPixels.Length; i++) textPixels[i] = 255;
                }
                Marshal.Copy(textPixels, 0, textBits, textPixels.Length);

                Win32.SetBkMode(textDc, 1);
                // На светлой панели задач рисуем чёрным по белому (чтобы GDI не включал тёмнофоновое утолщение штрихов).
                Win32.SetTextColor(textDc, lightTaskbar ? 0x00000000u : 0x00FFFFFFu);
                Win32.RECT rc = new Win32.RECT();
                rc.Left = hasIcon ? (sidePad + iconW + iconGap) : 0;
                rc.Top = 0;
                rc.Right = hasIcon ? (w - sidePad) : w;
                rc.Bottom = h;
                Win32.DrawTextW(textDc, _text, -1, ref rc, Win32.DT_NOPREFIX | Win32.DT_CENTER | Win32.DT_SINGLELINE);

                Marshal.Copy(textBits, textPixels, 0, textPixels.Length);

                int gyMin = h;
                int gyMax = -1;
                for (int y = 0; y < h; y++)
                {
                    int rowOff = y * w * 4;
                    for (int x = 0; x < w; x++)
                    {
                        int o = rowOff + x * 4;
                        int sum = textPixels[o] + textPixels[o + 1] + textPixels[o + 2];
                        int inkSum = lightTaskbar ? (765 - sum) : sum;
                        if (inkSum > 20)
                        {
                            if (y < gyMin) gyMin = y;
                            if (y > gyMax) gyMax = y;
                        }
                    }
                }

                if (gyMax >= gyMin)
                {
                    int gh = gyMax - gyMin + 1;
                    // При h=48 и gh=9: targetTop = (48 - 9) / 2 = 19 -> строки 19..27, один в один с "РУС".
                    int targetTop = (h - gh) / 2;
                    int shiftY = targetTop - gyMin;
                    const double gamma = 1.03;

                    for (int sy = gyMin; sy <= gyMax; sy++)
                    {
                        int ty = sy + shiftY;
                        if (ty < 0 || ty >= h) continue;

                        int sRow = sy * w * 4;
                        int dRow = ty * w * 4;

                        for (int x = 0; x < w; x++)
                        {
                            int so = sRow + x * 4;
                            int sum = textPixels[so] + textPixels[so + 1] + textPixels[so + 2];
                            int inkSum = lightTaskbar ? (765 - sum) : sum;
                            if (inkSum <= 0) continue;

                            double cov = inkSum / 765.0;
                            double a = Math.Pow(cov, gamma);
                            int srcA = (int)Math.Round(a * 255.0);
                            if (srcA <= 0) continue;
                            if (srcA > 255) srcA = 255;

                            int srcR = (textCol.R * srcA + 127) / 255;
                            int srcG = (textCol.G * srcA + 127) / 255;
                            int srcB = (textCol.B * srcA + 127) / 255;

                            int dstO = dRow + x * 4;
                            int invA = 255 - srcA;

                            int outB = srcB + (outPixels[dstO] * invA + 127) / 255;
                            int outG = srcG + (outPixels[dstO + 1] * invA + 127) / 255;
                            int outR = srcR + (outPixels[dstO + 2] * invA + 127) / 255;
                            int outA = srcA + (outPixels[dstO + 3] * invA + 127) / 255;

                            outPixels[dstO] = (byte)(outB > 255 ? 255 : outB);
                            outPixels[dstO + 1] = (byte)(outG > 255 ? 255 : outG);
                            outPixels[dstO + 2] = (byte)(outR > 255 ? 255 : outR);
                            outPixels[dstO + 3] = (byte)(outA > 255 ? 255 : outA);
                        }
                    }
                }

                Marshal.Copy(outPixels, 0, outBits, outPixels.Length);

                Win32.POINT ptDst = new Win32.POINT(Left, Top);
                Win32.SIZE sz = new Win32.SIZE(w, h);
                Win32.POINT ptSrc = new Win32.POINT(0, 0);
                Win32.BLENDFUNCTION blend = new Win32.BLENDFUNCTION();
                blend.BlendOp = Win32.AC_SRC_OVER;
                blend.BlendFlags = 0;
                blend.SourceConstantAlpha = 255;
                blend.AlphaFormat = Win32.AC_SRC_ALPHA;

                Win32.UpdateLayeredWindow(Handle, screenDc, ref ptDst, ref sz, outDc, ref ptSrc, 0, ref blend, Win32.ULW_ALPHA);
            }
            finally
            {
                Win32.SelectObject(textDc, oldFont);
                Win32.DeleteObject(hFont);
                Win32.SelectObject(textDc, oldTextBmp);
                Win32.SelectObject(outDc, oldOutBmp);
                Win32.DeleteObject(hTextBmp);
                Win32.DeleteObject(hOutBmp);
                Win32.DeleteDC(textDc);
                Win32.DeleteDC(outDc);
                Win32.ReleaseDC(IntPtr.Zero, screenDc);
            }
        }
    }

    // Полоса прогресса со скруглёнными краями в стиле Windows 11.
    public class FluentProgressBar : Control
    {
        private int _value;
        private Color _trackColor = Color.FromArgb(232, 232, 232);
        private Color _fillColor = Color.FromArgb(16, 124, 16);

        public int Value
        {
            get { return _value; }
            set
            {
                _value = Math.Max(0, Math.Min(100, value));
                Invalidate();
            }
        }

        public Color TrackColor
        {
            get { return _trackColor; }
            set { _trackColor = value; Invalidate(); }
        }

        public Color FillColor
        {
            get { return _fillColor; }
            set { _fillColor = value; Invalidate(); }
        }

        public FluentProgressBar()
        {
            DoubleBuffered = true;
            Height = 6;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle bg = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath bgPath = ThemeHelper.CreateRoundedRect(bg, 3))
            using (SolidBrush bgBrush = new SolidBrush(_trackColor))
            {
                e.Graphics.FillPath(bgBrush, bgPath);
            }

            int fillW = (int)Math.Round((Width - 1) * (_value / 100.0));
            if (fillW > 2)
            {
                Rectangle fg = new Rectangle(0, 0, fillW, Height - 1);
                using (GraphicsPath fgPath = ThemeHelper.CreateRoundedRect(fg, 3))
                using (SolidBrush fgBrush = new SolidBrush(_fillColor))
                {
                    e.Graphics.FillPath(fgBrush, fgPath);
                }
            }
        }
    }

    // Скруглённая карточка в стиле Windows 11.
    public class FluentCardPanel : Panel
    {
        public Color CardFill = Color.White;
        public Color CardStroke = Color.FromArgb(232, 232, 232);

        public FluentCardPanel()
        {
            DoubleBuffered = true;
            BackColor = Color.Transparent;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = ThemeHelper.CreateRoundedRect(rect, 8))
            using (SolidBrush fill = new SolidBrush(CardFill))
            using (Pen stroke = new Pen(CardStroke, 1))
            {
                e.Graphics.FillPath(fill, path);
                e.Graphics.DrawPath(stroke, path);
            }
        }
    }

    // Кнопка со скруглёнными краями в стиле Windows 11.
    public class FluentButton : Control
    {
        private bool _hover;
        public Color FillColor = Color.White;
        public Color HoverColor = Color.FromArgb(243, 243, 243);
        public Color StrokeColor = Color.FromArgb(214, 214, 214);

        public FluentButton()
        {
            DoubleBuffered = true;
            Cursor = Cursors.Hand;
            Size = new Size(84, 28);
            Font = new Font("Segoe UI", 8.5F, FontStyle.Regular);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hover = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hover = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = ThemeHelper.CreateRoundedRect(rect, 5))
            using (SolidBrush bg = new SolidBrush(_hover && Enabled ? HoverColor : FillColor))
            using (Pen pen = new Pen(StrokeColor, 1))
            {
                e.Graphics.FillPath(bg, path);
                e.Graphics.DrawPath(pen, path);
            }

            Color fg = Enabled ? ForeColor : Color.FromArgb(140, ForeColor);
            TextRenderer.DrawText(
                e.Graphics,
                Text,
                Font,
                ClientRectangle,
                fg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter
            );
        }
    }

    // Компактное всплывающее окно над виджетом в стиле Windows 11.
    public class QuotaPopupForm : Form
    {
        private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        private const int DWMWCP_ROUND = 2;

        [DllImport("dwmapi.dll", PreserveSig = true)]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        private readonly Label _titleLabel;
        private readonly Label _statusLabel;
        private readonly FluentButton _refreshButton;
        private readonly Panel _contentPanel;
        private readonly Action _onRefreshClick;

        private FluentPalette _palette;

        public QuotaPopupForm(Action onRefreshClick)
        {
            _onRefreshClick = onRefreshClick;
            _palette = FluentPalette.FromWindowsTheme();

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            DoubleBuffered = true;
            Font = new Font("Segoe UI", 9F, FontStyle.Regular);
            Width = 344;
            Height = 260;
            Padding = new Padding(14);

            Panel header = new Panel();
            header.Dock = DockStyle.Top;
            header.Height = 44;
            header.BackColor = Color.Transparent;

            _titleLabel = new Label();
            _titleLabel.Text = "Лимиты Antigravity";
            _titleLabel.Font = new Font("Segoe UI Semibold", 10.5F, FontStyle.Bold);
            _titleLabel.AutoSize = true;
            _titleLabel.Location = new Point(0, 0);

            _statusLabel = new Label();
            _statusLabel.Text = "Загрузка…";
            _statusLabel.Font = new Font("Segoe UI", 8.2F, FontStyle.Regular);
            _statusLabel.AutoSize = true;
            _statusLabel.Location = new Point(0, 22);

            _refreshButton = new FluentButton();
            _refreshButton.Text = "Обновить";
            _refreshButton.Location = new Point(Width - 28 - _refreshButton.Width, 4);
            _refreshButton.Click += delegate { _onRefreshClick(); };

            header.Controls.Add(_titleLabel);
            header.Controls.Add(_statusLabel);
            header.Controls.Add(_refreshButton);

            _contentPanel = new Panel();
            _contentPanel.Dock = DockStyle.Fill;
            _contentPanel.AutoScroll = true;
            _contentPanel.BackColor = Color.Transparent;

            Controls.Add(_contentPanel);
            Controls.Add(header);

            ApplyTheme();
            Deactivate += delegate { Hide(); };
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try
            {
                int pref = DWMWCP_ROUND;
                DwmSetWindowAttribute(Handle, DWMWA_WINDOW_CORNER_PREFERENCE, ref pref, sizeof(int));
            }
            catch { }
        }

        public void ApplyTheme()
        {
            _palette = FluentPalette.FromWindowsTheme();
            BackColor = _palette.FlyoutBg;
            ForeColor = _palette.TextPrimary;
            _titleLabel.ForeColor = _palette.TextPrimary;
            _statusLabel.ForeColor = _palette.TextSecondary;
            _refreshButton.FillColor = _palette.ButtonBg;
            _refreshButton.HoverColor = _palette.ButtonHover;
            _refreshButton.StrokeColor = _palette.ButtonBorder;
            _refreshButton.ForeColor = _palette.TextPrimary;
            _refreshButton.Invalidate();
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (Pen pen = new Pen(_palette.FlyoutBorder, 1))
            {
                e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            }
        }

        public void PositionAboveAnchor(Rectangle? anchorBounds)
        {
            Rectangle area = Screen.PrimaryScreen.WorkingArea;
            int x = area.Right - Width - 12;
            if (anchorBounds.HasValue && anchorBounds.Value.Width > 0)
            {
                int centeredX = anchorBounds.Value.Left + (anchorBounds.Value.Width - Width) / 2;
                x = Math.Max(area.Left + 12, Math.Min(area.Right - Width - 12, centeredX));
            }
            Location = new Point(x, area.Bottom - Height - 12);
        }

        public void SetLoading(bool loading)
        {
            _refreshButton.Enabled = !loading;
            _refreshButton.Text = loading ? "…" : "Обновить";
            _refreshButton.Invalidate();
            if (loading)
            {
                _statusLabel.Text = "Обновляю данные…";
            }
        }

        public void UpdateSnapshot(QuotaSnapshot snapshot, Rectangle? anchorBounds)
        {
            ApplyTheme();
            SetLoading(false);
            _contentPanel.SuspendLayout();
            _contentPanel.Controls.Clear();

            if (snapshot == null)
            {
                _statusLabel.Text = "Нет данных";
                _contentPanel.ResumeLayout();
                return;
            }

            _statusLabel.Text = string.Format("Обновлено в {0}", snapshot.UpdatedAt.ToString("HH:mm:ss"));

            int y = 4;
            int cardWidth = Width - 30;

            if (!string.IsNullOrEmpty(snapshot.Error))
            {
                Label err = new Label();
                err.Text = snapshot.Error;
                err.ForeColor = _palette.ToneDanger;
                err.Location = new Point(2, y);
                err.MaximumSize = new Size(cardWidth, 0);
                err.AutoSize = true;
                _contentPanel.Controls.Add(err);
                y += err.Height + 12;
            }
            else if (snapshot.Groups.Count == 0)
            {
                Label empty = new Label();
                empty.Text = "Данные о квотах не найдены.";
                empty.ForeColor = _palette.TextSecondary;
                empty.Location = new Point(2, y);
                empty.AutoSize = true;
                _contentPanel.Controls.Add(empty);
                y += 30;
            }
            else
            {
                foreach (QuotaGroup group in snapshot.Groups)
                {
                    FluentCardPanel card = BuildGroupCard(group, cardWidth, _palette);
                    card.Location = new Point(0, y);
                    _contentPanel.Controls.Add(card);
                    y += card.Height + 10;
                }
            }

            int desiredHeight = Math.Min(480, Math.Max(150, 44 + 28 + y));
            Height = desiredHeight;
            PositionAboveAnchor(anchorBounds);
            _contentPanel.ResumeLayout();
        }

        private static FluentCardPanel BuildGroupCard(QuotaGroup group, int width, FluentPalette pal)
        {
            FluentCardPanel card = new FluentCardPanel();
            card.Width = width;
            card.CardFill = pal.CardBg;
            card.CardStroke = pal.CardBorder;

            int y = 11;

            Label title = new Label();
            title.Text = group.Model;
            title.Font = new Font("Segoe UI Semibold", 9.5F, FontStyle.Bold);
            title.ForeColor = pal.TextPrimary;
            title.BackColor = Color.Transparent;
            title.AutoSize = true;
            title.Location = new Point(12, y);
            card.Controls.Add(title);
            y += 24;

            foreach (QuotaItem item in group.Items)
            {
                Color tone = pal.GetTone(item.Remaining);

                Label lbl = new Label();
                lbl.Text = item.Label;
                lbl.Font = new Font("Segoe UI", 8.5F, FontStyle.Regular);
                lbl.ForeColor = pal.TextSecondary;
                lbl.BackColor = Color.Transparent;
                lbl.AutoSize = true;
                lbl.Location = new Point(12, y);
                card.Controls.Add(lbl);

                Label pct = new Label();
                pct.Text = string.Format("{0}%", item.Remaining);
                pct.Font = new Font("Segoe UI Semibold", 9.5F, FontStyle.Bold);
                pct.ForeColor = tone;
                pct.BackColor = Color.Transparent;
                pct.AutoSize = true;
                pct.Location = new Point(width - 48, y - 1);
                card.Controls.Add(pct);

                y += 19;

                FluentProgressBar bar = new FluentProgressBar();
                bar.Value = item.Remaining;
                bar.TrackColor = pal.TrackBg;
                bar.FillColor = tone;
                bar.Location = new Point(12, y);
                bar.Width = width - 24;
                card.Controls.Add(bar);

                y += 10;

                Label reset = new Label();
                reset.Text = item.ResetActive
                    ? QuotaAppContext.FormatResetInfo(item.ResetText)
                    : "Окно ещё не начато";
                reset.Font = new Font("Segoe UI", 7.8F, FontStyle.Regular);
                reset.ForeColor = pal.TextMuted;
                reset.BackColor = Color.Transparent;
                reset.AutoSize = true;
                reset.Location = new Point(12, y);
                card.Controls.Add(reset);

                y += 22;
            }

            card.Height = y + 4;
            return card;
        }
    }

    public class QuotaAppContext : ApplicationContext
    {
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunValueName = "AntigravityQuotaTray";
        private const string PrefsKeyPath = @"Software\AntigravityQuotaTray";

        private readonly TaskbarBadgeWindow _taskbarBadge;
        private readonly NotifyIcon _fallbackTrayIcon;
        private readonly QuotaPopupForm _popup;
        private readonly System.Windows.Forms.Timer _refreshTimer;
        private readonly System.Windows.Forms.Timer _watchdogTimer;
        private readonly ToolStripMenuItem _interval5;
        private readonly ToolStripMenuItem _interval10;
        private readonly ToolStripMenuItem _interval15;
        private readonly ToolStripMenuItem _iconColorItem;
        private readonly ToolStripMenuItem _iconMonoItem;
        private readonly ToolStripMenuItem _iconHideItem;
        private readonly ToolStripMenuItem _autostartItem;
        private readonly SynchronizationContext _uiContext;

        private QuotaSnapshot _lastSnapshot;
        private bool _isFetching;
        private DateTime _suppressToggleUntil = DateTime.MinValue;

        public QuotaAppContext()
        {
            _uiContext = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();

            _popup = new QuotaPopupForm(TriggerFetch);
            _popup.VisibleChanged += delegate
            {
                if (_taskbarBadge != null && !_taskbarBadge.IsDisposed)
                {
                    _taskbarBadge.SetPopupOpen(_popup.Visible);
                }
                if (!_popup.Visible)
                {
                    _suppressToggleUntil = DateTime.UtcNow.AddMilliseconds(200);
                }
            };

            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Items.Add("Показать лимиты", null, delegate { TogglePopup(true); });
            menu.Items.Add("Обновить сейчас", null, delegate { TriggerFetch(); });
            menu.Items.Add(new ToolStripSeparator());

            _interval5 = new ToolStripMenuItem("Автообновление: 5 мин", null, delegate { SetIntervalMinutes(5); });
            _interval10 = new ToolStripMenuItem("Автообновление: 10 мин", null, delegate { SetIntervalMinutes(10); });
            _interval15 = new ToolStripMenuItem("Автообновление: 15 мин", null, delegate { SetIntervalMinutes(15); });
            _interval5.Checked = true;
            menu.Items.Add(_interval5);
            menu.Items.Add(_interval10);
            menu.Items.Add(_interval15);
            menu.Items.Add(new ToolStripSeparator());

            _iconColorItem = new ToolStripMenuItem("Значок: цветной", null, delegate { SetIconMode(BadgeIconMode.Color); });
            _iconMonoItem = new ToolStripMenuItem("Значок: монохромный", null, delegate { SetIconMode(BadgeIconMode.Monochrome); });
            _iconHideItem = new ToolStripMenuItem("Значок: скрыть", null, delegate { SetIconMode(BadgeIconMode.Hidden); });
            _iconMonoItem.Checked = true;
            menu.Items.Add(_iconColorItem);
            menu.Items.Add(_iconMonoItem);
            menu.Items.Add(_iconHideItem);
            menu.Items.Add(new ToolStripSeparator());

            _autostartItem = new ToolStripMenuItem("Автозапуск с Windows", null, delegate { ToggleAutostart(); });
            _autostartItem.Checked = IsAutostartEnabled();
            menu.Items.Add(_autostartItem);
            menu.Items.Add(new ToolStripSeparator());

            menu.Items.Add("Выход", null, delegate { ExitApp(); });

            // Нативный виджет прямо на панели задач слева от стрелки "^".
            _taskbarBadge = new TaskbarBadgeWindow(menu, delegate { TogglePopup(false); });
            SetIconMode(LoadSavedIconMode());
            _taskbarBadge.SetBadgeState("…", -1, false);
            _taskbarBadge.SetTooltipText("Лимиты Antigravity: загрузка…");

            // Резервная иконка трея — включается только если Shell_TrayWnd не найден.
            _fallbackTrayIcon = new NotifyIcon();
            _fallbackTrayIcon.ContextMenuStrip = menu;
            _fallbackTrayIcon.Icon = SystemIcons.Information;
            _fallbackTrayIcon.Text = "Лимиты Antigravity";
            _fallbackTrayIcon.Visible = !_taskbarBadge.IsDockedOnTaskbar;
            _fallbackTrayIcon.MouseClick += delegate(object sender, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left) TogglePopup(false);
            };

            SystemEvents.UserPreferenceChanged += OnSystemThemeChanged;

            // Лёгкий таймер синхронизации позиции с TrayNotifyWnd (если сдвинулась стрелка "^" или включился полный экран).
            _watchdogTimer = new System.Windows.Forms.Timer();
            _watchdogTimer.Interval = 200;
            _watchdogTimer.Tick += delegate
            {
                _taskbarBadge.SyncWithTaskbar(false);
                bool needFallback = !_taskbarBadge.IsDockedOnTaskbar;
                if (_fallbackTrayIcon.Visible != needFallback)
                {
                    _fallbackTrayIcon.Visible = needFallback;
                }
            };
            _watchdogTimer.Start();

            _refreshTimer = new System.Windows.Forms.Timer();
            _refreshTimer.Interval = 5 * 60 * 1000;
            _refreshTimer.Tick += delegate { TriggerFetch(); };
            _refreshTimer.Start();

            TriggerFetch();
        }

        private void OnSystemThemeChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            _uiContext.Post(delegate
            {
                _popup.ApplyTheme();
                _taskbarBadge.SyncWithTaskbar(true);
                if (_lastSnapshot != null && _popup.Visible)
                {
                    _popup.UpdateSnapshot(_lastSnapshot, GetAnchorBounds());
                }
            }, null);
        }

        private Rectangle? GetAnchorBounds()
        {
            if (_taskbarBadge != null && _taskbarBadge.Visible)
            {
                return _taskbarBadge.Bounds;
            }
            return null;
        }

        private void SetIntervalMinutes(int minutes)
        {
            _refreshTimer.Interval = minutes * 60 * 1000;
            _interval5.Checked = (minutes == 5);
            _interval10.Checked = (minutes == 10);
            _interval15.Checked = (minutes == 15);
        }

        private static BadgeIconMode LoadSavedIconMode()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(PrefsKeyPath, false))
                {
                    if (key != null)
                    {
                        object val = key.GetValue("IconMode");
                        if (val is int)
                        {
                            int v = (int)val;
                            if (v >= 0 && v <= 2) return (BadgeIconMode)v;
                        }
                    }
                }
            }
            catch { }
            return BadgeIconMode.Monochrome;
        }

        private void SetIconMode(BadgeIconMode mode)
        {
            _taskbarBadge.IconMode = mode;
            _iconColorItem.Checked = (mode == BadgeIconMode.Color);
            _iconMonoItem.Checked = (mode == BadgeIconMode.Monochrome);
            _iconHideItem.Checked = (mode == BadgeIconMode.Hidden);
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(PrefsKeyPath))
                {
                    if (key != null) key.SetValue("IconMode", (int)mode);
                }
            }
            catch { }
        }

        private void TogglePopup(bool forceShow)
        {
            if (!forceShow && DateTime.UtcNow < _suppressToggleUntil)
            {
                return;
            }
            if (_popup.Visible && !forceShow)
            {
                _popup.Hide();
                return;
            }
            if (_lastSnapshot != null)
            {
                _popup.UpdateSnapshot(_lastSnapshot, GetAnchorBounds());
            }
            else
            {
                _popup.ApplyTheme();
                _popup.PositionAboveAnchor(GetAnchorBounds());
            }
            _popup.Show();
            _popup.Activate();
        }

        private void TriggerFetch()
        {
            if (_isFetching) return;
            _isFetching = true;
            _popup.SetLoading(true);

            ThreadPool.QueueUserWorkItem(delegate
            {
                QuotaSnapshot snap = FetchQuota();
                _uiContext.Post(delegate
                {
                    _isFetching = false;
                    _lastSnapshot = snap;
                    ApplySnapshot(snap);
                    if (_popup.Visible)
                    {
                        _popup.UpdateSnapshot(snap, GetAnchorBounds());
                    }
                    else
                    {
                        _popup.SetLoading(false);
                    }
                }, null);
            });
        }

        private void ApplySnapshot(QuotaSnapshot snap)
        {
            if (snap == null || !string.IsNullOrEmpty(snap.Error) || snap.Groups.Count == 0)
            {
                _taskbarBadge.SetBadgeState("!", -1, true);
                _taskbarBadge.SetTooltipText("Лимиты Antigravity: ошибка обновления");
                return;
            }

            int mainPct = 100;
            bool foundGemini5h = false;
            List<string> tooltipLines = new List<string>();

            foreach (QuotaGroup g in snap.Groups)
            {
                int? fh = null;
                int? wk = null;
                foreach (QuotaItem item in g.Items)
                {
                    if (item.Kind == "five_hour") fh = item.Remaining;
                    else if (item.Kind == "weekly") wk = item.Remaining;
                }

                if (g.Model.StartsWith("Gemini", StringComparison.OrdinalIgnoreCase) && fh.HasValue && !foundGemini5h)
                {
                    mainPct = fh.Value;
                    foundGemini5h = true;
                }

                string fhText = fh.HasValue ? string.Format("{0}%", fh.Value) : "-";
                string wkText = wk.HasValue ? string.Format("{0}%", wk.Value) : "-";
                tooltipLines.Add(string.Format("{0}: 5ч {1}  •  нед {2}", g.Model, fhText, wkText));
            }

            if (!foundGemini5h && snap.Groups[0].Items.Count > 0)
            {
                mainPct = snap.Groups[0].Items[0].Remaining;
            }

            _taskbarBadge.SetBadgeState(string.Format("{0}%", mainPct), mainPct, false);
            _taskbarBadge.SetTooltipText(string.Join("\n", tooltipLines.ToArray()));
        }

        private static string ResolveAgyBinary()
        {
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (!string.IsNullOrEmpty(localAppData))
            {
                string candidate = Path.Combine(localAppData, "agy", "bin", "agy.exe");
                if (File.Exists(candidate)) return candidate;
            }
            return "agy";
        }

        private static class ConPtyProcess
        {
            [StructLayout(LayoutKind.Sequential)]
            private struct COORD { public short X, Y; }

            [StructLayout(LayoutKind.Sequential)]
            private struct SECURITY_ATTRIBUTES { public int nLength; public IntPtr lpSecurityDescriptor; public bool bInheritHandle; }

            [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
            private struct STARTUPINFO
            {
                public int cb; public string lpReserved; public string lpDesktop; public string lpTitle;
                public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags;
                public short wShowWindow, cbReserved2; public IntPtr lpReserved2, hStdInput, hStdOutput, hStdError;
            }

            [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
            private struct STARTUPINFOEX
            {
                public STARTUPINFO StartupInfo;
                public IntPtr lpAttributeList;
            }

            [StructLayout(LayoutKind.Sequential)]
            private struct PROCESS_INFORMATION { public IntPtr hProcess, hThread; public uint dwProcessId, dwThreadId; }

            [DllImport("kernel32.dll", SetLastError = true)]
            private static extern int CreatePseudoConsole(COORD size, IntPtr hInput, IntPtr hOutput, uint dwFlags, out IntPtr phPC);
            [DllImport("kernel32.dll", SetLastError = true)]
            private static extern void ClosePseudoConsole(IntPtr hPC);
            [DllImport("kernel32.dll", SetLastError = true)]
            private static extern bool CreatePipe(out IntPtr hRead, out IntPtr hWrite, ref SECURITY_ATTRIBUTES sa, uint size);
            [DllImport("kernel32.dll", SetLastError = true)]
            private static extern bool SetHandleInformation(IntPtr h, uint mask, uint flags);
            [DllImport("kernel32.dll", SetLastError = true)]
            private static extern bool InitializeProcThreadAttributeList(IntPtr lpAttributeList, int dwAttributeCount, int dwFlags, ref IntPtr lpSize);
            [DllImport("kernel32.dll", SetLastError = true)]
            private static extern bool UpdateProcThreadAttribute(IntPtr lpAttributeList, uint dwFlags, IntPtr Attribute, IntPtr lpValue, IntPtr cbSize, IntPtr lpPreviousValue, IntPtr lpReturnSize);
            [DllImport("kernel32.dll", SetLastError = true)]
            private static extern void DeleteProcThreadAttributeList(IntPtr lpAttributeList);
            [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
            private static extern bool CreateProcess(string app, string cmd, IntPtr pa, IntPtr ta, bool inherit, uint flags, IntPtr env, string cwd, ref STARTUPINFOEX si, out PROCESS_INFORMATION pi);
            [DllImport("kernel32.dll", SetLastError = true)]
            private static extern uint WaitForSingleObject(IntPtr h, uint ms);
            [DllImport("kernel32.dll", SetLastError = true)]
            private static extern bool TerminateProcess(IntPtr h, uint exitCode);
            [DllImport("kernel32.dll", SetLastError = true)]
            private static extern bool CloseHandle(IntPtr h);
            [DllImport("kernel32.dll", SetLastError = true)]
            private static extern bool ReadFile(IntPtr h, byte[] buf, uint toRead, out uint read, IntPtr ov);

            public static bool TryRun(string exe, string args, int timeoutMs, out string output, out bool timedOut)
            {
                output = "";
                timedOut = false;

                IntPtr ptyInRead = IntPtr.Zero, ptyInWrite = IntPtr.Zero;
                IntPtr ptyOutRead = IntPtr.Zero, ptyOutWrite = IntPtr.Zero;
                IntPtr stdRead = IntPtr.Zero, stdWrite = IntPtr.Zero;
                IntPtr hPC = IntPtr.Zero, attrList = IntPtr.Zero;
                IntPtr hProc = IntPtr.Zero, hThread = IntPtr.Zero;

                try
                {
                    SECURITY_ATTRIBUTES saNoInherit = new SECURITY_ATTRIBUTES { nLength = Marshal.SizeOf(typeof(SECURITY_ATTRIBUTES)), bInheritHandle = false };
                    if (!CreatePipe(out ptyInRead, out ptyInWrite, ref saNoInherit, 0)) return false;
                    if (!CreatePipe(out ptyOutRead, out ptyOutWrite, ref saNoInherit, 0)) return false;

                    int hr = CreatePseudoConsole(new COORD { X = 120, Y = 30 }, ptyInRead, ptyOutWrite, 0, out hPC);
                    if (hr != 0) return false;
                    CloseHandle(ptyInRead); ptyInRead = IntPtr.Zero;
                    CloseHandle(ptyOutWrite); ptyOutWrite = IntPtr.Zero;

                    // Отдельный pipe для чистого stdout/stderr (без ANSI-мусора ConPTY)
                    SECURITY_ATTRIBUTES saInherit = new SECURITY_ATTRIBUTES { nLength = Marshal.SizeOf(typeof(SECURITY_ATTRIBUTES)), bInheritHandle = true };
                    if (!CreatePipe(out stdRead, out stdWrite, ref saInherit, 0)) return false;
                    SetHandleInformation(stdRead, 1, 0);

                    IntPtr lpSize = IntPtr.Zero;
                    InitializeProcThreadAttributeList(IntPtr.Zero, 1, 0, ref lpSize);
                    attrList = Marshal.AllocHGlobal(lpSize);
                    if (!InitializeProcThreadAttributeList(attrList, 1, 0, ref lpSize)) return false;
                    // PROC_THREAD_ATTRIBUTE_PSEUDOCONSOLE = 0x00020016
                    if (!UpdateProcThreadAttribute(attrList, 0, (IntPtr)0x00020016, hPC, (IntPtr)IntPtr.Size, IntPtr.Zero, IntPtr.Zero))
                        return false;

                    STARTUPINFOEX siEx = new STARTUPINFOEX();
                    siEx.StartupInfo.cb = Marshal.SizeOf(typeof(STARTUPINFOEX));
                    siEx.StartupInfo.dwFlags = 0x00000100; // STARTF_USESTDHANDLES
                    siEx.StartupInfo.hStdOutput = stdWrite;
                    siEx.StartupInfo.hStdError = stdWrite;
                    siEx.lpAttributeList = attrList;

                    PROCESS_INFORMATION pi;
                    string cmdLine = "\"" + exe + "\" " + args;
                    // EXTENDED_STARTUPINFO_PRESENT = 0x00080000
                    if (!CreateProcess(exe, cmdLine, IntPtr.Zero, IntPtr.Zero, true, 0x00080000u, IntPtr.Zero, null, ref siEx, out pi))
                        return false;

                    hProc = pi.hProcess;
                    hThread = pi.hThread;
                    CloseHandle(stdWrite); stdWrite = IntPtr.Zero;

                    // Сливаем ConPTY-вывод в фоне, чтобы буфер псевдоконсоли не забился
                    IntPtr ptyDrain = ptyOutRead;
                    Thread ptyReader = new Thread(delegate ()
                    {
                        byte[] d = new byte[4096];
                        uint r;
                        while (ReadFile(ptyDrain, d, (uint)d.Length, out r, IntPtr.Zero) && r > 0) { }
                    });
                    ptyReader.IsBackground = true;
                    ptyReader.Start();

                    MemoryStream ms = new MemoryStream();
                    IntPtr stdDrain = stdRead;
                    Thread stdReader = new Thread(delegate ()
                    {
                        byte[] buf = new byte[4096];
                        uint r;
                        while (ReadFile(stdDrain, buf, (uint)buf.Length, out r, IntPtr.Zero) && r > 0)
                        {
                            ms.Write(buf, 0, (int)r);
                        }
                    });
                    stdReader.IsBackground = true;
                    stdReader.Start();

                    uint wait = WaitForSingleObject(hProc, (uint)timeoutMs);
                    if (wait != 0)
                    {
                        timedOut = true;
                        TerminateProcess(hProc, 1);
                        ClosePseudoConsole(hPC); hPC = IntPtr.Zero;
                        stdReader.Join(1000);
                        return true;
                    }
                    ClosePseudoConsole(hPC); hPC = IntPtr.Zero;
                    stdReader.Join(2000);
                    ptyReader.Join(500);
                    output = Encoding.UTF8.GetString(ms.ToArray());
                    return true;
                }
                finally
                {
                    if (hThread != IntPtr.Zero) CloseHandle(hThread);
                    if (hProc != IntPtr.Zero) CloseHandle(hProc);
                    if (attrList != IntPtr.Zero) { DeleteProcThreadAttributeList(attrList); Marshal.FreeHGlobal(attrList); }
                    if (hPC != IntPtr.Zero) ClosePseudoConsole(hPC);
                    if (ptyInRead != IntPtr.Zero) CloseHandle(ptyInRead);
                    if (ptyInWrite != IntPtr.Zero) CloseHandle(ptyInWrite);
                    if (ptyOutRead != IntPtr.Zero) CloseHandle(ptyOutRead);
                    if (ptyOutWrite != IntPtr.Zero) CloseHandle(ptyOutWrite);
                    if (stdRead != IntPtr.Zero) CloseHandle(stdRead);
                    if (stdWrite != IntPtr.Zero) CloseHandle(stdWrite);
                }
            }
        }

        private static QuotaSnapshot FetchQuota()
        {
            QuotaSnapshot snap = new QuotaSnapshot();
            snap.UpdatedAt = DateTime.Now;

            string agyBin = ResolveAgyBinary();
            try
            {
                // Запускаем agy usage внутри невидимой псевдоконсоли ConPTY:
                // дочерние процессы наследуют её и не вызывают DcomLaunch / WindowsTerminal.exe.
                string hiddenOut;
                bool timedOut;
                if (ConPtyProcess.TryRun(agyBin, "usage", 25000, out hiddenOut, out timedOut))
                {
                    if (timedOut)
                    {
                        snap.Error = "Превышено время ожидания ответа от agy.";
                        return snap;
                    }
                    ParseUsage(hiddenOut ?? "", snap);
                    if (snap.Groups.Count == 0 && string.IsNullOrEmpty(snap.Error))
                    {
                        snap.Error = string.IsNullOrWhiteSpace(hiddenOut)
                            ? "Команда agy не вернула данных."
                            : hiddenOut.Trim();
                    }
                    return snap;
                }

                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = agyBin;
                psi.Arguments = "usage";
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.WindowStyle = ProcessWindowStyle.Hidden;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.StandardOutputEncoding = Encoding.UTF8;
                psi.StandardErrorEncoding = Encoding.UTF8;

                using (Process proc = Process.Start(psi))
                {
                    string stdout = proc.StandardOutput.ReadToEnd();
                    string stderr = proc.StandardError.ReadToEnd();
                    if (!proc.WaitForExit(25000))
                    {
                        try { proc.Kill(); } catch { }
                        snap.Error = "Превышено время ожидания ответа от agy.";
                        return snap;
                    }

                    string combined = !string.IsNullOrWhiteSpace(stdout) ? stdout : stderr;
                    ParseUsage(combined ?? "", snap);
                    if (snap.Groups.Count == 0 && string.IsNullOrEmpty(snap.Error))
                    {
                        snap.Error = string.IsNullOrWhiteSpace(combined)
                            ? "Команда agy не вернула данных."
                            : combined.Trim();
                    }
                }
            }
            catch (Exception ex)
            {
                snap.Error = "Ошибка запуска agy: " + ex.Message;
            }

            return snap;
        }

        private static void ParseUsage(string raw, QuotaSnapshot snap)
        {
            string clean = Regex.Replace(raw, @"\x1B\[[0-9;]*[A-Za-z]", "").Replace("\r\n", "\n");
            string[] lines = clean.Split('\n');
            Regex rx = new Regex(@"^(.*?)\s+(Weekly Limit Remaining|Five Hour Limit Remaining)\s+(\d+)%\s+(.+)$", RegexOptions.IgnoreCase);

            Dictionary<string, QuotaGroup> map = new Dictionary<string, QuotaGroup>(StringComparer.OrdinalIgnoreCase);

            foreach (string rawLine in lines)
            {
                string line = rawLine.Trim();
                if (string.IsNullOrEmpty(line)) continue;
                Match m = rx.Match(line);
                if (!m.Success) continue;

                string model = m.Groups[1].Value.Trim();
                bool isFiveHour = m.Groups[2].Value.IndexOf("five hour", StringComparison.OrdinalIgnoreCase) >= 0;
                int pct;
                if (!int.TryParse(m.Groups[3].Value, out pct)) pct = 0;
                pct = Math.Max(0, Math.Min(100, pct));
                string resetText = m.Groups[4].Value.Trim();
                bool resetActive = !resetText.StartsWith("1970-01-01", StringComparison.Ordinal);

                QuotaGroup group;
                if (!map.TryGetValue(model, out group))
                {
                    group = new QuotaGroup();
                    group.Model = model;
                    map[model] = group;
                    snap.Groups.Add(group);
                }

                QuotaItem item = new QuotaItem();
                item.Kind = isFiveHour ? "five_hour" : "weekly";
                item.Label = isFiveHour ? "5-часовой лимит" : "Недельный лимит";
                item.Remaining = pct;
                item.ResetText = resetText;
                item.ResetActive = resetActive;
                group.Items.Add(item);
            }

            foreach (QuotaGroup g in snap.Groups)
            {
                g.Items.Sort(delegate(QuotaItem a, QuotaItem b)
                {
                    int oa = a.Kind == "five_hour" ? 0 : 1;
                    int ob = b.Kind == "five_hour" ? 0 : 1;
                    return oa.CompareTo(ob);
                });
            }
        }

        public static string FormatResetInfo(string resetText)
        {
            DateTime target;
            if (!DateTime.TryParse(resetText, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out target))
            {
                Match m = Regex.Match(resetText, @"^(\d{4})-(\d{2})-(\d{2})\s+(\d{2}):(\d{2})");
                if (!m.Success) return "Сброс: " + resetText;
                target = new DateTime(
                    int.Parse(m.Groups[1].Value),
                    int.Parse(m.Groups[2].Value),
                    int.Parse(m.Groups[3].Value),
                    int.Parse(m.Groups[4].Value),
                    int.Parse(m.Groups[5].Value),
                    0,
                    DateTimeKind.Local
                );
            }
            else
            {
                target = target.ToLocalTime();
            }

            string baseStr = string.Format("Сброс: {0} в {1}", target.ToString("dd.MM"), target.ToString("HH:mm"));
            TimeSpan diff = target - DateTime.Now;
            if (diff.TotalMinutes > 1)
            {
                int days = (int)diff.TotalDays;
                int hours = diff.Hours;
                int mins = diff.Minutes;
                if (days > 0) return string.Format("{0} (через {1} д {2} ч)", baseStr, days, hours);
                if (hours > 0) return string.Format("{0} (через {1} ч {2} мин)", baseStr, hours, mins);
                return string.Format("{0} (через {1} мин)", baseStr, mins);
            }
            return baseStr;
        }

        private static bool IsAutostartEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false))
                {
                    return key != null && key.GetValue(RunValueName) != null;
                }
            }
            catch
            {
                return false;
            }
        }

        private void ToggleAutostart()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
                {
                    if (key == null) return;
                    if (IsAutostartEnabled())
                    {
                        key.DeleteValue(RunValueName, false);
                        _autostartItem.Checked = false;
                    }
                    else
                    {
                        key.SetValue(RunValueName, "\"" + Application.ExecutablePath + "\"");
                        _autostartItem.Checked = true;
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Не удалось изменить автозапуск: " + ex.Message, "Лимиты Antigravity", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void ExitApp()
        {
            SystemEvents.UserPreferenceChanged -= OnSystemThemeChanged;
            _watchdogTimer.Stop();
            _refreshTimer.Stop();
            _fallbackTrayIcon.Visible = false;
            _fallbackTrayIcon.Dispose();
            _taskbarBadge.Close();
            _popup.Close();
            ExitThread();
        }
    }

    internal static class Program
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [STAThread]
        private static void Main()
        {
            try { SetProcessDPIAware(); } catch { }

            bool createdNew;
            using (Mutex mutex = new Mutex(true, "AntigravityQuotaTray_SingleInstance", out createdNew))
            {
                if (!createdNew) return;
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new QuotaAppContext());
            }
        }
    }
}
