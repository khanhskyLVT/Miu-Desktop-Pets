using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Navigation;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace MiuDesktop;

internal partial class SettingsWindow : Window
{
    private readonly PetWindow pet;
    private readonly PetPreferencesStore store;
    private readonly DispatcherTimer saveTimer;
    private readonly SettingsAppearance appearance;
    private bool refreshing;

    public SettingsWindow(PetWindow pet, PetPreferencesStore store)
    {
        this.pet = pet;
        this.store = store;
        saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) };
        saveTimer.Tick += (_, _) => SavePending();
        InitializeComponent();
        appearance = new SettingsAppearance(this, pet.SettingsTheme);
        SizeSlider.Minimum = PetWindow.MinimumSizePercent;
        SizeSlider.Maximum = PetWindow.MaximumSizePercent;
        Preview.Source = pet.PreviewFrame;

        foreach (var activity in PetActivity.All)
        {
            var button = new Button { Content = activity.Name, Margin = new Thickness(0, 0, 8, 8) };
            button.Click += (_, _) =>
            {
                RevealPet();
                pet.ShowActivity(activity);
                Refresh();
            };
            DailyActions.Children.Add(button);
        }

        Activated += (_, _) => Refresh();
        Closed += (_, _) => SavePending();
        Refresh();
    }

    public void Refresh()
    {
        refreshing = true;
        var themeButton = pet.SettingsTheme switch
        {
            SettingsThemeMode.Light => LightTheme,
            SettingsThemeMode.System => SystemTheme,
            _ => DarkTheme
        };
        themeButton.IsChecked = true;
        SizeSlider.Value = pet.SizePercent;
        SizeValue.Text = $"{pet.SizePercent}%";
        VisibilityButton.Content = pet.IsVisible ? "Ẩn pet" : "Hiện pet";
        PauseButton.Content = pet.IsPaused ? "Chạy tiếp" : "Tạm dừng";
        ScreenButton.IsEnabled = Forms.Screen.AllScreens.Length > 1;
        StatusText.Text = pet.IsVisible
            ? (pet.IsPaused ? "Pet đang tạm dừng" : "Pet đang hiện trên desktop")
            : "Pet đang ẩn";
        refreshing = false;
    }

    private void ChangeTheme(object sender, RoutedEventArgs e)
    {
        if (refreshing || sender is not RadioButton { Tag: string value } ||
            !Enum.TryParse(value, out SettingsThemeMode theme) || theme == pet.SettingsTheme)
            return;
        pet.SettingsTheme = theme;
        appearance.Apply(theme);
        QueueSave();
    }

    private void ChangeSize(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (refreshing || SizeValue is null || !IsLoaded)
            return;
        pet.SetPetSize((int)Math.Round(e.NewValue));
        SizeValue.Text = $"{pet.SizePercent}%";
        QueueSave();
    }

    private void ResetSize(object sender, RoutedEventArgs e) => SizeSlider.Value = PetWindow.DefaultSizePercent;

    private void ToggleVisibility(object sender, RoutedEventArgs e)
    {
        pet.SetPetVisible(!pet.IsVisible);
        Refresh();
    }

    private void TogglePause(object sender, RoutedEventArgs e)
    {
        pet.SetPaused(!pet.IsPaused);
        Refresh();
    }

    private void NextScreen(object sender, RoutedEventArgs e)
    {
        RevealPet();
        pet.MoveToNextScreen();
        Refresh();
    }

    private void CloseSettings(object sender, RoutedEventArgs e) => Close();

    private void OpenGitHub(object sender, RequestNavigateEventArgs e)
    {
        e.Handled = true;
        try
        {
            using var browser = Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
        }
        catch (Win32Exception error)
        {
            Trace.TraceWarning($"Miu could not open GitHub: {error.Message}");
            MessageBox.Show(this, $"Windows chưa mở được trình duyệt. Bạn có thể truy cập {e.Uri.AbsoluteUri}.",
                "Miu Desktop", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void RevealPet()
    {
        if (!pet.IsVisible)
            pet.SetPetVisible(true);
    }

    private void QueueSave()
    {
        saveTimer.Stop();
        saveTimer.Start();
    }

    private void SavePending()
    {
        if (!saveTimer.IsEnabled)
            return;
        saveTimer.Stop();
        SaveStatus.Text = store.Save(PetPreferences.Capture(pet))
            ? "Các tùy chọn được tự lưu."
            : "Đã áp dụng thay đổi. Windows chưa lưu được cài đặt.";
    }
}
