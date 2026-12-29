using System;

namespace MiuDesktop;

internal static class GeminiCarryFace
{
    private readonly record struct Eye(double X, double Y, double Radius, double Tilt, double Cheek);
    private static readonly Eye nearEye = new(222.4, 71.5, 5.15, -.18, 76.5);
    private static readonly Eye farEye = new(240.7, 70.9, 5.1, .06, 76.1);
    private static readonly Eye scholarNearEye = new(240.7, 70.7, 5.0, -.10, 76.0);
    private static readonly Eye scholarFarEye = new(256.7, 70.5, 4.7, .10, 75.9);

    private static readonly Eye deepSeekNearEye = new(238.3, 71.1, 6.1, -.20, 77);
    private static readonly Eye deepSeekFarEye = new(259.2, 68.3, 5.2, -.15, 74);

    public static void Paint(uint[] pixels, uint[] source, int stride, GeminiCarryExpression face,
        bool scholar = false, bool deepSeek = false, bool gemma = false)
    {
        PaintEye(pixels, source, stride, gemma ? new Eye(277.8, 72.1, 5.6, .12, 77) : deepSeek ? deepSeekNearEye : scholar ? scholarNearEye : nearEye, face);
        PaintEye(pixels, source, stride, gemma ? new Eye(293.8, 73.7, 4.7, -.05, 79) : deepSeek ? deepSeekFarEye : scholar ? scholarFarEye : farEye, face);

        double mouth = Smooth((face.Surprise - .16) / .63);
        if (mouth <= .001 && face.Smile <= .001)
            return;
        int mouthOffset = gemma ? 52 : scholar ? 16 : 0;
        for (int y = 76; y <= 87; y++)
        for (int x = 229 + mouthOffset; x <= 241 + mouthOffset; x++)
        {
            double dx = x - (234.6 + mouthOffset), dy = y - 82;
            double cover = Smooth((5.2 - Math.Abs(dx)) / 1.55) * Smooth((4.6 - Math.Abs(dy)) / 1.4);
            uint skin = Read(source, stride, 234.8 + mouthOffset + dx * .64, 78.2 + dy * .21);
            int index = y * stride + x;
            uint baseColor = Mix(pixels[index], skin, cover * Math.Max(mouth, face.Smile * .73));

            double oval = Math.Sqrt(Math.Pow(dx / (2.2 + mouth * .85), 2) +
                Math.Pow((dy - .34) / (.65 + mouth * 2.25), 2));
            double interior = Smooth((1.16 - oval) / .36) * mouth;
            uint expression = Mix(0xff8e425b, 0xffed889b, Smooth((dy + 1.3) / 4.1));
            double arcHeight = .62 - .10 * dx * dx;
            double smile = Smooth((4.0 - Math.Abs(dx)) / 1.65) *
                Smooth((.82 - Math.Abs(dy - arcHeight)) / .73) * face.Smile * (1 - mouth) * .72;
            pixels[index] = Mix(Mix(baseColor, 0xffae6478, smile), expression, interior);
        }
    }

    private static void PaintEye(uint[] pixels, uint[] source, int stride, Eye eye, GeminiCarryExpression expression)
    {
        double open = Math.Min(1.13, expression.EyeOpen * (1 + .13 * expression.Surprise));
        for (int y = (int)eye.Y - 6; y <= eye.Y + 7; y++)
        for (int x = (int)Math.Floor(eye.X - eye.Radius - 2); x <= eye.X + eye.Radius + 2; x++)
        {
            double dx = x - eye.X;
            double span = Math.Sqrt(Math.Max(0, 1 - Math.Pow(dx / eye.Radius, 2)));
            double middle = eye.Y + eye.Tilt * dx;
            double top = middle - (.48 + 2.55 * span);
            double bottom = middle + (.48 + 2.78 * span);
            double mask = Smooth((eye.Radius + 1.24 - Math.Abs(dx)) / 1.44) *
                Smooth((y - top + 1.0) / .98) * Smooth((bottom - y + 1.0) / .91);
            if (mask <= .001)
                continue;
            uint skin = Read(source, stride, x, eye.Cheek + .18 * (y - middle));
            double lid = middle + .62 * span + .38;
            double mappedY = middle + (y - lid * (1 - open) - middle * open) / Math.Max(.13, open);
            double iris = span * Smooth((mappedY - top - .8) / 1.4) * Smooth((bottom - mappedY + .10) / 1.32);
            uint detail = skin;
            if (open > .035)
            {
                double aperture = Smooth((mappedY - top + .52) / .73) * Smooth((bottom - mappedY + .44) / .7);
                if (aperture > .002)
                    detail = Mix(skin, Read(source, stride, x - expression.GazeX * 1.65 * iris,
                        mappedY - expression.GazeY * .94 * iris), aperture);
            }
            double lash = Smooth((.38 - open) / .33) *
                Smooth((1.1 - Math.Abs(y - lid)) / .82) * span;
            detail = Mix(detail, 0xff55365d, lash * .94);
            double movement = Math.Abs(1 - open);
            double look = Math.Max(Math.Abs(expression.GazeX), Math.Abs(expression.GazeY));
            double gain = movement > .025 ? 1 : Math.Min(1, look * 2.9) * Smooth((y - top - .95) / .89);
            int index = y * stride + x;
            pixels[index] = Mix(pixels[index], detail, mask * gain);
        }
    }

    private static uint Read(uint[] source, int width, double x, double y)
    {
        int ix = (int)x, iy = (int)y, offset = iy * width + ix;
        return Mix(Mix(source[offset], source[offset + 1], x - ix),
            Mix(source[offset + width], source[offset + width + 1], x - ix), y - iy);
    }

    private static uint Mix(uint a, uint b, double amount)
    {
        const uint channels = 0x00FF00FF;
        uint q = (uint)(Math.Clamp(amount, 0, 1) * 256 + .5), p = 256 - q;
        uint even = (((a & channels) * p + (b & channels) * q) >> 8) & channels;
        uint odd = ((((a >> 8) & channels) * p + ((b >> 8) & channels) * q) >> 8) & channels;
        return even | (odd << 8);
    }

    private static double Smooth(double value)
    {
        double t = Math.Clamp(value, 0, 1);
        return t * t * (3 - 2 * t);
    }
}
