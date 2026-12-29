using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace MiuDesktop;

internal partial class SettingsWindow : Window
{
    private static readonly (string Name, GeminiAction Action)[] SpecialActivities =
    [
        ("Đi bộ", GeminiAction.Walk), ("Chạy nhanh", GeminiAction.Dash),
        ("Nhảy", GeminiAction.Jump), ("Bay lơ lửng", GeminiAction.Glide),
        ("Ngồi mép cửa sổ", GeminiAction.Perch), ("Tựa mép màn hình", GeminiAction.Lean),
        ("Leo cạnh màn hình", GeminiAction.Climb), ("Leo cạnh cửa sổ đang mở", GeminiAction.WindowClimb),
        ("Đu trần", GeminiAction.Ceiling), ("Nhìn lén", GeminiAction.Peek),
        ("Trượt xuống", GeminiAction.Slide), ("Vẫy tay", GeminiAction.Wave),
        ("Vuốt tóc", GeminiAction.Groom), ("Vươn vai", GeminiAction.Stretch),
        ("Ngáp", GeminiAction.Yawn), ("Nhìn quanh", GeminiAction.Look),
        ("Hắt hơi", GeminiAction.Sneeze), ("Nghịch nơ đuôi", GeminiAction.Ribbon),
        ("Triệu hồi sao", GeminiAction.Magic), ("Chơi quả cầu sao", GeminiAction.Orb),
        ("Phân thân", GeminiAction.Clone)
    ];

    private readonly PetWindow pet;
    private readonly PetPreferencesStore store;
    private readonly DispatcherTimer saveTimer;
    private readonly DispatcherTimer vitalsTimer;
    private readonly SettingsAppearance appearance;
    private readonly ObservableCollection<PetSkin> skins;
    private bool refreshing;
    private bool closed;
    private bool wasGoingToSleep;
    private PetSkin? previewSkin;
    private Button? ribbonButton;
    private Button? walkButton;

    public SettingsWindow(PetWindow pet, PetPreferencesStore store)
    {
        this.pet = pet;
        this.store = store;
        saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) };
        saveTimer.Tick += (_, _) => SavePending();
        vitalsTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        vitalsTimer.Tick += (_, _) => RefreshVitals();
        InitializeComponent();
        appearance = new SettingsAppearance(this, pet.SettingsTheme);

        SizeSlider.Minimum = PetWindow.MinimumSizePercent;
        SizeSlider.Maximum = PetWindow.MaximumSizePercent;
        skins = new ObservableCollection<PetSkin>(PetSkin.All.Concat(store.ImportedSkins.Load()));
        SkinChoice.ItemsSource = skins;
        foreach (var activity in PetActivity.All)
            AddActivity(DailyActions, activity.Name, () => RunDailyActivity(activity)).Tag = activity;
        foreach (var (name, action) in SpecialActivities)
        {
            var button = AddActivity(SpecialActions, name, () =>
            {
                if (!pet.PlayGemini(action))
                    ShowActivityBlock();
            });
            if (action == GeminiAction.Ribbon)
                ribbonButton = button;
            if (action == GeminiAction.Walk)
                walkButton = button;
        }

        Connect(FollowPointer, value => pet.FollowPointer = value);
        Connect(LiveIdleRig, value => pet.LiveIdleRig = value);
        Connect(GemmaCubismMode, value => { pet.UseGemmaCubism = value; LiveIdleRig.IsEnabled = !value || pet.CubismFailed; });
        Connect(ChasePointer, value => pet.ChasePointer = value);
        Connect(AutoPerch, value => pet.AutoPerch = value);
        Connect(TypingReaction, value => pet.TypingReaction = value);
        Connect(Reminders, value => pet.Reminders = value);
        Connect(DanceToAudio, value => pet.DanceToAudio = value);
        Activated += (_, _) => Refresh();
        IsVisibleChanged += (_, _) => vitalsTimer.IsEnabled = IsVisible;
        Closed += (_, _) =>
        {
            closed = true;
            vitalsTimer.Stop();
            SavePending();
        };
        Refresh();
    }

    private const string SleepMessage = "Pet đang ngủ. Dùng nút Đánh thức hoặc bấm nhanh 3 lần vào pet.";
    private static string DeepSleepMessage =>
        $"Pet đang ngủ sâu. Nút Đánh thức mở từ 15%, bấm chuột để đánh thức mở từ {GeminiNeeds.DeepSleepWakeAt:P0}.";
    private const string WakingMessage = "Pet đang tỉnh dậy.";
    private const string GoingToSleepMessage = "Pet đang về góc phải để ngủ.";
    private const string StayAwakeMessage = "Pet sẽ tự ngủ lại khi thể lực xuống dưới 15%.";
    private const string EatingMessage = "Pet đang ăn bánh. Hãy chờ em ấy ăn xong.";
    private const string DrinkingMessage = "Pet đang uống trà. Hãy chờ em ấy uống xong.";

    private string? CurrentActivityBlock => pet.GeminiSleepProtected ? DeepSleepMessage : pet.GeminiSleeping ? SleepMessage :
        pet.GeminiGoingToSleep ? GoingToSleepMessage : pet.GeminiWaking ? WakingMessage :
        pet.GeminiMeal switch
        {
            PetPose.Eating => EatingMessage,
            PetPose.Tea => DrinkingMessage,
            _ => null
        };

    private void ShowActivityBlock() => StatusText.Text = CurrentActivityBlock ??
        "Mở một cửa sổ ứng dụng không phóng to trên màn hình của pet, rồi thử lại.";

    private void RunDailyActivity(PetActivity activity)
    {
        double? recovery = null;
        if (activity.Pose == PetPose.Sleeping && pet.Skin.UsesGeminiBehavior)
        {
            if (CurrentActivityBlock is { } block)
            {
                StatusText.Text = block;
                return;
            }
            var dialog = new SleepRecoveryDialog(pet) { Owner = this };
            if (dialog.ShowDialog() != true)
                return;
            recovery = dialog.Recovery;
        }

        if (!pet.ShowActivity(activity, recovery))
            ShowActivityBlock();
        else if (pet.GeminiGoingToSleep || pet.ManualSleepTarget.HasValue)
            QueueSave();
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
        SkinChoice.SelectedItem = pet.Skin;
        SizeSlider.Maximum = pet.SizeLimit;
        SizeLimitText.Text = $"{pet.SizeLimit}%";
        SizeSlider.Value = pet.SizePercent;
        SizeValue.Text = $"{pet.SizePercent}%";
        VisibilityButton.Content = pet.IsVisible ? "Ẩn pet" : "Hiện pet";
        PauseButton.Content = pet.IsPaused ? "Chạy tiếp" : "Tạm dừng";
        ScreenButton.IsEnabled = Forms.Screen.AllScreens.Length > 1;
        StatusText.Text = pet.IsVisible ? (pet.IsPaused ? "Pet đang tạm dừng" : "Pet đang hiện trên desktop") : "Pet đang ẩn";

        if (previewSkin != pet.Skin)
        {
            previewSkin = pet.Skin;
            Preview.Source = pet.PreviewFrame;
        }

        bool gemini = pet.Skin.UsesGeminiBehavior;
        foreach (Button button in DailyActions.Children)
            if (button.Tag is PetActivity activity)
                button.Visibility = pet.Skin.Supports(activity) ? Visibility.Visible : Visibility.Collapsed;
        GeminiOptions.IsEnabled = gemini;
        DailyActions.IsEnabled = true;
        SpecialActions.IsEnabled = gemini;
        if (ribbonButton is not null)
            ribbonButton.Visibility = pet.Skin.HasTailRibbon ? Visibility.Visible : Visibility.Collapsed;
        if (walkButton is not null)
            walkButton.Visibility = pet.Skin.HasWalk ? Visibility.Visible : Visibility.Collapsed;
        OptionsNotice.Visibility = ActionsNotice.Visibility = gemini ? Visibility.Collapsed : Visibility.Visible;
        FollowPointer.IsChecked = pet.FollowPointer;
        LiveIdleRig.IsChecked = pet.LiveIdleRig;
        GemmaCubismMode.Visibility = pet.Skin.UsesGeminiBehavior ? Visibility.Visible : Visibility.Collapsed;
        GemmaCubismMode.IsEnabled = GemmaCubism.CoreAvailable;
        GemmaCubismMode.IsChecked = pet.UseGemmaCubism;
        LiveIdleRig.IsEnabled = !pet.Skin.UsesGeminiBehavior || !pet.UseGemmaCubism || pet.CubismFailed;
        GemmaCubismMode.Content = !GemmaCubism.CoreAvailable ? "Live2D cần Cubism Core · Đang dùng 2D" :
            pet.CubismFailed ? "Live2D không tải được · Đang dùng rig cũ" : "Live2D cho "+pet.Skin.Name.Split('·')[0].Trim();
        ChasePointer.IsChecked = pet.ChasePointer;
        AutoPerch.IsChecked = pet.AutoPerch;
        TypingReaction.IsChecked = pet.TypingReaction;
        Reminders.IsChecked = pet.Reminders;
        DanceToAudio.IsChecked = pet.DanceToAudio;
        VitalsPanel.Visibility = gemini ? Visibility.Visible : Visibility.Collapsed;
        RefreshVitals();
        refreshing = false;
    }

    private void RefreshVitals()
    {
        if (VitalsPanel.Visibility != Visibility.Visible)
            return;
        GeminiVitals vitals = pet.Vitals;
        SetVital(HungerBar, HungerValue, vitals.Hunger);
        SetVital(ThirstBar, ThirstValue, vitals.Thirst);
        SetVital(EnergyBar, EnergyValue, vitals.Energy);
        if (wasGoingToSleep && !pet.GeminiGoingToSleep && pet.ManualSleepTarget.HasValue)
            QueueSave();
        wasGoingToSleep = pet.GeminiGoingToSleep;
        WakeButton.IsEnabled = pet.CanWakeGemini;
        double? seconds = pet.SleepRemainingSeconds;
        SleepCountdown.Visibility = seconds.HasValue ? Visibility.Visible : Visibility.Collapsed;
        if (seconds is { } remaining)
        {
            SleepCountdown.Text = $"Còn {SleepRecoveryDialog.FormatDuration(Math.Ceiling(remaining))}";
            DateTimeOffset now = DateTimeOffset.Now;
            DateTimeOffset wakeAt = now.AddSeconds(remaining).ToLocalTime();
            string time = wakeAt.ToString("HH:mm", CultureInfo.GetCultureInfo("vi-VN"));
            if (wakeAt.Date > now.Date)
                time += " ngày mai";
            WakeClock.Text = pet.GeminiActivityPaused || !pet.IsVisible
                ? $"Nếu chạy tiếp ngay, pet sẽ tỉnh lúc {time}"
                : $"Dự kiến {time}";
        }
        DailyActions.IsEnabled = SpecialActions.IsEnabled = !pet.GeminiSleeping && !pet.GeminiWaking && !pet.GeminiGoingToSleep;
        string? block = CurrentActivityBlock;
        string? status = block;
        if (pet.AutomaticSleepStartEnergy is { } start)
            status = $"Tự ngủ lúc thể lực còn {FormatSleepStart(start)}. {block ?? "Đang hồi thể lực."}";
        else if (pet.ManualSleepTarget is { } target)
            status = $"Đang ngủ theo lệnh. Pet sẽ tự tỉnh khi thể lực đạt {SleepRecoveryDialog.FormatEnergy(target)}.";
        else if (pet.GeminiSleeping)
            status ??= "Đang hồi thể lực. Bạn có thể đánh thức pet.";
        else if (pet.GeminiStaysAwake)
            status ??= StayAwakeMessage;
        VitalsStatus.Text = pet.GeminiActivityPaused ? "Hoạt động đang tạm dừng." :
            status ?? (vitals.Energy < GeminiNeeds.QuietBelow ? "Thể lực thấp. Pet ưu tiên hoạt động nhẹ." :
            $"Khi ít vận động, pet khát sau {GeminiNeeds.MinutesToThirst} phút và đói sau {GeminiNeeds.MinutesToHunger} phút.");
        if (block is null && (StatusText.Text == DeepSleepMessage ||
            StatusText.Text is SleepMessage or WakingMessage or GoingToSleepMessage or EatingMessage or DrinkingMessage))
            StatusText.Text = "Pet có thể tương tác.";
    }

    private static string FormatSleepStart(double start)
    {
        double percent = Math.Floor(start * 1000) / 10;
        return percent.ToString("0.#", CultureInfo.GetCultureInfo("vi-VN")) + "%";
    }

    private static void SetVital(ProgressBar bar, TextBlock label, double value)
    {
        bar.Value = 100 * value;
        label.Text = $"{Math.Floor(bar.Value)}%";
    }

    private void Connect(CheckBox checkBox, Action<bool> update)
    {
        void Apply(object sender, RoutedEventArgs e)
        {
            if (refreshing)
                return;
            update(checkBox.IsChecked == true);
            QueueSave();
        }
        checkBox.Checked += Apply;
        checkBox.Unchecked += Apply;
    }

    private Button AddActivity(Panel panel, string title, Action perform)
    {
        var button = new Button { Content = title, Margin = new Thickness(0, 0, 8, 8) };
        button.Click += (_, _) =>
        {
            RevealPet();
            Refresh();
            perform();
            RefreshVitals();
        };
        panel.Children.Add(button);
        return button;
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

    private async void ChangeSkin(object sender, SelectionChangedEventArgs e)
    {
        if (refreshing || SkinChoice.SelectedItem is not PetSkin skin || skin == pet.Skin)
            return;
        if (!skin.ImportedId.HasValue)
        {
            ApplySkin(skin);
            return;
        }

        SkinChoice.IsEnabled = AddSkinButton.IsEnabled = false;
        try
        {
            var frames = await Task.Run(() => new Sprites(skin));
            if (!closed)
                ApplySkin(skin, frames);
        }
        catch (InvalidDataException error)
        {
            if (!closed)
            {
                Refresh();
                StatusText.Text = error.Message;
            }
        }
        finally
        {
            SkinChoice.IsEnabled = AddSkinButton.IsEnabled = true;
        }
    }

    private void AddSkin(object sender, RoutedEventArgs e)
    {
        var dialog = new ImportSkinDialog(store.ImportedSkins, pet.SettingsTheme, skins.Select(skin => skin.Name))
        {
            Owner = this
        };
        if (dialog.ShowDialog() != true || dialog.Result is not { } imported)
            return;
        skins.Add(imported.Skin);
        ApplySkin(imported.Skin, imported.Frames);
    }

    private void ApplySkin(PetSkin skin, Sprites? frames = null)
    {
        pet.ChangeSkin(skin, frames);
        Refresh();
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

    private void WakePet(object sender, RoutedEventArgs e)
    {
        if (!pet.WakeGemini())
            return;

        RevealPet();
        RefreshVitals();
        QueueSave();
    }

    private void NextScreen(object sender, RoutedEventArgs e)
    {
        RevealPet();
        pet.MoveToNextScreen();
        Refresh();
    }

    private void CloseSettings(object sender, RoutedEventArgs e) => Close();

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
