using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace MiuDesktop;

internal partial class ImportSkinDialog : Window
{
    private readonly ImportedSkinStore store;
    private readonly HashSet<string> existingNames;
    private string? motionPath;
    private string? activityPath;
    private bool importing;

    public (PetSkin Skin, Sprites Frames)? Result { get; private set; }

    public ImportSkinDialog(ImportedSkinStore store, SettingsThemeMode theme, IEnumerable<string> names)
    {
        this.store = store;
        existingNames = new HashSet<string>(names, StringComparer.OrdinalIgnoreCase);
        InitializeComponent();
        SkinName.MaxLength = ImportedSkinStore.MaxNameLength;
        _ = new SettingsAppearance(this, theme);
        Loaded += (_, _) => SkinName.Focus();
        Closing += (_, e) => e.Cancel = importing;
    }

    private void ChooseMotion(object sender, RoutedEventArgs e)
    {
        if (PickPng("Chọn ảnh di chuyển") is not { } path)
            return;
        motionPath = path;
        MotionName.Text = Path.GetFileName(path);
        MotionName.ToolTip = path;
        if (string.IsNullOrWhiteSpace(SkinName.Text))
        {
            string fileName = Path.GetFileNameWithoutExtension(path);
            SkinName.Text = fileName[..Math.Min(fileName.Length, ImportedSkinStore.MaxNameLength)];
        }
        UpdateForm();
    }

    private void ChooseActivities(object sender, RoutedEventArgs e)
    {
        if (PickPng("Chọn ảnh hoạt động") is not { } path)
            return;
        activityPath = path;
        ActivityName.Text = Path.GetFileName(path);
        ActivityName.ToolTip = path;
        UpdateForm();
    }

    private string? PickPng(string title)
    {
        var dialog = new OpenFileDialog { Title = title, Filter = "Ảnh PNG (*.png)|*.png", CheckFileExists = true };
        return dialog.ShowDialog(this) == true ? dialog.FileName : null;
    }

    private void UpdateForm(object sender, TextChangedEventArgs e)
    {
        if (IsLoaded)
            UpdateForm();
    }

    private void UpdateForm()
    {
        ConfirmImport.IsEnabled = !importing && motionPath is not null && activityPath is not null &&
            !string.IsNullOrWhiteSpace(SkinName.Text);
        ImportError.Visibility = Visibility.Collapsed;
    }

    private async void Import(object sender, RoutedEventArgs e)
    {
        if (importing || motionPath is not { } motion || activityPath is not { } activities)
            return;
        string name = SkinName.Text.Trim();
        if (existingNames.Contains(name))
        {
            ShowError("Tên skin này đã có. Hãy chọn tên khác.");
            return;
        }

        importing = true;
        Inputs.IsEnabled = CancelImport.IsEnabled = false;
        ConfirmImport.Content = "Đang nhập…";
        UpdateForm();
        try
        {
            Result = await Task.Run(() => store.Import(name, motion, activities));
        }
        catch (InvalidDataException error)
        {
            ShowError(error.Message);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Trace.TraceWarning($"Miu could not import a skin: {error.Message}");
            ShowError("Windows chưa đọc hoặc lưu được ảnh. Hãy kiểm tra hai file rồi thử lại.");
        }
        finally
        {
            importing = false;
            Inputs.IsEnabled = CancelImport.IsEnabled = ConfirmImport.IsEnabled = true;
            ConfirmImport.Content = "Thêm skin";
        }

        if (Result.HasValue)
            DialogResult = true;
    }

    private void ShowError(string text)
    {
        ImportError.Text = text;
        ImportError.Visibility = Visibility.Visible;
    }
}
