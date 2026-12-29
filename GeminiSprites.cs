using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MiuDesktop;

// One second per left/right pair. Integrate the speed ramp for both the
// animation clock and horizontal travel, including the last partial tick.
internal static class GeminiWalk
{
    public const int Cycle = GeminiClips.FramesPerSecond;
    private const int Lead = Cycle / 2;
    public const int Frames = Lead + Cycle + Lead;
    public const double StrideWidths = 232.0 / (2 * Sprites.CellWidth);
    private const double Ramp = .5;
    public const double Duration = 4;

    public static double Sample(double elapsed)
    {
        int step = (int)(Math.Clamp(elapsed, 0, Duration) * Cycle + .0001);
        int end = (int)(Duration * Cycle) - Lead;
        int key = step < Lead ? step : step < end ? Lead + (step - Lead) % Cycle :
            Lead + Cycle + step - end;
        return Math.Min(Frames - 1, key) / (double)Cycle;
    }

    public static double Phase(double elapsed)
    {
        double t = Math.Clamp(elapsed, 0, Duration);
        if (t < Ramp) return t * t / (2 * Ramp);
        double left = Duration - t;
        if (left < Ramp) return Duration - Ramp - left * left / (2 * Ramp);
        return t - Ramp / 2;
    }
}

internal sealed class GeminiSprites
{
    internal const int AngerFrames = (int)(GeminiBehavior.WakeMoodDuration * GeminiClips.FramesPerSecond);
    internal const int LeanFrames = 70; // 2.9 seconds at 24 Hz, including recovery
    internal const int PeekFrames = 70;
    private readonly bool hasWakeAnger;
    internal bool HasAngerClip(GeminiAction action) => action switch
    {
        GeminiAction.Angry => hasWakeAnger,
        GeminiAction.ReadingAngry => true,
        _ => false
    };

    public void PrepareReadingAnger()
    {
        if(LiveMotion) GemmaCubism.Prepare(profile,"reading-angry");
        else GeminiClips.Prepare(prefix, "reading-angry", GeminiBehavior.ReadingAngerFrames);
    }

    // Gemini's off-centre tail requires a second clip to match her idle silhouette.
    private string EdgeName(string name, bool atLeft) => !scholar && atLeft ? name + "-left" : name;

    private const int FallFrames = 14;
    private const double PerchSwingSpeed = .55;
    internal const double FallContactTime = (FallFrames - 1.0) / GeminiClips.FramesPerSecond;
    private readonly string prefix;
    private readonly string profile;
    private readonly bool scholar;
    private readonly bool deepSeek;
    private readonly bool gemma;
    private GeminiAction previousAction;
    private byte[]? glidePixels;
    private ImageSource? previousBackground, previousForeground, blendedWakeFrame;
    private double previousBlend;
    private byte[]? wakeBackgroundPixels, wakeForegroundPixels, wakeBlendPixels;
    private double lastWakeSample = -1;
    private bool lastWakeFromClicks;
    private ImageSource? wakeFrame;

    public GeminiSprites(PetSkin? skin = null)
    {
        const int width = Sprites.CellWidth * 2, height = Sprites.CellHeight * 2;
        scholar = skin?.UsesScholarTimeline == true;
        deepSeek = skin == PetSkin.DeepSeek;
        gemma = skin == PetSkin.Gemma;
        hasWakeAnger = skin == PetSkin.Scholar;
        profile=(skin??PetSkin.Gemini).CubismId;
        string resources = gemma ? "Miu.Gemma." : deepSeek ? "Miu.DeepSeek." : scholar ? "Miu.Scholar." : "Miu.Gemini.";
        prefix = resources + "Clips.";
        GlideFrame = scholar ? Sprites.LoadSheet(resources + "Glide.png", width, height) :
            Crop(Sprites.LoadSheet("Miu.Gemini.Interactions.png", 8 * width, 11 * height), 1, 5, width, height);
    }

    // Same timeline in both renderers. Keep fractional source time for the rig.
    internal bool LiveMotion {get;private set;}
    internal GemmaClip? Motion {get;private set;}
    internal void BeginMotion(bool enabled){LiveMotion=enabled;Motion=null;}
    private BitmapSource Frame(string name, int count, double time, bool loop = false)
    {
        double key=Math.Max(0,time*GeminiClips.FramesPerSecond);
        if(!LiveMotion){
            return GeminiClips.Frame(name,count,time,loop,prefix);
        }
        if(name!="idle") Motion=new GemmaClip(name,loop?key%count:Math.Min(count-1,key));
        return GlideFrame; // dimensions for the physics solver only
    }
    private BitmapSource Glide()
    {
        if(LiveMotion) Motion=new GemmaClip("glide",0);
        return GlideFrame;
    }

    public ImageSource Idle(double elapsed) => Frame("idle", 42, elapsed, true);
    public BitmapSource GlideFrame { get; }

    public void PrepareTransition(GeminiBehavior body, double dpi)
    {
        if(LiveMotion)
        {
            GemmaCubism.Prepare(profile,body.Action switch {
                GeminiAction.Waking when !gemma && body.Elapsed<.515=>"pointer-rest",
                GeminiAction.Waking when !gemma && body.Elapsed<1.415=>"yawn",
                GeminiAction.Waking when hasWakeAnger=>"angry",
                GeminiAction.Jump=>"fall",
                GeminiAction.Fall=>body.ExpectHardLanding(dpi)?"splat":"land",
                GeminiAction.Perch when body.Elapsed < GeminiBehavior.PerchApproachSeconds=>"perch",
                GeminiAction.Lean when body.ApproachingEdge=>EdgeName("lean",!body.FacingLeft),
                GeminiAction.Peek when body.ApproachingEdge=>EdgeName("peek",!body.FacingLeft),
                GeminiAction.Climb or GeminiAction.Slide when body.ApproachingEdge=>"climb",
                GeminiAction.Ceiling when body.Elapsed<1.25=>"climb",
                GeminiAction.Pounce=>"pointer-rest",
                GeminiAction.GoingToBed=>"sleeping",
                _=>null
            });
            return;
        }
        // The wake sequence uses the look-ahead slot for rising first.
        if (hasWakeAnger && body.Action == GeminiAction.Waking &&
            body.Elapsed >= 1.47 && body.Vitals.Energy < GeminiNeeds.AngryBelow)
            GeminiClips.Prepare(prefix, "angry", AngerFrames);
        if (body.Action == previousAction) return;
        previousAction = body.Action;
        switch (body.Action)
        {
            case GeminiAction.Lean:
                GeminiClips.Prepare(prefix, EdgeName("lean", !body.FacingLeft), LeanFrames);
                break;
            case GeminiAction.Peek:
                GeminiClips.Prepare(prefix, EdgeName("peek", !body.FacingLeft), PeekFrames);
                break;
            case GeminiAction.Jump:
                GeminiClips.Prepare(prefix, "fall", FallFrames);
                break;
            case GeminiAction.Fall:
                if (body.ExpectHardLanding(dpi)) GeminiClips.Prepare(prefix, "splat", 38);
                else GeminiClips.Prepare(prefix, "land", 11);
                break;
            case GeminiAction.Perch:
                GeminiClips.Prepare(prefix, "perch", 17);
                break;
            case GeminiAction.Waking when gemma:
                GeminiClips.Prepare(prefix, "wake", 57);
                break;
            case GeminiAction.Pounce:
            case GeminiAction.Waking:
                GeminiClips.Prepare(prefix, "pointer-rest", 24);
                break;
        }
    }

    public Point GlideGrip(Point preferred)
    {
        int width = GlideFrame.PixelWidth, height = GlideFrame.PixelHeight;
        int stride = width * 4;
        if (glidePixels is null)
        {
            glidePixels = new byte[stride * height];
            new FormatConvertedBitmap(GlideFrame, PixelFormats.Bgra32, null, 0).CopyPixels(glidePixels, stride, 0);
        }
        double sourceX = Math.Clamp(preferred.X, 0, 1) * (width - 1);
        double sourceY = Math.Clamp(preferred.Y, 0, 1) * (height - 1);
        if (glidePixels[(int)Math.Round(sourceY) * stride + (int)Math.Round(sourceX) * 4 + 3] >= 160)
            return new(sourceX / (width - 1), sourceY / (height - 1));

        // A limb can move away from the original click between the standing
        // and gliding poses. Keep the cursor on the closest painted detail.
        double closest = double.PositiveInfinity;
        Point anchor = new(.54, .31);
        for (int y = 0; y < height; y++)
        {
            double dy = y - sourceY;
            if (dy * dy >= closest)
                continue;
            for (int x = 0; x < width; x++)
            {
                double dx = x - sourceX;
                double distance = dx * dx + dy * dy;
                if (distance >= closest || glidePixels[y * stride + x * 4 + 3] < 160)
                    continue;
                closest = distance;
                anchor = new((double)x / (width - 1), (double)y / (height - 1));
            }
        }
        return anchor;
    }

    public ImageSource Look(Vector direction)
    {
        if (scholar)
        {
            // The scholar's drawn keys sweep from left to right, with straight gaze at key four.
            double horizontal = Math.Clamp(direction.X, -1, 1);
            double frame = 32 + horizontal * (horizontal < 0 ? 32 : 24);
            return Frame("look", 64, frame / GeminiClips.FramesPerSecond);
        }
        double turn = Math.Atan2(direction.X, -direction.Y) * (32 / Math.PI);
        int index = ((int)Math.Round(turn) + 64) % 64;
        return Frame("look", 64, (double)index / GeminiClips.FramesPerSecond);
    }

    public ImageSource Run(bool left, double elapsed) =>
        Frame(left ? "run-left" : "run-right", deepSeek || gemma ? 17 : 16, elapsed, true);

    public ImageSource Sleeping(double elapsed, double? duration, double glanceAge)
    {
        var resting = (BitmapSource)Daily(PetPose.Sleeping, elapsed, duration)!;
        double t = LiveMotion ? glanceAge : AtFrame(glanceAge);
        if (t >= GeminiBehavior.SleepPeekDuration)
            return resting;
        double openness = Ease(t / .17) * Ease((GeminiBehavior.SleepPeekDuration - t) / .40);
        if(LiveMotion && Motion is { } clip)
        {
            Motion=clip with { Key=clip.Key+(24*HalfOpenSleepTime-clip.Key)*openness };
            return resting;
        }
        var peeking = Frame("sleeping", 133, HalfOpenSleepTime);
        return BlendWake(resting, peeking, openness);
    }

    private double HalfOpenSleepTime => (scholar ? 24 : 15) / 24.0;

    public ImageSource Wake(double elapsed, bool fromClicks = false)
    {
        double t = AtFrame(elapsed);
        if (gemma)
            return Frame("wake", 57, LiveMotion ? elapsed : t);
        if (LiveMotion)
        {
            // Preserve the two wake gestures and the original handoff times.
            // Sample the three source rigs at fractional keys instead of
            // blending two placeholder images through the CPU sprite path.
            if(elapsed<.515)
                return Frame("sleeping",133,(fromClicks?HalfOpenSleepTime:1.83)*(1-Ease(elapsed/.48)));
            if(elapsed<1.415)
                return Frame("pointer-rest",24,23*(1-Math.Clamp((elapsed-.46)/.96,0,1))/24);
            return Frame("yawn",44,43*Math.Clamp((elapsed-1.47)/(GeminiBehavior.WakeDuration-1.47),0,1)/24);
        }
        if (t == lastWakeSample && fromClicks == lastWakeFromClicks && wakeFrame is not null)
            return wakeFrame;
        lastWakeSample = t;
        lastWakeFromClicks = fromClicks;
        return wakeFrame = DrawWake(t, fromClicks);
    }

    private ImageSource DrawWake(double t, bool fromClicks)
    {
        BitmapSource EyesOpen() => Frame("sleeping", 133, (fromClicks ? HalfOpenSleepTime : 1.83) *
            (1 - Ease(t / .48)));
        BitmapSource Rising()
        {
            // Rest and wake now use the same full-size drawings, in reverse order.
            double progress = Math.Clamp((t - .46) / .96, 0, 1);
            return Frame("pointer-rest", 24, Math.Round(23 * (1 - progress)) / GeminiClips.FramesPerSecond);
        }
        if (t < .46)
            return EyesOpen();
        if (t < .57)
            return BlendWake(EyesOpen(), Rising(), Ease((t - .46) / .11));
        if (t < 1.36)
            return Rising();

        double yawnTime = Math.Clamp((t - 1.47) / (GeminiBehavior.WakeDuration - 1.47), 0, 1) * (43 / 24.0);
        var yawn = Frame("yawn", 44, yawnTime);
        if (t < 1.47)
            return BlendWake(Rising(), yawn, Ease((t - 1.36) / .11));
        return t >= GeminiBehavior.WakeDuration - .13
            ? BlendWake(yawn, Idle(0), Ease((t - GeminiBehavior.WakeDuration + .13) / .11))
            : yawn;
    }

    private ImageSource BlendWake(ImageSource background, ImageSource foreground, double amount)
    {
        if (amount <= 0)
            return background;
        if (amount >= 1)
            return foreground;
        if (blendedWakeFrame is not null && previousBlend == amount &&
            ReferenceEquals(background, previousBackground) && ReferenceEquals(foreground, previousForeground))
            return blendedWakeFrame;

        const int stride = GeminiIdleRig.Width * 4;
        const int count = stride * GeminiIdleRig.Height;
        var back = wakeBackgroundPixels ??= new byte[count];
        var front = wakeForegroundPixels ??= new byte[count];
        var blend = wakeBlendPixels ??= new byte[count];
        RasterWakeLayer(background).CopyPixels(back, stride, 0);
        RasterWakeLayer(foreground).CopyPixels(front, stride, 0);
        int weight = (int)Math.Round(amount * 256);
        // Blend associated colors and alpha together. Two translucent WPF
        // image layers would make the pet fade where the silhouettes overlap.
        for (int i = 0; i < count; i++)
            blend[i] = (byte)((back[i] * (256 - weight) + front[i] * weight + 128) >> 8);
        var image = BitmapSource.Create(GeminiIdleRig.Width, GeminiIdleRig.Height, 96, 96,
            PixelFormats.Pbgra32, null, blend, stride);
        image.Freeze();
        previousBackground = background;
        previousForeground = foreground;
        previousBlend = amount;
        return blendedWakeFrame = image;
    }

    private static BitmapSource RasterWakeLayer(ImageSource art)
    {
        var bitmap = (BitmapSource)art;
        return bitmap.Format == PixelFormats.Pbgra32 ? bitmap :
            new FormatConvertedBitmap(bitmap, PixelFormats.Pbgra32, null, 0);
    }

    private static double AtFrame(double time) => Math.Floor(time * 24 + .0001) / 24;

    private static double Ease(double value)
    {
        double t = Math.Clamp(value, 0, 1);
        return t * t * (3 - 2 * t);
    }

    public ImageSource? Daily(PetPose pose, double elapsed, double? duration = null)
    {
        double frameTime = scholar && pose == PetPose.Reading
            ? GeminiActivityTiming.ScholarReadingTime(elapsed, duration)
            : GeminiActivityTiming.SpriteTime(pose, elapsed, duration);
        return pose switch
        {
            PetPose.Skincare => Frame("skincare", 72, frameTime),
            PetPose.Selfie => Frame("selfie", 71, frameTime),
            PetPose.Coding => Frame("coding", 68, frameTime),
            PetPose.Tea => Frame("tea", 73, frameTime),
            PetPose.Eating => Frame("eating", 68, frameTime),
            PetPose.Sleeping => Frame("sleeping", 133, frameTime),
            PetPose.Reading => Frame("reading", 82, frameTime),
            _ => null
        };
    }

    public ImageSource? For(GeminiAction action, double elapsed, bool atLeft = false) => action switch
    {
        GeminiAction.Angry when hasWakeAnger => Frame("angry", AngerFrames, elapsed),
        GeminiAction.ReadingAngry => Frame("reading-angry", GeminiBehavior.ReadingAngerFrames, elapsed),
        GeminiAction.Walk => Frame("walk", GeminiWalk.Frames, GeminiWalk.Sample(elapsed)+
            (LiveMotion?(elapsed*24-Math.Floor(elapsed*24+.0001))/24:0)),
        GeminiAction.Waking => Wake(elapsed),
        GeminiAction.Wave or GeminiAction.Reminder or GeminiAction.Clone
            => Frame("wave", 22, elapsed, true),
        GeminiAction.Splat => Frame("splat", 38, elapsed),
        GeminiAction.Typing => Frame("typing", 12, elapsed, true),
        GeminiAction.Glide => Glide(),
        GeminiAction.Ceiling when elapsed >= 1.25 => Frame("climb", 13, elapsed - 1.25, true),
        GeminiAction.Ceiling => Glide(),
        GeminiAction.Lean => Frame(EdgeName("lean", atLeft), LeanFrames, elapsed),
        GeminiAction.Held => Frame("held", 15, elapsed, true),
        GeminiAction.Jump => Frame("jump", 9, elapsed),
        GeminiAction.Fall => Frame("fall", FallFrames, elapsed),
        GeminiAction.Slide when elapsed > 1.83 => Frame("climb", 13, 0.25),
        GeminiAction.Slide => Frame("climb", 13, elapsed, true),
        GeminiAction.Land => Frame("land", 11, elapsed),
        GeminiAction.Perch when elapsed >= GeminiBehavior.PerchApproachSeconds =>
            Frame("perch", 17, (elapsed - GeminiBehavior.PerchApproachSeconds) * PerchSwingSpeed, true),
        GeminiAction.Perch => Frame("perch-entry", 26, elapsed),
        GeminiAction.Ribbon when !scholar || gemma => Frame("ribbon", 36, elapsed, true),
        GeminiAction.Orb => Frame("groom", 27, 0.36 + 0.16 * Math.Sin(elapsed * 4)),
        GeminiAction.Magic => Frame(gemma ? "magic" : "stretch", 32, elapsed - Math.Clamp(elapsed - .75, 0, .46)),
        GeminiAction.Stretch => Frame("stretch", 32, elapsed),
        GeminiAction.Groom or GeminiAction.Horn or GeminiAction.Tail or GeminiAction.Pat
            => Frame("groom", 27, elapsed),
        GeminiAction.Climb or GeminiAction.WindowClimb => Frame("climb", 13, elapsed, true),
        GeminiAction.Peek => Frame(EdgeName("peek", atLeft), PeekFrames, elapsed),
        GeminiAction.Yawn => Frame("yawn", 44, elapsed),
        GeminiAction.Sneeze when gemma => Frame("sneeze", 36, elapsed),
        GeminiAction.Sneeze => Frame("yawn", 44, elapsed < .45 ? elapsed * 1.75 : Math.Min(1.79, .78 + (elapsed - .45) * 1.8)),
        GeminiAction.Pounce => Frame("pounce", 13, elapsed),
        // Pounce ends at key 12. Frames 0–11 lead from kneeling to standing on wake.
        GeminiAction.PointerRest => Frame("pointer-rest", 24, elapsed + 12.0 / GeminiClips.FramesPerSecond),
        GeminiAction.LowBattery => Frame("tired", 24, elapsed, true),
        _ => null
    };

    private static CroppedBitmap Crop(BitmapSource atlas, int x, int y, int width, int height)
    {
        var frame = new CroppedBitmap(atlas, new Int32Rect(x * width, y * height, width, height));
        frame.Freeze();
        return frame;
    }
}
