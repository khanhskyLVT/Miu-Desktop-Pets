using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media.Imaging;

namespace MiuDesktop;

internal static class GeminiClips
{
    public const int FramesPerSecond = 24;
    private const int Columns = 8;
    private const int Capacity = 3;
    private static readonly LinkedList<Clip> cache = new();
    // The UI thread owns both the LRU and this single look-ahead slot.
    // The worker decodes a private sheet and only returns frozen frames.
    private static (string Name, Task<Clip> Decode)? upcoming;

    public static void Prepare(string prefix, string name, int count)
    {
        string resource = prefix + name + ".png";
        if (upcoming is { } pending && (pending.Name == resource || !pending.Decode.IsCompleted))
            return;
        foreach (var clip in cache)
            if (clip.Name == resource) return;
        upcoming = (resource, Task.Run(() => new Clip(resource, count)));
    }

    public static CroppedBitmap Frame(string name, int frames, double seconds, bool loop = false,
        string prefix = "Miu.Gemini.Clips.")
    {
        string resource = prefix + name + ".png";
        LinkedListNode<Clip>? node = cache.First;
        while (node is not null && node.Value.Name != resource)
            node = node.Next;
        Clip clip;
        if (node is null)
        {
            if (upcoming is { } pending && pending.Name == resource)
            {
                upcoming = null;
                clip = pending.Decode.GetAwaiter().GetResult();
            }
            else
                clip = new Clip(resource, frames);
            if (cache.Count == Capacity)
                cache.RemoveLast();
        }
        else
        {
            clip = node.Value;
            cache.Remove(node);
        }
        cache.AddFirst(clip);
        int index = Math.Max(0, (int)(seconds * FramesPerSecond + 0.0001));
        return clip.Frames[loop ? index % frames : Math.Min(frames - 1, index)];
    }

    private sealed class Clip
    {
        public string Name { get; }
        public CroppedBitmap[] Frames { get; }

        public Clip(string name, int count)
        {
            Name = name;
            const int width = Sprites.CellWidth * 2, height = Sprites.CellHeight * 2;
            var atlas = Sprites.LoadSheet(name, width * Columns, height * ((count + Columns - 1) / Columns));
            Frames = new CroppedBitmap[count];
            for (int index = 0; index < count; index++)
            {
                var frame = new CroppedBitmap(atlas, new Int32Rect(
                    index % Columns * width, index / Columns * height, width, height));
                frame.Freeze();
                Frames[index] = frame;
            }
        }
    }
}
