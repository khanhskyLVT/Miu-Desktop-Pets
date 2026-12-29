using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Media.Imaging;

namespace MiuDesktop;

internal sealed class Sprites
{
    public const int CellWidth = 192;
    public const int CellHeight = 208;
    public const int GeneratedColumns = 24;
    public const int GeneratedRunFrames = 18;
    public const int GeneratedJumpFrames = 16;

    private readonly Dictionary<PetPose, (CroppedBitmap[] Frames, int[] Milliseconds)> states = new();
    private readonly int frameWidth;
    private readonly int frameHeight;

    public Sprites(PetSkin skin)
    {
        frameWidth=CellWidth*skin.Density;
        frameHeight=CellHeight*skin.Density;
        Populate(skin,MotionAtlas(skin),DailyAtlas(skin));
    }

    private static BitmapSource MotionAtlas(PetSkin skin)=>LoadSkinSheet(skin,skin.MotionResource,
        (skin.Generated2D?GeneratedColumns:8)*CellWidth*skin.Density,skin.MotionRows*CellHeight*skin.Density);
    private static BitmapSource DailyAtlas(PetSkin skin)=>LoadSkinSheet(skin,skin.ActivityResource,
        (skin.Generated2D?GeneratedColumns:5)*CellWidth*skin.Density,
        (skin.Generated2D?1:PetActivity.All.Length)*CellHeight*skin.Density);

    internal Sprites(PetSkin skin, BitmapSource standard, BitmapSource activities)
    {
        frameWidth = CellWidth * skin.Density;
        frameHeight = CellHeight * skin.Density;
        Populate(skin,standard,activities);
    }

    private void Populate(PetSkin skin, BitmapSource standard, BitmapSource activities)
    {
        if (skin.Generated2D)
        {
            Add(standard, 0, PetPose.Idle, SpreadTime(1000, GeneratedColumns));
            Add(standard, 1, PetPose.RunRight, SpreadTime(750, GeneratedRunFrames));
            Add(standard, 2, PetPose.RunLeft, SpreadTime(750, GeneratedRunFrames));
            Add(standard, 4, PetPose.Jump, SpreadTime((int)(1000 * PetMotion.JumpDuration), GeneratedJumpFrames));
            Add(activities, 0, PetPose.Reading, SpreadTime((int)(1000 * PetActivity.ReadingOnly[0].Duration), GeneratedColumns));
            return;
        }
        Add(standard, 0, PetPose.Idle, [280, 110, 110, 140, 140, 320]);
        Add(standard, 1, PetPose.RunRight, [90, 90, 90, 90, 90, 90, 90, 90]);
        Add(standard, 2, PetPose.RunLeft, [90, 90, 90, 90, 90, 90, 90, 90]);
        Add(standard, 4, PetPose.Jump, [140, 125, 145, 125, 145]);

        for (int row = 0; row < PetActivity.All.Length; row++)
        {
            var activity = PetActivity.All[row];
            Add(activities, row, activity.Pose, activity.FrameMilliseconds);
        }
    }

    private static int[] SpreadTime(int milliseconds, int frames) => Enumerable.Range(0, frames)
        .Select(frame => milliseconds * (frame + 1) / frames - milliseconds * frame / frames).ToArray();

    private static BitmapSource LoadSkinSheet(PetSkin skin, string source, int width, int height)
    {
        if (!skin.ImportedId.HasValue)
            return LoadSheet(source, width, height);

        var image = LoadImportedPng(source);
        if (image.PixelWidth != width || image.PixelHeight != height)
            throw new InvalidDataException($"Ảnh {Path.GetFileName(source)} phải có kích thước {width} × {height} px.");
        return image;
    }

    internal static BitmapSource LoadImportedPng(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            var decoder = new PngBitmapDecoder(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            var frame = decoder.Frames[0];
            frame.Freeze();
            return frame;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or FormatException or NotSupportedException)
        {
            throw new InvalidDataException($"Không đọc được ảnh PNG {Path.GetFileName(path)}.", error);
        }
    }

    internal static BitmapImage LoadSheet(string resource, int width, int height)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"Thiếu bộ ảnh động của Miu ({resource}).");
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.StreamSource = stream;
        image.EndInit();
        image.Freeze();
        if (image.PixelWidth != width || image.PixelHeight != height)
            throw new InvalidOperationException($"Bộ ảnh động của Miu có kích thước không hợp lệ ({resource}).");
        return image;
    }

    private void Add(BitmapSource image, int row, PetPose pose, int[] milliseconds)
    {
        var frames = new CroppedBitmap[milliseconds.Length];
        for (int index = 0; index < frames.Length; index++)
        {
            frames[index] = new CroppedBitmap(image, new Int32Rect(
                index * frameWidth, row * frameHeight, frameWidth, frameHeight));
            frames[index].Freeze();
        }
        states.Add(pose, (frames, milliseconds));
    }

    internal CroppedBitmap Preview => Frame(PetPose.Idle,0);

    public CroppedBitmap Frame(PetPose pose, double elapsed)
    {
        var (frames, durations) = states[pose];
        int total = 0;
        foreach (int duration in durations)
            total += duration;

        int time = (int)(elapsed * 1000 % total);
        for (int index = 0; index < frames.Length - 1; index++)
        {
            if (time < durations[index])
                return frames[index];
            time -= durations[index];
        }
        return frames[^1];
    }
}
