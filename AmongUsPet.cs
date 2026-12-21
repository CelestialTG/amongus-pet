using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

[assembly: AssemblyTitle("Амонгасик — Among Us desktop pet")]
[assembly: AssemblyDescription("Красный крюмейт, бегающий по рабочему столу. Fan-made, not affiliated with InnerSloth.")]
[assembly: AssemblyCompany("CelestialTG")]
[assembly: AssemblyProduct("AmongUsPet")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace AmongUsPet
{
    public static class Program
    {
        [STAThread]
        public static void Main()
        {
            // Single-instance: второй запуск молча выходит, чтобы не плодить петов и иконок в трее.
            bool createdNew;
            using (Mutex mutex = new Mutex(true, "AmongUsPet_SingleInstance", out createdNew))
            {
                if (!createdNew) return;
                try
                {
                    Application app = new Application();
                    app.ShutdownMode = ShutdownMode.OnMainWindowClose;
                    app.DispatcherUnhandledException += delegate(object s, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
                    {
                        // Не падаем с ghost-иконкой в трее: чистим трей и выходим аккуратно.
                        try { Debug.WriteLine("Unhandled: " + e.Exception); } catch { }
                        e.Handled = true;
                        try { app.Shutdown(); } catch { }
                    };
                    PetWindow w = new PetWindow();
                    app.Run(w);
                }
                finally
                {
                    try { mutex.ReleaseMutex(); } catch { }
                }
            }
        }
    }

    public class Dust
    {
        public double X, Y, Vx, Vy, Life, MaxLife, Size;
    }

    public class After
    {
        public double X, Y, Phase, Life, Age, Rot;
        public int Facing;
        public bool OnGround;
        public double LegA, LegB;
    }

    public class Streak
    {
        public double X, Y, Life, Age, Len;
    }

    public partial class PetWindow : Window
    {
        // ---------- layout (DIPs) ----------
        const int WinW = 400, WinH = 400, OriginX = 200, OriginY = 350;

        // ---------- общее состояние ----------
        const double LandDur = 0.26;

        Stopwatch sw = new Stopwatch();
        double lastT = 0, time = 0;
        double renderOriginX = OriginX, renderOriginY = OriginY;
        IntPtr currentMonitor = IntPtr.Zero;

        double x = 300;
        double vx = 300;
        int dir = 1;
        int facing = 1;
        bool onGround = true;
        double airT = 0, airTotal = 0.7;
        bool flipping = false;
        int spinDir = 1;

        double phase = 0;
        double tilt = 0;
        double landT = 0;
        double nextJumpT = 0.7;
        volatile bool jumpRequested = false;
        volatile bool paused = false;
        bool runtimeErrorShown = false;

        double legA = 0, legB = 0, bob = 0, sx = 1, sy = 1, rotNow = 0, spinNow = 0;
        double afterT = 0;

        Random rnd = new Random();
        List<Dust> dusts = new List<Dust>();
        List<After> afters = new List<After>();
        List<Streak> streaks = new List<Streak>();
        // Пул объектов: переиспользуем Dust/After/Streak вместо new каждый спавн (меньше GC).
        List<Dust> dustPool = new List<Dust>();
        List<After> afterPool = new List<After>();
        List<Streak> streakPool = new List<Streak>();

        IntPtr hwnd = IntPtr.Zero;
        bool exitHotkeyRegistered;
        bool pauseHotkeyRegistered;
        bool dpiApiChecked;
        bool dpiApiAvailable;
        HwndSource hwndSource;
        System.Windows.Forms.NotifyIcon tray;
        bool trayIconOwned;
        System.Windows.Forms.ContextMenuStrip trayMenu;
        System.Windows.Forms.ToolStripMenuItem miPause;
        System.Windows.Forms.ToolStripMenuItem miTopmost;

        // ---------- art ----------
        static readonly Geometry BodyGeo = MakeBody(-42, -128, 46, -24, 44, 22);
        static readonly Geometry BackpackGeo = MakeBody(-68, -98, -32, -46, 16, 16);
        static readonly Geometry VisorGeo = RectGeo(new Rect(-8, -114, 52, 38), 19);
        static readonly Geometry LegGeo = MakeBody(-14, -42, 14, 0, 12, 10);
        static readonly Geometry TailGeo = MakeTri(new Point(-7, 13), new Point(7, 13), new Point(0, 26));

        static readonly Brush BodyBrush = Grad(0xEC3F3F, 0xCC1515, 0xA10C0C);
        static readonly Brush LegBrush = Grad(0xCF1A1A, 0xB01010, 0x950B0B);
        static readonly Brush BackpackBrush = Grad(0xD92020, 0xB51111, 0x960B0B);
        static readonly Brush VisorBrush = MakeVisorBrush();
        static readonly Pen VisorPen = FrozenPen(0x4E93B1, 2.0);
        static readonly Brush WhiteHi = AlphaBrush(200, 255, 255, 255);
        static readonly Brush WhiteDot = AlphaBrush(170, 255, 255, 255);
        static readonly Brush BodyShade = AlphaBrush(92, 70, 6, 6);
        static readonly Brush BodyGloss = AlphaBrush(38, 255, 255, 255);
        static readonly Brush PackShade = AlphaBrush(85, 65, 5, 5);
        static readonly Brush GhostBody = AlphaBrush(255, 255, 90, 90);
        static readonly Brush GhostVisor = AlphaBrush(255, 190, 234, 252);
        static readonly Brush ShadowBrush = MakeShadowBrush();
        static readonly Brush BubbleWhite = AlphaBrush(255, 255, 255, 255);
        static readonly Pen BubblePen = FrozenPen(0x262626, 2.4);
        static readonly Pen LegPen = FrozenPen(0x7A0A0A, 1.2);
        static readonly Brush BubbleDark = AlphaBrush(255, 0x26, 0x26, 0x26);
        static readonly Brush DustBrush = AlphaBrush(190, 236, 229, 220);
        static readonly Pen StreakPen = MakeRoundPen(0xFFFFFF, 2.2);

        // ---------- win32 ----------
        const int GWL_EXSTYLE = -20;
        const uint WS_EX_TRANSPARENT = 0x20;
        const uint WS_EX_TOOLWINDOW = 0x80;
        const uint WS_EX_LAYERED = 0x80000;
        const uint WS_EX_NOACTIVATE = 0x8000000;
        const int WM_MOVE = 0x0003;
        const int WM_DISPLAYCHANGE = 0x007E;
        const int WM_DPICHANGED = 0x02E0;
        const int WM_HOTKEY = 0x0312;
        const int HOTKEY_EXIT = 1;
        const int HOTKEY_PAUSE = 2;
        const uint MOD_CONTROL = 0x0002;
        const uint MOD_SHIFT = 0x0004;
        const uint VK_Q = 0x51;
        const uint VK_P = 0x50;
        const uint MONITOR_DEFAULTTONEAREST = 2;
        const int LOGPIXELSX = 88;
        const int LOGPIXELSY = 90;

        [StructLayout(LayoutKind.Sequential)]
        struct NativePoint
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct NativeRect
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct NativeMonitorInfo
        {
            public int cbSize;
            public NativeRect Monitor;
            public NativeRect Work;
            public uint Flags;
        }

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
        static extern IntPtr GetWindowLongPtr64(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongW", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
        static extern int GetWindowLong32(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
        static extern IntPtr SetWindowLongPtr64(IntPtr hWnd, int nIndex, IntPtr dwNewLong);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongW", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
        static extern int SetWindowLong32(IntPtr hWnd, int nIndex, int dwNewLong);
        [DllImport("user32.dll", SetLastError = true)]
        static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
        [DllImport("user32.dll", SetLastError = true)]
        static extern bool UnregisterHotKey(IntPtr hWnd, int id);
        [DllImport("user32.dll", SetLastError = true)]
        static extern uint GetDpiForWindow(IntPtr hWnd);
        [DllImport("user32.dll")]
        static extern bool GetCursorPos(out NativePoint point);
        [DllImport("user32.dll")]
        static extern bool ScreenToClient(IntPtr hWnd, ref NativePoint point);
        [DllImport("user32.dll")]
        static extern IntPtr MonitorFromWindow(IntPtr hWnd, uint flags);
        [DllImport("user32.dll", SetLastError = true)]
        static extern bool GetMonitorInfo(IntPtr hMonitor, ref NativeMonitorInfo info);
        [DllImport("user32.dll")]
        static extern IntPtr GetDC(IntPtr hWnd);
        [DllImport("user32.dll")]
        static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
        [DllImport("gdi32.dll")]
        static extern int GetDeviceCaps(IntPtr hDC, int index);

        static uint GetExStyle(IntPtr h)
        {
            if (IntPtr.Size == 8) return unchecked((uint)GetWindowLongPtr64(h, GWL_EXSTYLE).ToInt64());
            return unchecked((uint)GetWindowLong32(h, GWL_EXSTYLE));
        }

        static bool SetExStyle(IntPtr h, uint value)
        {
            if (IntPtr.Size == 8) SetWindowLongPtr64(h, GWL_EXSTYLE, new IntPtr((long)value));
            else SetWindowLong32(h, GWL_EXSTYLE, unchecked((int)value));
            // Проверяем фактическое состояние: ноль в результате может быть и успешным ответом.
            return (GetExStyle(h) & value) == value;
        }

        void GetDpiScale(out double scaleX, out double scaleY)
        {
            scaleX = 1.0;
            scaleY = 1.0;
            if (!dpiApiChecked)
            {
                dpiApiChecked = true;
                try { dpiApiAvailable = hwnd != IntPtr.Zero && GetDpiForWindow(hwnd) >= 48; }
                catch { dpiApiAvailable = false; }
            }
            if (dpiApiAvailable && hwnd != IntPtr.Zero)
            {
                try
                {
                    uint dpi = GetDpiForWindow(hwnd);
                    if (dpi >= 48 && dpi <= 480)
                    {
                        scaleX = dpi / 96.0;
                        scaleY = scaleX;
                        return;
                    }
                    dpiApiAvailable = false;
                }
                catch { dpiApiAvailable = false; }
            }
            try
            {
                if (hwndSource != null && hwndSource.CompositionTarget != null)
                {
                    Matrix m = hwndSource.CompositionTarget.TransformToDevice;
                    if (m.M11 > 0 && m.M22 > 0 && (m.M11 != 1.0 || m.M22 != 1.0))
                    {
                        scaleX = m.M11;
                        scaleY = m.M22;
                        return;
                    }
                }
            }
            catch { }
            IntPtr dc = IntPtr.Zero;
            try
            {
                dc = GetDC(hwnd);
                if (dc != IntPtr.Zero)
                {
                    int dx = GetDeviceCaps(dc, LOGPIXELSX);
                    int dy = GetDeviceCaps(dc, LOGPIXELSY);
                    if (dx >= 48 && dx <= 480 && dy >= 48 && dy <= 480)
                    {
                        scaleX = dx / 96.0;
                        scaleY = dy / 96.0;
                    }
                }
            }
            catch { }
            finally
            {
                if (dc != IntPtr.Zero)
                {
                    try { ReleaseDC(hwnd, dc); } catch { }
                }
            }
        }

        bool TryGetMonitorWorkArea(out Rect area)
        {
            area = SystemParameters.WorkArea;
            try
            {
                if (hwnd == IntPtr.Zero || double.IsNaN(Left) || double.IsNaN(Top)) return false;
                IntPtr monitor = MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);
                if (monitor == IntPtr.Zero) return false;
                NativeMonitorInfo info = new NativeMonitorInfo();
                info.cbSize = Marshal.SizeOf(typeof(NativeMonitorInfo));
                if (!GetMonitorInfo(monitor, ref info)) return false;

                NativePoint topLeft = new NativePoint();
                topLeft.X = info.Work.Left;
                topLeft.Y = info.Work.Top;
                NativePoint bottomRight = new NativePoint();
                bottomRight.X = info.Work.Right;
                bottomRight.Y = info.Work.Bottom;
                if (!ScreenToClient(hwnd, ref topLeft) || !ScreenToClient(hwnd, ref bottomRight)) return false;

                double scaleX, scaleY;
                GetDpiScale(out scaleX, out scaleY);
                if (scaleX <= 0 || scaleY <= 0) return false;
                double left = Left + topLeft.X / scaleX;
                double right = Left + bottomRight.X / scaleX;
                double top = Top + topLeft.Y / scaleY;
                double bottom = Top + bottomRight.Y / scaleY;
                if (right <= left || bottom <= top) return false;
                area = new Rect(left, top, right - left, bottom - top);
                currentMonitor = monitor;
                return true;
            }
            catch
            {
                return false;
            }
        }

        // ---------- ctor ----------
        public PetWindow()
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ShowActivated = false;
            ResizeMode = ResizeMode.NoResize;
            Width = WinW;
            Height = WinH;
            Title = "Амонгасик";
            Loaded += OnLoaded;
            Closed += OnClosed;
            GameConstructor();
        }

        void OnLoaded(object sender, RoutedEventArgs e)
        {
            GameLoaded(sender, e);
        }

        void ReleaseHotkeys(IntPtr h)
        {
            if (h == IntPtr.Zero)
            {
                exitHotkeyRegistered = false;
                pauseHotkeyRegistered = false;
                return;
            }
            if (exitHotkeyRegistered)
            {
                try { UnregisterHotKey(h, HOTKEY_EXIT); } catch { }
                exitHotkeyRegistered = false;
            }
            if (pauseHotkeyRegistered)
            {
                try { UnregisterHotKey(h, HOTKEY_PAUSE); } catch { }
                pauseHotkeyRegistered = false;
            }
        }

        void OnClosed(object sender, EventArgs e)
        {
            GameClosed();
            ReleaseHotkeys(hwnd);
            if (hwndSource != null)
            {
                try { hwndSource.RemoveHook(WndProc); } catch { }
                hwndSource = null;
            }
            DisposeTray();
        }

        void DisposeTray()
        {
            if (tray != null)
            {
                try { tray.Visible = false; } catch { }
                try
                {
                    if (tray.ContextMenuStrip != null) tray.ContextMenuStrip.Dispose();
                    trayMenu = null;
                }
                catch { }
                try
                {
                    if (trayIconOwned && tray.Icon != null) tray.Icon.Dispose();
                }
                catch { }
                trayIconOwned = false;
                try { tray.Dispose(); } catch { }
                tray = null;
            }
            trayIconOwned = false;
            trayMenu = null;
            miPause = null;
            miTopmost = null;
        }

        IntPtr WndProc(IntPtr h, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            return GameWndProc(h, msg, wParam, lParam, ref handled);
        }

        void TogglePause()
        {
            paused = !paused;
            if (paused) jumpRequested = false;
            if (miPause != null) miPause.Checked = paused;
            if (tray != null) tray.Text = paused ? "Амонгасик (пауза)" : "Амонгасик";
            InvalidateVisual();
        }

        void ToggleTopmost()
        {
            Topmost = !Topmost;
            if (miTopmost != null) miTopmost.Checked = Topmost;
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            ReleaseHotkeys(hwnd);
            if (hwndSource != null)
            {
                try { hwndSource.RemoveHook(WndProc); } catch { }
                hwndSource = null;
            }
            hwnd = new WindowInteropHelper(this).Handle;
            try
            {
                hwndSource = (HwndSource)PresentationSource.FromVisual(this);
                if (hwndSource != null) hwndSource.AddHook(WndProc);
            }
            catch (Exception ex) { try { Debug.WriteLine("HwndSource: " + ex); } catch { } }

            uint ex = GetExStyle(hwnd);
            ex |= WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_LAYERED;
            if (!SetExStyle(hwnd, ex))
            {
                try { Debug.WriteLine("SetExStyle failed: " + Marshal.GetLastWin32Error()); } catch { }
                try
                {
                    MessageBox.Show("Не удалось настроить прозрачное click-through окно. Приложение будет закрыто.",
                        "Амонгасик", MessageBoxButton.OK, MessageBoxImage.Error);
                }
                catch { }
                Dispatcher.BeginInvoke(new Action(Close));
                return;
            }

            // Fallback-выход, если трей недоступен: Ctrl+Shift+Q — выход, Ctrl+Shift+P — пауза.
            bool exitHotkeyOk = false, pauseHotkeyOk = false;
            try { exitHotkeyOk = RegisterHotKey(hwnd, HOTKEY_EXIT, MOD_CONTROL | MOD_SHIFT, VK_Q); }
            catch (Exception ex) { try { Debug.WriteLine("Exit hotkey: " + ex); } catch { } }
            try { pauseHotkeyOk = RegisterHotKey(hwnd, HOTKEY_PAUSE, MOD_CONTROL | MOD_SHIFT, VK_P); }
            catch (Exception ex) { try { Debug.WriteLine("Pause hotkey: " + ex); } catch { } }
            exitHotkeyRegistered = exitHotkeyOk;
            pauseHotkeyRegistered = pauseHotkeyOk;
            if (!exitHotkeyOk || !pauseHotkeyOk)
            {
                try { Debug.WriteLine("RegisterHotKey failed: " + Marshal.GetLastWin32Error()); } catch { }
            }
            GameSourceInitialized();
        }

        void InitTray()
        {
            try
            {
                tray = new System.Windows.Forms.NotifyIcon();
                trayIconOwned = false;
                try
                {
                    tray.Icon = System.Drawing.Icon.ExtractAssociatedIcon(
                        Assembly.GetExecutingAssembly().Location);
                    trayIconOwned = tray.Icon != null;
                }
                catch (Exception ex) { try { Debug.WriteLine("Icon: " + ex.Message); } catch { } }
                if (tray.Icon == null)
                {
                    tray.Icon = System.Drawing.SystemIcons.Application;
                    trayIconOwned = false;
                }
                tray.Text = "Амонгасик";
                trayMenu = new System.Windows.Forms.ContextMenuStrip();
                var miJump = new System.Windows.Forms.ToolStripMenuItem("Прыгнуть!");
                miJump.Click += delegate { jumpRequested = true; };
                miPause = new System.Windows.Forms.ToolStripMenuItem("Пауза");
                miPause.CheckOnClick = true;
                miPause.Click += delegate { Dispatcher.BeginInvoke(new Action(TogglePause)); };
                miTopmost = new System.Windows.Forms.ToolStripMenuItem("Всегда поверх");
                miTopmost.CheckOnClick = true;
                miTopmost.Checked = Topmost;
                miTopmost.Click += delegate { Dispatcher.BeginInvoke(new Action(ToggleTopmost)); };
                var miAbout = new System.Windows.Forms.ToolStripMenuItem("О программе");
                miAbout.Click += delegate
                {
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        MessageBox.Show(
                            "Амонгасик — fan-made пет. Не аффилирован с InnerSloth.\n\n" +
                            "Прыжок: клик по иконке в трее или «Прыгнуть!»\n" +
                            "Пауза: Ctrl+Shift+P · Выход: Ctrl+Shift+Q или правый клик по трею → Выход\n" +
                            "Режим «Всегда поверх» можно отключить в меню трея.\n\n" +
                            "Курсор опрашивается локально, сеть не используется.",
                            "Амонгасик", MessageBoxButton.OK, MessageBoxImage.Information);
                    }));
                };
                var miExit = new System.Windows.Forms.ToolStripMenuItem("Выход");
                miExit.Click += delegate { Dispatcher.BeginInvoke(new Action(Close)); };
                trayMenu.Items.Add(miJump);
                trayMenu.Items.Add(miPause);
                trayMenu.Items.Add(miTopmost);
                trayMenu.Items.Add(miAbout);
                trayMenu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
                trayMenu.Items.Add(miExit);
                tray.ContextMenuStrip = trayMenu;
                tray.MouseClick += delegate(object sender, System.Windows.Forms.MouseEventArgs e)
                {
                    if (e.Button == System.Windows.Forms.MouseButtons.Left) jumpRequested = true;
                };
                tray.Visible = true;
            }
            catch (Exception ex)
            {
                // Трей упал — не глотаем молча: окно click-through без fallback не закрыть.
                try { Debug.WriteLine("InitTray failed: " + ex); } catch { }
                DisposeTray();
                try
                {
                    string exitHint = exitHotkeyRegistered ? "Ctrl+Shift+Q" : "Task Manager";
                    string pauseHint = pauseHotkeyRegistered ? "Ctrl+Shift+P" : "недоступна";
                    MessageBox.Show(
                        "Не удалось создать иконку в трее.\n\nВыход: " + exitHint + "\nПауза: " + pauseHint,
                        "Амонгасик", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
                catch { }
            }
        }

        // ---------- helpers ----------
        static double Clamp(double v, double a, double b) { return v < a ? a : (v > b ? b : v); }

        static Geometry MakeBody(double l, double t, double r, double b, double rt, double rb)
        {
            if (r <= l || b <= t) throw new ArgumentException("Некорректные размеры фигуры");
            double maxRadius = Math.Min((r - l) / 2.0, (b - t) / 2.0);
            rt = Clamp(rt, 0, maxRadius);
            rb = Clamp(rb, 0, maxRadius);
            StreamGeometry g = new StreamGeometry();
            using (StreamGeometryContext c = g.Open())
            {
                c.BeginFigure(new Point(l + rt, t), true, true);
                c.LineTo(new Point(r - rt, t), true, false);
                c.ArcTo(new Point(r, t + rt), new Size(rt, rt), 0, false, SweepDirection.Clockwise, true, false);
                c.LineTo(new Point(r, b - rb), true, false);
                c.ArcTo(new Point(r - rb, b), new Size(rb, rb), 0, false, SweepDirection.Clockwise, true, false);
                c.LineTo(new Point(l + rb, b), true, false);
                c.ArcTo(new Point(l, b - rb), new Size(rb, rb), 0, false, SweepDirection.Clockwise, true, false);
                c.LineTo(new Point(l, t + rt), true, false);
                c.ArcTo(new Point(l + rt, t), new Size(rt, rt), 0, false, SweepDirection.Clockwise, true, false);
            }
            g.Freeze();
            return g;
        }

        static Geometry RectGeo(Rect r, double radius)
        {
            RectangleGeometry g = new RectangleGeometry(r, radius, radius);
            g.Freeze();
            return g;
        }

        static Geometry MakeTri(Point a, Point b, Point c)
        {
            StreamGeometry g = new StreamGeometry();
            using (StreamGeometryContext ctx = g.Open())
            {
                ctx.BeginFigure(a, true, true);
                ctx.LineTo(b, true, false);
                ctx.LineTo(c, true, false);
            }
            g.Freeze();
            return g;
        }

        static Brush Grad(int c0, int c1, int c2)
        {
            LinearGradientBrush b = new LinearGradientBrush();
            b.StartPoint = new Point(0.12, 0);
            b.EndPoint = new Point(0.78, 1);
            b.GradientStops.Add(new GradientStop(Color.FromRgb((byte)(c0 >> 16), (byte)((c0 >> 8) & 255), (byte)(c0 & 255)), 0));
            b.GradientStops.Add(new GradientStop(Color.FromRgb((byte)(c1 >> 16), (byte)((c1 >> 8) & 255), (byte)(c1 & 255)), 0.55));
            b.GradientStops.Add(new GradientStop(Color.FromRgb((byte)(c2 >> 16), (byte)((c2 >> 8) & 255), (byte)(c2 & 255)), 1));
            b.Freeze();
            return b;
        }

        static Brush MakeVisorBrush()
        {
            LinearGradientBrush b = new LinearGradientBrush();
            b.StartPoint = new Point(0.1, 0);
            b.EndPoint = new Point(0.9, 1);
            b.GradientStops.Add(new GradientStop(Color.FromRgb(0xDD, 0xF6, 0xFE), 0));
            b.GradientStops.Add(new GradientStop(Color.FromRgb(0x98, 0xD8, 0xF2), 0.5));
            b.GradientStops.Add(new GradientStop(Color.FromRgb(0x6C, 0xB6, 0xDC), 1));
            b.Freeze();
            return b;
        }

        static SolidColorBrush AlphaBrush(byte a, byte r, byte g, byte b)
        {
            SolidColorBrush br = new SolidColorBrush(Color.FromArgb(a, r, g, b));
            br.Freeze();
            return br;
        }

        static Pen FrozenPen(int rgb, double w)
        {
            Pen p = new Pen(new SolidColorBrush(Color.FromRgb((byte)(rgb >> 16), (byte)((rgb >> 8) & 255), (byte)(rgb & 255))), w);
            p.Freeze();
            return p;
        }

        static Pen MakeRoundPen(int rgb, double w)
        {
            Pen p = new Pen(new SolidColorBrush(Color.FromRgb((byte)(rgb >> 16), (byte)((rgb >> 8) & 255), (byte)(rgb & 255))), w);
            p.StartLineCap = PenLineCap.Round;
            p.EndLineCap = PenLineCap.Round;
            p.Freeze();
            return p;
        }

        static Brush MakeShadowBrush()
        {
            RadialGradientBrush b = new RadialGradientBrush();
            b.GradientStops.Add(new GradientStop(Color.FromArgb(120, 0, 0, 0), 0));
            b.GradientStops.Add(new GradientStop(Color.FromArgb(70, 0, 0, 0), 0.55));
            b.GradientStops.Add(new GradientStop(Color.FromArgb(0, 0, 0, 0), 1));
            b.Freeze();
            return b;
        }

        // ---------- main loop ----------
        Dust GetDust()
        {
            if (dustPool.Count > 0)
            {
                Dust p = dustPool[dustPool.Count - 1];
                dustPool.RemoveAt(dustPool.Count - 1);
                return p;
            }
            return new Dust();
        }
        After GetAfter()
        {
            if (afterPool.Count > 0)
            {
                After a = afterPool[afterPool.Count - 1];
                afterPool.RemoveAt(afterPool.Count - 1);
                return a;
            }
            return new After();
        }
        Streak GetStreak()
        {
            if (streakPool.Count > 0)
            {
                Streak s = streakPool[streakPool.Count - 1];
                streakPool.RemoveAt(streakPool.Count - 1);
                return s;
            }
            return new Streak();
        }
        void ReleaseDust(Dust p) { if (dustPool.Count < 128) dustPool.Add(p); }
        void ReleaseAfter(After a) { if (afterPool.Count < 32) afterPool.Add(a); }
        void ReleaseStreak(Streak s) { if (streakPool.Count < 64) streakPool.Add(s); }

        void SpawnDust(double wx, double wy, int count, double power)
        {
            for (int i = 0; i < count; i++)
            {
                Dust p = GetDust();
                p.X = wx + (rnd.NextDouble() - 0.5) * 20;
                p.Y = wy - rnd.NextDouble() * 4;
                p.Vx = -facing * (30 + rnd.NextDouble() * power) + (rnd.NextDouble() - 0.5) * 30;
                p.Vy = -(15 + rnd.NextDouble() * power * 0.75);
                p.MaxLife = 0.32 + rnd.NextDouble() * 0.34;
                p.Life = p.MaxLife;
                p.Size = 3.0 + rnd.NextDouble() * 4.0;
                dusts.Add(p);
            }
            while (dusts.Count > 70)
            {
                ReleaseDust(dusts[0]);
                dusts.RemoveAt(0);
            }
        }

        void DrawLeg(DrawingContext dc, double cx, double hipY, double angleRad)
        {
            dc.PushTransform(new RotateTransform(angleRad * 57.29578, cx, hipY));
            dc.PushTransform(new TranslateTransform(cx, 0));
            dc.DrawGeometry(LegBrush, LegPen, LegGeo);
            dc.Pop(); dc.Pop();
        }

        void DrawCrewmate(DrawingContext dc, double legA, double legB, double visorShift)
        {
            // legs
            DrawLeg(dc, -17, -31, legA);
            DrawLeg(dc, 13, -31, legB);

            // backpack
            dc.DrawGeometry(BackpackBrush, LegPen, BackpackGeo);
            dc.PushClip(BackpackGeo);
            dc.DrawEllipse(PackShade, null, new Point(-42, -42), 36, 16);
            dc.Pop();

            // body
            dc.DrawGeometry(BodyBrush, LegPen, BodyGeo);
            dc.PushClip(BodyGeo);
            dc.DrawEllipse(BodyShade, null, new Point(6, -18), 72, 27);
            dc.DrawEllipse(BodyGloss, null, new Point(-14, -112), 34, 14);
            dc.Pop();

            // visor
            dc.DrawGeometry(VisorBrush, VisorPen, VisorGeo);
            dc.PushClip(VisorGeo);
            dc.PushTransform(new RotateTransform(-18 + Clamp(visorShift, -8, 8) * 0.5, 10 + visorShift, -98));
            dc.DrawRoundedRectangle(WhiteHi, null, new Rect(4 + visorShift, -113, 9, 30), 4.5, 4.5);
            dc.Pop();
            dc.DrawEllipse(WhiteDot, null, new Point(31 + visorShift * 0.8, -104), 3.3, 2.3);
            dc.Pop();
        }

    }
}
