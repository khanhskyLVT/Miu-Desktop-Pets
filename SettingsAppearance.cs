using System;
using System.Diagnostics;
using System.IO;
using System.Security;
using System.Text.Json.Serialization;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Microsoft.Win32;

namespace MiuDesktop;

[JsonConverter(typeof(JsonStringEnumConverter<SettingsThemeMode>))]
internal enum SettingsThemeMode { Dark, Light, System }

internal sealed class SettingsAppearance
{
    private const int SettingsChanged = 0x001A;
    private const int ThemeChanged = 0x031A;
    private const string WindowsPersonalization = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private readonly Window window;
    private ResourceDictionary? lightPalette;
    private HwndSource? source;
    private SettingsThemeMode mode;
    private bool? dark;

    public SettingsAppearance(Window window, SettingsThemeMode mode)
    {
        this.window = window;
        window.SourceInitialized += (_, _) =>
        {
            source = HwndSource.FromHwnd(new WindowInteropHelper(window).Handle);
            source?.AddHook(HandleThemeChange);
            DesktopWindow.ApplySettingsCaption(window, dark == true);
        };
        window.Closed += (_, _) =>
        {
            if (source is { IsDisposed: false })
                source.RemoveHook(HandleThemeChange);
            source = null;
        };
        Apply(mode);
    }

    public void Apply(SettingsThemeMode selection)
    {
        mode = selection;
        bool useDark = UsesDarkPalette(selection);
        if (dark == useDark)
            return;
        dark = useDark;
        if (useDark)
        {
            if (lightPalette is not null)
                window.Resources.MergedDictionaries.Remove(lightPalette);
        }
        else
        {
            lightPalette ??= LoadPalette(dark: false);
            window.Resources.MergedDictionaries.Add(lightPalette);
        }
        DesktopWindow.ApplySettingsCaption(window, useDark);
    }

    private nint HandleThemeChange(nint handle, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (mode == SettingsThemeMode.System && message is SettingsChanged or ThemeChanged)
            window.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
            {
                if (source is { IsDisposed: false } && mode == SettingsThemeMode.System)
                    Apply(mode);
            }));
        return 0;
    }

    internal static ResourceDictionary LoadPalette(bool dark) =>
        new() { Source = new Uri(dark ? "SettingsDark.xaml" : "SettingsLight.xaml", UriKind.Relative) };

    internal static bool UsesDarkPalette(SettingsThemeMode selection) =>
        selection == SettingsThemeMode.System ? WindowsUsesDarkApps() : selection != SettingsThemeMode.Light;

    private static bool WindowsUsesDarkApps()
    {
        try
        {
            return Registry.GetValue(WindowsPersonalization, "AppsUseLightTheme", 1) is 0;
        }
        catch (Exception error) when (error is SecurityException or IOException or UnauthorizedAccessException)
        {
            Trace.TraceWarning($"Miu could not read the Windows app theme: {error.Message}");
            return false;
        }
    }
}
