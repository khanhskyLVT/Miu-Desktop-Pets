using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace MiuDesktop;

internal sealed class GeminiEffects : FrameworkElement
{
    private static readonly Typeface Typeface = new("Segoe UI");
    private static readonly SolidColorBrush Lavender = ColorBrush("#F2C5FF");
    private static readonly SolidColorBrush Purple = ColorBrush("#A65EEA");
    private static readonly SolidColorBrush Pink = ColorBrush("#FFD0EB");
    private static readonly SolidColorBrush Mint = ColorBrush("#D4FFEA");
    private static readonly SolidColorBrush Red = ColorBrush("#F54672");
    private GeminiAction action;
    private PetPose pose;
    private double elapsed;
    private double? activityDuration;
    private bool scholar;
    private bool gemma;
    private bool angerClip;
    private GeminiReminder? reminder;

    public GeminiEffects() => IsHitTestVisible = false;

    public void Show(GeminiAction next, PetPose basePose, double time, double? duration = null, bool scholarSkin = false,
        GeminiReminder? reminder = null, bool animatedAnger = false, bool gemmaSkin = false)
    {
        // Do not invalidate layout for an empty overlay every animation tick.
        if (reminder==null && !animatedAnger && basePose is not (PetPose.Sleeping or PetPose.Reading)
            && next is GeminiAction.None or GeminiAction.Walk or GeminiAction.Dash or GeminiAction.Glide
                or GeminiAction.Wave or GeminiAction.Jump or GeminiAction.Fall or GeminiAction.Land
                or GeminiAction.Groom or GeminiAction.Stretch)
            time=0;
        if (action == next && pose == basePose && time == elapsed &&
            activityDuration == duration && scholar == scholarSkin && gemma == gemmaSkin && this.reminder == reminder &&
            angerClip == animatedAnger)
            return;
        action = next;
        pose = basePose;
        elapsed = time;
        activityDuration = duration;
        scholar = scholarSkin;
        gemma = gemmaSkin;
        angerClip = animatedAnger;
        this.reminder = reminder;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w <= 0 || h <= 0)
            return;
        string? text = action switch
        {
            GeminiAction.Look => "?",
            GeminiAction.Poke => "!",
            GeminiAction.Horn or GeminiAction.Tail => "♡",
            GeminiAction.Sneeze when elapsed is >= .42 and < 1.10 => "Hắt xì!",
            GeminiAction.LowBattery => "Pin yếu",
            _ when !scholar && pose == PetPose.Sleeping => "Zzz…",
            _ => null
        };
        if (text is not null)
            Caption(dc, text, new Point(w * 0.62, h * 0.09 - 5 * Math.Sin(elapsed * 3)), w);
        if (reminder is { } notice)
            Placard(dc, notice == GeminiReminder.Eyes ? "Nghỉ mắt một chút nhé!" : "Đến giờ uống nước rồi!", w, h, elapsed);
        if (scholar && action == GeminiAction.None && pose == PetPose.Sleeping)
            DrawSleepLetters(dc, w, h, elapsed, gemma);
        if (angerClip)
            DrawScholarAnger(dc, w, h, elapsed, action == GeminiAction.ReadingAngry);
        else if (action is GeminiAction.Sulking or GeminiAction.Angry or GeminiAction.ReadingAngry)
            DrawMood(dc, w, h, elapsed, action != GeminiAction.Sulking);

        if ((action is GeminiAction.Magic or GeminiAction.Clone) && elapsed >= .34)
        {
            for (int i = 0; i < 8; i++)
            {
                double phase = Math.Clamp((elapsed - .34 - i * .065) / 1.53, 0, 1);
                if (phase <= 0 || phase >= 1)
                    continue;
                double angle = i * Math.PI / 4 + phase;
                double x = w * (.54 + (.04 + phase * .33) * Math.Cos(angle));
                double y = h * (.24 + (.04 + phase * .15) * Math.Sin(angle) + phase * .16);
                dc.PushOpacity(Math.Sin(Math.PI * phase) * .92);
                Spark(dc, new Point(x, y), Math.Max(2, w * 0.024), i % 2 == 0 ? Lavender : Purple);
                dc.Pop();
            }
        }

        if (action == GeminiAction.Pat)
            for (int i = 0; i < 3; i++)
            {
                double phase = (elapsed * 0.9 + i / 3.0) % 1;
                dc.PushOpacity(1 - phase);
                Caption(dc, "♥", new Point(w * (0.53 + i * 0.14), h * (0.29 - 0.24 * phase)), w);
                dc.Pop();
            }

        if (action == GeminiAction.Orb)
        {
            double phase = elapsed * 4.8;
            double scale = Math.Min(1, elapsed * 4) * Math.Min(1, Math.Max(0, (3.2 - elapsed) * 4));
            var center = new Point(w * (.56 + .18 * Math.Sin(phase)),
                h * (.40 - .16 * Math.Abs(Math.Sin(phase * .5))));
            dc.PushOpacity(scale);
            dc.DrawEllipse(Purple, new Pen(Lavender, 1.4), center, w * 0.043, w * 0.043);
            Spark(dc, center, w * 0.029, Brushes.White);
            dc.Pop();
        }

        if (action == GeminiAction.Sneeze && elapsed is > .42 and < .96)
        {
            double spread = (elapsed - .42) / .54;
            dc.PushOpacity((1 - spread) * .72);
            for (int i = 0; i < 4; i++)
                dc.DrawEllipse(Lavender, null, new Point(w * (.59 + (.12 + .05 * i) * spread),
                    h * (.26 + (.04 * i - .06) * spread)), w * .009, w * .006);
            dc.Pop();
        }

        if (!scholar && action == GeminiAction.None && pose == PetPose.Reading && activityDuration is { } duration)
        {
            double extra = GeminiActivityTiming.ReadingExtraTime(duration);
            const double firstTurn = 1.18;
            double pageTime = elapsed - firstTurn;
            double interval = GeminiActivityTiming.ReadingPageInterval(extra);
            TurnPage(dc, w, h, pageTime >= extra ? pageTime - extra : pageTime % interval);
        }
    }

    private static void DrawScholarAnger(DrawingContext dc, double w, double h, double t, bool reading)
    {
        // The book disappears as the reader stands up. Keep the accent by
        // her temple until the end of the retort, then let it fade on the exhale.
        double key = t * GeminiClips.FramesPerSecond;
        if (reading && key is > 14 and < 25)
        {
            double u = (key - 14) / 11;
            dc.PushOpacity(Math.Sin(Math.PI * u));
            for (int i = 0; i < 7; i++)
            {
                double angle = i * Math.Tau / 7;
                var point = new Point(w * (.52 + (.048 + .10 * u) * Math.Cos(angle)),
                    h * (.66 - .15 * u + .066 * Math.Sin(angle)));
                Spark(dc, point, w * (.011 + .006 * Math.Sin(i)), Mint);
            }
            dc.Pop();
        }
        double age = t - (reading ? 1.55 : .20);
        if (age <= 0 || age >= 1.10) return;
        double rise = reading ? Math.Clamp((key - 23) / 23, 0, 1) : 1;
        double seated = 1 - rise * rise * (3 - 2 * rise);
        double weight = Math.Min(1, age / .13) * Math.Min(1, (1.1 - age) / .24);
        double bump = 1 - .6 * Math.Exp(-age * 11) * Math.Cos(age * 22);
        var center = new Point(w * (.606 + .046 * seated), h * (.082 + .237 * seated - .012 * age));
        dc.PushOpacity(weight);
        StressMark(dc, center, Math.Clamp(w * .023, 3.5, 11) * bump, w);
        dc.Pop();
    }

    private static void DrawMood(DrawingContext dc, double width, double height, double time, bool angry)
    {
        double pulse = Math.Clamp((time - .10) / .18, 0, 1) *
            Math.Clamp((GeminiBehavior.WakeMoodDuration - time) / .40, 0, 1);
        if (pulse <= 0)
            return;
        dc.PushOpacity(pulse);
        if (angry)
        {
            var center = new Point(width * .64, height * (.12 - .018 * Math.Sin(time * 10)));
            double radius = Math.Clamp(width * (.026 + .003 * Math.Sin(time * 10)), 3.5, 11);
            StressMark(dc, center, radius, width);
        }
        else
        {
            double age = (time * 1.3) % 1;
            var center = new Point(width * (.41 - .06 * age), height * (.19 - .07 * age));
            double size = width * (.012 + .013 * age);
            dc.PushOpacity(Math.Sin(Math.PI * age) * .83);
            dc.DrawEllipse(Lavender, null, center, size, size * .68);
            dc.DrawEllipse(Lavender, null, center + new Vector(size * .58, -size * .46), size * .67, size * .63);
            dc.Pop();
        }
        dc.Pop();
    }

    private static void StressMark(DrawingContext dc, Point center, double radius, double width)
    {
        var pen = new Pen(Red, Math.Max(1.2, width * .009)) { LineJoin = PenLineJoin.Round };
        var stress = new StreamGeometry();
        using (var path = stress.Open())
            for (int i = 0; i < 4; i++)
            {
                double x = i % 2 == 0 ? -1 : 1;
                double y = i < 2 ? -1 : 1;
                path.BeginFigure(center + new Vector(x * radius, y * radius * .26), false, false);
                path.QuadraticBezierTo(center + new Vector(x * radius * .24, y * radius * .24),
                    center + new Vector(x * radius * .27, y * radius), true, false);
            }
        dc.DrawGeometry(null, pen, stress);
    }

    private static void DrawSleepLetters(DrawingContext dc, double width, double height, double time, bool gemma)
    {
        // Gemma curls up with her head at the opposite end of the canvas.
        for (int i = 0; i < 3; i++)
        {
            double phase = (time / 2.8 + i / 3.0) % 1;
            var position = new Point(width * (gemma ? .28 - .11 * phase : .78 + .12 * phase + .015 * Math.Sin(phase * 2 * Math.PI)),
                height * ((gemma ? .36 : .59) - .25 * phase));
            dc.PushOpacity(Math.Sin(Math.PI * phase));
            Caption(dc, i == 0 ? "Z" : "z", position, width, Mint, .07 + .035 * phase);
            dc.Pop();
        }
    }

    private static void TurnPage(DrawingContext dc, double width, double height, double time)
    {
        double phase = time / .56;
        if (phase is <= 0 or >= 1)
            return;
        double ease = phase * phase * (3 - 2 * phase);
        double sweep = Math.Cos(ease * Math.PI);
        double curl = Math.Sin(ease * Math.PI);
        var hingeTop = new Point(width * .573, height * .584);
        var hingeBottom = new Point(width * .566, height * .640);
        var outerTop = new Point(hingeTop.X + width * .069 * sweep, hingeTop.Y - height * (.025 + .065 * curl));
        var outerBottom = new Point(hingeBottom.X + width * .069 * sweep, hingeBottom.Y - height * (.017 + .038 * curl));
        var page = new StreamGeometry();
        using (var path = page.Open())
        {
            path.BeginFigure(hingeTop, true, true);
            path.QuadraticBezierTo(new Point(width * .574 + width * .04 * sweep, outerTop.Y - height * .011),
                outerTop, true, false);
            path.LineTo(outerBottom, true, false);
            path.QuadraticBezierTo(new Point(width * .57 + width * .036 * sweep, hingeBottom.Y - height * .018),
                hingeBottom, true, false);
        }
        dc.PushOpacity(Math.Min(1, 5 * Math.Min(phase, 1 - phase)));
        dc.DrawGeometry(Lavender, new Pen(Purple, Math.Max(.5, width * .003)), page);
        dc.Pop();
    }

    private static void Placard(DrawingContext dc, string value, double width, double height, double time)
    {
        var words = new FormattedText(value, CultureInfo.GetCultureInfo("vi-VN"), FlowDirection.LeftToRight,
            Typeface, Math.Clamp(width * 0.072, 8, 20), Brushes.Indigo, 1);
        words.MaxTextWidth = Math.Max(1, width - 22);
        words.TextAlignment = TextAlignment.Center;
        double raise = Math.Clamp(time / .30, 0, 1);
        double boxWidth = words.MaxTextWidth + 14;
        double x = (width - boxWidth) / 2;
        double y = height * (.47 - .16 * raise * raise * (3 - 2 * raise));
        dc.DrawRoundedRectangle(Lavender, new Pen(Brushes.Indigo, 1.1),
            new Rect(x, y, boxWidth, words.Height + 9), 5, 5);
        dc.DrawText(words, new Point(x + 7, y + 4));
    }

    private static void Caption(DrawingContext dc, string value, Point location, double width,
        Brush? color = null, double size = .10)
    {
        color ??= Pink;
        var words = new FormattedText(value, CultureInfo.GetCultureInfo("vi-VN"), FlowDirection.LeftToRight,
            Typeface, Math.Clamp(width * (value.Length > 10 ? 0.071 : size), 10, 23), color, 1);
        var start = new Point(Math.Clamp(location.X - words.Width / 2, 3, Math.Max(3, width - words.Width - 3)), location.Y);
        var shape = words.BuildGeometry(start);
        dc.DrawGeometry(color, new Pen(Brushes.Indigo, 1.3), shape);
    }

    private static void Spark(DrawingContext dc, Point point, double radius, Brush brush)
    {
        var star = new StreamGeometry();
        using (var context = star.Open())
        {
            context.BeginFigure(new Point(point.X, point.Y - radius), true, true);
            for (int i = 1; i < 8; i++)
            {
                double angle = i * Math.PI / 4 - Math.PI / 2;
                double distance = i % 2 == 0 ? radius : radius * 0.29;
                context.LineTo(new Point(point.X + Math.Cos(angle) * distance, point.Y + Math.Sin(angle) * distance), true, false);
            }
        }
        dc.DrawGeometry(brush, null, star);
    }

    private static SolidColorBrush ColorBrush(string color)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        brush.Freeze();
        return brush;
    }
}
