using System;
using System.Windows;
using System.Windows.Media;

namespace MiuDesktop;

internal static class GeminiWakeExpression
{
    private static readonly Brush Plum = BrushOf("#644165");
    private static readonly Brush Brown = BrushOf("#644650");
    private static readonly Brush Lips = BrushOf("#A05269");
    private static readonly Brush Cheek = Fade(Color.FromArgb(144, 227, 98, 124));
    private static readonly Brush Skin = Fade(Color.FromArgb(248, 255, 225, 215));

    public static ImageSource Face(ImageSource character, bool scholar, bool angry, double expression, double gazeX,
        bool reading = false, bool deepSeek = false, bool gemma = false)
    {
        var drawing = new DrawingGroup();
        using (DrawingContext dc = drawing.Open())
        {
            dc.DrawImage(character, new Rect(0, 0, GeminiIdleRig.Width, GeminiIdleRig.Height));
            double x = reading ? 203.5 : (scholar ? 193 : 212) + gazeX * 5;
            double browY = reading ? 165.8 : scholar ? 49 : 57;
            double mouthY = reading ? 186.8 : scholar ? 65 : 75;
            double browScale = reading ? 1.17 : 1;
            if (reading && !scholar)
            {
                x = 208.5;
                browY = 167;
                mouthY = 186;
                browScale = 1;
            }
            if (deepSeek)
            {
                x = reading ? 204 : 192 + gazeX * 5;
                browY = reading ? 165 : 64;
                mouthY = reading ? 189 : 83;
                browScale = reading ? 1.28 : 1.11;
            }
            if (gemma)
            {
                x = reading ? 204 : 192 + gazeX * 5;
                browY = reading ? 166 : 58;
                mouthY = reading ? 184 : 74;
                browScale = reading ? .99 : .95;
            }
            Point Brow(double dx, double dy) => new(x + dx * browScale, browY + dy);
            dc.PushOpacity(expression);
            dc.DrawEllipse(Cheek, null, new Point(x - 14, mouthY - 4), angry ? 8.5 : 7, 4.4);
            dc.DrawEllipse(Cheek, null, new Point(x + 14, mouthY - 4), angry ? 8.5 : 7, 4.4);
            dc.DrawEllipse(Skin, null, new Point(x, mouthY + .4), 7.1, 4.2);
            var brows = new Pen(scholar ? Brown : Plum, angry ? 1.40 : 1.15)
            {
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round
            };
            Curve(dc, brows, Brow(-18, angry ? -3.2 : -.5),
                Brow(-13, angry ? -.8 : -2), Brow(-5, angry ? 2 : .5));
            Curve(dc, brows, Brow(5, angry ? 2 : .1),
                Brow(11, angry ? -.8 : -2.9), Brow(18, angry ? -3.2 : -.3));
            var mouth = new Pen(Lips, angry ? 1.4 : 1.25)
            {
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round
            };
            if (angry)
                Curve(dc, mouth, new Point(x - 5, mouthY + 1.8), new Point(x, mouthY - 3.7),
                    new Point(x + 5, mouthY + 1.8));
            else
                Curve(dc, mouth, new Point(x - 4.1, mouthY + 1.05), new Point(x - .6, mouthY - 1.33),
                    new Point(x + 3.5, mouthY + .25));
            dc.Pop();
        }
        return new DrawingImage(drawing);
    }

    private static void Curve(DrawingContext dc, Pen pen, Point start, Point control, Point end)
    {
        var geometry = new StreamGeometry();
        using (var path = geometry.Open())
        {
            path.BeginFigure(start, false, false);
            path.QuadraticBezierTo(control, end, true, false);
        }
        dc.DrawGeometry(null, pen, geometry);
    }

    private static Brush Fade(Color color)
    {
        var brush = new RadialGradientBrush(color, Color.FromArgb(0, color.R, color.G, color.B));
        brush.Freeze();
        return brush;
    }

    private static Brush BrushOf(string color)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        brush.Freeze();
        return brush;
    }
}
