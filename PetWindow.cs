using System;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace MiuDesktop;

internal sealed class PetWindow : Window
{
    public const int DefaultSizePercent = 125;
    public const int MinimumSizePercent = 50;
    public const int MaximumSizePercent = 250;

    private readonly Image image = new() { Stretch = Stretch.Fill };
    private readonly Sprites sprites = new();
    private readonly PetMotion motion = new();
    private readonly DispatcherTimer timer = new(DispatcherPriority.Render)
    {
        Interval = TimeSpan.FromMilliseconds(1000.0 / 30)
    };
    private readonly Stopwatch clock = new();
    private Forms.Screen activeScreen = Forms.Screen.PrimaryScreen ?? Forms.Screen.FromPoint(default);
    private nint handle;
    private Point? renderedAt;
    private System.Drawing.Point? grabbedAt;
    private Point grabFraction;
    private bool dragging;

    public bool IsPaused { get; private set; }
    public int SizePercent { get; private set; } = DefaultSizePercent;
    public SettingsThemeMode SettingsTheme { get; set; } = SettingsThemeMode.Dark;
    internal ImageSource PreviewFrame => sprites.Frame(PetPose.Idle, 0);

    public PetWindow()
    {
        Title = "Miu Desktop Pet";
        AllowsTransparency = true;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Content = image;
        Cursor = Cursors.Hand;
        UpdateBounds();
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);

        SourceInitialized += (_, _) =>
        {
            handle = new WindowInteropHelper(this).Handle;
            UpdateBounds();
            motion.MoveTo(new Point(motion.Bounds.Right - 32, motion.Bounds.Bottom - 28));
            PaintPet();
        };
        timer.Tick += (_, _) => Tick();
        MouseLeftButtonDown += Grab;
        MouseMove += Drag;
        MouseLeftButtonUp += ReleasePet;
        LostMouseCapture += (_, _) => FinishDrag();
        DpiChanged += (_, _) => Dispatcher.InvokeAsync(RefreshPlacement);
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
        SystemParameters.StaticPropertyChanged += OnSystemParametersChanged;
        Closed += (_, _) =>
        {
            timer.Stop();
            handle = 0;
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
            timer.Start();
        }
        else
        {
            timer.Stop();
            ReleaseMouseCapture();
            Hide();
        }
    }

    public void SetPaused(bool paused)
    {
        IsPaused = paused;
        if (paused)
            motion.StopActivity();
        PaintPet();
    }

    public void ShowActivity(PetActivity activity)
    {
        FinishDrag();
        ReleaseMouseCapture();
        motion.StartActivity(activity);
        PaintPet();
    }

    public void SetPetSize(int percent)
    {
        percent = Math.Clamp(percent, MinimumSizePercent, MaximumSizePercent);
        if (SizePercent == percent)
            return;

        FinishDrag();
        ReleaseMouseCapture();
        Size previous = PixelSize();
        Point position = motion.Position;
        SizePercent = percent;
        UpdateBounds();
        Size current = PixelSize();
        motion.MoveTo(new Point(position.X + (previous.Width - current.Width) / 2,
            position.Y + previous.Height - current.Height));
        PaintPet();
    }

    public void MoveToNextScreen()
    {
        Forms.Screen[] screens = Forms.Screen.AllScreens;
        if (screens.Length < 2)
            return;
        int current = Array.FindIndex(screens, screen => screen.DeviceName == activeScreen.DeviceName);
        FinishDrag();
        ReleaseMouseCapture();
        Forms.Screen next = screens[(current + 1) % screens.Length];
        var area = next.WorkingArea;
        Size size = PixelSize();
        PlaceOnScreen(next, new Point(area.Left + (area.Width - size.Width) / 2,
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
        if (handle == 0 || grabbedAt.HasValue)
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
        Width = Sprites.CellWidth * scale;
        Height = Sprites.CellHeight * scale;
        Size size = PixelSize();
        motion.SetBounds(new Rect(area.Left, area.Top,
            Math.Max(0, area.Width - size.Width), Math.Max(0, area.Height - size.Height)));
    }

    private void PlaceOnScreen(Forms.Screen screen, Point position)
    {
        activeScreen = screen;
        UpdateBounds();
        motion.MoveTo(position);
        motion.Settle(4);
        PaintPet();
    }

    private void Tick()
    {
        double elapsed = Math.Min(clock.Elapsed.TotalSeconds, 0.10);
        clock.Restart();
        motion.Step(elapsed, !IsPaused && grabbedAt is null, VisualTreeHelper.GetDpi(this).DpiScaleX);
        if (dragging && DesktopWindow.CursorPosition() is { } cursor)
            MoveWindow(DragLocation(cursor));
        PaintPet();
    }

    private void PaintPet()
    {
        if (!grabbedAt.HasValue)
            MoveWindow(motion.Position);
        bool idle = (IsPaused || grabbedAt.HasValue) && !motion.IsJumping && !motion.IsPerformingActivity;
        var frame = sprites.Frame(idle ? PetPose.Idle : motion.Pose, idle ? 0 : motion.PoseElapsed);
        if (!ReferenceEquals(image.Source, frame))
            image.Source = frame;
    }

    private void MoveWindow(Point position)
    {
        var pixels = new Point(Math.Round(position.X), Math.Round(position.Y));
        if (handle != 0 && renderedAt != pixels)
        {
            DesktopWindow.Move(handle, pixels);
            renderedAt = pixels;
        }
    }

    private void Grab(object sender, MouseButtonEventArgs args)
    {
        if (DesktopWindow.CursorPosition() is not { } cursor || !CaptureMouse())
            return;

        grabbedAt = cursor;
        Point point = args.GetPosition(this);
        grabFraction = new Point(point.X / Width, point.Y / Height);
        motion.StopActivity();
        args.Handled = true;
    }

    private void Drag(object sender, MouseEventArgs args)
    {
        if (grabbedAt is not { } origin || DesktopWindow.CursorPosition() is not { } cursor)
            return;

        DpiScale dpi = VisualTreeHelper.GetDpi(this);
        dragging |= Math.Abs(cursor.X - origin.X) > 4 * dpi.DpiScaleX ||
            Math.Abs(cursor.Y - origin.Y) > 4 * dpi.DpiScaleY;
        if (dragging)
            MoveWindow(DragLocation(cursor));
        PaintPet();
    }

    private void ReleasePet(object sender, MouseButtonEventArgs args)
    {
        if (grabbedAt is null)
            return;

        bool click = !dragging;
        FinishDrag();
        ReleaseMouseCapture();
        if (click)
            motion.Jump();
        args.Handled = true;
    }

    private Point DragLocation(System.Drawing.Point cursor)
    {
        Size size = PixelSize();
        return new Point(cursor.X - size.Width * grabFraction.X, cursor.Y - size.Height * grabFraction.Y);
    }

    private void FinishDrag()
    {
        bool moved = dragging;
        grabbedAt = null;
        dragging = false;
        if (!moved)
            return;
        var cursor = DesktopWindow.CursorPosition() ??
            new System.Drawing.Point((int)motion.Position.X, (int)motion.Position.Y);
        PlaceOnScreen(Forms.Screen.FromPoint(cursor), DragLocation(cursor));
    }
}
