using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace MiuDesktop;

internal partial class SleepRecoveryDialog : Window
{
    private static readonly CultureInfo Vietnamese = CultureInfo.GetCultureInfo("vi-VN");
    private readonly PetWindow pet;
    private readonly DispatcherTimer previewTimer = new() { Interval = TimeSpan.FromMilliseconds(300) };

    public double? Recovery { get; private set; }

    public SleepRecoveryDialog(PetWindow pet)
    {
        this.pet = pet;
        InitializeComponent();
        _ = new SettingsAppearance(this, pet.SettingsTheme);
        previewTimer.Tick += (_, _) => UpdatePreview();
        Loaded += (_, _) =>
        {
            UpdatePreview();
            RecoveryInput.Focus();
            previewTimer.Start();
        };
        Closed += (_, _) => previewTimer.Stop();
    }

    private void RecoveryChanged(object sender, TextChangedEventArgs e)
    {
        if (IsLoaded)
            UpdatePreview();
    }

    private void UpdatePreview()
    {
        double energy = pet.Vitals.Energy;
        bool valid = TryReadRecovery(out double? recovery);
        ConfirmSleep.IsEnabled = valid;
        ValidationMessage.Visibility = valid ? Visibility.Collapsed : Visibility.Visible;
        ValidationMessage.Text = valid ? "" : "Nhập số điểm lớn hơn 0 và tối đa 100.";
        CurrentEnergy.Text = $"Thể lực hiện tại {FormatEnergy(energy)}";
        SleepEstimate.Visibility = valid ? Visibility.Visible : Visibility.Collapsed;
        if (!valid)
        {
            TargetEnergy.Text = "";
            return;
        }

        double target = GeminiNeeds.GetManualSleepTarget(energy, recovery);
        double seconds = GeminiNeeds.GetSleepRecoverySeconds(energy, target);
        TargetEnergy.Text = $"Tự tỉnh ở {FormatEnergy(target)} thể lực";
        SleepEstimate.Text = $"Ngủ khoảng {FormatDuration(seconds)}";
    }

    private void Confirm(object sender, RoutedEventArgs e)
    {
        if (!TryReadRecovery(out double? recovery))
            return;
        Recovery = recovery;
        DialogResult = true;
    }

    private bool TryReadRecovery(out double? recovery)
    {
        recovery = null;
        string text = RecoveryInput.Text.Trim();
        if (text.Length == 0)
            return true;

        const NumberStyles style = NumberStyles.AllowDecimalPoint;
        if ((!double.TryParse(text, style, Vietnamese, out double points) &&
            !double.TryParse(text, style, CultureInfo.InvariantCulture, out points)) ||
            points is not (> 0 and <= 100))
            return false;

        recovery = points / 100;
        return true;
    }

    internal static string FormatEnergy(double energy) => (energy * 100).ToString("0.##", Vietnamese) + "%";

    internal static string FormatDuration(double seconds)
    {
        int total = seconds > 0 ? Math.Max(1, (int)Math.Round(seconds)) : 0;
        int minutes = Math.DivRem(total, 60, out int remainder);
        if (minutes == 0)
            return $"{remainder} giây";
        return remainder == 0 ? $"{minutes} phút" : $"{minutes} phút {remainder} giây";
    }
}
