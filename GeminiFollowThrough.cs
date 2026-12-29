using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MiuDesktop;

internal sealed class GeminiFollowThrough
{
    private const int Width = Sprites.CellWidth * 2;
    private const int Height = Sprites.CellHeight * 2;
    private const int Stride = Width * 4;
    // A native rig reads only the two vectors. The per-pixel maps belong
    // to the sprite fallback, which can also be selected after startup.
    private uint[] input = [], output = [];
    private float[] hair = [], ribbons = [], legs = [];
    private WriteableBitmap? bitmap;
    private BitmapSource? previousSource;
    private readonly bool scholar;
    private readonly bool deepSeek;
    private readonly bool gemma;
    private Point? previous;
    private Vector movement, hairOffset, ribbonOffset;
    internal Vector HairOffset => hairOffset;
    internal Vector RibbonOffset => ribbonOffset;
    private bool wasActive;

    public GeminiFollowThrough(bool scholar = false, bool deepSeek = false, bool gemma = false)
    {
        this.scholar = scholar;
        this.deepSeek = deepSeek;
        this.gemma = gemma;
    }

    private WriteableBitmap CreateRaster()
    {
        input=new uint[Width*Height];output=new uint[Width*Height];
        hair=new float[Width*Height];ribbons=new float[Width*Height];legs=new float[Width*Height];
        for (int y = 0; y < Height; y++)
        {
            double v = (double)y / Height;
            for (int x = 0; x < Width; x++)
            {
                double u = (double)x / Width;
                double sides = Ramp((Math.Abs(u - 0.5) - 0.085) / 0.16);
                int index = y * Width + x;
                hair[index] = (float)(sides * Ramp((v - 0.18) / 0.51) *
                    Ramp((0.91 - v) / 0.20));
                double ends = Ramp((Math.Abs(u - 0.5) - 0.064) / 0.16);
                double bands = Math.Max(Bell(v, 0.49, 0.11), 0.75 * Bell(v, 0.83, 0.095));
                double pendant = 0.23 * Bell(u, 0.51, 0.046) * Bell(v, 0.31, 0.08);
                ribbons[index] = (float)(ends * bands + pendant);
                if (gemma)
                {
                    // Her long coat, boots and bow extend past the standard
                    // central strip. Ease displacement to zero at the canvas.
                    float margin=(float)(Ramp(Math.Min(x, Width-1-x)/32d)*
                        Ramp((y-70)/32d)*Ramp((Height-12-y)/32d));
                    hair[index]*=margin;
                    ribbons[index]*=margin;
                }
                legs[index] = (float)(Ramp((v - .50) / .42) * Ramp((.993 - v) / .052) *
                    Ramp((.165 - Math.Abs(u - (scholar ? .51 : .55))) / .085));
            }
        }
        return new WriteableBitmap(Width,Height,96,96,PixelFormats.Pbgra32,null);
    }

    public void Update(Point position, bool active, double seconds, double scale, bool mirrored)
    {
        Vector change = previous is { } last && active && wasActive ? position - last : default;
        previous = position;
        wasActive = active;
        double horizontal = Math.Clamp(change.X / Math.Max(0.012, seconds) / scale, -1200, 1200);
        double vertical = Math.Clamp(change.Y / Math.Max(0.012, seconds) / scale, -1200, 1200);
        movement += (new Vector(mirrored ? -horizontal : horizontal, vertical) - movement) * (1 - Math.Exp(-15 * seconds));
        hairOffset += (new Vector(-movement.X * 0.008, -movement.Y * 0.009) - hairOffset) * (1 - Math.Exp(-9 * seconds));
        ribbonOffset += (new Vector(-movement.X * 0.012, -movement.Y * 0.012) - ribbonOffset) * (1 - Math.Exp(-5 * seconds));
    }

    public void Reset()
    {
        previousSource = null;
        previous = null;
        wasActive = false;
        movement = hairOffset = ribbonOffset = default;
    }

    public ImageSource Apply(BitmapSource source, Vector kneeMotion = default, Point? grip = null,
        GeminiCarryExpression? face = null, double strength = 1)
    {
        if (face is null && (strength <= 0 || hairOffset.LengthSquared + ribbonOffset.LengthSquared + kneeMotion.LengthSquared < 0.8))
            return source;
        bitmap??=CreateRaster();
        if (!ReferenceEquals(previousSource, source))
        {
            BitmapSource premultiplied = source.Format == PixelFormats.Pbgra32 ? source :
                new FormatConvertedBitmap(source, PixelFormats.Pbgra32, null, 0);
            premultiplied.CopyPixels(input, Stride, 0);
            previousSource = source;
        }

        Array.Copy(input, output, input.Length);
        int bottom = grip.HasValue ? Height : Height - 12;
        for (int y = Height / 6; y < bottom; y++)
        {
            for (int x = gemma ? 0 : Width / 8; x < (gemma ? Width : Width * 7 / 8); x++)
            {
                int i = y * Width + x;
                double knees = grip.HasValue ? legs[i] : 0;
                if (hair[i] + ribbons[i] + knees < 0.045)
                    continue;
                double weight = strength;
                if (grip is { } point)
                {
                    double distanceX = x - point.X * Width, distanceY = y - point.Y * Height;
                    weight *= Ramp((distanceX * distanceX + distanceY * distanceY - 144) / 792);
                }
                double sx = x - weight * (hairOffset.X * hair[i] + ribbonOffset.X * ribbons[i] + kneeMotion.X * knees);
                double sy = y - weight * (hairOffset.Y * hair[i] + ribbonOffset.Y * ribbons[i] - kneeMotion.Y * knees);
                int ix = Math.Clamp((int)sx, 0, Width - 2), iy = Math.Clamp((int)sy, 0, Height - 2);
                int fx = Math.Clamp((int)((sx - ix) * 256), 0, 255);
                int fy = Math.Clamp((int)((sy - iy) * 256), 0, 255);
                int pos = iy * Width + ix;
                output[i] = Mix(Mix(input[pos], input[pos + 1], fx),
                    Mix(input[pos + Width], input[pos + Width + 1], fx), fy);
            }
        }
        if (face is { } expression)
            GeminiCarryFace.Paint(output, input, Width, expression, scholar, deepSeek, gemma);
        bitmap.WritePixels(new Int32Rect(0, 0, Width, Height), output, Stride, 0);
        return bitmap;
    }

    private static uint Mix(uint a, uint b, int weight)
    {
        const uint channels = 0x00FF00FF;
        uint q = (uint)weight, p = 256 - q;
        uint even = (((a & channels) * p + (b & channels) * q) >> 8) & channels;
        uint odd = ((((a >> 8) & channels) * p + ((b >> 8) & channels) * q) >> 8) & channels;
        return even | (odd << 8);
    }

    private static double Ramp(double value)
    {
        double x = Math.Clamp(value, 0, 1);
        return x * x * (3 - 2 * x);
    }

    private static double Bell(double v, double center, double width) => Ramp(1 - Math.Abs(v - center) / width);
}
