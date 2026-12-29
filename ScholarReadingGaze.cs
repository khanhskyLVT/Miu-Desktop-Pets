using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MiuDesktop;

internal sealed class ScholarReadingGaze(bool deepSeek = false, bool dragon = false, bool gemma = false)
{
    private const int Width = GeminiIdleRig.Width;
    private const int Height = GeminiIdleRig.Height;
    private readonly Int32Rect Eyes = new(180, 168, 48, 13);
    private readonly uint[] pixels = new uint[Width * Height];
    private readonly uint[] eyePixels = new uint[48 * 13];
    private readonly WriteableBitmap canvas = new(Width, Height, 96, 96, PixelFormats.Pbgra32, null);
    private BitmapSource? source;
    private ImageSource? displayedFrame;
    private Vector gaze;
    private double pout;
    private double previousTime = double.NaN, nextUpdate;

    public ImageSource Frame(BitmapSource drawnFrame, double now, Vector target, bool sulking)
    {
        bool newPose = !ReferenceEquals(source, drawnFrame);
        if (!newPose && displayedFrame is not null && now < nextUpdate)
            return displayedFrame;
        nextUpdate = now + 1.0 / 30;
        double delta = double.IsNaN(previousTime) ? 1.0 / 30 : Math.Clamp(now - previousTime, 0, .10);
        previousTime = now;
        var previousGaze = gaze;
        double priorPout = pout;
        gaze += (target - gaze) * (1 - Math.Exp(-delta * 13));
        pout += ((sulking ? 1 : 0) - pout) * (1 - Math.Exp(-delta * 10));
        if (gaze.LengthSquared < .0001 && target.LengthSquared == 0)
            gaze = default;
        if (pout < .01 && !sulking)
            pout = 0;
        if (gaze.LengthSquared == 0 && pout == 0)
            return displayedFrame = drawnFrame;

        if (newPose)
        {
            var converted = drawnFrame.Format == PixelFormats.Pbgra32 ? drawnFrame :
                new FormatConvertedBitmap(drawnFrame, PixelFormats.Pbgra32, null, 0);
            converted.CopyPixels(pixels, Width * 4, 0);
            canvas.WritePixels(new Int32Rect(0, 0, Width, Height), pixels, Width * 4, 0);
            source = drawnFrame;
        }
        else if (!ReferenceEquals(displayedFrame, drawnFrame) && displayedFrame is { } ready &&
            (gaze - previousGaze).LengthSquared < .000001 && Math.Abs(pout - priorPout) < .0005)
            return ready;

        for (int y = Eyes.Y; y < Eyes.Y + Eyes.Height; y++)
            for (int x = Eyes.X; x < Eyes.X + Eyes.Width; x++)
                eyePixels[(y - Eyes.Y) * Eyes.Width + x - Eyes.X] = IrisPixel(x, y);
        canvas.WritePixels(Eyes, eyePixels, Eyes.Width * 4, 0);
        return displayedFrame = pout > 0 ? GeminiWakeExpression.Face(canvas, scholar: !dragon,
            angry: false, expression: pout, gazeX: 0, reading: true, deepSeek: deepSeek, gemma: gemma) : canvas;
    }

    public void Suspend()
    {
        previousTime = double.NaN;
        nextUpdate = 0;
        gaze = default;
        pout = 0;
        displayedFrame = null;
    }

    private uint IrisPixel(int x, int y)
    {
        // Each book clip has a fixed eye line through the entire page turn.
        double center = gemma ? (x < 204 ? 194 : 214) : dragon ? (x < 208 ? 197.1 : 219.6) : deepSeek ? (x < 204 ? 190.4 : 217.6) : (x < 204 ? 192.2 : 215.7);
        double line = gemma ? (x < 204 ? 174.8 : 170.8) : 173;
        double edge = Ease(((deepSeek ? 8.2 : 7.2) - Math.Abs(x - center)) / 3.8) *
            Ease((y - line + 3.4) / 2.0) * Ease(((deepSeek ? 6.4 : 5.4) + line - y) / 2.2);
        double sx = x - gaze.X * 2.2 * edge;
        double sy = y + ((y - line) * pout * .30 - gaze.Y * 1.15) * edge;
        int ix = (int)sx, iy = (int)sy;
        int index = iy * Width + ix;
        return GeminiIdleRig.Mix(GeminiIdleRig.Mix(pixels[index], pixels[index + 1], sx - ix),
            GeminiIdleRig.Mix(pixels[index + Width], pixels[index + Width + 1], sx - ix), sy - iy);
    }

    private static double Ease(double value)
    {
        double t = Math.Clamp(value, 0, 1);
        return t * t * (3 - 2 * t);
    }
}
