using System;
using System.Collections.Generic;
using System.Reflection;
using System.Windows;
using System.Windows.Media.Imaging;

namespace MiuDesktop;

internal sealed class Sprites
{
    public const int CellWidth = 192;
    public const int CellHeight = 208;

    private readonly Dictionary<PetPose, (CroppedBitmap[] Frames, int[] Milliseconds)> states = new();

    public Sprites()
    {
        var standard = LoadSheet("Miu.Spritesheet.png", 8 * CellWidth, 11 * CellHeight);
        Add(standard, 0, PetPose.Idle, [280, 110, 110, 140, 140, 320]);
        Add(standard, 1, PetPose.RunRight, [90, 90, 90, 90, 90, 90, 90, 90]);
        Add(standard, 2, PetPose.RunLeft, [90, 90, 90, 90, 90, 90, 90, 90]);
        Add(standard, 4, PetPose.Jump, [140, 125, 145, 125, 145]);

        var activities = LoadSheet("Miu.Activities.png", 5 * CellWidth, PetActivity.All.Length * CellHeight);
        for (int row = 0; row < PetActivity.All.Length; row++)
        {
            var activity = PetActivity.All[row];
            Add(activities, row, activity.Pose, activity.FrameMilliseconds);
        }
    }

    private static BitmapImage LoadSheet(string resource, int width, int height)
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
                index * CellWidth, row * CellHeight, CellWidth, CellHeight));
            frames[index].Freeze();
        }
        states.Add(pose, (frames, milliseconds));
    }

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
