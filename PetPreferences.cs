using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MiuDesktop;

internal sealed record PetPreferences(
    string Skin = PetSkin.GeminiName,
    int SizePercent = PetWindow.DefaultSizePercent,
    bool FollowPointer = true,
    bool PlayWithNearbyPointer = true,
    bool AutoPerch = false,
    bool TypingReaction = false,
    bool Reminders = true,
    bool DanceToAudio = false,
    bool LiveIdleRig = true,
    GeminiProgress? GeminiProgress = null,
    DateTimeOffset? EyeRestDueUtc = null,
    SettingsThemeMode Theme = SettingsThemeMode.Dark,
    Guid? ImportedSkinId = null,
    bool UseGemmaCubism = true)
{
    [JsonIgnore]
    public PetSkin SelectedSkin => Skin == "Hồ Ly" ? PetSkin.Miu :
        PetSkin.All.FirstOrDefault(skin => skin.Name == Skin) ?? PetSkin.Gemini;

    public PetSkin ResolveSkin(System.Collections.Generic.IReadOnlyList<PetSkin> imported) =>
        ImportedSkinId is { } id ? imported.FirstOrDefault(skin => skin.ImportedId == id) ?? PetSkin.Gemini : SelectedSkin;

    public void Apply(PetWindow pet, PetSkin? skin = null)
    {
        pet.UseGemmaCubism = UseGemmaCubism && GemmaCubism.CoreAvailable;
        pet.ChangeSkin(skin ?? SelectedSkin);
        pet.SetPetSize(SizePercent);
        pet.FollowPointer = FollowPointer;
        pet.ChasePointer = PlayWithNearbyPointer;
        pet.AutoPerch = AutoPerch;
        pet.TypingReaction = TypingReaction;
        pet.RestoreEyeRestSchedule(EyeRestDueUtc);
        pet.Reminders = Reminders;
        pet.DanceToAudio = DanceToAudio;
        pet.LiveIdleRig = LiveIdleRig;
        pet.SettingsTheme = Enum.IsDefined(Theme) ? Theme : SettingsThemeMode.Dark;
        if (GeminiProgress is { } progress)
            pet.RestoreGeminiProgress(progress);
    }

    public static PetPreferences Capture(PetWindow pet) => new(
        pet.Skin.Name, pet.SizePercent, pet.FollowPointer, pet.ChasePointer, pet.AutoPerch,
        pet.TypingReaction, pet.Reminders, pet.DanceToAudio, pet.LiveIdleRig, pet.CaptureGeminiProgress(), pet.EyeRestDueUtc,
        pet.SettingsTheme, pet.Skin.ImportedId, !GemmaCubism.CoreAvailable || pet.UseGemmaCubism);
}

internal sealed class PetPreferencesStore(string path)
{
    public ImportedSkinStore ImportedSkins { get; } = new(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!, "skins"));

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
