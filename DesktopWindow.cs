using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace MiuDesktop;

internal readonly record struct DesktopLedge(nint Handle, Rect Bounds);

internal static class DesktopWindow
{
    private const uint NoResize = 0x0001;
    private const uint NoZOrder = 0x0004;
    private const uint NoActivation = 0x0010;

    public static System.Drawing.Point? CursorPosition() =>
        GetCursorPos(out var point) ? new System.Drawing.Point(point.X, point.Y) : null;

    public static void ApplySettingsCaption(Window window, bool dark)
    {
        nint handle = new WindowInteropHelper(window).Handle;
        if (handle == 0 || SystemParameters.HighContrast ||
            window.Background is not SolidColorBrush background || window.Foreground is not SolidColorBrush foreground)
            return;
        const int immersiveDarkMode = 20, captionColor = 35, captionTextColor = 36;
        DwmSetWindowAttribute(handle, immersiveDarkMode, dark ? 1 : 0, sizeof(int));
        DwmSetWindowAttribute(handle, captionColor, ColorReference(background.Color), sizeof(int));
        DwmSetWindowAttribute(handle, captionTextColor, ColorReference(foreground.Color), sizeof(int));
    }

    private static int ColorReference(Color color) => color.R | (color.G << 8) | (color.B << 16);

    public static uint ForegroundProcessId()
    {
        GetWindowThreadProcessId(GetForegroundWindow(), out uint processId);
        return processId;
    }

    public static bool IsCodeEditor(uint processId)
    {
        if (processId == 0 || processId == Environment.ProcessId)
            return false;
        try
        {
            using var process = Process.GetProcessById((int)processId);
            return IsCodeEditorName(process.ProcessName);
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or Win32Exception)
        {
            return false;
        }
    }

    internal static bool IsCodeEditorName(string name)
    {
        string executable = name.ToLowerInvariant();
        // JetBrains IDEs ship both plain and 64-suffixed launchers.
        if (executable.EndsWith("64", StringComparison.Ordinal))
            executable = executable[..^2];
        return executable is "code" or "code - insiders" or "code - exploration" or "codium" or
            "devenv" or "wdexpress" or "studio" or "idea" or "ideaic" or "rider" or "pycharm" or
            "webstorm" or "phpstorm" or "clion" or "goland" or "rubymine" or "datagrip" or
            "rustrover" or "dataspell" or "eclipse" or "springtoolsuite4" or "netbeans" or
            "qtcreator" or "codeblocks" or "cursor" or "windsurf" or "zed" or "sublime_text" or
            "notepad++" or "gvim" or "neovide" or "r-studio" or "rstudio" or "wing";
    }

    public static DesktopLedge? ForegroundLedge(nint overlay, System.Drawing.Rectangle workArea, Size size)
    {
        nint window = GetForegroundWindow();
        return window == overlay ? null : WindowLedge(window, workArea, size);
    }

    public static DesktopLedge? FirstLedge(System.Drawing.Rectangle workArea, Size size, Func<DesktopLedge, bool> accept)
    {
        DesktopLedge? result = null;
        EnumWindows((window, _) =>
        {
            if (WindowLedge(window, workArea, size) is not { } candidate || !accept(candidate))
                return true;
            result = candidate;
            return false;
        }, 0);
        return result;
    }

    public static DesktopLedge? WindowLedge(nint window, System.Drawing.Rectangle workArea, Size size)
    {
        if (window == 0 || !IsWindowVisible(window) || window == GetShellWindow() ||
            IsIconic(window) || IsZoomed(window))
            return null;
        GetWindowThreadProcessId(window, out uint process);
        if (process == Environment.ProcessId)
            return null;
        if (DwmGetWindowAttribute(window, 9, out NativeRect rect, Marshal.SizeOf<NativeRect>()) != 0 &&
            !GetWindowRect(window, out rect))
            return null;
        int left = Math.Max(workArea.Left, rect.Left);
        int right = Math.Min(workArea.Right, rect.Right);
        if (right - left < size.Width * 0.6 || Math.Min(workArea.Bottom, rect.Bottom) -
            Math.Max(workArea.Top, rect.Top) < size.Height * .4 ||
            rect.Top >= workArea.Bottom - size.Height * 0.4)
            return null;
        if (DwmGetWindowAttribute(window, 14, out int cloaked, sizeof(int)) == 0 && cloaked != 0)
            return null;
        return new DesktopLedge(window, new Rect(rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top));
    }

    public static bool EnableTyping(nint handle, bool enabled)
    {
        var device = new RawInputDevice { Page = 1, Usage = 6, Flags = enabled ? 0x100u : 1u,
            Target = enabled ? handle : 0 };
        return RegisterRawInputDevices(ref device, 1, (uint)Marshal.SizeOf<RawInputDevice>());
    }

    public static bool IsKeyPress(nint input, byte[] buffer)
    {
        uint header = (uint)(8 + 2 * IntPtr.Size);
        uint available = (uint)buffer.Length;
        uint received = GetRawInputData(input, 0x10000003, buffer, ref available, header);
        bool pressed = received != uint.MaxValue && received >= header + 4 &&
            buffer[0] == 1 && (buffer[header + 2] & 1) == 0;
        Array.Clear(buffer);
        return pressed;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RawInputDevice
    {
        public ushort Page, Usage;
        public uint Flags;
        public nint Target;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect { public int Left, Top, Right, Bottom; }


    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")]
    private static extern nint GetShellWindow();
    [DllImport("user32.dll")]
    private static extern bool IsIconic(nint window);
    [DllImport("user32.dll")]
    private static extern bool IsZoomed(nint window);
    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(nint window);
    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint window, out uint process);
    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(nint window, out NativeRect rect);
    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(nint window, int attribute, out NativeRect rect, int size);
    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(nint window, int attribute, out int value, int size);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(nint window, int attribute, in int value, int size);
    private delegate bool WindowVisitor(nint window, nint context);
    [DllImport("user32.dll")]
    private static extern bool EnumWindows(WindowVisitor callback, nint context);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterRawInputDevices(ref RawInputDevice device, uint count, uint size);
    [DllImport("user32.dll")]
    private static extern uint GetRawInputData(nint input, uint command, [Out] byte[] data, ref uint size, uint header);

    public static void Move(IntPtr handle, Point position)
    {
        if (!SetWindowPos(handle, IntPtr.Zero,
            (int)Math.Round(position.X), (int)Math.Round(position.Y),
            0, 0, NoResize | NoZOrder | NoActivation))
            throw new Win32Exception(Marshal.GetLastWin32Error());
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X;
        public int Y;
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetCursorPos(out NativePoint point);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(
        IntPtr handle, IntPtr after, int x, int y, int width, int height, uint flags);
}
