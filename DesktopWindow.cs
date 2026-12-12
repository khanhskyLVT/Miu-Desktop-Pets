using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace MiuDesktop;

internal static class DesktopWindow
{
    private const uint NoResize = 0x0001;
    private const uint NoZOrder = 0x0004;
    private const uint NoActivation = 0x0010;

    public static System.Drawing.Point? CursorPosition() =>
        GetCursorPos(out var point) ? new System.Drawing.Point(point.X, point.Y) : null;

    public static void Move(nint handle, Point position)
    {
        if (!SetWindowPos(handle, 0, (int)Math.Round(position.X), (int)Math.Round(position.Y),
            0, 0, NoResize | NoZOrder | NoActivation))
            throw new Win32Exception(Marshal.GetLastWin32Error());
    }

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
    private static extern bool SetWindowPos(nint handle, nint after, int x, int y, int width, int height, uint flags);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(nint handle, int attribute, in int value, int size);
}
