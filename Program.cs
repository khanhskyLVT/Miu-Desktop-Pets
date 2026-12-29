using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace MiuDesktop;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        using var openSettingsRequest = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\MiuDesktopPublicPet.Settings");
        using var instance = new Mutex(true, @"Local\MiuDesktopPublicPet", out bool isFirst);
        if (!isFirst)
        {
            openSettingsRequest.Set();
            return;
        }

        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        try
        {
            using var iconStream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Miu.Icon.ico")
                ?? throw new InvalidOperationException("Thiếu biểu tượng Miu.");
            using var icon = new Icon(iconStream);
            var store = new PetPreferencesStore();
            PetPreferences preferences = store.Load();
            var selectedSkin = preferences.ResolveSkin(store.ImportedSkins.Load());
            PetWindow pet;
            try
            {
                pet = new PetWindow(selectedSkin);
            }
            catch (InvalidDataException error) when (selectedSkin.ImportedId.HasValue)
            {
                Trace.TraceWarning($"Miu could not open the selected skin: {error.Message}");
                selectedSkin = PetSkin.Gemini;
                pet = new PetWindow(selectedSkin);
            }
            preferences.Apply(pet, selectedSkin);
            using var menu = new PetTrayMenu(() => pet.SettingsTheme);
            using var tray = new Forms.NotifyIcon { Icon = icon, Text = "Miu Desktop", ContextMenuStrip = menu };
            SettingsWindow? settings = null;
            PetPreferences lastCheckpoint = preferences;

            void SaveProgress()
            {
                var current = PetPreferences.Capture(pet);
                if (current != lastCheckpoint && store.Save(current))
                    lastCheckpoint = current;
            }

            var progressTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
            progressTimer.Tick += (_, _) => SaveProgress();
            pet.EyeRestScheduleChanged += SaveProgress;

            void OpenSettings()
            {
                if (settings is null)
                {
                    settings = new SettingsWindow(pet, store);
                    settings.Closed += (_, _) => settings = null;
                }
                settings.Refresh();
                if (!settings.IsVisible)
                    settings.Show();
                if (settings.WindowState == WindowState.Minimized)
                    settings.WindowState = WindowState.Normal;
                settings.Activate();
            }

            var pause = new Forms.ToolStripMenuItem();
            var visibility = new Forms.ToolStripMenuItem();
            pause.Click += (_, _) =>
            {
                pet.SetPaused(!pet.IsPaused);
                settings?.Refresh();
            };
            visibility.Click += (_, _) =>
            {
                pet.SetPetVisible(!pet.IsVisible);
                settings?.Refresh();
            };
            menu.Opening += (_, _) =>
            {
                pause.Text = pet.IsPaused ? "Chạy tiếp" : "Tạm dừng";
                visibility.Text = pet.IsVisible ? "Ẩn pet" : "Hiện pet";
            };
            menu.Items.Add("Cài đặt…", null, (_, _) => OpenSettings());
            menu.Items.Add(pause);
            menu.Items.Add(visibility);
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("Thoát", null, (_, _) => app.Shutdown());
            tray.DoubleClick += (_, _) => OpenSettings();
            app.SessionEnding += (_, _) => SaveProgress();
            app.Exit += (_, _) =>
            {
                progressTimer.Stop();
                pet.EyeRestScheduleChanged -= SaveProgress;
                SaveProgress();
                tray.Visible = false;
            };

            var request = ThreadPool.RegisterWaitForSingleObject(openSettingsRequest,
                (_, _) => app.Dispatcher.BeginInvoke((Action)OpenSettings), null, Timeout.Infinite, false);
            try
            {
                tray.Visible = true;
                pet.SetPetVisible(true);
                SaveProgress();
                progressTimer.Start();
                app.Run();
            }
            finally
            {
                request.Unregister(null);
            }
        }
        catch (Exception error)
        {
            MessageBox.Show($"Không thể mở Miu.\n\n{error.Message}", "Miu", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}
