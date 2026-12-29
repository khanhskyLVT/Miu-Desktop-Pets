using System;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace MiuDesktop;

internal sealed class PetWindow : Window
{
    public const int DefaultSizePercent = 125;
    public const int MinimumSizePercent = 50;
    public const int MaximumSizePercent = 250;
    internal int SizeLimit => Skin.UsesGeminiBehavior ? 450 : MaximumSizePercent;
    public const int SizeStep = 25;

    private readonly Image image = new() { Stretch = Stretch.Uniform, SnapsToDevicePixels = true, UseLayoutRounding = true };
    private Sprites sprites;
    private readonly PetMotion motion = new();
    private readonly GeminiBehavior gemini;
    private readonly bool advancedGemini;
    private readonly GeminiEffects effects = new();
    private readonly GeminiPointerPlay pointerPlay = new();
    private readonly ScholarReadingGesture readingGesture = new();
    private readonly MatrixTransform imageMotion = new();
    private readonly Stopwatch uptime = Stopwatch.StartNew();
    private readonly byte[] keyboardBuffer = new byte[64];
    private GeminiSprites? geminiSprites;
    private DesktopLedge? ledge;
    private Point pointer;
    private bool pointerAvailable;
    private Vector throwSpeed;
    private System.Drawing.Point lastDragPoint;
    private double lastDragTime, nextDesktopPoll, stillPointerSince, lastInteraction, previousKey;
    private double nextPowerPoll;
    private int typingCount;
    private uint foregroundProcessId;
    private bool lowBatteryShown, autoPerch, typingRegistered, pointerPatted;
    private PetWindow? doublePet;
    private PlaybackMeter? playback;
    private GeminiBeat beat = new();
    private double nextAudioSample, audioPulse;
    private bool compositionActive;
    private double? gazeAngle;
    private double gazeTimestamp;
    private GeminiIdleRig? idleRig;
    private ScholarRig? scholarRig;
    private ScholarReadingGaze? readingGaze;
    private Vector readingTarget;
    private TimeSpan lastRender;
    private GeminiFollowThrough? secondary;
    private GemmaMotion? gemmaMotion;
    private GemmaCubism? cubism;
    private bool cubismRequested, cubismFailed;
    private Vector cubismTarget;
    internal bool UseGemmaCubism { get; set; } = GemmaCubism.CoreAvailable;
    internal bool CubismFailed => cubismFailed;
    internal long CubismSamples => cubism?.Samples ?? 0;
    private readonly GemmaTouch gemmaTouch=new();
    private double secondaryTimestamp;
    private nint lastWindow;
    private readonly DispatcherTimer timer = new(DispatcherPriority.Render)
    {
        Interval = TimeSpan.FromMilliseconds(1000.0 / 30)
    };
    private readonly DispatcherTimer reminderTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly Stopwatch clock = new();
    private Forms.Screen activeScreen = Forms.Screen.PrimaryScreen ?? Forms.Screen.FromPoint(default);
    private IntPtr handle;
    private Point? renderedAt;
    private System.Drawing.Point? grabbedAt;
    private Point grabFraction;
    private bool dragging;
    private bool grabbedSleepingPet;
    private readonly GeminiCarryMotion carry = new();
    private BitmapSource? carrySprite;
    private GeminiFollowThrough? carryFabric;
    private Point carryImageGrip;
    private Point carryCursor;
    private double carryRenderedAt;
    private bool activityPaused;
    private GeminiAction moodRenderedAction;
    private int moodRenderedTick = -1;
    private ImageSource? moodFrame;

    public bool IsPaused { get; private set; }
    public PetSkin Skin { get; private set; }
    public int SizePercent { get; private set; } = DefaultSizePercent;

    private bool IsGemini => advancedGemini && Skin.UsesGeminiBehavior;
    internal Image PetImage => image;
    internal CroppedBitmap? CurrentCell => image.Source as CroppedBitmap ?? gemmaMotion?.SourceOf(image.Source);
    internal ImageSource PreviewFrame => sprites.Preview;
    internal GeminiVitals Vitals => gemini.Vitals;
    internal GeminiProgress CaptureGeminiProgress() =>
        IsGemini ? gemini.CaptureProgress() : new GeminiProgress(gemini.Vitals);

    internal void RestoreGeminiProgress(GeminiProgress progress)
    {
        gemini.RestoreProgress(IsGemini ? progress : new GeminiProgress(progress.Vitals));
        if (IsVisible)
            PaintPet();
    }

    internal bool GeminiSleeping => IsGemini && gemini.IsSleeping;
    internal bool GeminiGoingToSleep => IsGemini && gemini.IsGoingToSleep;
    internal double? SleepRemainingSeconds => IsGemini ? gemini.SleepRemainingSeconds : null;
    internal bool CanWakeGemini => IsGemini && gemini.CanWakeWithButton;
    internal bool GeminiStaysAwake => IsGemini && gemini.StayAwakeUntilExhausted;
    internal double? AutomaticSleepStartEnergy => IsGemini ? gemini.AutomaticSleepStartEnergy : null;
    internal double? ManualSleepTarget => IsGemini ? gemini.ManualSleepTarget : null;
    internal bool GeminiSleepProtected => IsGemini && gemini.SleepClickProtected;
    internal bool GeminiWaking => IsGemini && gemini.IsWaking;
    internal PetPose? GeminiMeal => IsGemini ? gemini.LockedMeal : null;
    internal bool GeminiActivityPaused => activityPaused && CanPauseCurrentActivity;
    private bool CanPauseCurrentActivity => IsGemini &&
        (gemini.IsSleeping || gemini.IsGoingToSleep || gemini.IsReminding || gemini.LockedMeal.HasValue);
    public bool FollowPointer { get => gemini.FollowsPointer; set => gemini.FollowsPointer = value; }
    public bool LiveIdleRig { get; set; } = true;
    private SettingsThemeMode settingsTheme = SettingsThemeMode.Dark;
    internal event Action? SettingsThemeChanged;
    internal event Action? SkinChanged;
    public SettingsThemeMode SettingsTheme
    {
        get => settingsTheme;
        set
        {
            if (settingsTheme == value)
                return;
            settingsTheme = value;
            SettingsThemeChanged?.Invoke();
        }
    }
    public bool ChasePointer { get => gemini.ChaseEnabled; set => gemini.ChaseEnabled = value; }
    public bool AutoPerch { get => autoPerch; set => autoPerch = value; }
    public bool DanceToAudio
    {
        get => playback is not null;
        set
        {
            playback?.Dispose();
            playback = value ? new PlaybackMeter() : null;
            beat = new GeminiBeat();
            audioPulse = 0;
        }
    }
    public bool Reminders
    {
        get => gemini.Reminders.Enabled;
        set
        {
            gemini.Reminders.SetEnabled(value, uptime.Elapsed.TotalSeconds, DateTimeOffset.UtcNow);
            UpdateReminderTimer();
        }
    }
    internal DateTimeOffset? EyeRestDueUtc => gemini.Reminders.EyeRestDueUtc;
    internal void RestoreEyeRestSchedule(DateTimeOffset? due) =>
        gemini.Reminders.RestoreEyeRestSchedule(due, DateTimeOffset.UtcNow);
    internal event Action? EyeRestScheduleChanged
    {
        add => gemini.Reminders.EyeRestScheduleChanged += value;
        remove => gemini.Reminders.EyeRestScheduleChanged -= value;
    }
    public bool TypingReaction
    {
        get => gemini.TypingEnabled;
        set { gemini.TypingEnabled = value; UpdateTypingRegistration(); }
    }

    public PetWindow(PetSkin skin, bool advancedGemini = true)
    {
        this.advancedGemini = advancedGemini;
        gemini = new GeminiBehavior(motion, size => FindActionWindow(size, seat: false))
        {
            TailRibbonEnabled = skin.HasTailRibbon, WalkEnabled = skin.HasWalk, SeatHeight = skin.SeatHeight
        };
        sprites = new Sprites(skin);
        Skin = skin;
        motion.RandomActivities = skin.Generated2D ? PetActivity.ReadingOnly : PetActivity.RandomChoices;
        Title = "Miu Desktop Pet";
        AllowsTransparency = true;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        WindowStartupLocation = WindowStartupLocation.Manual;
        var stage = new Grid { ClipToBounds = true };
        stage.Children.Add(image);
        stage.Children.Add(effects);
        image.RenderTransform = imageMotion;
        Content = stage;
        Cursor = Cursors.Hand;
        UpdateBounds();
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);

        SourceInitialized += (_, _) =>
        {
            handle = new WindowInteropHelper(this).Handle;
            HwndSource.FromHwnd(handle)?.AddHook(ProcessMessage);
            UpdateBounds();
            motion.MoveTo(GeminiSleeping ? motion.Bounds.BottomRight :
                new Point(motion.Bounds.Right - 32, motion.Bounds.Bottom - (IsGemini ? 0 : 28)));
            PaintPet();
        };
        timer.Tick += (_, _) => Tick();
        reminderTimer.Tick += (_, _) => gemini.Reminders.Observe(uptime.Elapsed.TotalSeconds, DateTimeOffset.UtcNow);
        MouseLeftButtonDown += Grab;
        MouseMove += Drag;
        MouseLeftButtonUp += ReleasePet;
        MouseRightButtonDown += BeginGemmaRub;
        MouseRightButtonUp += EndGemmaRub;
        LostMouseCapture += (_, _) =>
        {
            gemmaTouch.Leave();
            gemmaMotion?.TraceContact(default,uptime.Elapsed.TotalSeconds,false);
            if(grabbedAt.HasValue)FinishDrag();
        };
        DpiChanged += (_, _) => Dispatcher.InvokeAsync(RefreshPlacement);
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
        SystemParameters.StaticPropertyChanged += OnSystemParametersChanged;
        Closed += (_, _) =>
        {
            doublePet?.Close();
            playback?.Dispose();
            ReleaseCubism();
            StopRendering();
            reminderTimer.Stop();
            if (typingRegistered)
                DesktopWindow.EnableTyping(handle, false);
            timer.Stop();
            handle = IntPtr.Zero;
            SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
            SystemParameters.StaticPropertyChanged -= OnSystemParametersChanged;
        };
    }

    public void SetPetVisible(bool visible)
    {
        if (visible)
        {
            Show();
            renderedAt = null;
            PaintPet();
            clock.Restart();
            StartRendering();
            UpdateTypingRegistration();
        }
        else
        {
            gemmaTouch.Reset();
            pointerPlay.Reset();
            ResetReadingPointer();
            StopRendering();
            ReleaseMouseCapture();
            Hide();
            UpdateTypingRegistration();
            playback?.Dispose();
        }
    }

    public void SetPaused(bool paused)
    {
        IsPaused = paused;
        activityPaused = paused && CanPauseCurrentActivity;
        if (paused)
        {
            StopGemmaRub();
            gemmaTouch.Reset();
            pointerPlay.Reset();
            playback?.Dispose();
            audioPulse = 0;
            if (!GeminiActivityPaused && !GeminiWaking)
            {
                if (IsGemini)
                {
                    gemini.SuspendActivity();
                    gemini.Reset();
                }
                else
                    motion.StopActivity();
            }
        }
        UpdateTypingRegistration();
        PaintPet();
    }

    public bool ShowActivity(PetActivity activity, double? sleepRecovery = null)
    {
        if (!Skin.Supports(activity) || IsGemini && gemini.BlocksUserActions)
            return false;
        FinishDrag();
        ReleaseMouseCapture();
        if (IsGemini)
        {
            activityPaused = false;
            gemini.Reset();
            if (!gemini.PlayActivity(activity, sleepRecovery: sleepRecovery))
                return false;
        }
        else
            motion.StartActivity(activity);
        PaintPet();
        return true;
    }

    internal bool WakeGemini()
    {
        if (!CanWakeGemini)
            return false;
        FinishDrag();
        ReleaseMouseCapture();
        if (!gemini.WakeWithButton())
            return false;
        OnGeminiWoken();
        return true;
    }

    private void OnGeminiWoken()
    {
        activityPaused = false;
        lastInteraction = uptime.Elapsed.TotalSeconds;
        PaintPet();
    }

    public void ChangeSkin(PetSkin skin, Sprites? frames = null)
    {
        if (skin == Skin)
            return;

        var nextSprites = frames ?? new Sprites(skin);
        bool usesAdvancedBehavior = advancedGemini && skin.UsesGeminiBehavior;
        bool keepSimulation = IsGemini && usesAdvancedBehavior;
        bool changingReadingClip = gemini.Action == GeminiAction.ReadingAngry;
        FinishDrag();
        ReleaseMouseCapture();
        if ((motion.CurrentActivity is { } activity && !skin.Supports(activity)) ||
            (IsGemini != usesAdvancedBehavior &&
                (motion.CurrentActivity?.Pose == PetPose.Sleeping || GeminiMeal.HasValue || gemini.IsIdeCoding)))
            motion.StopActivity();
        if (IsGemini != usesAdvancedBehavior)
            gemini.ClearSuspendedActivities();
        sprites = nextSprites;
        ReleaseCubism();
        Skin = skin;
        motion.RandomActivities = skin.Generated2D ? PetActivity.ReadingOnly : PetActivity.RandomChoices;
        if (!usesAdvancedBehavior)
            gemini.Reset(5);
        else if (!keepSimulation || changingReadingClip || (gemini.Action == GeminiAction.Ribbon && !skin.HasTailRibbon) ||
            (gemini.Action == GeminiAction.Walk && !skin.HasWalk))
            gemini.Reset();
        gemini.TailRibbonEnabled = skin.HasTailRibbon;
        gemini.WalkEnabled = skin.HasWalk;
        gemini.SeatHeight = skin.SeatHeight;
        geminiSprites = null;
        idleRig = null;
        scholarRig = null;
        readingGaze = null;
        ResetReadingPointer();
        moodFrame = null;
        secondary = carryFabric = null;
        gemmaMotion = null;
        gemmaTouch.Reset();
        doublePet?.Close();
        if (SizePercent > SizeLimit) SetPetSize(SizeLimit);
        if (IsVisible)
            StartRendering();
        UpdateTypingRegistration();
        UpdateReminderTimer();
        PaintPet();
        SkinChanged?.Invoke();
    }

    public void SetPetSize(int percent)
    {
        percent = Math.Clamp(percent, MinimumSizePercent, SizeLimit);
        if (SizePercent == percent)
            return;

        FinishDrag();
        ReleaseMouseCapture();
        Size previous = PixelSize();
        Point position = motion.Position;
        SizePercent = percent;
        doublePet?.SetPetSize(percent);
        UpdateBounds();
        Size current = PixelSize();
        motion.MoveTo(new Point(
            position.X + (previous.Width - current.Width) / 2,
            position.Y + previous.Height - current.Height));
        PaintPet();
    }

    public void MoveToNextScreen()
    {
        Forms.Screen[] screens = Forms.Screen.AllScreens;
        int current = Array.FindIndex(screens, screen => screen.DeviceName == activeScreen.DeviceName);
        if (screens.Length < 2)
            return;

        FinishDrag();
        ReleaseMouseCapture();
        Forms.Screen next = screens[(current + 1) % screens.Length];
        var area = next.WorkingArea;
        Size size = PixelSize();
        PlaceOnScreen(next, new Point(
            area.Left + (area.Width - size.Width) / 2,
            area.Top + (area.Height - size.Height) / 2));
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs args) =>
        Dispatcher.InvokeAsync(RefreshPlacement);

    private void OnSystemParametersChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(SystemParameters.WorkArea))
            Dispatcher.InvokeAsync(RefreshPlacement);
    }

    private void RefreshPlacement()
    {
        if (handle == IntPtr.Zero || grabbedAt.HasValue)
            return;

        activeScreen = Forms.Screen.AllScreens.FirstOrDefault(screen => screen.DeviceName == activeScreen.DeviceName)
            ?? Forms.Screen.FromHandle(handle);
        UpdateBounds();
        renderedAt = null;
        PaintPet();
    }

    private Size PixelSize()
    {
        DpiScale dpi = VisualTreeHelper.GetDpi(this);
        return new Size(Math.Ceiling(Width * dpi.DpiScaleX), Math.Ceiling(Height * dpi.DpiScaleY));
    }

    private void UpdateBounds()
    {
        var area = activeScreen.WorkingArea;
        DpiScale dpi = VisualTreeHelper.GetDpi(this);
        double scale = Math.Min(0.85 * SizePercent / 100,
            Math.Min(area.Width / (Sprites.CellWidth * dpi.DpiScaleX),
                     area.Height / (Sprites.CellHeight * dpi.DpiScaleY)));
        // WPF dimensions are DIPs, but window placement and the floor use physical pixels.
        // Round once so a layout pass cannot change the anchor by a pixel on scaled monitors.
        Width = Math.Round(Sprites.CellWidth * scale * dpi.DpiScaleX) / dpi.DpiScaleX;
        Height = Math.Round(Sprites.CellHeight * scale * dpi.DpiScaleY) / dpi.DpiScaleY;
        var size = PixelSize();
        motion.SetBounds(new Rect(area.Left, area.Top,
            Math.Max(0, area.Width - size.Width), Math.Max(0, area.Height - size.Height)));
    }

    private void PlaceOnScreen(Forms.Screen screen, Point position)
    {
        activeScreen = screen;
        UpdateBounds();
        motion.MoveTo(position);
        motion.Settle(4);
        if (IsGemini && !gemini.IsSleeping && !gemini.IsWaking && !gemini.IsGoingToSleep && !gemini.IsReminding)
            gemini.Reset();
        PaintPet();
    }

    private void Tick()
    {
        double elapsed = Math.Min(clock.Elapsed.TotalSeconds, 0.10);
        clock.Restart();
        if (gemmaRenderTick && gemmaDelta>0)
            elapsed=Math.Min(.10,gemmaDelta);
        double scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        if (IsGemini)
        {
            PollDesktop();
            Size size = PixelSize();
            if(gemmaTouch.Holding && (!IsMouseCaptured || Mouse.RightButton!=MouseButtonState.Pressed || !CanRubGemma))
                StopGemmaRub();
            bool touching=gemmaTouch.Holding || gemmaTouch.Active(uptime.Elapsed.TotalSeconds);
            bool wantsToPlay = !touching && SamplePointerPlay(size);
            if (!IsPaused && playback is not null)
                SampleAudio();
            if (grabbedAt is null)
            {
                if (!GeminiActivityPaused)
                    gemini.Step(elapsed, !IsPaused, scale, size, ledge, pointer, pointerPlay.Watching || touching);
                if (gemini.AttachedWindow != 0 && ledge?.Handle != gemini.AttachedWindow)
                    ledge = DesktopWindow.WindowLedge(gemini.AttachedWindow, activeScreen.WorkingArea, size);
                UpdateReadingPointer(size);
                if(!touching)CheckGeminiTriggers(wantsToPlay);
            }
            else if (grabbedSleepingPet && !GeminiActivityPaused)
                gemini.Step(elapsed, false, scale, size, ledge, pointer, holdSleepingPose: true);
            else if (dragging && !grabbedSleepingPet)
                gemini.Step(elapsed, false, scale, size, ledge, pointer);
            if (grabbedAt is not null)
                ResetReadingPointer();
        }
        else
            motion.Step(elapsed, !IsPaused && grabbedAt is null, scale);
        if (dragging && DesktopWindow.CursorPosition() is { } cursor)
        {
            carryCursor = new Point(cursor.X, cursor.Y);
            if (!IsGemini)
                MoveWindow(DragLocation(cursor));
        }
        PaintPet();
    }

    private void StartRendering()
    {
        StopRendering();
        if (IsGemini)
        {
            compositionActive = true;
            lastRender = TimeSpan.MinValue;
            nextGemmaFrame=double.NaN;
            CompositionTarget.Rendering += RenderGemini;
        }
        else
            timer.Start();
    }

    private void StopRendering()
    {
        timer.Stop();
        if (compositionActive)
        {
            CompositionTarget.Rendering -= RenderGemini;
            compositionActive = false;
        }
    }

    private double nextGemmaFrame=double.NaN;
    private bool gemmaRenderTick;
    private double gemmaTime,gemmaDelta;
    private double AnimationTime => gemmaRenderTick ? gemmaTime : uptime.Elapsed.TotalSeconds;
    private void RenderGemini(object? sender, EventArgs args)
    {
        if (args is RenderingEventArgs frame && frame.RenderingTime != lastRender)
        {
            lastRender = frame.RenderingTime;
            // Schedule the whole layered window, including SetWindowPos, on
            // the compositor's clock. Moving it on every 144 Hz event while
            // the mesh runs at 60 Hz makes the two motions drift apart.
            if (UseGemmaCubism && !cubismFailed)
            {
                double time=frame.RenderingTime.TotalSeconds;
                const double step=1d/60;
                bool reset=double.IsNaN(nextGemmaFrame) || Math.Abs(time-nextGemmaFrame)>.1;
                if(reset)nextGemmaFrame=time;
                if(time+.0001<nextGemmaFrame)return;
                // Advance pose, window travel and secondary motion by the
                // same interval. Allow one refresh of lateness, not a burst
                // of catch-up ticks after an expensive frame.
                double advance=Math.Max(step,time-nextGemmaFrame-.005);
                nextGemmaFrame+=advance;
                double wall=uptime.Elapsed.TotalSeconds;
                double previous=gemmaTime;
                gemmaTime=reset ? wall : Math.Clamp(previous+advance,wall-.025,wall+.025);
                gemmaDelta=reset ? 0 : gemmaTime-previous;
                gemmaRenderTick=true;
                try { Tick(); }
                finally { gemmaRenderTick=false; }
            }
            else
            {
                nextGemmaFrame=double.NaN;
                Tick();
            }
        }
    }

    private void PaintPet()
    {
        if (IsGemini && grabbedAt.HasValue && !grabbedSleepingPet)
        {
            if (dragging)
                PaintCarriedGemini();
            else if (Skin==PetSkin.Gemma && UseGemmaCubism && !IsPaused && !GeminiActivityPaused &&
                cubism?.View.IsVisible==true && (gemini.Action==GeminiAction.Look ||
                    gemini.Action==GeminiAction.None && motion.Pose==PetPose.Idle) &&
                gemmaMotion?.Hit(carryImageGrip)==true)
            {
                // Preserve the ongoing response while deciding between a tap
                // and a drag. A click is still registered only on release.
                double now=uptime.Elapsed.TotalSeconds;
                gemmaMotion.Apply(sprites.Frame(PetPose.Idle,0),gemini.Action,PetPose.Idle,0,
                    now,gemini.Elapsed,motion.Position,PixelSize().Width,meshOnly:true);
                cubism.Expression=gemmaTouch.Sample(now);
                DrawGemma(null,now,null);
            }
            return;
        }
        if (grabbedSleepingPet && dragging)
            MoveWindow(DragLocation(carryCursor));
        else if (!grabbedAt.HasValue)
            MoveWindow(motion.Position);
        bool idle = (IsPaused || grabbedAt.HasValue) && !motion.IsJumping && !motion.IsPerformingActivity;
        var pose = idle ? PetPose.Idle : motion.Pose;
        var frame = sprites.Frame(pose, idle ? 0 : motion.PoseElapsed);
        if (IsGemini)
        {
            PaintGemini(frame, pose);
            return;
        }
        imageMotion.Matrix = Matrix.Identity;
        image.Clip = null;
        effects.Visibility = Visibility.Collapsed;
        if (!ReferenceEquals(image.Source, frame))
            image.Source = frame;
    }

    private void MoveWindow(Point position)
    {
        var pixels = new Point(Math.Round(position.X), Math.Round(position.Y));
        if (handle != IntPtr.Zero && renderedAt != pixels)
        {
            DesktopWindow.Move(handle, pixels);
            renderedAt = pixels;
        }
    }

    private void Grab(object sender, MouseButtonEventArgs args)
    {
        if (IsGemini && gemini.BlocksUserActions && !gemini.IsSleeping)
        {
            args.Handled = true;
            return;
        }
        StopGemmaRub();
        if (DesktopWindow.CursorPosition() is not { } cursor || !CaptureMouse())
            return;
        grabbedAt = cursor;
        grabbedSleepingPet = GeminiSleeping;
        lastDragPoint = cursor;
        lastDragTime = uptime.Elapsed.TotalSeconds;
        throwSpeed = default;
        var point = args.GetPosition(this);
        grabFraction = new Point(point.X / Width, point.Y / Height);
        if (IsGemini)
            carryImageGrip=ImageFraction(point);
        else
            motion.StopActivity();
        args.Handled = true;
    }

    private void Drag(object sender, MouseEventArgs args)
    {
        if(gemmaTouch.Holding)
        {
            RubGemma(args);
            return;
        }
        if (grabbedAt is not { } origin || DesktopWindow.CursorPosition() is not { } cursor)
            return;

        DpiScale dpi = VisualTreeHelper.GetDpi(this);
        double dx = (cursor.X - origin.X) / dpi.DpiScaleX;
        double dy = (cursor.Y - origin.Y) / dpi.DpiScaleY;
        bool starting = !dragging && (Math.Abs(dx) > 4 || Math.Abs(dy) > 4);
        dragging |= starting;
        if (dragging)
        {
            if (IsGemini)
            {
                double now = uptime.Elapsed.TotalSeconds;
                carryCursor = new Point(cursor.X, cursor.Y);
                if (grabbedSleepingPet)
                {
                    if (starting)
                        gemini.InterruptSleepTaps();
                    PaintPet();
                    return;
                }
                if (starting)
                {
                    gemmaTouch.Reset();
                    gemini.SuspendActivity(userInitiated: true);
                    geminiSprites ??= new GeminiSprites(Skin);
                    carrySprite = geminiSprites.GlideFrame;
                    carryImageGrip = geminiSprites.GlideGrip(carryImageGrip);
                    carry.Start(carryCursor, now, facingLeft: dx < -4);
                    carryRenderedAt = now;
                    carryFabric?.Reset();
                    idleRig?.Suspend();
                    scholarRig?.Suspend();
                    gemini.Begin(GeminiAction.Held, double.PositiveInfinity);
                    if (!UseGemmaCubism || cubismFailed || IsPaused)
                    {
                        ShowSprite();
                        image.Source = carrySprite;
                    }
                }
                double seconds = Math.Clamp(now - lastDragTime, 0.009, 0.15);
                Vector sample = new((cursor.X - lastDragPoint.X) / seconds, (cursor.Y - lastDragPoint.Y) / seconds);
                if (sample.Length > 1650)
                    sample *= 1650 / sample.Length;
                throwSpeed = throwSpeed * 0.36 + sample * 0.64;
                lastDragTime = now;
                lastDragPoint = cursor;
            }
            if (!IsGemini)
                MoveWindow(DragLocation(cursor));
            PaintPet();
        }
    }

    private void ReleasePet(object sender, MouseButtonEventArgs args)
    {
        if (grabbedAt is null)
            return;

        bool click = !dragging;
        bool sleeping = grabbedSleepingPet;
        FinishDrag();
        ReleaseMouseCapture();
        if (click && IsGemini)
        {
            if (sleeping)
            {
                if (gemini.TapSleeper(uptime.Elapsed.TotalSeconds))
                    OnGeminiWoken();
                else
                    PaintPet();
            }
            else if (TouchGemma(carryImageGrip,uptime.Elapsed.TotalSeconds))
            {
                PaintPet();
            }
            else
            {
                GeminiAction action = grabFraction.Y < 0.15 && Math.Abs(grabFraction.X - 0.5) < 0.31 ? GeminiAction.Horn :
                    grabFraction.Y < 0.32 ? GeminiAction.Pat :
                    grabFraction.Y > 0.52 && Math.Abs(grabFraction.X - 0.5) > 0.20 ? GeminiAction.Tail : GeminiAction.Poke;
                PlayGemini(action);
            }
        }
        else if (click)
            motion.Jump();
        args.Handled = true;
    }

    private Point DragLocation(System.Drawing.Point cursor)
        => DragLocation(new Point(cursor.X, cursor.Y));

    private Point DragLocation(Point cursor)
    {
        Size size = PixelSize();
        Point grip = carrySprite is not null ? carry.DisplayGrip(carryImageGrip) : grabFraction;
        return new Point(cursor.X - size.Width * grip.X, cursor.Y - size.Height * grip.Y);
    }

    private void PaintCarriedGemini()
    {
        if (carrySprite is null)
            return;

        double now = uptime.Elapsed.TotalSeconds;
        double dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
        carry.Sample(carryCursor, now, dpi);
        Point grip = carry.DisplayGrip(carryImageGrip);
        MoveWindow(DragLocation(carryCursor));
        var pivot = new Point(grip.X * Width, grip.Y * Height);
        var facing = Matrix.Identity;
        if (carry.FacingLeft)
            facing.ScaleAt(-1, 1, Width / 2, 0);
        imageMotion.Matrix = carry.Transform(facing, pivot);
        image.Clip = null;
        effects.Visibility = Visibility.Collapsed;

        // Update the heavier pixel deformation at 30 fps. The pivot rotation
        // tracks the display refresh rate and keeps the grabbed detail fixed.
        double elapsed = now - carryRenderedAt;
        bool liveCarry = UseGemmaCubism && !IsPaused && TryCubism();
        if (!liveCarry && elapsed < 1.0 / 30)
            return;

        carryFabric ??= new GeminiFollowThrough(scholar: Skin.UsesScholarTimeline, deepSeek: Skin == PetSkin.DeepSeek, gemma: Skin == PetSkin.Gemma);
        carryFabric.Update(carryCursor, true, Math.Min(.09, elapsed), dpi, carry.FacingLeft);
        var legs = carry.Legs;
        if (carry.FacingLeft)
            legs.X = -legs.X;
        if (liveCarry)
        {
            if (Skin==PetSkin.Gemma)
            {
                gemmaMotion ??= new GemmaMotion();
                gemmaMotion.Apply(carrySprite, GeminiAction.Held, PetPose.Idle, 0,
                    now, gemini.Elapsed, carryCursor, PixelSize().Width, carry.FacingLeft, grip: carryImageGrip, meshOnly:true);
            }
            if (DrawGemma(new GemmaClip("glide",0),now,carryFabric,legs,carryImageGrip,carry.Expression))
            {
                carryRenderedAt=now;
                return;
            }
        }
        ShowSprite();
        var frame = carryFabric.Apply(carrySprite, legs, carryImageGrip, carry.Expression);
        if (Skin == PetSkin.Gemma && !IsPaused)
            frame = (gemmaMotion ??= new GemmaMotion()).Apply(frame, GeminiAction.Held, PetPose.Idle, 0,
                now, gemini.Elapsed, carryCursor, PixelSize().Width, carry.FacingLeft, grip: carryImageGrip);
        if (!ReferenceEquals(image.Source, frame))
            image.Source = frame;
        carryRenderedAt = now;
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        base.OnClosing(e);
        if(e.Cancel)return;
        // Losing capture while the native window is being destroyed cannot
        // place the pet on another monitor or start a throw.
        grabbedAt=null;
        dragging=grabbedSleepingPet=false;
        carrySprite=null;
        StopRendering();
        if(IsMouseCaptured)ReleaseMouseCapture();
    }

    private void FinishDrag()
    {
        bool moved = dragging;
        bool sleeping = grabbedSleepingPet;
        System.Drawing.Point cursor = moved ? DesktopWindow.CursorPosition()
            ?? new System.Drawing.Point((int)motion.Position.X, (int)motion.Position.Y) : default;
        Point location = moved ? DragLocation(cursor) : default;
        grabbedAt = null;
        dragging = false;
        grabbedSleepingPet = false;
        carrySprite = null;
        carryFabric?.Reset();
        if (moved)
        {
            var screen = Forms.Screen.FromPoint(cursor);
            if (sleeping)
            {
                activeScreen = screen;
                UpdateBounds();
                motion.MoveTo(DragLocation(cursor));
                PaintPet();
            }
            else
            {
                PlaceOnScreen(screen, location);
                if (IsGemini && !IsPaused)
                    gemini.Release(uptime.Elapsed.TotalSeconds - lastDragTime < 0.14 ? throwSpeed : default);
            }
        }
    }

    private DesktopLedge? FindActionWindow(Size size, bool seat)
    {
        var workArea = activeScreen.WorkingArea;
        bool Accept(DesktopLedge candidate) => gemini.CanUseWindow(candidate, size, seat);
        var preferred = DesktopWindow.ForegroundLedge(handle, workArea, size) ??
            DesktopWindow.WindowLedge(lastWindow, workArea, size);
        return preferred is { } window && Accept(window) ? window :
            DesktopWindow.FirstLedge(workArea, size, Accept);
    }

    public bool PlayGemini(GeminiAction action, bool userInitiated = true)
    {
        if (!IsGemini || gemini.BlocksUserActions)
            return false;
        var size = PixelSize();
        DesktopLedge? target = ledge;
        if (action is GeminiAction.Perch or GeminiAction.WindowClimb)
        {
            target = FindActionWindow(size, seat: action == GeminiAction.Perch);
            if (target is null)
                return false;
        }
        if (!gemini.Start(action, VisualTreeHelper.GetDpi(this).DpiScaleX, size, target, pointer, userInitiated))
            return false;
        lastInteraction = uptime.Elapsed.TotalSeconds;
        if (gemini.AttachedWindow != 0)
            ledge = target;
        if (action == GeminiAction.Clone && doublePet is null)
        {
            var clone = new PetWindow(Skin) { Owner = this, UseGemmaCubism = UseGemmaCubism };
            doublePet = clone;
            clone.SetPetSize(SizePercent);
            clone.SetPetVisible(true);
            clone.PlaceOnScreen(activeScreen, motion.Position + new Vector(-size.Width * 0.65, 0));
            clone.PlayGemini(GeminiAction.Dash, userInitiated: false);
            var lifetime = new DispatcherTimer { Interval = TimeSpan.FromSeconds(11) };
            lifetime.Tick += (_, _) => clone.Close();
            clone.Closed += (_, _) => { lifetime.Stop(); doublePet = null; };
            lifetime.Start();
        }
        PaintPet();
        return true;
    }

    private void PollDesktop()
    {
        double now = uptime.Elapsed.TotalSeconds;
        var cursorSample = DesktopWindow.CursorPosition();
        pointerAvailable = cursorSample.HasValue;
        if (cursorSample is { } cursor)
        {
            var current = new Point(cursor.X, cursor.Y);
            if ((current - pointer).LengthSquared >= 4)
            {
                stillPointerSince = now;
                pointerPatted = false;
            }
            pointer = current;
        }
        if (now < nextDesktopPoll)
            return;
        nextDesktopPoll = now + 0.19;
        uint currentProcessId = DesktopWindow.ForegroundProcessId();
        if (currentProcessId != foregroundProcessId)
        {
            foregroundProcessId = currentProcessId;
            gemini.IdeFocused = DesktopWindow.IsCodeEditor(currentProcessId);
            typingCount = 0;
        }
        nint oldWindow = ledge?.Handle ?? 0;
        var size = PixelSize();
        var currentWindow = DesktopWindow.ForegroundLedge(handle, activeScreen.WorkingArea, size);
        if (currentWindow is { } recent)
            lastWindow = recent.Handle;
        ledge = gemini.AttachedWindow != 0
            ? DesktopWindow.WindowLedge(gemini.AttachedWindow, activeScreen.WorkingArea, size)
            : currentWindow;
        if (autoPerch && !gemini.IdeFocused && !IsPaused && grabbedAt is null &&
            !gemmaTouch.Holding && !pointerPlay.Watching && gemini.CanReact && !motion.IsPerformingActivity &&
            ledge is { } currentLedge && currentLedge.Handle != oldWindow && now - lastInteraction > 10)
            PlayGemini(GeminiAction.Perch, userInitiated: false);
    }

    private bool TouchGemma(Point fraction,double now,bool stroke=false)
    {
        if(Skin!=PetSkin.Gemma || IsPaused || GeminiActivityPaused || gemini.BlocksUserActions ||
           gemmaMotion?.Tap(fraction,now,rubbing:stroke)!=true)return false;
        if(!stroke)gemmaTouch.Click(now,fraction.X);
        lastInteraction=now;
        pointerPlay.Reset();
        // Use the front drawing for the expression instead of stamping the
        // front eyes on an unrelated profile, waving or casting frame.
        if(gemini.Action is GeminiAction.Walk or GeminiAction.Wave or GeminiAction.Magic)
            gemini.Begin(GeminiAction.Look,2.4);
        return true;
    }

    private bool CanRubGemma => Skin==PetSkin.Gemma && !IsPaused && !GeminiActivityPaused &&
        !gemini.BlocksUserActions && grabbedAt==null && (gemini.Action is GeminiAction.Look
        or GeminiAction.Wave or GeminiAction.Magic ||
        gemini.Action==GeminiAction.None && motion.Pose==PetPose.Idle);

    private Point ImageFraction(Point point)
    {
        var inverse=imageMotion.Matrix;
        if(inverse.HasInverse)
        {
            inverse.Invert();
            point=inverse.Transform(point);
        }
        return new Point(point.X/Width,point.Y/Height);
    }

    private void BeginGemmaRub(object sender,MouseButtonEventArgs args)
    {
        if(!CanRubGemma || args.LeftButton==MouseButtonState.Pressed)return;
        var fraction=ImageFraction(args.GetPosition(this));
        if(gemmaMotion?.Hit(fraction)!=true || !CaptureMouse())return;
        double now=uptime.Elapsed.TotalSeconds;
        gemmaTouch.BeginRub(fraction,now);
        gemmaMotion.TraceContact(fraction,now,true);
        pointerPlay.Reset();
        args.Handled=true;
    }

    private void StopGemmaRub()
    {
        if(!gemmaTouch.Holding)return;
        gemmaMotion?.TraceContact(default,uptime.Elapsed.TotalSeconds,false);
        gemmaTouch.Leave();
        if(IsMouseCaptured)ReleaseMouseCapture();
    }

    private void EndGemmaRub(object sender,MouseButtonEventArgs args)
    {
        if(!gemmaTouch.Holding)return;
        StopGemmaRub();
        args.Handled=true;
    }

    private void RubGemma(MouseEventArgs args)
    {
        if(!CanRubGemma || args.RightButton!=MouseButtonState.Pressed || !IsMouseCaptured)
        {
            StopGemmaRub();
            return;
        }
        var fraction=ImageFraction(args.GetPosition(this));
        double now=uptime.Elapsed.TotalSeconds;
        bool inside=gemmaMotion?.Hit(fraction,rubbing:true)==true;
        gemmaMotion?.TraceContact(fraction,now,inside);
        if(gemmaTouch.Stroke(fraction,now,inside))
            TouchGemma(fraction,now,stroke:true);
        args.Handled=true;
    }

    private bool SamplePointerPlay(Size size)
    {
        if (!gemini.ChaseEnabled || !pointerAvailable)
        {
            pointerPlay.Reset();
            return false;
        }
        Point center = motion.Position + new Vector(size.Width * .53, size.Height * .48);
        bool nearby = activeScreen.Bounds.Contains((int)pointer.X, (int)pointer.Y) &&
            (pointer - center).Length <= size.Height * 1.2;
        return pointerPlay.Observe(uptime.Elapsed.TotalSeconds, pointer, nearby,
            !IsPaused && grabbedAt is null && gemini.CanPlayWithPointer, Math.Max(2, size.Width * .012));
    }

    private void UpdateReadingPointer(Size size)
    {
        if (!IsGemini || IsPaused || gemini.Action != GeminiAction.None || motion.Pose != PetPose.Reading)
        {
            ResetReadingPointer();
            return;
        }

        Vector offset = pointer - (motion.Position + new Vector(size.Width * .53, size.Height * .415));
        bool nearby = pointerAvailable && activeScreen.Bounds.Contains((int)pointer.X, (int)pointer.Y) &&
            offset.Length <= size.Height * 1.05;
        readingTarget = nearby && gemini.FollowsPointer ? new Vector(
            Math.Tanh(offset.X / Math.Max(1, size.Width * .34)),
            Math.Tanh(offset.Y / Math.Max(1, size.Height * .34))) : default;
        if (readingGesture.Observe(uptime.Elapsed.TotalSeconds, new Point(offset.X, offset.Y), size, nearby) &&
            gemini.StopReadingFromPointer())
        {
            ResetReadingPointer();
            lastInteraction = uptime.Elapsed.TotalSeconds;
        }
    }

    private void ResetReadingPointer()
    {
        readingTarget = default;
        readingGesture.Reset();
        readingGaze?.Suspend();
    }

    private void CheckGeminiTriggers(bool wantsToPlay)
    {
        double now = uptime.Elapsed.TotalSeconds;
        if (IsPaused || !gemini.CanReact || motion.IsPerformingActivity)
            return;
        if (wantsToPlay && gemini.CanPlayWithPointer && PlayGemini(GeminiAction.Chase, userInitiated: false))
        {
            pointerPlay.MarkPlayed();
            return;
        }
        if (pointerPlay.Watching)
            return;
        Size size = PixelSize();
        Point position = motion.Position;
        Vector offset = pointer - position;
        if (pointerAvailable && !pointerPatted && now - lastInteraction > 6 && now - stillPointerSince > 0.42 &&
            offset.X > size.Width * 0.33 && offset.X < size.Width * 0.65 &&
            offset.Y > size.Height * 0.12 && offset.Y < size.Height * 0.28)
        {
            pointerPatted = true;
            PlayGemini(GeminiAction.Pat, userInitiated: false);
        }
        if (now < nextPowerPoll)
            return;
        nextPowerPoll = now + 30;
        var power = Forms.SystemInformation.PowerStatus;
        bool low = power.PowerLineStatus == Forms.PowerLineStatus.Offline &&
            power.BatteryLifePercent >= 0 && power.BatteryLifePercent <= 0.15;
        if (low && !lowBatteryShown && gemini.CanReact)
            PlayGemini(GeminiAction.LowBattery, userInitiated: false);
        if (!low || gemini.Action == GeminiAction.LowBattery)
            lowBatteryShown = low;
    }

    private void UpdateReminderTimer() => reminderTimer.IsEnabled = IsGemini && Reminders;

    private void UpdateTypingRegistration()
    {
        if (handle == 0)
            return;
        bool enabled = IsGemini && IsVisible && !IsPaused && gemini.TypingEnabled;
        if (enabled != typingRegistered && DesktopWindow.EnableTyping(handle, enabled))
            typingRegistered = enabled;
        if (!typingRegistered)
            typingCount = 0;
    }

    private nint ProcessMessage(nint hwnd, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message != 0xFF || !typingRegistered || gemini.IdeFocused || gemini.IsSleeping || gemini.LockedMeal.HasValue ||
            !DesktopWindow.IsKeyPress(lParam, keyboardBuffer))
            return 0;
        double now = uptime.Elapsed.TotalSeconds;
        typingCount = now - previousKey > 0.4 ? 1 : typingCount + 1;
        previousKey = now;
        if (gemini.Action == GeminiAction.Typing)
        {
            gemini.ExtendTyping();
            return 0;
        }
        if (typingCount >= 4 && !IsPaused && gemini.CanReact && !motion.IsPerformingActivity && grabbedAt is null && !gemmaTouch.Holding)
        {
            typingCount = 0;
            PlayGemini(GeminiAction.Typing);
        }
        return 0;
    }

    private void SampleAudio()
    {
        double now = uptime.Elapsed.TotalSeconds;
        if (now >= nextAudioSample)
        {
            nextAudioSample = now + 1.0 / 30;
            beat.Sample(now, playback!.Level(now));
        }
        audioPulse = beat.Bounce(now);
    }

    private void PaintGemini(ImageSource normal, PetPose pose)
    {
        geminiSprites ??= new GeminiSprites(Skin);
        bool live = UseGemmaCubism && TryCubism();
        geminiSprites.BeginMotion(live);
        GeminiAction action = gemini.Action;
        if (!live) geminiSprites.PrepareTransition(gemini, VisualTreeHelper.GetDpi(this).DpiScaleX);
        double time = gemini.Elapsed;
        double edgeTime = gemini.EdgeTime;
        bool approaching = gemini.ApproachingEdge;
        bool waitAtEdge = approaching && (action is GeminiAction.Lean or GeminiAction.Peek)
            && gemini.ApproachDistance < PixelSize().Width * .08;
        double shift = 0, lift = 0, tilt = 0, squash = 1;
        bool trackingGaze = false;
        bool usingRig = false;
        cubismRequested = false;
        cubismTarget = default;
        bool scholar = Skin.UsesScholarTimeline;
        if(Skin==PetSkin.Gemma && !CanRubGemma)
        {
            StopGemmaRub();
            gemmaTouch.Reset();
        }
        if (live)
        {
            cubism!.Expression=Skin==PetSkin.Gemma?gemmaTouch.Sample(uptime.Elapsed.TotalSeconds):default;
            cubism.Mood=0;
        }
        double groundClearance = motion.Bounds.Bottom - motion.Position.Y;
        double landingBlend = gemini.FallingTowardGround
            ? 1 - SmoothStep((groundClearance / PixelSize().Height - .035) / .19)
            : 0;
        double direction = gemini.FacingLeft ? -1 : 1;
        ImageSource frame;
        if (pose == PetPose.Sleeping)
            frame = geminiSprites.Sleeping(motion.PoseElapsed, motion.CurrentActivityDuration, gemini.SleepPeekAge);
        else if (action == GeminiAction.Waking)
            frame = geminiSprites.Wake(time, gemini.WakingFromClicks);
        else if (action == GeminiAction.None && pose == PetPose.Reading && !IsPaused)
        {
            var reading = (BitmapSource)geminiSprites.Daily(pose, motion.PoseElapsed, motion.CurrentActivityDuration)!;
            double now = uptime.Elapsed.TotalSeconds;
            bool sulking = readingGesture.IsSulking(now);
            if (sulking)
                geminiSprites.PrepareReadingAnger();
            if (live || readingGaze is null && readingTarget.LengthSquared == 0 && !sulking)
                frame = reading;
            else
                frame = (readingGaze ??= new ScholarReadingGaze(Skin == PetSkin.DeepSeek, dragon: !scholar, gemma: Skin == PetSkin.Gemma))
                    .Frame(reading, now, readingTarget, sulking);
        }
        else if (geminiSprites.HasAngerClip(action))
        {
            // The clip already contains the weight shift, hand gesture and facial performance.
            frame = geminiSprites.For(action, time)!;
        }
        else if (action is GeminiAction.Sulking or GeminiAction.Angry or GeminiAction.ReadingAngry)
        {
            usingRig = true;
            bool angry = action != GeminiAction.Sulking;
            double reaction = SmoothStep(time / .21) * SmoothStep((GeminiBehavior.WakeMoodDuration - time) / .36);
            double pulse = Math.Sin(time * (angry ? 16 : 4.1));
            tilt = reaction * (angry ? pulse * 3.7 : -5 + 1.1 * pulse);
            lift = angry ? -Height * .027 * reaction * Math.Pow(Math.Max(0, pulse), 2) : 0;
            squash = 1 - reaction * (angry ? .035 * Math.Max(0, -pulse) : .018);
            if (live)
            {
                cubism!.Mood=(angry?1:-1)*reaction;
                cubismTarget=new Vector((angry?.19*pulse:-.52)*reaction,.31*reaction);
                frame=normal;
            }
            else frame = PaintMood(action, time, reaction, scholar);
        }
        else if (action is GeminiAction.Dash or GeminiAction.Chase or GeminiAction.GoingToBed or
            GeminiAction.ReminderApproach or GeminiAction.ReminderReturn)
            frame = geminiSprites.Run(gemini.FacingLeft, time);
        else if (approaching)
            frame = waitAtEdge ? geminiSprites.Idle(0) : geminiSprites.Run(!gemini.FacingLeft, time);
        else if (action == GeminiAction.Look)
        {
            if (live || Skin == PetSkin.Gemma)
            {
                // If movement takes over the automatic look-around, keep
                // watching the resting cursor for the rest of this action.
                bool following = gemini.FollowsPointer && pointerAvailable &&
                    (pointerPlay.Watching || stillPointerSince > 0 &&
                     uptime.Elapsed.TotalSeconds - stillPointerSince < time + .7);
                var target = following ? GeminiIdleRig.GemmaTarget(pointer,motion.Position,PixelSize(),Skin)
                    : new Vector(Math.Sin(time * 3),-.15);
                frame = RigFrame(target);
                usingRig = true;
            }
            else if (LiveIdleRig)
            {
                frame = RigFrame(new Vector(Math.Sin(time * 3), -.15));
                usingRig = true;
            }
            else
            {
                frame = TrackGaze(new Vector(Math.Sin(time * 3), -1));
                trackingGaze = true;
            }
        }
        else if (action == GeminiAction.None && pose == PetPose.Idle)
        {
            Size size = PixelSize();
            Vector gaze = pointer - (motion.Position + new Vector(size.Width * .55, size.Height * .16));
            bool gemmaGaze = Skin == PetSkin.Gemma && gemini.FollowsPointer && pointerAvailable;
            bool reacting=Skin==PetSkin.Gemma && gemmaTouch.Active(uptime.Elapsed.TotalSeconds);
            usingRig = (LiveIdleRig || live ||
                gemmaGaze || reacting) && !IsPaused && grabbedAt is null;
            if (usingRig)
            {
                Vector look = (live || gemmaGaze) && gemini.FollowsPointer && pointerAvailable ?
                    GeminiIdleRig.GemmaTarget(pointer,motion.Position,size,Skin) :
                    gemini.FollowsPointer && pointerAvailable ? GeminiIdleRig.PointerTarget(gaze,size) : default;
                frame = RigFrame(look);
            }
            else
            {
                frame = geminiSprites.Idle(IsPaused ? 0 : motion.PoseElapsed);
                if (Skin == PetSkin.Gemma && !live)
                    frame = (idleRig ??= CreateIdleRig()).GemmaStanding((BitmapSource)frame);
            }
            if (!IsPaused && grabbedAt is null && audioPulse > 0.035)
            {
                lift = -Height * audioPulse * 0.071;
                tilt = (beat.Beats % 2 == 0 ? 1 : -1) * audioPulse * 9;
            }
            else if (!usingRig && gemini.FollowsPointer && pointerAvailable && !IsPaused && grabbedAt is null &&
                gaze.LengthSquared > 1 && gaze.Length < size.Width * 3.2 &&
                (pointerPlay.Watching || uptime.Elapsed.TotalSeconds - stillPointerSince < 3))
            {
                frame = TrackGaze(gaze);
                trackingGaze = true;
            }
        }
        else
        {
            double poseTime = action switch
            {
                GeminiAction.Lean => edgeTime,
                GeminiAction.Fall => time + landingBlend * Math.Max(0, GeminiSprites.FallContactTime - time),
                GeminiAction.Slide when gemini.SlidingDown => 1.9,
                GeminiAction.Climb or GeminiAction.Slide or GeminiAction.Peek => edgeTime,
                _ => time
            };
            frame = geminiSprites.For(action, poseTime, atLeft: !gemini.FacingLeft) ??
                geminiSprites.Daily(pose, motion.PoseElapsed, motion.CurrentActivityDuration) ?? normal;
        }
        if (!trackingGaze)
            gazeAngle = null;
        if (action is not (GeminiAction.Sulking or GeminiAction.Angry or GeminiAction.ReadingAngry))
            moodFrame = null;
        if (!usingRig)
            idleRig?.Suspend();
        if (!usingRig || action == GeminiAction.Sulking)
            scholarRig?.Suspend();
        if (action is GeminiAction.Glide or GeminiAction.Held or GeminiAction.Fall)
            tilt = action == GeminiAction.Glide ? direction * (10 + 4 * Math.Sin(time * 3)) :
                Math.Sin(time * 6) * (action == GeminiAction.Held ? 7 : 3);
        if (action is GeminiAction.Jump or GeminiAction.Fall)
            squash = 1 + Math.Sin(Math.Min(time, 0.35) * 8) * 0.035;
        tilt *= 1 - landingBlend;
        squash = 1 + (squash - 1) * (1 - landingBlend);
        if (!approaching && (action is GeminiAction.Climb or GeminiAction.Slide))
            shift = -direction * Width * .22 * SmoothStep(edgeTime / .23);
        if (action == GeminiAction.Ceiling)
        {
            double attach = SmoothStep((time - .87) / .43);
            tilt = direction * attach * (9 + Math.Sin(time * 7) * 2);
            lift -= Height * .05 * attach;
        }
        if (action == GeminiAction.Sneeze)
        {
            double burst = Math.Sin(Math.PI * Math.Clamp((time - .41) / .24, 0, 1));
            tilt = burst * 10;
            squash = 1 - burst * .045;
        }
        var matrix = Matrix.Identity;
        bool mirror = !approaching && (action switch
        {
            // Gemini's mirrored motion is baked into the left edge assets.
            GeminiAction.Lean or GeminiAction.Peek => scholar && !gemini.FacingLeft,
            GeminiAction.Walk or GeminiAction.LowBattery or GeminiAction.WindowClimb or
            GeminiAction.Pounce or GeminiAction.PointerRest => gemini.FacingLeft,
            GeminiAction.Climb or GeminiAction.Slide or GeminiAction.Ceiling => !gemini.FacingLeft,
            _ => false
        });
        double flip = mirror ? -1 : 1;
        matrix.ScaleAt(flip, squash, Width / 2, Height);
        matrix.RotateAt(tilt, Width / 2, Height * (action == GeminiAction.Lean ? .97 :
            action == GeminiAction.Ceiling ? .05 : .65));
        matrix.Translate(shift, lift);
        if (!live || imageMotion.Matrix!=matrix) imageMotion.Matrix = matrix;
        image.Clip = null;
        var clip=geminiSprites.Motion;
        cubismRequested=live;
        double key = clip?.Key ?? (Skin == PetSkin.Gemma ? GemmaMotion.Key(frame) : 0);
        bool movingFabric = action is GeminiAction.Glide or GeminiAction.Fall or GeminiAction.Held;
        if (movingFabric || secondary is not null)
        {
            secondary ??= new GeminiFollowThrough(scholar: scholar, gemma: Skin == PetSkin.Gemma);
            double now = AnimationTime;
            Point location = dragging && renderedAt is { } current ? current : motion.Position;
            secondary.Update(location, movingFabric, Math.Clamp(now - secondaryTimestamp, 0, 0.10),
                VisualTreeHelper.GetDpi(this).DpiScaleX, mirror);
            secondaryTimestamp = now;
            if (!live && movingFabric && frame is BitmapSource pixels)
                frame = secondary.Apply(pixels, strength: 1 - landingBlend);
        }
        if (Skin == PetSkin.Gemma)
        {
            if (IsPaused || GeminiActivityPaused) gemmaMotion?.Reset();
            else
            {
                // Match the drawing actually on screen. On the way to an edge
                // the behavior has already changed but the run clip has not.
                var drawn = !approaching ? action : waitAtEdge ? GeminiAction.None : GeminiAction.Dash;
                var state = waitAtEdge ? PetPose.Idle : pose;
                double clipTime = action == GeminiAction.None ? motion.PoseElapsed : time;
                gemmaMotion ??= new GemmaMotion();
                frame = gemmaMotion.Apply(frame, drawn, state, key,
                    AnimationTime, clipTime, motion.Position, PixelSize().Width,
                    mirror, approaching ? !gemini.FacingLeft : gemini.FacingLeft,perform:true,
                    distracted:state==PetPose.Reading && (live ? readingTarget.LengthSquared>0 : frame is not CroppedBitmap),meshOnly:cubismRequested);
            }
        }
        if (cubismRequested && cubism != null)
        {
            if (!DrawGemma(clip,AnimationTime,movingFabric?secondary:null))
            {
                PaintGemini(normal,pose);
                return;
            }
            geminiSprites.PrepareTransition(gemini, VisualTreeHelper.GetDpi(this).DpiScaleX);
        }
        else ShowSprite();
        if (!ReferenceEquals(image.Source, frame))
            image.Source = frame;
        effects.Visibility = Visibility.Visible;
        effects.Show(action, pose, action == GeminiAction.None ? motion.PoseElapsed : time,
            duration: motion.CurrentActivityDuration, scholarSkin: scholar, reminder: gemini.ReminderSign,
            animatedAnger: geminiSprites.HasAngerClip(action), gemmaSkin: Skin == PetSkin.Gemma);
    }

    private ImageSource PaintMood(GeminiAction action, double time, double reaction, bool scholar)
    {
        int tick = (int)(time * GeminiClips.FramesPerSecond);
        if (moodFrame is not null && moodRenderedAction == action && moodRenderedTick == tick)
            return moodFrame;

        bool angry = action != GeminiAction.Sulking;
        idleRig ??= CreateIdleRig();
        double look = reaction * (angry ? .08 * Math.Sin(time * 6) : -.76);
        double blink = 1 - .89 * Math.Exp(-Math.Pow((time - 1.13) / .086, 2));
        var frame = idleRig.Render(new GeminiRigPose(new Vector(look, reaction * (angry ? .09 : .31)),
            (1 - reaction * (angry ? .29 : .42)) * blink,
            reaction * .43 * Math.Sin(time * 6), new Vector(reaction * 4 * Math.Sin(time * 8), 0)));
        moodRenderedTick = tick;
        moodRenderedAction = action;
        return moodFrame = GeminiWakeExpression.Face(frame, scholar, angry, reaction, look, deepSeek: Skin == PetSkin.DeepSeek, gemma: Skin == PetSkin.Gemma);
    }

    private GeminiIdleRig CreateIdleRig() => new((BitmapSource)geminiSprites!.Idle(0),
        scholar: Skin.UsesScholarTimeline, deepSeek: Skin == PetSkin.DeepSeek, gemma: Skin == PetSkin.Gemma);

    private bool DrawGemma(GemmaClip? clip,double now,GeminiFollowThrough? fabric,
        Vector legs=default,Point? grip=null,GeminiCarryExpression? expression=null)
    {
        try
        {
            var rig=cubism!;
            rig.Composing=gemmaRenderTick;
            if (!(IsPaused || GeminiActivityPaused) || !rig.View.IsVisible)
            {
                if (clip is { } moving && rig.TryPresent(ref moving))
                    rig.ActionFrame(moving,now,gemmaMotion,readingTarget,readingGesture.IsSulking(now),
                        fabric,legs,grip,expression);
                else if (clip.HasValue && rig.LastVisibleClip is { } previous)
                    rig.ActionFrame(previous,now,gemmaMotion,readingTarget,readingGesture.IsSulking(now));
                else
                {
                    rig.FabricFollow=gemmaMotion?.Follow ?? 0;
                    rig.FabricRoll=gemmaMotion?.Roll ?? 0;
                    rig.FabricTwist=gemmaMotion?.Twist ?? 0;
                    rig.Sample(now,cubismTarget,gemmaMotion?.Displacement ?? default);
                }
            }
            rig.View.Visibility=Visibility.Visible;
            image.Visibility=Visibility.Hidden;
            return true;
        }
        catch (Exception e) when (e is System.IO.IOException or System.IO.InvalidDataException or
            InvalidOperationException or System.Collections.Generic.KeyNotFoundException or
            System.Text.Json.JsonException or NotSupportedException or ArgumentException or UnauthorizedAccessException)
        {
            Trace.TraceWarning($"Cubism motion {clip?.Name}: {e.Message}");
            ReleaseCubism();
            cubismFailed=true;
            geminiSprites?.BeginMotion(false);
            return false;
        }
    }

    private void ShowSprite()
    {
        if (cubism?.View.Visibility != Visibility.Visible) return;
        cubism.View.Visibility=Visibility.Collapsed;
        cubism.Suspend();
        image.Visibility=Visibility.Visible;
    }

    private void ReleaseCubism()
    {
        ShowSprite();
        if (cubism != null)
        {
            ((Grid)Content).Children.Remove(cubism.View);
            cubism.Dispose();
            cubism=null;
        }
        cubismFailed=false;
    }

    private bool TryCubism()
    {
        if (cubismFailed) return false;
        if (cubism != null) return true;
        try
        {
            cubism = new GemmaCubism(Skin);
            cubism.View.RenderTransform=imageMotion;
            ((Grid)Content).Children.Insert(1,cubism.View);
            return true;
        }
        catch (Exception e) when (e is DllNotFoundException or BadImageFormatException
            or EntryPointNotFoundException or System.IO.InvalidDataException or TypeInitializationException
            or System.IO.IOException or UnauthorizedAccessException or System.Collections.Generic.KeyNotFoundException)
        {
            Trace.TraceWarning($"Cubism: {e.Message}");
            cubismFailed=true;
            return false;
        }
    }

    private ImageSource RigFrame(Vector gaze)
    {
        double now=uptime.Elapsed.TotalSeconds;
        if (UseGemmaCubism && TryCubism())
        {
            cubismRequested=true;
            cubismTarget=gaze;
            // The mesh supplies the artwork. Reuse the preloaded neutral cell
            // for pose dimensions and hit testing without decoding an idle strip.
            return sprites.Preview;
        }
        if (Skin == PetSkin.Scholar)
            return (scholarRig ??= new ScholarRig()).Frame(now, gaze);
        idleRig ??= CreateIdleRig();
        return idleRig.Frame(now,gaze,gazeOnly: Skin == PetSkin.Gemma && !LiveIdleRig,
            expression:Skin==PetSkin.Gemma?gemmaTouch.Sample(now):default);
    }

    private ImageSource TrackGaze(Vector target)
    {
        double angle = Math.Atan2(target.X, -target.Y), now = uptime.Elapsed.TotalSeconds;
        if (gazeAngle is { } previous)
        {
            double turn = Math.IEEERemainder(angle - previous, 2 * Math.PI);
            angle = previous + turn * (1 - Math.Exp(-12 * (now - gazeTimestamp)));
        }
        gazeAngle = angle;
        gazeTimestamp = now;
        return geminiSprites!.Look(new Vector(Math.Sin(angle), -Math.Cos(angle)));
    }

    private static double SmoothStep(double value)
    {
        double progress = Math.Clamp(value, 0, 1);
        return progress * progress * (3 - 2 * progress);
    }
}
