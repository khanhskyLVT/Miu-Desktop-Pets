using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.Json;

namespace MiuDesktop;

internal sealed class ImportedSkinStore(string root)
{
    private const string MotionFile = "motion.png";
    private const string ActivityFile = "activities.png";
    private const string ManifestFile = "skin.json";
    public const int MaxNameLength = 64;

    private sealed record Manifest(string Name, int MotionRows, int Density, bool Generated2D = false)
    {
        public bool IsValid => Name is { Length: > 0 and <= MaxNameLength } &&
            (Generated2D ? MotionRows == 5 && Density == 1 : MotionRows is 5 or 11 && Density is 1 or 2);

        public PetSkin ToSkin(string folder, Guid id) => new(Name, Path.Combine(folder, MotionFile),
            MotionRows, Path.Combine(folder, ActivityFile), Density, id, Generated2D);
    }

    public IReadOnlyList<PetSkin> Load()
    {
        var skins = new List<PetSkin>();
        if (!Directory.Exists(root))
            return skins;

        try
        {
            foreach (string folder in Directory.EnumerateDirectories(root))
            {
                if (!Guid.TryParseExact(Path.GetFileName(folder), "N", out Guid id))
                    continue;

                try
                {
                    var manifest = JsonSerializer.Deserialize<Manifest>(File.ReadAllText(Path.Combine(folder, ManifestFile)));
                    if (manifest?.IsValid != true)
                        continue;
                    var skin = manifest.ToSkin(folder, id);
                    if (File.Exists(skin.MotionResource) && File.Exists(skin.ActivityResource))
                        skins.Add(skin);
                }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
                {
                    Trace.TraceWarning($"Miu could not read a skin: {error.Message}");
                }
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Trace.TraceWarning($"Miu could not list imported skins: {error.Message}");
        }

        skins.Sort((a, b) => StringComparer.CurrentCultureIgnoreCase.Compare(a.Name, b.Name));
        return skins;
    }

    public (PetSkin Skin, Sprites Frames) Import(string name, string motionPath, string activityPath)
    {
        name = name.Trim();
        if (name.Length is 0 or > MaxNameLength)
            throw new InvalidDataException($"Tên skin cần từ 1 đến {MaxNameLength} ký tự.");

        var id = Guid.NewGuid();
        string folder = Path.Combine(root, id.ToString("N"));
        string staging = folder + ".importing";
        Directory.CreateDirectory(staging);
        try
        {
            string motionCopy = Path.Combine(staging, MotionFile);
            string activityCopy = Path.Combine(staging, ActivityFile);
            File.Copy(motionPath, motionCopy);
            File.Copy(activityPath, activityCopy);
            var motion = Sprites.LoadImportedPng(motionCopy);
            int columnsWidth = 8 * Sprites.CellWidth;
            int density = motion.PixelWidth / columnsWidth;
            int rowHeight = Sprites.CellHeight * density;
            if (density is not (1 or 2) || motion.PixelWidth != columnsWidth * density ||
                motion.PixelHeight % rowHeight != 0 || motion.PixelHeight / rowHeight is not (5 or 11))
            {
                throw new InvalidDataException("Ảnh di chuyển cần 8 cột và 5 hoặc 11 hàng, với ô 192 × 208 hoặc 384 × 416 px.");
            }

            int activityWidth = 5 * Sprites.CellWidth * density;
            int activityHeight = PetActivity.All.Length * rowHeight;
            var activities = Sprites.LoadImportedPng(activityCopy);
            if (activities.PixelWidth != activityWidth || activities.PixelHeight != activityHeight)
            {
                throw new InvalidDataException(
                    $"Ảnh hoạt động cần {activityWidth} × {activityHeight} px để dùng cùng kích thước ô với ảnh di chuyển.");
            }

            var manifest = new Manifest(name, motion.PixelHeight / rowHeight, density);
            var skin = manifest.ToSkin(folder, id);
            var frames = new Sprites(skin, motion, activities);
            File.WriteAllText(Path.Combine(staging, ManifestFile), JsonSerializer.Serialize(manifest));
            Directory.Move(staging, folder);
            return (skin, frames);
        }
        finally
        {
            if (Directory.Exists(staging))
            {
                try
                {
                    Directory.Delete(staging, recursive: true);
                }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException)
                {
                    Trace.TraceWarning($"Miu could not remove an incomplete skin import: {error.Message}");
                }
            }
        }
    }
}
