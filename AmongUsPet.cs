using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace AmongUsPet
{
    public static class Program
    {
        [STAThread]
        public static void Main()
        {
            Application app = new Application();
            app.ShutdownMode = ShutdownMode.OnMainWindowClose;
            PetWindow w = new PetWindow();
            app.Run(w);
        }
    }

    public class Dust
    {
        public double X, Y, Vx, Vy, Life, MaxLife, Size;
    }

    public class After
    {
        public double X, H, Phase, Life, Age, Rot;
        public int Facing;
        public bool OnGround;
        public double LegA, LegB;
    }

    public class Streak
    {
        public double X, Y, Life, Age, Len;
    }

    public class PetWindow : Window
    {
        // ---------- layout (DIPs) ----------
        const int WinW = 400, WinH = 370, OriginX = 200, OriginY = 330;

        // ---------- physics ----------
        const double G = 1700.0;
        const double LandDur = 0.26;
        const double PopDur = 0.75;

        Stopwatch sw = new Stopwatch();
        double lastT = 0, time = 0;
        double floorY, leftBound, rightBound;

        double x = 300;
        double vx = 300;
        int dir = 1;
        int facing = 1;
        double pace = 370;

        double h = 0, vy = 0;
        bool onGround = true;
        double airT = 0, airTotal = 0.7;
        bool flipping = false;
        int spinDir = 1;

        double phase = 0;
        double tilt = 0;
        double landT = 0;
        double restT = 0;
        double nextRestT = 9;
        double nextJumpT = 0.7;
        double scaredT = 0;
        double popT = 0;
        bool fearPrev = false;
        bool jumpRequested = false;

        double legA = 0, legB = 0, bob = 0, sx = 1, sy = 1, rotNow = 0, spinNow = 0;
        double afterT = 0, skidDustT = 0, strikeDustSide = 0;

        Random rnd = new Random();
        List<Dust> dusts = new List<Dust>();
        List<After> afters = new List<After>();
        List<Streak> streaks = new List<Streak>();

        System.Windows.Forms.NotifyIcon tray;

        // ---------- art ----------
        static readonly Geometry BodyGeo = MakeBody(-42, -128, 46, -24, 44, 22);
        static readonly Geometry BackpackGeo = MakeBody(-68, -98, -32, -46, 16, 16);
        static readonly Geometry VisorGeo = RectGeo(new Rect(-8, -114, 52, 38), 19);
        static readonly Geometry LegGeo = MakeBody(-14, -42, 14, 0, 12, 10);
        static readonly Geometry TailGeo = MakeTri(new Point(-8, 11), new Point(8, 11), new Point(0, 26));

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

        readonly SolidColorBrush dynBrush = new SolidColorBrush(Colors.White);
        readonly Pen dynPen = MakeDynPen();

        // ---------- win32 ----------
        const int GWL_EXSTYLE = -20;
        const int WS_EX_TRANSPARENT = 0x20;
        const int WS_EX_TOOLWINDOW = 0x80;
        const int WS_EX_LAYERED = 0x80000;
        const int WS_EX_NOACTIVATE = 0x8000000;

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtr")]
        static extern IntPtr GetWindowLongPtr64(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll", EntryPoint = "GetWindowLong")]
        static extern IntPtr GetWindowLongPtr32(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtr")]
        static extern IntPtr SetWindowLongPtr64(IntPtr hWnd, int nIndex, IntPtr dwNewLong);
        [DllImport("user32.dll", EntryPoint = "SetWindowLong")]
        static extern IntPtr SetWindowLongPtr32(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

        static IntPtr GetExStyle(IntPtr h)
        {
            return IntPtr.Size == 8 ? GetWindowLongPtr64(h, GWL_EXSTYLE) : GetWindowLongPtr32(h, GWL_EXSTYLE);
        }
        static void SetExStyle(IntPtr h, IntPtr v)
        {
            if (IntPtr.Size == 8) SetWindowLongPtr64(h, GWL_EXSTYLE, v);
            else SetWindowLongPtr32(h, GWL_EXSTYLE, v);
        }

        // ---------- ctor ----------
        public PetWindow()
        {
            Rect wa = SystemParameters.WorkArea;
            floorY = wa.Bottom - 3;
            leftBound = wa.Left + 92;
            rightBound = wa.Right - 92;
            x = wa.Left + 320;
            vx = pace;

            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ShowActivated = false;
            ResizeMode = ResizeMode.NoResize;
            Width = WinW;
            Height = WinH;
            Left = x - OriginX;
            Top = floorY - OriginY;
            Title = "Амонгасик";
            Loaded += OnLoaded;
            Closed += OnClosed;
        }

        void OnLoaded(object sender, RoutedEventArgs e)
        {
            InitTray();
            sw.Start();
            lastT = sw.Elapsed.TotalSeconds;
            CompositionTarget.Rendering += OnRendering;
        }

        void OnClosed(object sender, EventArgs e)
        {
            CompositionTarget.Rendering -= OnRendering;
            if (tray != null)
            {
                try { tray.Visible = false; tray.Dispose(); } catch { }
                tray = null;
            }
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            long ex = GetExStyle(hwnd).ToInt64();
            ex |= WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_LAYERED;
            SetExStyle(hwnd, new IntPtr(ex));
        }

        void InitTray()
        {
            try
            {
                tray = new System.Windows.Forms.NotifyIcon();
                try
                {
                    tray.Icon = System.Drawing.Icon.ExtractAssociatedIcon(
                        System.Reflection.Assembly.GetExecutingAssembly().Location);
                }
                catch { }
                if (tray.Icon == null) tray.Icon = System.Drawing.SystemIcons.Application;
                tray.Text = "Амонгасик";
                var menu = new System.Windows.Forms.ContextMenuStrip();
                var miJump = new System.Windows.Forms.ToolStripMenuItem("Прыгнуть!");
                miJump.Click += delegate { jumpRequested = true; };
                var miExit = new System.Windows.Forms.ToolStripMenuItem("Выход");
                miExit.Click += delegate { Dispatcher.BeginInvoke(new Action(Close)); };
                menu.Items.Add(miJump);
                menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
                menu.Items.Add(miExit);
                tray.ContextMenuStrip = menu;
                tray.DoubleClick += delegate { jumpRequested = true; };
                tray.Visible = true;
            }
            catch { }
        }

        // ---------- helpers ----------
        static double Clamp(double v, double a, double b) { return v < a ? a : (v > b ? b : v); }

        static Geometry MakeBody(double l, double t, double r, double b, double rt, double rb)
        {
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

        static Pen MakeDynPen()
        {
            Pen d = new Pen(new SolidColorBrush(Colors.White), 2.2);
            d.StartLineCap = PenLineCap.Round;
            d.EndLineCap = PenLineCap.Round;
            return d;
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
        void OnRendering(object sender, EventArgs e)
        {
            double now = sw.Elapsed.TotalSeconds;
            double dt = now - lastT;
            if (dt <= 0) return;
            if (dt > 0.05) dt = 0.05;
            lastT = now;
            time = now;

            Update(dt);

            double nl = x - OriginX;
            if (Math.Abs(Left - nl) > 0.001) Left = nl;
            InvalidateVisual();
        }

        void StartJump(double v0)
        {
            if (!onGround) return;
            onGround = false;
            vy = v0;
            h = 0.01;
            airT = 0;
            airTotal = 2.0 * v0 / G;
            flipping = rnd.NextDouble() < 0.45;
            spinDir = facing;
            landT = 0;
            SpawnDust(x - facing * 8, floorY, 3, 55);
        }

        void SpawnDust(double wx, double wy, int count, double power)
        {
            for (int i = 0; i < count; i++)
            {
                Dust p = new Dust();
                p.X = wx + (rnd.NextDouble() - 0.5) * 20;
                p.Y = wy - rnd.NextDouble() * 4;
                p.Vx = -facing * (30 + rnd.NextDouble() * power) + (rnd.NextDouble() - 0.5) * 30;
                p.Vy = -(15 + rnd.NextDouble() * power * 0.75);
                p.MaxLife = 0.32 + rnd.NextDouble() * 0.34;
                p.Life = p.MaxLife;
                p.Size = 3.0 + rnd.NextDouble() * 4.0;
                dusts.Add(p);
            }
            if (dusts.Count > 70) dusts.RemoveRange(0, dusts.Count - 70);
        }

        void Update(double dt)
        {
            // ----- cursor / fear -----
            System.Drawing.Point cp = System.Windows.Forms.Cursor.Position;
            double cx = cp.X, cy = cp.Y;
            double centerY = floorY - 72 - h;
            double ddx = cx - x, ddy = cy - centerY;
            double dist = Math.Sqrt(ddx * ddx + ddy * ddy);
            bool fear = dist < 210.0;

            if (fear && !fearPrev)
            {
                popT = PopDur;
                if (onGround) StartJump(660);
            }
            if (fear)
            {
                scaredT = Math.Max(scaredT, 0.8);
            }
            fearPrev = fear;

            bool wasScared = scaredT > 0;
            if (scaredT > 0)
            {
                scaredT -= dt;
                dir = cx >= x ? -1 : 1;
                if (x <= leftBound + 8 && dir < 0) dir = 1;
                if (x >= rightBound - 8 && dir > 0) dir = -1;
                restT = 0;
                if (onGround && dist < 120 && rnd.NextDouble() < 0.4) StartJump(660);
            }
            else if (wasScared)
            {
                pace = 340 + rnd.NextDouble() * 55;
            }

            // ----- rest scheduling -----
            if (scaredT <= 0 && restT <= 0)
            {
                nextRestT -= dt;
                if (nextRestT <= 0 && onGround)
                {
                    restT = 0.9 + rnd.NextDouble() * 1.4;
                    nextRestT = 8 + rnd.NextDouble() * 8;
                }
            }
            if (restT > 0)
            {
                restT -= dt;
                if (restT <= 0)
                {
                    if (rnd.NextDouble() < 0.55) dir = -dir;
                    pace = 340 + rnd.NextDouble() * 60;
                }
            }

            // ----- velocity -----
            double wantedMax = scaredT > 0 ? 600.0 : pace;
            if (scaredT > 0) wantedMax = Math.Max(wantedMax, 520 + (scaredT > 0.3 ? 80 : 0));
            double want = restT > 0 ? 0.0 : dir * wantedMax;
            double dv = want - vx;
            double rate;
            if (want == 0) rate = 3000;
            else if (want * vx < 0) rate = 3600;
            else if (Math.Abs(want) > Math.Abs(vx)) rate = 2000;
            else rate = 2400;
            double applied;
            double step = rate * dt;
            if (Math.Abs(dv) <= step) { applied = dv / Math.Max(dt, 1e-4); vx = want; }
            else { applied = Math.Sign(dv) * rate; vx += applied * dt; }

            double sp = Math.Abs(vx);

            // ----- integrate x -----
            x += vx * dt;
            if (x < leftBound)
            {
                x = leftBound;
                if (vx < -60)
                {
                    if (sp > 160) SpawnDust(x + 20, floorY, 6, 90);
                    if (scaredT > 0) dir = 1; else dir = 1;
                }
            }
            if (x > rightBound)
            {
                x = rightBound;
                if (vx > 60)
                {
                    if (sp > 160) SpawnDust(x - 20, floorY, 6, 90);
                    dir = -1;
                }
            }
            facing = sp > 20 ? (vx > 0 ? 1 : -1) : dir;

            // ----- jumps -----
            if (jumpRequested)
            {
                jumpRequested = false;
                if (onGround) { restT = 0; StartJump(640); }
            }
            if (onGround)
            {
                nextJumpT -= dt;
                if (nextJumpT <= 0)
                {
                    nextJumpT = 1.1 + rnd.NextDouble() * 2.4;
                    if (sp > 230 && restT <= 0) StartJump(615 + rnd.NextDouble() * 40);
                }
            }
            else
            {
                vy -= G * dt;
                h += vy * dt;
                airT += dt;
                if (h <= 0 && vy < 0)
                {
                    double impact = -vy;
                    h = 0;
                    vy = 0;
                    onGround = true;
                    landT = LandDur;
                    flipping = false;
                    int n = (int)Clamp(impact / 55, 4, 14);
                    SpawnDust(x - facing * 6, floorY, n, 80 + impact * 0.06);
                }
            }

            // ----- run cycle -----
            if (onGround && sp > 25)
            {
                phase += sp * dt * 0.048;
                int strikeIdx = (int)Math.Floor(phase / Math.PI);
                if (strikeIdx != (int)strikeDustSide && sp > 130)
                {
                    strikeDustSide = strikeIdx;
                    SpawnDust(x - facing * 28, floorY, 1, 26);
                }
            }
            else if (onGround)
            {
                strikeDustSide = (int)Math.Floor(phase / Math.PI);
            }

            // skid dust
            if (onGround && sp > 150 && want * vx < 0)
            {
                skidDustT -= dt;
                if (skidDustT <= 0)
                {
                    skidDustT = 0.028;
                    SpawnDust(x + facing * 22, floorY, 1, 70);
                }
            }

            // ----- tilt / squash -----
            double tiltTarget = Clamp(applied * 0.0052, -16, 16) + Clamp(vx * 0.011, -7, 7);
            if (!onGround) tiltTarget = Clamp(tiltTarget, -8, 8);
            tilt += (tiltTarget - tilt) * Math.Min(1, dt * 11.0);

            if (landT > 0) landT = Math.Max(0, landT - dt);

            double syLocal = 1, sxLocal = 1;
            if (landT > 0)
            {
                double p = 1 - landT / LandDur;
                double c = Math.Pow(1 - p, 2) * 0.21;
                syLocal -= c;
                sxLocal += c * 0.85;
            }
            else if (onGround && sp < 35)
            {
                double br = Math.Sin(time * 2.4) * 0.012;
                syLocal *= 1 + br;
                sxLocal *= 1 - br * 0.5;
            }
            else if (!onGround && !flipping)
            {
                syLocal *= 1.03;
                sxLocal *= 0.975;
            }

            bob = (onGround && sp > 25) ? -Math.Abs(Math.Sin(phase)) * 5.0 * Math.Min(1, sp / 320.0) : 0;
            legA = 0; legB = 0;
            if (!onGround)
            {
                if (flipping) { legA = 0.55; legB = -0.55; }
                else if (vy > 0) { legA = -0.5; legB = 0.38; }
                else { legA = 0.42; legB = -0.42; }
            }
            else if (sp > 25)
            {
                double amp = Math.Min(1, sp / 300.0) * 0.80;
                double s = Math.Sin(phase);
                legA = s * amp;
                legB = -s * amp;
            }
            spinNow = (!onGround && flipping) ? spinDir * 360.0 * Math.Min(1, airT / airTotal) : 0;
            rotNow = tilt + spinNow;
            sx = sxLocal;
            sy = syLocal;

            // ----- effects -----
            if (popT > 0) popT = Math.Max(0, popT - dt);

            for (int i = dusts.Count - 1; i >= 0; i--)
            {
                Dust p = dusts[i];
                p.X += p.Vx * dt;
                p.Y += p.Vy * dt;
                p.Vy += 130 * dt;
                p.Vx *= (1 - 1.8 * dt);
                p.Life -= dt;
                if (p.Life <= 0) dusts.RemoveAt(i);
            }

            if (sp > 330)
            {
                afterT -= dt;
                if (afterT <= 0)
                {
                    afterT = 0.042;
                    After a = new After();
                    a.X = x; a.H = h; a.Phase = phase; a.Facing = facing; a.Rot = rotNow;
                    a.Life = 0.24; a.Age = 0; a.OnGround = onGround;
                    a.LegA = legA; a.LegB = legB;
                    afters.Add(a);
                    if (afters.Count > 8) afters.RemoveAt(0);
                }
            }
            for (int i = afters.Count - 1; i >= 0; i--)
            {
                afters[i].Age += dt;
                if (afters[i].Age >= afters[i].Life) afters.RemoveAt(i);
            }

            if (scaredT > 0 && sp > 430)
            {
                int guard = 0;
                while (rnd.NextDouble() < dt * 60 && guard < 3)
                {
                    guard++;
                    Streak s = new Streak();
                    s.X = x - facing * (65 + rnd.NextDouble() * 110);
                    s.Y = floorY - (18 + rnd.NextDouble() * 112);
                    s.Life = 0.16 + rnd.NextDouble() * 0.16;
                    s.Age = 0;
                    s.Len = 22 + rnd.NextDouble() * 52;
                    streaks.Add(s);
                }
            }
            for (int i = streaks.Count - 1; i >= 0; i--)
            {
                streaks[i].Age += dt;
                if (streaks[i].Age >= streaks[i].Life) streaks.RemoveAt(i);
            }
        }

        // ---------- rendering ----------
        protected override void OnRender(DrawingContext dc)
        {
            // shadow on the ground
            double shrink = Clamp(1 - h / 230.0, 0.42, 1.0);
            double shA = Clamp(1 - h / 260.0, 0.2, 1.0);
            dc.PushTransform(new TranslateTransform(OriginX, OriginY));
            dc.PushOpacity(shA);
            dc.DrawEllipse(ShadowBrush, null, new Point(0, 3), 52 * shrink, 10 * shrink);
            dc.Pop();
            dc.Pop();

            // speed streaks
            for (int i = 0; i < streaks.Count; i++)
            {
                Streak s = streaks[i];
                double a = 1 - s.Age / s.Life;
                ((SolidColorBrush)dynPen.Brush).Color = Color.FromArgb((byte)(a * 150), 255, 255, 255);
                double ly = OriginY + (s.Y - floorY);
                double lx = OriginX + (s.X - x);
                dc.DrawLine(dynPen, new Point(lx, ly), new Point(lx + s.Len, ly));
            }

            // afterimages
            for (int i = 0; i < afters.Count; i++)
            {
                After a = afters[i];
                double al = (1 - a.Age / a.Life) * 0.18;
                if (al <= 0.004) continue;
                dc.PushOpacity(al);
                DrawGhost(dc, a);
                dc.Pop();
            }

            // dust
            dc.PushTransform(new TranslateTransform(OriginX, OriginY));
            for (int i = 0; i < dusts.Count; i++)
            {
                Dust p = dusts[i];
                double k = p.Life / p.MaxLife;
                double grow = 1.0 + (1 - k) * 1.4;
                byte alpha = (byte)(Clamp(k, 0, 1) * 190);
                dynBrush.Color = Color.FromArgb(alpha, 236, 229, 220);
                dc.DrawEllipse(dynBrush, null, new Point(p.X - x, p.Y - floorY), p.Size * grow, p.Size * grow * 0.78);
            }
            dc.Pop();

            // character
            double visorShift = Math.Abs(vx) > 30 ? Math.Sin(phase) * 3.0 : Math.Sin(time * 1.6) * 7.0;
            dc.PushTransform(new TranslateTransform(OriginX, OriginY - h + bob));
            dc.PushTransform(new RotateTransform(rotNow, 0, -66 * sy));
            dc.PushTransform(new ScaleTransform(facing * sx, sy));
            DrawCrewmate(dc, legA, legB, visorShift);
            dc.Pop(); dc.Pop(); dc.Pop();

            // "!" bubble
            if (popT > 0)
            {
                double p = 1 - popT / PopDur;
                double sc;
                if (p < 0.16) sc = (p / 0.16) * 1.22;
                else sc = 1.22 - 0.22 * Math.Min(1, (p - 0.16) / 0.18);
                double al = popT < 0.16 ? popT / 0.16 : 1.0;
                dc.PushOpacity(al);
                dc.PushTransform(new TranslateTransform(OriginX + facing * 12, OriginY - h + bob - 176 - (1 - Math.Min(1, p * 6)) * 8));
                dc.PushTransform(new ScaleTransform(sc, sc));
                dc.DrawGeometry(BubbleWhite, BubblePen, TailGeo);
                dc.DrawRoundedRectangle(BubbleWhite, BubblePen, new Rect(-17, -25, 34, 38), 14, 14);
                dc.DrawRectangle(BubbleWhite, null, new Rect(-6.5, 8.5, 13, 5.5));
                dc.DrawRoundedRectangle(BubbleDark, null, new Rect(-3.2, -18, 6.4, 15.5), 3.2, 3.2);
                dc.DrawEllipse(BubbleDark, null, new Point(0, 3.6), 3.3, 3.3);
                dc.Pop(); dc.Pop(); dc.Pop();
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

        void DrawGhost(DrawingContext dc, After a)
        {
            double dx = a.X - x;
            dc.PushTransform(new TranslateTransform(OriginX + dx, OriginY - a.H));
            dc.PushTransform(new RotateTransform(a.Rot, 0, -66));
            dc.PushTransform(new ScaleTransform(a.Facing, 1));

            // legs
            dc.PushTransform(new RotateTransform(a.LegA * 57.29578, -17, -31));
            dc.PushTransform(new TranslateTransform(-17, 0));
            dc.DrawGeometry(GhostBody, null, LegGeo);
            dc.Pop(); dc.Pop();
            dc.PushTransform(new RotateTransform(a.LegB * 57.29578, 13, -31));
            dc.PushTransform(new TranslateTransform(13, 0));
            dc.DrawGeometry(GhostBody, null, LegGeo);
            dc.Pop(); dc.Pop();

            dc.DrawGeometry(GhostBody, null, BackpackGeo);
            dc.DrawGeometry(GhostBody, null, BodyGeo);
            dc.DrawGeometry(GhostVisor, null, VisorGeo);

            dc.Pop(); dc.Pop(); dc.Pop();
        }
    }
}
