using System;
using System.Diagnostics;
using System.IO;
using System.Text.Json;

namespace MiuDesktop;

internal sealed record PetPreferences(
    int SizePercent = PetWindow.DefaultSizePercent,
    SettingsThemeMode Theme = SettingsThemeMode.Dark)
{
    public void Apply(PetWindow pet)
    {
        pet.SetPetSize(SizePercent);
        pet.SettingsTheme = Enum.IsDefined(Theme) ? Theme : SettingsThemeMode.Dark;
    }

    public static PetPreferences Capture(PetWindow pet) => new(pet.SizePercent, pet.SettingsTheme);
}

internal sealed class PetPreferencesStore(string path)
{
    public PetPreferencesStore() : this(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MiuDesktopPublic", "settings.json"))
    {
    }

    public PetPreferences Load()
    {
        try
        {
            return JsonSerializer.Deserialize<PetPreferences>(File.ReadAllText(path)) ?? new PetPreferences();
        }
        catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException)
        {
            return new PetPreferences();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            Trace.TraceWarning($"Miu could not read settings: {error.Message}");
            return new PetPreferences();
        }
    }

    public bool Save(PetPreferences preferences)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            string temporary = path + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(preferences));
            File.Move(temporary, path, overwrite: true);
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Trace.TraceWarning($"Miu could not save settings: {error.Message}");
            return false;
        }
    }
}
