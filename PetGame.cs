using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace AmongUsPet
{
    // 30 дополнительных действий. Базовые бег, прыжок, слайд, карабканье,
    // захват и бросок отдельно от этого списка.
    public enum PetAction
    {
        Sprint,
        Skid,
        Crouch,
        CrouchJump,
        LongJump,
        HighJump,
        DoubleJump,
        Flip,
        Backflip,
        Cartwheel,
        SpinJump,
        Roll,
        Dash,
        AirDash,
        WallSlide,
        WallJump,
        LedgeGrab,
        LedgeClimb,
        LedgeJump,
        WallKick,
        Bounce,
        GroundPound,
        Parachute,
        FeatherFall,
        WallBounce,
        CursorDodge,
        CursorEject,
        EnergySteal,
        KineticCharge,
        ClimbDown
    }

    public class GameWindowPlatform
    {
        public IntPtr Hwnd;
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
        public string Title;
    }

    public partial class PetWindow
    {
        const int GAME_VK_LBUTTON = 0x01;
        const double GAME_GRAVITY = 1900.0;

        // Положение пета в DIP-координатах всего рабочего стола.
        // x — центр тела, gY — ноги; gVy положительное вниз.
        double gY = 700;
        double gVy = 0;
        bool gHasPlatform;
        Rect gCurrentPlatform;
        List<GameWindowPlatform> gNativePlatforms = new List<GameWindowPlatform>();
        List<Rect> gPlatforms = new List<Rect>();
        double gPlatformTimer;
        bool gGameInitialized;
        bool gMenuAdded;

        bool gCursorDown;
        Point gCursor;
        Point gPreviousCursor;
        Point gCursorVelocity;
        bool gHasCursor;
        bool gHasPreviousCursor;
        double gCatchCooldown;

        bool gGrabbed;
        double gThrowCharge;
        double gEnergy = 100;
        double gStolenEnergy;
        double gScore;
        double gKineticEnergy;
        double gStunT;

        string gCurrentAction = "Бег";
        double gActionT;
        double gActionCooldown;
        double gNextSpecialT = 2;
        double gClimbCooldown;
        double gTrayTimer;

        bool gSliding;
        bool gSlideRequested;
        bool gClimbing;
        bool gClimbDown;
        bool gLedgeGrabbed;
        Rect gClimbRect;
        Rect gLedgeRect;
        int gClimbSide;
        int gLedgeSide;
        double gSlideT;
        double gCrouchT;
        double gRollT;
        double gDashT;
        double gSprintT;
        double gSkidT;
        double gParachuteT;
        double gFeatherT;
        double gWallSlideT;
        double gFlipT;
        double gFlipDuration = 0.6;
        double gCartwheelT;
        int gDoubleJumps;
        bool gAirDashUsed;
        bool gGroundPounding;
        double gRunDustT;

        static readonly Brush GameHudBack = AlphaBrush(150, 20, 20, 28);
        static readonly Brush GameHudEnergy = AlphaBrush(230, 80, 220, 120);
        static readonly Brush GameHudStolen = AlphaBrush(210, 245, 190, 70);

        static List<GameWindowPlatform> enumGamePlatforms;
        static IntPtr enumGameOwnHwnd;

        [DllImport("user32.dll")]
        static extern short GetAsyncKeyState(int vKey);
        [DllImport("user32.dll")]
        static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);
        [DllImport("user32.dll")]
        static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")]
        static extern bool GetWindowRect(IntPtr hWnd, out NativeRect rect);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        static extern int GetClassNameW(IntPtr hWnd, StringBuilder className, int maxCount);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        static extern int GetWindowTextLengthW(IntPtr hWnd);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        static extern int GetWindowTextW(IntPtr hWnd, StringBuilder text, int maxCount);

        delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        void GameConstructor()
        {
            Rect wa = SystemParameters.WorkArea;
            x = wa.Left + wa.Width * 0.5;
            gY = wa.Bottom - 4;
            vx = 300;
            gVy = 0;
            onGround = true;
            gHasPlatform = false;
            Left = x - OriginX;
            Top = gY - OriginY;
            renderOriginX = x - Left;
            renderOriginY = gY - Top;
            gNextSpecialT = 2;
            nextJumpT = 1;
        }

        void GameSourceInitialized()
        {
            if (hwnd == IntPtr.Zero) return;
            gGameInitialized = true;
            RefreshGamePlatforms();
            UpdateGameWindowPosition();
        }

        void GameLoaded(object sender, RoutedEventArgs e)
        {
            CompositionTarget.Rendering -= OnGameRendering;
            SystemParameters.StaticPropertyChanged -= OnGameSystemParametersChanged;
            if (tray == null) InitTray();
            if (!gMenuAdded)
            {
                AddGameMenu();
                gMenuAdded = true;
            }
            RefreshGamePlatforms();
            SystemParameters.StaticPropertyChanged += OnGameSystemParametersChanged;
            sw.Start();
            lastT = sw.Elapsed.TotalSeconds;
            CompositionTarget.Rendering += OnGameRendering;
            UpdateGameTray(0, true);
        }

        void GameClosed()
        {
            CompositionTarget.Rendering -= OnGameRendering;
            SystemParameters.StaticPropertyChanged -= OnGameSystemParametersChanged;
            gNativePlatforms.Clear();
            gPlatforms.Clear();
            gGrabbed = false;
            gGameInitialized = false;
        }

        void AddGameMenu()
        {
            if (trayMenu == null) return;
            var miActions = new System.Windows.Forms.ToolStripMenuItem("30 действий");
            miActions.Click += delegate
            {
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    MessageBox.Show(GameActionList(), "Амонгасик — действия",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                }));
            };
            var miSlide = new System.Windows.Forms.ToolStripMenuItem("Слайд");
            miSlide.Click += delegate { gSlideRequested = true; };
            trayMenu.Items.Insert(1, miSlide);
            int index = Math.Max(0, trayMenu.Items.Count - 2);
            trayMenu.Items.Insert(index, miActions);
        }

        string GameActionList()
        {
            StringBuilder text = new StringBuilder();
            text.AppendLine("Управление курсором:");
            text.AppendLine("касание + ЛКМ — захват, перетаскивание и бросок;");
            text.AppendLine("контакт без ЛКМ — кража энергии и выкидывание;");
            text.AppendLine("Ctrl+Shift+P — пауза, Ctrl+Shift+Q — выход.\n");
            text.AppendLine("30 дополнительных действий:");
            PetAction[] actions = (PetAction[])Enum.GetValues(typeof(PetAction));
            for (int i = 0; i < actions.Length; i++)
            {
                text.AppendLine((i + 1).ToString() + ". " + GameActionName(actions[i]));
            }
            return text.ToString();
        }

        IntPtr GameWndProc(IntPtr h, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_DISPLAYCHANGE || msg == WM_DPICHANGED || msg == WM_MOVE)
            {
                ScheduleGamePlatformRefresh();
            }
            else if (msg == WM_HOTKEY)
            {
                int id = wParam.ToInt32();
                if (id == HOTKEY_EXIT) Dispatcher.BeginInvoke(new Action(Close));
                else if (id == HOTKEY_PAUSE) Dispatcher.BeginInvoke(new Action(TogglePause));
                handled = true;
            }
            return IntPtr.Zero;
        }

        void ScheduleGamePlatformRefresh()
        {
            gPlatformTimer = 0;
            try
            {
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (IsLoaded) RefreshGamePlatforms();
                }));
            }
            catch { }
        }

        void OnGameSystemParametersChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName != "WorkArea") return;
            if (!Dispatcher.CheckAccess())
            {
                ScheduleGamePlatformRefresh();
                return;
            }
            RefreshGamePlatforms();
            ClampGameToPlayArea();
            UpdateGameWindowPosition();
        }

        Rect GetGameVirtualScreen()
        {
            double width = SystemParameters.VirtualScreenWidth;
            double height = SystemParameters.VirtualScreenHeight;
            if (width <= 0 || height <= 0) return SystemParameters.WorkArea;
            return new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop, width, height);
        }

        void UpdateGameWindowPosition()
        {
            Rect virtualScreen = GetGameVirtualScreen();
            x = Clamp(x, virtualScreen.Left + 24, virtualScreen.Right - 24);
            gY = Clamp(gY, virtualScreen.Top + 70, virtualScreen.Bottom - 4);
            Left = x - OriginX;
            Top = gY - OriginY;
            renderOriginX = x - Left;
            renderOriginY = gY - Top;
        }

        void OnGameRendering(object sender, EventArgs e)
        {
            try
            {
                double now = sw.Elapsed.TotalSeconds;
                double dt = now - lastT;
                if (dt <= 0) return;
                lastT = now;
                if (dt > 0.05) dt = 0.05;
                if (!paused)
                {
                    time += dt;
                    UpdateGame(dt);
                }
                UpdateGameWindowPosition();
                UpdateGameTray(dt, false);
                InvalidateVisual();
            }
            catch (Exception ex)
            {
                HandleRuntimeError(ex);
            }
        }

        void HandleRuntimeError(Exception ex)
        {
            try { System.Diagnostics.Debug.WriteLine("Runtime error: " + ex); } catch { }
            if (runtimeErrorShown) return;
            if (!Dispatcher.CheckAccess())
            {
                try { Dispatcher.BeginInvoke(new Action(delegate { HandleRuntimeError(ex); })); } catch { }
                return;
            }
            runtimeErrorShown = true;
            try
            {
                MessageBox.Show("Амонгасик столкнулся с ошибкой и будет закрыт.\n\n" + ex.Message,
                    "Амонгасик", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            catch { }
            try { Dispatcher.BeginInvoke(new Action(Close)); } catch { }
        }

        void UpdateGame(double dt)
        {
            gPlatformTimer -= dt;
            if (gPlatformTimer <= 0)
            {
                gPlatformTimer = 1.0;
                RefreshGamePlatforms();
            }
            gCatchCooldown = Math.Max(0, gCatchCooldown - dt);
            gActionCooldown = Math.Max(0, gActionCooldown - dt);
            gClimbCooldown = Math.Max(0, gClimbCooldown - dt);
            UpdateGameTimers(dt);
            RefreshGameCursor(dt);

            if (gGrabbed)
            {
                UpdateGrabbedGamePet(dt);
                UpdateGameEffects(dt);
                return;
            }

            if (gStunT > 0)
            {
                gStunT -= dt;
                IntegrateGame(dt);
                UpdateGameEffects(dt);
                return;
            }

            if (gSlideRequested)
            {
                gSlideRequested = false;
                if (onGround) GameSlide();
            }

            if (jumpRequested)
            {
                jumpRequested = false;
                if (gClimbing) GameWallJump();
                else if (onGround) GameStartJump(gSliding ? 760 : 660);
            }

            UpdateGameAI(dt);
            if (gClimbing)
            {
                UpdateGameClimbing(dt);
                UpdateGameEffects(dt);
                return;
            }

            IntegrateGame(dt);
            HandleGameCursorContact();
            UpdateGameEffects(dt);
        }

        bool TryGetGameCursorScreen(out Point point)
        {
            point = new Point();
            try
            {
                if (hwnd == IntPtr.Zero) return false;
                NativePoint cursor;
                if (!GetCursorPos(out cursor)) return false;
                NativePoint client = cursor;
                if (!ScreenToClient(hwnd, ref client)) return false;
                double scaleX, scaleY;
                GetDpiScale(out scaleX, out scaleY);
                if (scaleX <= 0 || scaleY <= 0) return false;
                point = new Point(Left + client.X / scaleX, Top + client.Y / scaleY);
                return true;
            }
            catch
            {
                return false;
            }
        }

        void RefreshGameCursor(double dt)
        {
            Point cursor;
            bool ok = TryGetGameCursorScreen(out cursor);
            if (!ok)
            {
                gHasCursor = false;
                gHasPreviousCursor = false;
                gCursorVelocity = new Point();
                gCursorDown = false;
                return;
            }
            if (gHasPreviousCursor && dt > 0)
            {
                Point instant = new Point((cursor.X - gPreviousCursor.X) / dt,
                    (cursor.Y - gPreviousCursor.Y) / dt);
                gCursorVelocity = new Point(gCursorVelocity.X * 0.65 + instant.X * 0.35,
                    gCursorVelocity.Y * 0.65 + instant.Y * 0.35);
            }
            gPreviousCursor = cursor;
            gCursor = cursor;
            gHasCursor = true;
            gHasPreviousCursor = true;
            gCursorDown = GetAsyncKeyState(GAME_VK_LBUTTON) < 0;
        }

        double GameCursorDistance()
        {
            if (!gHasCursor) return double.MaxValue;
            double centerY = gY - ((gSliding || gRollT > 0 || gCrouchT > 0) ? 38 : 72);
            double dx = gCursor.X - x;
            double dy = gCursor.Y - centerY;
            return Math.Sqrt(dx * dx + dy * dy);
        }

        void TryGrabGamePet()
        {
            if (gGrabbed || gCatchCooldown > 0 || !gCursorDown || !gHasCursor) return;
            if (GameCursorDistance() > 58) return;
            gGrabbed = true;
            onGround = false;
            gHasPlatform = false;
            gClimbing = false;
            gLedgeGrabbed = false;
            double amount = Math.Min(gEnergy, 4);
            gEnergy -= amount;
            gStolenEnergy += amount;
            gScore -= 2;
            gStunT = 0.12;
            gThrowCharge = 0;
            gCurrentAction = "Захват";
            gActionT = 0.35;
            PerformGameAction(PetAction.KineticCharge);
        }

        void UpdateGrabbedGamePet(double dt)
        {
            if (!gCursorDown || !gHasCursor)
            {
                ThrowGamePet();
                return;
            }
            Rect virtualScreen = GetGameVirtualScreen();
            double targetX = Clamp(gCursor.X, virtualScreen.Left + 24, virtualScreen.Right - 24);
            double targetY = Clamp(gCursor.Y + 72, virtualScreen.Top + 70, virtualScreen.Bottom - 4);
            double k = Math.Min(1, dt * 20);
            x += (targetX - x) * k;
            gY += (targetY - gY) * k;
            vx = gCursorVelocity.X;
            gVy = gCursorVelocity.Y;
            double cursorSpeed = Math.Sqrt(gCursorVelocity.X * gCursorVelocity.X +
                gCursorVelocity.Y * gCursorVelocity.Y);
            gThrowCharge += cursorSpeed * dt * 0.002;
            gCurrentAction = "Кинетический заряд";
            gActionT = 0.2;
        }

        void ThrowGamePet()
        {
            if (!gGrabbed) return;
            double speed = Math.Sqrt(gCursorVelocity.X * gCursorVelocity.X +
                gCursorVelocity.Y * gCursorVelocity.Y);
            double boost = 1.25 + gThrowCharge;
            vx = Clamp(gCursorVelocity.X * boost, -1800, 1800);
            gVy = Clamp(gCursorVelocity.Y * boost, -1600, 1600);
            if (speed < 90)
            {
                vx = facing * 280;
                gVy = -300;
            }
            gKineticEnergy = 0.5 * speed * speed;
            gEnergy = Clamp(gEnergy + gKineticEnergy / 25000, 0, 100);
            gScore += (int)(gKineticEnergy / 1000);
            gGrabbed = false;
            onGround = false;
            gHasPlatform = false;
            gClimbing = false;
            gLedgeGrabbed = false;
            gStunT = 0.08;
            gCatchCooldown = 0.9;
            gCurrentAction = "Бросок";
            gActionT = 0.6;
            SpawnDust(x, gY, 5, 100);
        }

        void StealGameEnergy()
        {
            double amount = Math.Min(gEnergy, 5);
            gEnergy -= amount;
            gStolenEnergy += amount;
            gCurrentAction = "Кража энергии";
            gActionT = 0.5;
        }

        void EjectGamePet()
        {
            double away = x >= gCursor.X ? 1 : -1;
            if (Math.Abs(x - gCursor.X) < 5) away = -facing;
            vx = away * 560;
            gVy = -480;
            onGround = false;
            gHasPlatform = false;
            gClimbing = false;
            gLedgeGrabbed = false;
            gCurrentAction = "Выброс";
            gActionT = 0.5;
            gScore -= 2;
        }

        void HandleGameCursorContact()
        {
            if (gGrabbed || gCatchCooldown > 0 || !gHasCursor) return;
            if (GameCursorDistance() > 44) return;
            if (gCursorDown)
            {
                TryGrabGamePet();
                return;
            }
            StealGameEnergy();
            EjectGamePet();
            gCatchCooldown = 1.4;
        }

        static double ApproachGameValue(double current, double target, double maxDelta)
        {
            if (current < target) return Math.Min(current + maxDelta, target);
            if (current > target) return Math.Max(current - maxDelta, target);
            return target;
        }

        bool FindGameTarget(out Rect target)
        {
            target = new Rect();
            bool found = false;
            double best = double.MaxValue;
            foreach (Rect p in gPlatforms)
            {
                if (p.Width < 100 || p.Height < 50 || p.Top >= gY - 35) continue;
                if (gHasPlatform && Math.Abs(p.Top - gCurrentPlatform.Top) < 2 &&
                    x >= p.Left && x <= p.Right) continue;
                double center = Clamp(x, p.Left + 20, p.Right - 20);
                double distance = Math.Abs(p.Top - gY) + Math.Abs(center - x) * 0.25;
                if (distance < best && distance < 900)
                {
                    best = distance;
                    target = p;
                    found = true;
                }
            }
            return found;
        }

        int DirectionTowardGamePlatform(Rect platform)
        {
            if (x >= platform.Left && x <= platform.Right)
            {
                double leftDistance = x - platform.Left;
                double rightDistance = platform.Right - x;
                return leftDistance < rightDistance ? -1 : 1;
            }
            double center = (platform.Left + platform.Right) * 0.5;
            return center >= x ? 1 : -1;
        }

        bool FindGameWall(out Rect wall, out int side)
        {
            wall = new Rect();
            side = 0;
            foreach (Rect p in gPlatforms)
            {
                if (p.Width < 80 || p.Height < 60 || gY < p.Top || gY > p.Bottom) continue;
                if (Math.Abs(x - p.Left) < 55)
                {
                    wall = p;
                    side = -1;
                    return true;
                }
                if (Math.Abs(x - p.Right) < 55)
                {
                    wall = p;
                    side = 1;
                    return true;
                }
            }
            return false;
        }

        bool TryGameFindLedge(out Rect ledge, out int side)
        {
            ledge = new Rect();
            side = 0;
            foreach (Rect p in gPlatforms)
            {
                if (p.Width < 80 || p.Height < 50 || Math.Abs(gY - p.Top) > 90) continue;
                if (x > p.Left - 65 && x < p.Left + 10)
                {
                    ledge = p;
                    side = -1;
                    return true;
                }
                if (x < p.Right + 65 && x > p.Right - 10)
                {
                    ledge = p;
                    side = 1;
                    return true;
                }
            }
            return false;
        }

        bool TryGameStartClimb()
        {
            if (gClimbCooldown > 0) return false;
            foreach (Rect p in gPlatforms)
            {
                if (p.Width < 100 || p.Height < 70 || p.Top >= gY - 30 || p.Bottom <= gY - 10) continue;
                if (x > p.Left - 65 && x < p.Left - 12 && dir > 0)
                {
                    GameStartClimb(p, -1);
                    return true;
                }
                if (x < p.Right + 65 && x > p.Right + 12 && dir < 0)
                {
                    GameStartClimb(p, 1);
                    return true;
                }
            }
            return false;
        }

        void GameStartClimb(Rect platform, int side)
        {
            gClimbing = true;
            gClimbRect = platform;
            gClimbSide = side;
            gClimbDown = false;
            onGround = false;
            gHasPlatform = false;
            vx = 0;
            gVy = 0;
            x = side < 0 ? platform.Left - 24 : platform.Right + 24;
            gY = Clamp(gY, platform.Top + 12, platform.Bottom - 12);
            gCurrentAction = "Карабканье";
            gActionT = 0.5;
            gClimbCooldown = 1;
        }

        void UpdateGameClimbing(double dt)
        {
            if (jumpRequested)
            {
                jumpRequested = false;
                GameWallJump();
                return;
            }
            if (gActionCooldown <= 0 && rnd.NextDouble() < dt * 0.15)
            {
                if (gClimbDown)
                {
                    gClimbDown = false;
                    gCurrentAction = "Карабканье";
                }
                else PerformGameAction(PetAction.ClimbDown);
            }
            gY += (gClimbDown ? 1 : -1) * 190 * dt;
            x = gClimbSide < 0 ? gClimbRect.Left - 24 : gClimbRect.Right + 24;
            if (!gClimbDown && gY <= gClimbRect.Top + 6)
            {
                GameMantle(gClimbRect);
                return;
            }
            if (gClimbDown && gY >= gClimbRect.Bottom - 6)
            {
                gClimbing = false;
                onGround = false;
                gHasPlatform = false;
                gVy = 120;
                gCurrentAction = "Спуск";
                gActionT = 0.4;
            }
        }

        void GameMantle(Rect platform)
        {
            gY = platform.Top;
            x = Clamp(x, platform.Left + 28, platform.Right - 28);
            onGround = true;
            gHasPlatform = true;
            gCurrentPlatform = platform;
            gVy = 0;
            vx *= 0.4;
            gClimbing = false;
            gLedgeGrabbed = false;
            gCurrentAction = "Перелезание";
            gActionT = 0.4;
            landT = 0.15;
        }

        void GameWallJump()
        {
            int away = gClimbSide;
            if (away == 0) away = -facing;
            vx = away * 560;
            gVy = -720;
            onGround = false;
            gHasPlatform = false;
            gClimbing = false;
            gLedgeGrabbed = false;
            gCurrentAction = "Отпрыгивание";
            gActionT = 0.45;
        }

        void GameSlide()
        {
            if (!onGround || gSlideT > 0) return;
            gSliding = true;
            gSlideT = 0.45;
            vx += facing * 180;
            gCurrentAction = "Слайд";
            gActionT = 0.45;
            SpawnDust(x, gY, 4, 70);
        }

        void GameStartJump(double upwardSpeed)
        {
            if (!onGround && !gClimbing) return;
            onGround = false;
            gHasPlatform = false;
            gVy = -upwardSpeed;
            gY -= 0.5;
            airT = 0;
            airTotal = 2.0 * upwardSpeed / GAME_GRAVITY;
            flipping = false;
            spinNow = 0;
            gDoubleJumps = 0;
            gAirDashUsed = false;
            gGroundPounding = false;
            gFlipT = 0;
            gLedgeGrabbed = false;
            gClimbing = false;
            if (gSliding)
            {
                vx *= 1.18;
                gSliding = false;
                gCurrentAction = "Прыжок со слайда";
            }
            else gCurrentAction = "Прыжок";
            gActionT = 0.4;
            SpawnDust(x, gY, 3, 55);
        }

        void UpdateGameAI(double dt)
        {
            if (gClimbing) return;
            if (gLedgeGrabbed)
            {
                gNextSpecialT -= dt;
                if (gNextSpecialT <= 0 && gActionCooldown <= 0)
                {
                    ChooseGameAction();
                    gNextSpecialT = 1.0 + rnd.NextDouble() * 1.5;
                }
                return;
            }
            double cursorDistance = GameCursorDistance();
            Rect target;
            bool hasTarget = FindGameTarget(out target);

            if (onGround)
            {
                if (cursorDistance < 115 && gActionCooldown <= 0 && rnd.NextDouble() < 0.35)
                {
                    if (gCursor.Y < gY - 70) GameSlide();
                    else PerformGameAction(PetAction.CursorDodge);
                }
                if (TryGameStartClimb()) return;

                if (hasTarget)
                {
                    dir = DirectionTowardGamePlatform(target);
                }
                else
                {
                    Rect virtualScreen = GetGameVirtualScreen();
                    if (x < virtualScreen.Left + 100) dir = 1;
                    else if (x > virtualScreen.Right - 100) dir = -1;
                    else if (rnd.NextDouble() < 0.01) dir = -dir;
                }
                double wanted = dir * (gSprintT > 0 ? 620 : 340);
                vx = ApproachGameValue(vx, wanted, 2200 * dt);

                nextJumpT -= dt;
                if (nextJumpT <= 0)
                {
                    if (cursorDistance < 150) GameStartJump(700);
                    else if (hasTarget && rnd.NextDouble() < 0.45) GameStartJump(620);
                    nextJumpT = 1.0 + rnd.NextDouble() * 2.0;
                }
            }
            else
            {
                if (hasTarget)
                {
                    dir = DirectionTowardGamePlatform(target);
                }
                else if (cursorDistance < 130)
                {
                    dir = x >= gCursor.X ? 1 : -1;
                }
                vx = ApproachGameValue(vx, dir * 260, 900 * dt);
                if (gActionCooldown <= 0 && rnd.NextDouble() < dt * 0.8)
                {
                    PetAction[] airActions = new PetAction[]
                    {
                        PetAction.DoubleJump, PetAction.Flip, PetAction.Backflip,
                        PetAction.Cartwheel, PetAction.SpinJump, PetAction.AirDash,
                        PetAction.GroundPound, PetAction.Parachute, PetAction.FeatherFall
                    };
                    PerformGameAction(airActions[rnd.Next(airActions.Length)]);
                }
            }

            gNextSpecialT -= dt;
            if (gNextSpecialT <= 0 && gActionCooldown <= 0)
            {
                ChooseGameAction();
                gNextSpecialT = 2.5 + rnd.NextDouble() * 4;
            }
        }

        void ChooseGameAction()
        {
            if (gGrabbed) return;
            if (gClimbing)
            {
                PerformGameAction(PetAction.ClimbDown);
                return;
            }
            if (gLedgeGrabbed)
            {
                PerformGameAction(rnd.NextDouble() < 0.55 ? PetAction.LedgeClimb : PetAction.LedgeJump);
                return;
            }
            if (!onGround)
            {
                Rect wall;
                int side;
                if (FindGameWall(out wall, out side))
                {
                    PetAction[] wallActions = new PetAction[]
                    {
                        PetAction.WallSlide, PetAction.WallJump, PetAction.WallKick,
                        PetAction.WallBounce, PetAction.LedgeGrab
                    };
                    PerformGameAction(wallActions[rnd.Next(wallActions.Length)]);
                }
                else
                {
                    PetAction[] airActions = new PetAction[]
                    {
                        PetAction.DoubleJump, PetAction.Flip, PetAction.Backflip,
                        PetAction.Cartwheel, PetAction.SpinJump, PetAction.AirDash,
                        PetAction.GroundPound, PetAction.Parachute, PetAction.FeatherFall
                    };
                    PerformGameAction(airActions[rnd.Next(airActions.Length)]);
                }
                return;
            }

            if (GameCursorDistance() < 150)
            {
                PerformGameAction(PetAction.CursorDodge);
                return;
            }
            Rect wall;
            int wallSide;
            if (FindGameWall(out wall, out wallSide))
            {
                PetAction[] wallActions = new PetAction[]
                {
                    PetAction.WallSlide, PetAction.WallJump, PetAction.WallKick,
                    PetAction.WallBounce, PetAction.LedgeGrab
                };
                PerformGameAction(wallActions[rnd.Next(wallActions.Length)]);
                return;
            }
            Rect ledge;
            int ledgeSide;
            if (TryGameFindLedge(out ledge, out ledgeSide))
            {
                PetAction[] ledgeActions = new PetAction[]
                {
                    PetAction.LedgeGrab, PetAction.LedgeClimb, PetAction.LedgeJump
                };
                PerformGameAction(ledgeActions[rnd.Next(ledgeActions.Length)]);
                return;
            }
            PetAction[] groundActions = new PetAction[]
            {
                PetAction.Sprint, PetAction.Skid, PetAction.Crouch,
                PetAction.CrouchJump, PetAction.LongJump, PetAction.HighJump,
                PetAction.Flip, PetAction.Backflip, PetAction.Cartwheel,
                PetAction.SpinJump, PetAction.Roll, PetAction.Dash, PetAction.Bounce
            };
            PerformGameAction(groundActions[rnd.Next(groundActions.Length)]);
        }

        bool PerformGameAction(PetAction action)
        {
            if (gGrabbed && action != PetAction.KineticCharge) return false;
            bool ok = true;
            switch (action)
            {
                case PetAction.Sprint:
                    if (!onGround) ok = false;
                    else { gSprintT = 0.8; vx += facing * 220; }
                    break;
                case PetAction.Skid:
                    if (!onGround) ok = false;
                    else { gSkidT = 0.35; vx *= -0.25; SpawnDust(x, gY, 5, 60); }
                    break;
                case PetAction.Crouch:
                    if (!onGround) ok = false;
                    else gCrouchT = 0.65;
                    break;
                case PetAction.CrouchJump:
                    if (!onGround) ok = false;
                    else { gCrouchT = 0.2; GameStartJump(760); }
                    break;
                case PetAction.LongJump:
                    if (!onGround) ok = false;
                    else { vx += facing * 320; GameStartJump(560); }
                    break;
                case PetAction.HighJump:
                    if (!onGround) ok = false;
                    else GameStartJump(880);
                    break;
                case PetAction.DoubleJump:
                    if (onGround || gDoubleJumps >= 1) ok = false;
                    else { gVy = -680; gDoubleJumps++; flipping = true; gFlipT = 0.5; gFlipDuration = 0.5; spinDir = facing; }
                    break;
                case PetAction.Flip:
                    if (onGround) GameStartJump(600);
                    flipping = true; spinDir = 1; gFlipT = 0.6; gFlipDuration = 0.6;
                    break;
                case PetAction.Backflip:
                    if (onGround) GameStartJump(600);
                    flipping = true; spinDir = -facing; gFlipT = 0.6; gFlipDuration = 0.6;
                    break;
                case PetAction.Cartwheel:
                    if (onGround) GameStartJump(620);
                    flipping = true; spinDir = facing; gCartwheelT = 0.55; gFlipT = 0.55; gFlipDuration = 0.55;
                    break;
                case PetAction.SpinJump:
                    if (onGround) GameStartJump(700);
                    flipping = true; spinDir = 1; gFlipT = 0.65; gFlipDuration = 0.65;
                    gVy = -720;
                    break;
                case PetAction.Roll:
                    if (!onGround) ok = false;
                    else { gRollT = 0.45; vx += facing * 240; }
                    break;
                case PetAction.Dash:
                    if (!onGround) ok = false;
                    else { gDashT = 0.18; vx += facing * 650; SpawnDust(x, gY, 6, 90); }
                    break;
                case PetAction.AirDash:
                    if (onGround || gAirDashUsed) ok = false;
                    else { vx += facing * 550; gVy *= 0.35; gAirDashUsed = true; gDashT = 0.18; }
                    break;
                case PetAction.WallSlide:
                    {
                        Rect wall; int side;
                        if (onGround || !FindGameWall(out wall, out side)) ok = false;
                        else { gWallSlideT = 0.7; gVy = Math.Min(gVy, 120); }
                    }
                    break;
                case PetAction.WallJump:
                    if (gClimbing) GameWallJump();
                    else
                    {
                        Rect wall; int side;
                        if (onGround || !FindGameWall(out wall, out side)) ok = false;
                        else { vx = side * 560; gVy = -700; gHasPlatform = false; }
                    }
                    break;
                case PetAction.LedgeGrab:
                    {
                        Rect ledge; int side;
                        if (onGround || !TryGameFindLedge(out ledge, out side)) ok = false;
                        else
                        {
                            gLedgeGrabbed = true; gLedgeRect = ledge; gLedgeSide = side;
                            x = side < 0 ? ledge.Left - 20 : ledge.Right + 20;
                            gY = ledge.Top + 20; gVy = 0; gHasPlatform = false;
                        }
                    }
                    break;
                case PetAction.LedgeClimb:
                    if (!gLedgeGrabbed) ok = false;
                    else GameMantle(gLedgeRect);
                    break;
                case PetAction.LedgeJump:
                    if (!gLedgeGrabbed) ok = false;
                    else
                    {
                        vx = gLedgeSide * 450; gVy = -700; gLedgeGrabbed = false;
                        onGround = false; gHasPlatform = false;
                    }
                    break;
                case PetAction.WallKick:
                    {
                        Rect wall; int side;
                        if (onGround || !FindGameWall(out wall, out side)) ok = false;
                        else { vx = side * 700; gVy = -760; gHasPlatform = false; }
                    }
                    break;
                case PetAction.Bounce:
                    if (!onGround) ok = false;
                    else { gVy = -820; onGround = false; gHasPlatform = false; }
                    break;
                case PetAction.GroundPound:
                    if (onGround) ok = false;
                    else { gVy = 1050; gGroundPounding = true; }
                    break;
                case PetAction.Parachute:
                    if (onGround || gVy <= 0) ok = false;
                    else gParachuteT = 0.9;
                    break;
                case PetAction.FeatherFall:
                    if (onGround) ok = false;
                    else gFeatherT = 1.2;
                    break;
                case PetAction.WallBounce:
                    {
                        Rect wall; int side;
                        if (onGround || !FindGameWall(out wall, out side)) ok = false;
                        else { vx = side * 700; gVy = -500; gHasPlatform = false; }
                    }
                    break;
                case PetAction.CursorDodge:
                    {
                        double away = gHasCursor && x < gCursor.X ? -1 : 1;
                        vx = away * 500;
                        if (onGround) { gVy = -450; onGround = false; gHasPlatform = false; }
                    }
                    break;
                case PetAction.CursorEject:
                    EjectGamePet();
                    break;
                case PetAction.EnergySteal:
                    StealGameEnergy();
                    break;
                case PetAction.KineticCharge:
                    if (!gGrabbed) ok = false;
                    else gThrowCharge = Math.Max(gThrowCharge, 1);
                    break;
                case PetAction.ClimbDown:
                    if (gClimbing) gClimbDown = true;
                    else if (!TryGameStartClimb()) ok = false;
                    else gClimbDown = true;
                    break;
            }
            if (ok)
            {
                gActionCooldown = 0.35;
                gActionT = 0.6;
                gCurrentAction = GameActionName(action);
            }
            return ok;
        }

        string GameActionName(PetAction action)
        {
            switch (action)
            {
                case PetAction.Sprint: return "Спринт";
                case PetAction.Skid: return "Юз";
                case PetAction.Crouch: return "Присед";
                case PetAction.CrouchJump: return "Присед-прыжок";
                case PetAction.LongJump: return "Дальний прыжок";
                case PetAction.HighJump: return "Высокий прыжок";
                case PetAction.DoubleJump: return "Двойной прыжок";
                case PetAction.Flip: return "Кувырок";
                case PetAction.Backflip: return "Сальто назад";
                case PetAction.Cartwheel: return "Колесо";
                case PetAction.SpinJump: return "Вращение в прыжке";
                case PetAction.Roll: return "Кувырок по земле";
                case PetAction.Dash: return "Рывок";
                case PetAction.AirDash: return "Рывок в воздухе";
                case PetAction.WallSlide: return "Слайд по стене";
                case PetAction.WallJump: return "Отпрыгивание от стены";
                case PetAction.LedgeGrab: return "Хват за край";
                case PetAction.LedgeClimb: return "Подъём за край";
                case PetAction.LedgeJump: return "Прыжок с края";
                case PetAction.WallKick: return "Отталкивание ногой";
                case PetAction.Bounce: return "Отскок";
                case PetAction.GroundPound: return "Удар о землю";
                case PetAction.Parachute: return "Парашют";
                case PetAction.FeatherFall: return "Мягкое падение";
                case PetAction.WallBounce: return "Отскок от стены";
                case PetAction.CursorDodge: return "Уклон от курсора";
                case PetAction.CursorEject: return "Выкидывание курсором";
                case PetAction.EnergySteal: return "Кража энергии";
                case PetAction.KineticCharge: return "Кинетический заряд";
                case PetAction.ClimbDown: return "Спуск по окну";
                default: return "Действие";
            }
        }

        void UpdateGameTimers(double dt)
        {
            gActionT = Math.Max(0, gActionT - dt);
            gSlideT = Math.Max(0, gSlideT - dt);
            gCrouchT = Math.Max(0, gCrouchT - dt);
            gRollT = Math.Max(0, gRollT - dt);
            gDashT = Math.Max(0, gDashT - dt);
            gSprintT = Math.Max(0, gSprintT - dt);
            gSkidT = Math.Max(0, gSkidT - dt);
            gParachuteT = Math.Max(0, gParachuteT - dt);
            gFeatherT = Math.Max(0, gFeatherT - dt);
            gWallSlideT = Math.Max(0, gWallSlideT - dt);
            gFlipT = Math.Max(0, gFlipT - dt);
            gCartwheelT = Math.Max(0, gCartwheelT - dt);
            landT = Math.Max(0, landT - dt);
            if (gSlideT <= 0) gSliding = false;
            if (gActionT <= 0 && !gGrabbed && !gClimbing)
            {
                gCurrentAction = onGround ? (gSliding ? "Слайд" : "Бег") : "В полёте";
            }
        }

        void IntegrateGame(double dt)
        {
            if (gClimbing || gLedgeGrabbed)
            {
                gVy = 0;
                return;
            }
            double previousY = gY;
            if (!onGround)
            {
                double gravity = GAME_GRAVITY;
                if (gFeatherT > 0) gravity *= 0.25;
                gVy += gravity * dt;
                airT += dt;
                if (gParachuteT > 0 && gVy > 0) gVy = Math.Min(gVy, 110);
                if (gFeatherT > 0 && gVy > 0) gVy = Math.Min(gVy, 180);
                if (gWallSlideT > 0 && gVy > 0) gVy = Math.Min(gVy, 120);
                x += vx * dt;
                gY += gVy * dt;
                if (gVy >= 0) TryGameLand(previousY);
            }
            else
            {
                x += vx * dt;
                if (gHasPlatform)
                {
                    Rect p = gCurrentPlatform;
                    if (x < p.Left - 22 || x > p.Right + 22)
                    {
                        onGround = false;
                        gHasPlatform = false;
                    }
                    else gY = p.Top;
                }
                else onGround = false;
            }
            ClampGameToPlayArea();
        }

        void TryGameLand(double previousY)
        {
            bool found = false;
            Rect landing = new Rect();
            foreach (Rect p in gPlatforms)
            {
                if (x < p.Left - 20 || x > p.Right + 20) continue;
                if (previousY <= p.Top + 3 && gY >= p.Top && p.Top >= previousY - 10)
                {
                    if (!found || p.Top < landing.Top)
                    {
                        landing = p;
                        found = true;
                    }
                }
            }
            if (!found) return;
            double impact = gVy;
            gY = landing.Top;
            gVy = 0;
            onGround = true;
            gHasPlatform = true;
            gCurrentPlatform = landing;
            landT = LandDur;
            gCurrentAction = "Приземление";
            gActionT = 0.25;
            if (gGroundPounding)
            {
                gScore += (int)(impact / 20);
                gGroundPounding = false;
                SpawnDust(x, gY, 12, 130);
            }
            else SpawnDust(x, gY, 4, 60 + impact * 0.03);
        }

        void ClampGameToPlayArea()
        {
            Rect virtualScreen = GetGameVirtualScreen();
            if (x < virtualScreen.Left + 24) { x = virtualScreen.Left + 24; if (vx < 0) vx = 0; dir = 1; }
            if (x > virtualScreen.Right - 24) { x = virtualScreen.Right - 24; if (vx > 0) vx = 0; dir = -1; }
            if (gY < virtualScreen.Top + 70) { gY = virtualScreen.Top + 70; if (gVy < 0) gVy = 0; }
            if (gY > virtualScreen.Bottom - 4) { gY = virtualScreen.Bottom - 4; if (gVy > 0) gVy = 0; }
        }

        void UpdateGameEffects(double dt)
        {
            facing = Math.Abs(vx) > 20 ? (vx > 0 ? 1 : -1) : dir;
            if (onGround && Math.Abs(vx) > 25) phase += Math.Abs(vx) * dt * 0.048;
            gRunDustT -= dt;
            if (onGround && Math.Abs(vx) > 160 && gRunDustT <= 0)
            {
                gRunDustT = 0.09;
                SpawnDust(x - facing * 24, gY, 1, 30);
            }

            for (int i = dusts.Count - 1; i >= 0; i--)
            {
                Dust p = dusts[i];
                p.X += p.Vx * dt;
                p.Y += p.Vy * dt;
                p.Vy += 500 * dt;
                p.Vx *= Math.Exp(-1.8 * dt);
                p.Life -= dt;
                if (p.Life <= 0) { ReleaseDust(p); dusts.RemoveAt(i); }
            }

            afterT -= dt;
            if (Math.Abs(vx) > 400 && afterT <= 0)
            {
                afterT = 0.042;
                After a = GetAfter();
                a.X = x; a.Y = gY; a.Phase = phase; a.Facing = facing;
                a.Rot = rotNow; a.Life = 0.24; a.Age = 0; a.OnGround = onGround;
                a.LegA = legA; a.LegB = legB;
                afters.Add(a);
                while (afters.Count > 8) { ReleaseAfter(afters[0]); afters.RemoveAt(0); }
            }
            for (int i = afters.Count - 1; i >= 0; i--)
            {
                After a = afters[i];
                a.Age += dt;
                if (a.Age >= a.Life) { ReleaseAfter(a); afters.RemoveAt(i); }
            }

            if (Math.Abs(vx) > 500 && rnd.NextDouble() < Math.Min(1, dt * 25))
            {
                Streak s = GetStreak();
                s.X = x - facing * (65 + rnd.NextDouble() * 110);
                s.Y = gY - (18 + rnd.NextDouble() * 112);
                s.Life = 0.16 + rnd.NextDouble() * 0.16;
                s.Age = 0;
                s.Len = 22 + rnd.NextDouble() * 52;
                streaks.Add(s);
                while (streaks.Count > 40) { ReleaseStreak(streaks[0]); streaks.RemoveAt(0); }
            }
            for (int i = streaks.Count - 1; i >= 0; i--)
            {
                Streak s = streaks[i];
                s.Age += dt;
                if (s.Age >= s.Life) { ReleaseStreak(s); streaks.RemoveAt(i); }
            }

            if (onGround && Math.Abs(vx) > 25)
            {
                double amp = Math.Min(1, Math.Abs(vx) / 300.0) * 0.8;
                double s = Math.Sin(phase);
                legA = s * amp;
                legB = -s * amp;
                bob = -Math.Abs(Math.Sin(phase)) * 5 * Math.Min(1, Math.Abs(vx) / 320.0);
            }
            else
            {
                legA = 0; legB = 0; bob = 0;
                if (!onGround)
                {
                    if (gVy < 0) { legA = -0.5; legB = 0.38; }
                    else { legA = 0.42; legB = -0.42; }
                }
            }

            double tiltTarget = Clamp(vx * 0.011, -7, 7);
            tilt += (tiltTarget - tilt) * Math.Min(1, dt * 11);
            if (gFlipT > 0 && !onGround)
            {
                double progress = Clamp(1 - gFlipT / Math.Max(gFlipDuration, 0.001), 0, 1);
                double eased = progress * progress * (3 - 2 * progress);
                spinNow = spinDir * 360 * eased;
                flipping = true;
            }
            else
            {
                spinNow = 0;
                flipping = false;
            }
            rotNow = tilt + spinNow;

            sx = 1; sy = 1;
            if (gSliding || gRollT > 0) { sy = 0.55; sx = 1.25; }
            else if (gCrouchT > 0) { sy = 0.72; sx = 1.1; }
            if (landT > 0)
            {
                double p = 1 - landT / LandDur;
                double c = Math.Pow(1 - p, 2) * 0.21;
                sy -= c;
                sx += c * 0.85;
            }
            if (!onGround && gFlipT <= 0) { sy *= 1.03; sx *= 0.975; }
            if (gParachuteT > 0) sy *= 1.06;
        }

        void RefreshGamePlatforms()
        {
            if (hwnd == IntPtr.Zero) return;
            gNativePlatforms.Clear();
            enumGamePlatforms = gNativePlatforms;
            enumGameOwnHwnd = hwnd;
            try { EnumWindows(new EnumWindowsProc(EnumGameWindowsProc), IntPtr.Zero); }
            catch (Exception ex) { try { System.Diagnostics.Debug.WriteLine("EnumWindows: " + ex); } catch { } }
            enumGamePlatforms = null;
            if (gNativePlatforms.Count > 32) gNativePlatforms.RemoveRange(32, gNativePlatforms.Count - 32);

            gPlatforms.Clear();
            Rect workArea;
            if (!TryGetMonitorWorkArea(out workArea)) workArea = SystemParameters.WorkArea;
            if (workArea.Width > 0 && workArea.Height > 0)
            {
                gPlatforms.Add(workArea);
                // Нижняя граница рабочего стола — отдельная платформа для бега и приземления.
                Rect floor = new Rect(workArea.Left, workArea.Bottom - 4, workArea.Width, 4);
                gPlatforms.Add(floor);
                if (onGround && !gHasPlatform)
                {
                    gCurrentPlatform = floor;
                    gHasPlatform = true;
                    gY = floor.Top;
                    gVy = 0;
                }
            }
            foreach (GameWindowPlatform p in gNativePlatforms)
            {
                NativeRect native = new NativeRect();
                native.Left = p.Left; native.Top = p.Top; native.Right = p.Right; native.Bottom = p.Bottom;
                Rect dip;
                if (TryGameNativeRectToScreenDip(native, out dip) && dip.Width >= 100 && dip.Height >= 60)
                {
                    gPlatforms.Add(dip);
                }
            }
        }

        static bool EnumGameWindowsProc(IntPtr hWnd, IntPtr lParam)
        {
            if (enumGamePlatforms == null || hWnd == enumGameOwnHwnd || !IsWindowVisible(hWnd)) return true;
            StringBuilder className = new StringBuilder(256);
            GetClassNameW(hWnd, className, className.Capacity);
            string cls = className.ToString();
            if (cls == "Shell_TrayWnd" || cls == "Progman" || cls == "WorkerW" ||
                cls == "Windows.UI.Input.InputSite.Window") return true;
            NativeRect rect;
            if (!GetWindowRect(hWnd, out rect)) return true;
            if (rect.Right - rect.Left < 120 || rect.Bottom - rect.Top < 80) return true;
            StringBuilder title = new StringBuilder(512);
            int length = GetWindowTextLengthW(hWnd);
            if (length > 0) GetWindowTextW(hWnd, title, title.Capacity);
            enumGamePlatforms.Add(new GameWindowPlatform
            {
                Hwnd = hWnd,
                Left = rect.Left,
                Top = rect.Top,
                Right = rect.Right,
                Bottom = rect.Bottom,
                Title = title.ToString()
            });
            return true;
        }

        bool TryGameNativeRectToScreenDip(NativeRect native, out Rect result)
        {
            result = new Rect();
            try
            {
                if (hwnd == IntPtr.Zero || double.IsNaN(Left) || double.IsNaN(Top)) return false;
                NativePoint topLeft = new NativePoint();
                topLeft.X = native.Left; topLeft.Y = native.Top;
                NativePoint bottomRight = new NativePoint();
                bottomRight.X = native.Right; bottomRight.Y = native.Bottom;
                if (!ScreenToClient(hwnd, ref topLeft) || !ScreenToClient(hwnd, ref bottomRight)) return false;
                double scaleX, scaleY;
                GetDpiScale(out scaleX, out scaleY);
                if (scaleX <= 0 || scaleY <= 0) return false;
                double left = Left + topLeft.X / scaleX;
                double right = Left + bottomRight.X / scaleX;
                double top = Top + topLeft.Y / scaleY;
                double bottom = Top + bottomRight.Y / scaleY;
                if (right <= left || bottom <= top) return false;
                result = new Rect(left, top, right - left, bottom - top);
                return true;
            }
            catch
            {
                return false;
            }
        }

        void UpdateGameTray(double dt, bool force)
        {
            gTrayTimer -= dt;
            if (!force && gTrayTimer > 0) return;
            gTrayTimer = 0.25;
            if (tray == null) return;
            if (paused)
            {
                try { tray.Text = "Амонгасик | пауза"; } catch { }
                return;
            }
            string text = "Амонгасик | " + gCurrentAction + " | " + (int)gEnergy;
            if (text.Length > 63) text = text.Substring(0, 63);
            try { tray.Text = text; } catch { }
        }

        double GameShadowY()
        {
            double result = gY + 240;
            foreach (Rect p in gPlatforms)
            {
                if (x >= p.Left && x <= p.Right && p.Top >= gY - 4 && p.Top < result) result = p.Top;
            }
            return result;
        }

        protected override void OnRender(DrawingContext dc)
        {
            try
            {
                double shadowY = GameShadowY();
                double shrink = Clamp(1 - (shadowY - gY) / 240.0, 0.42, 1.0);
                double shA = Clamp(1 - (shadowY - gY) / 260.0, 0.2, 1.0);
                dc.PushTransform(new TranslateTransform(renderOriginX, renderOriginY + shadowY - gY));
                dc.PushOpacity(shA);
                dc.DrawEllipse(ShadowBrush, null, new Point(0, 3), 52 * shrink, 10 * shrink);
                dc.Pop(); dc.Pop();

                for (int i = 0; i < streaks.Count; i++)
                {
                    Streak s = streaks[i];
                    double a = Clamp(1 - s.Age / s.Life, 0, 1);
                    if (a <= 0) continue;
                    double ly = renderOriginY + s.Y - gY;
                    double lx = renderOriginX + s.X - x;
                    dc.PushOpacity(a * (150.0 / 255.0));
                    dc.DrawLine(StreakPen, new Point(lx, ly), new Point(lx + s.Len, ly));
                    dc.Pop();
                }

                for (int i = 0; i < afters.Count; i++)
                {
                    After a = afters[i];
                    double al = (1 - a.Age / a.Life) * 0.18;
                    if (al <= 0.004) continue;
                    dc.PushOpacity(al);
                    DrawGameGhost(dc, a);
                    dc.Pop();
                }

                dc.PushTransform(new TranslateTransform(renderOriginX, renderOriginY));
                for (int i = 0; i < dusts.Count; i++)
                {
                    Dust p = dusts[i];
                    double k = Clamp(p.Life / p.MaxLife, 0, 1);
                    if (k <= 0) continue;
                    double grow = 1.0 + (1 - k) * 1.4;
                    dc.PushOpacity(k);
                    dc.DrawEllipse(DustBrush, null, new Point(p.X - x, p.Y - gY),
                        p.Size * grow, p.Size * grow * 0.78);
                    dc.Pop();
                }
                dc.Pop();

                double visorShift = Math.Abs(vx) > 30 ? Math.Sin(phase) * 3.0 : Math.Sin(time * 1.6) * 7.0;
                dc.PushTransform(new TranslateTransform(renderOriginX, renderOriginY + bob));
                dc.PushTransform(new RotateTransform(rotNow, 0, -66 * sy));
                dc.PushTransform(new ScaleTransform(facing * sx, sy));
                DrawCrewmate(dc, legA, legB, visorShift);
                dc.Pop(); dc.Pop(); dc.Pop();

                if (gActionT > 0 && (gCurrentAction == "Захват" || gCurrentAction == "Кража энергии" ||
                    gCurrentAction == "Выброс" || gCurrentAction == "Бросок"))
                {
                    double p = 1 - gActionT / 0.6;
                    double sc = p < 0.16 ? (p / 0.16) * 1.22 : 1.22 - 0.22 * Math.Min(1, (p - 0.16) / 0.18);
                    double al = gActionT < 0.16 ? gActionT / 0.16 : 1.0;
                    dc.PushOpacity(al);
                    double bubbleY = renderOriginY + bob - 176;
                    bubbleY = Math.Max(4 + 25 * sc, bubbleY);
                    dc.PushTransform(new TranslateTransform(renderOriginX + facing * 12, bubbleY));
                    dc.PushTransform(new ScaleTransform(sc, sc));
                    dc.DrawRoundedRectangle(BubbleWhite, BubblePen, new Rect(-17, -25, 34, 38), 10, 10);
                    dc.DrawGeometry(BubbleWhite, null, TailGeo);
                    dc.DrawRectangle(BubbleWhite, null, new Rect(-7, 12, 14, 2));
                    dc.DrawLine(BubblePen, new Point(-7, 13), new Point(0, 26));
                    dc.DrawLine(BubblePen, new Point(0, 26), new Point(7, 13));
                    dc.DrawRoundedRectangle(BubbleDark, null, new Rect(-3.2, -18, 6.4, 15.5), 3.2, 3.2);
                    dc.DrawEllipse(BubbleDark, null, new Point(0, 3.6), 3.3, 3.3);
                    dc.Pop(); dc.Pop(); dc.Pop();
                }

                dc.DrawRectangle(GameHudBack, null, new Rect(12, 12, 176, 10), 4, 4);
                dc.DrawRectangle(GameHudEnergy, null,
                    new Rect(12, 12, 176 * Clamp(gEnergy / 100, 0, 1), 10), 4, 4);
                dc.DrawRectangle(GameHudStolen, null,
                    new Rect(12, 26, 176 * Clamp(gStolenEnergy / 100, 0, 1), 4), 2, 2);
            }
            catch (Exception ex)
            {
                HandleRuntimeError(ex);
            }
        }

        void DrawGameGhost(DrawingContext dc, After a)
        {
            dc.PushTransform(new TranslateTransform(renderOriginX + a.X - x, renderOriginY + a.Y - gY));
            dc.PushTransform(new RotateTransform(a.Rot, 0, -66));
            dc.PushTransform(new ScaleTransform(a.Facing, 1));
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
