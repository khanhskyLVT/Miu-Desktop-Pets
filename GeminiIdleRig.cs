using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MiuDesktop;

internal readonly record struct GeminiRigPose(Vector Gaze, double EyeOpen, double Breath, Vector Tail);

internal sealed class GeminiIdleRig
{
    internal const int Width = Sprites.CellWidth * 2;
    internal const int Height = Sprites.CellHeight * 2;
    private const int Stride = Width * 4;
    private const double Interval = 1.0 / 30;

    private readonly record struct PartWeights(float Head, float Chest, float Tail);
    private readonly record struct Eye(double X, double Y, double HalfWidth, double CornerSlope, double SkinY);
    private readonly Eye leftEye;
    private readonly Eye rightEye;
    private readonly double centerX, eyeBandTop, eyeBandBottom;
    private readonly Random random;
    private readonly PartWeights[] weights = new PartWeights[Width * Height];
    private readonly uint[] neutral = new uint[Width * Height];
    private readonly uint[] pixels = new uint[Width * Height];
    private readonly WriteableBitmap output = new(Width, Height, 96, 96, PixelFormats.Pbgra32, null);
    private double previous = double.NegativeInfinity;
    private double nextFrame;
    private double firstSample;
    private double blinkAt;
    private Vector gaze, tail, tailVelocity;
    private readonly bool gemma;
    private readonly GemmaGaze? face;
    private readonly GemmaLayers? layers;
    internal static Vector PointerTarget(Vector offset,Size pixels) => new(
        Math.Tanh(offset.X / Math.Max(1,pixels.Width*.68)),
        Math.Tanh(offset.Y / Math.Max(1,pixels.Height*.62)));

    // Screen pixels are relative to the sprite, including transparent margins.
    // Do not normalize a subpixel displacement into a full turn.
    internal static Vector GemmaTarget(Point cursor, Point origin, Size screenPixels,PetSkin? skin=null)
    {
        Vector offset=cursor-origin;
        var (x,y)=skin==PetSkin.Gemini?(212.6,63.8):skin==PetSkin.Scholar?(193d,54.5):
            skin==PetSkin.DeepSeek?(192.75,71d):(191.5,64d);
        double dx=offset.X*Width/Math.Max(1,screenPixels.Width)-x;
        double dy=offset.Y*Height/Math.Max(1,screenPixels.Height)-y;
        double near=Smooth((Math.Sqrt(dx*dx+dy*dy)-2)/12);
        return near*PointerTarget(new Vector(dx,dy),new Size(Width,Height));
    }

    public GeminiIdleRig(BitmapSource source, Random? random = null, bool scholar = false, bool deepSeek = false, bool gemma = false)
    {
        this.random = random ?? Random.Shared;
        this.gemma = gemma;
        leftEye = scholar ? new(184.5, 54.5, 5.5, -.08, 60.0) : new(201.1, 64.0, 7.3, -.16, 70.4);
        rightEye = scholar ? new(201.2, 54.5, 5.5, .08, 60.0) : new(224.2, 63.6, 7.2, .06, 70.1);
        centerX = scholar ? 193 : 213;
        eyeBandTop = scholar ? 48 : 57.5;
        eyeBandBottom = scholar ? 62 : 71.3;
        if (deepSeek)
        {
            // The beret lowers the eye line. Match the pupils on DeepSeek's own first key.
            leftEye = new(181, 71.3, 7.5, .04, 78.7);
            rightEye = new(204.5, 70.7, 7.3, -.08, 78.3);
            centerX = 192;
            eyeBandTop = 65;
            eyeBandBottom = 78;
        }
        if(gemma)centerX=192;
        var bitmap = source.Format == PixelFormats.Pbgra32 ? source :
            new FormatConvertedBitmap(source, PixelFormats.Pbgra32, null, 0);
        bitmap.CopyPixels(neutral, Stride, 0);
        if(gemma)
        {
            face=new GemmaGaze(neutral,this.random);
            layers=new GemmaLayers(neutral);
        }

        // All anchors use the original 384 × 416 front-facing drawing.
        // Soft boundaries prevent seams between the torso, neck and hair.
        for (int y = 0; y < Height; y++)
        {
            double headY = Smooth((119 - y) / 35.0);
            double chestY = Smooth((y - 79) / 34.0) * Smooth((202 - y) / 38.0);
            double tailX = y < 271 ? 157 - (y - 213) * 1.05 : 96 - (y - 271) * .10;
            double tailY = Smooth((y - 210) / 87.0) * Smooth((366 - y) / 15.0);
            for (int x = 0; x < Width; x++)
            {
                double distance = Math.Abs(x - centerX);
                double head = headY * Smooth((73 - distance) / 26.0);
                double chest = chestY * Smooth((73 - distance) / 31.0);
                double tailPart = scholar
                    ? Smooth((distance - 48) / 49) * Smooth((y - 80) / 54.0) * Smooth((300 - y) / 48.0)
                    : tailY * Smooth((37 - Math.Abs(x - tailX)) / 22.0);
                if (deepSeek)
                {
                    // Keep the planted legs and the hem stationary while the flukes trail the curls.
                    double hair = .42 * Smooth((distance - 43) / 44) * Smooth((y - 90) / 55.0)
                        * Smooth((231 - y) / 38.0);
                    double flukes = Smooth((x - 215) / 26.0) * Smooth((y - 272) / 48.0)
                        * Smooth((356 - y) / 12.0);
                    tailPart = hair + flukes;
                }
                if (gemma)
                {
                    // Keep the zipper and pendant on the torso. Outside locks
                    // continue following the head beyond the collar line.
                    head=Smooth((104-y)/26d)*Smooth((78-distance)/36d);
                    head*=1-Smooth((y-85)/8d)*Smooth((13-distance)/5d);
                    chest*=Smooth((140-y)/18d)*Smooth((35-distance)/17d);
                    // The rear plane carries its own motion behind the sleeves.
                    tailPart=0;
                }
                weights[y * Width + x] = new((float)head, (float)chest, (float)tailPart);
            }
        }
    }

    public void Suspend()
    {
        previous=double.NegativeInfinity;
        face?.Motion.Suspend();
    }

    public BitmapSource Frame(double now, Vector target, bool gazeOnly = false, GemmaExpression expression=default)
    {
        if (now - previous > .27 || now < previous)
        {
            firstSample = now;
            previous = now;
            nextFrame = now;
            if(face==null)blinkAt=now+1.25+random.NextDouble()*1.05;
            else face.Motion.Suspend();
            gaze = tail = tailVelocity = default;
        }
        if (now + .0001 < nextFrame)
            return output;

        double dt = Math.Clamp(now - previous, 0, .09);
        previous = now;
        nextFrame += (Math.Floor(Math.Max(0, now - nextFrame) / Interval) + 1) * Interval;
        target = new Vector(Math.Clamp(target.X, -1, 1), Math.Clamp(target.Y, -1, 1));
        ScholarPose joints=default;
        double eyeOpen;
        if(face!=null)
        {
            joints=face.Motion.Sample(now,target);
            gaze=expression.Head(joints.Head);
            if(gazeOnly)return RenderPose(new(gaze,1,0,default),joints.Gaze,expression:expression);
            eyeOpen=joints.Open;
        }
        else
        {
            gaze += (target-gaze)*(1-Math.Exp(-dt*10));
            const double BlinkDuration = .205;
            if (now >= blinkAt + BlinkDuration)
                blinkAt = now + 2.35 + random.NextDouble() * 2.9;
            double blink = now - blinkAt;
            eyeOpen = blink < 0 ? 1 : blink < .068 ? 1 - Smooth(blink / .068) :
                blink < .098 ? 0 : Smooth((blink - .098) / (BlinkDuration - .098));
        }

        double t = now - firstSample;
        double introduction = Smooth(t / .48);
        Vector pull = new((Math.Sin(t * Math.Tau / 3.45) * 9 + 4.1 * gaze.X) * introduction,
            Math.Sin(t * Math.Tau / 3.45 - .75) * 4.2 * introduction);
        // A separate damped spring for the bow and tail follows the body
        // without changing the main silhouette or translating the feet.
        int substeps = Math.Max(1, (int)Math.Ceiling(dt * 120));
        for (int i = 0; i < substeps; i++)
        {
            double step = dt / substeps;
            tailVelocity += ((pull - tail) * 32 - tailVelocity * 6.5) * step;
            tail += tailVelocity * step;
        }
        return RenderPose(new(gaze, eyeOpen, Math.Sin(t * Math.Tau / 4.25) * introduction, tail),
            gemma ? joints.Gaze : gaze,joints.HairRoot,joints.HairTip,joints.Lift,joints.BowTip,expression);
    }

    internal BitmapSource Render(GeminiRigPose pose) => RenderPose(pose,pose.Gaze);

    private BitmapSource? standingKey;

    // The non-tracking loop already has its own blink and breathing baked in.
    // Attach the new layer to its original 42-key breathing curve.
    internal BitmapSource GemmaStanding(BitmapSource key)
    {
        if(ReferenceEquals(standingKey,key))return output;
        var image=key.Format==PixelFormats.Pbgra32 ? key :
            new FormatConvertedBitmap(key,PixelFormats.Pbgra32,null,0);
        image.CopyPixels(pixels,Stride,0);
        double breath=1.66*Math.Sin(Math.Tau*GemmaMotion.Key(key)/41);
        for(int y=71;y<=99;y++)for(int x=178;x<=205;x++)
        {
            int i=y*Width+x;
            double sy=y-breath*Smooth((225-y)/145d);
            pixels[i]=GemmaNeck.Paint(pixels[i],x,sy,x,sy,default);
        }
        output.WritePixels(new Int32Rect(0,0,Width,Height),pixels,Stride,0);
        standingKey=key;
        return output;
    }

    private BitmapSource RenderPose(GeminiRigPose pose,Vector iris,double hairRoot=0,double hairTip=0,
        double lift=0,double bow=0,GemmaExpression expression=default)
    {
        standingKey=null;
        var turn = pose.Gaze;
        var eyePose = pose with { Gaze=iris };
        face?.Prepare(iris,pose.EyeOpen,expression);
        var projection=new GemmaGaze.Projection(turn,pose.Breath,hairRoot,hairTip);
        double fringe=hairRoot*.53+hairTip*.18-turn.X*.66;
        bool animatedBack=layers!=null && (hairRoot!=0 || hairTip!=0 || pose.Tail!=default || lift!=0);
        double lean = turn.X * .034;
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                int index = y * Width + x;
                var point = weights[index];
                bool rear=animatedBack && y is >=71 and <260 && x is >=72 and <340;
                if (point.Head + point.Chest + point.Tail == 0 && !rear)
                {
                    pixels[index] = neutral[index];
                    continue;
                }

                double sx = x-point.Chest*(x-centerX)*pose.Breath*.024-point.Tail*pose.Tail.X;
                double sy = y+point.Chest*pose.Breath*2.5-point.Tail*pose.Tail.Y;
                if (gemma && point.Head>0)
                {
                    var d=projection.Offset(x,y);
                    sx+=point.Head*d.X;
                    sy+=point.Head*d.Y;
                    if(sy<43)
                    {
                        double ear=Smooth((43-sy)/24)*Smooth((Math.Abs(sx-191.5)-11)/10);
                        double flick=ear*((1-pose.EyeOpen)*1.16+.84*(iris.X-turn.X)+.16*hairRoot);
                        sx-=Math.Sign(sx-191.5)*flick;
                        sy-=.69*flick;
                    }
                }
                else if (!gemma)
                {
                    sx-=point.Head*(turn.X*4.6-lean*(y-89));
                    sy-=point.Head*(turn.Y*3.1+lean*(x-centerX)-.64*pose.Breath);
                }
                uint color=face!=null && sx is >166 and <217 && sy is >49 and <82
                    ? face.Sample(sx,sy) : Read(sx,sy);
                if(gemma && x>=178 && x<=205 && y>=73 && y<=97)
                    color=GemmaNeck.Paint(color,x,y+point.Chest*pose.Breath*2.5,sx,sy,turn);
                if (!gemma && sy >= eyeBandTop && sy < eyeBandBottom)
                {
                    if (Math.Abs(sx - leftEye.X) < leftEye.HalfWidth + .7)
                        color = AnimateEye(leftEye, color, sx, sy, eyePose);
                    else if (Math.Abs(sx - rightEye.X) < rightEye.HalfWidth + .7)
                        color = AnimateEye(rightEye, color, sx, sy, eyePose);
                }
                if(rear)color=layers!.Behind(color,x,y,sx,sy,pose.Tail,hairRoot,hairTip,lift,bow);
                if(gemma && y<104)
                {
                    double free=Smooth((104-y)/7.0);
                    color=GemmaLayers.Bangs(color,sx,sy,fringe*free,(.38*lift-.42*turn.Y)*free);
                }
                pixels[index] = color;
            }
        }
        output.WritePixels(new Int32Rect(0, 0, Width, Height), pixels, Stride, 0);
        return output;
    }

    private uint AnimateEye(Eye eye, uint original, double x, double y, GeminiRigPose pose)
    {
        double relativeX = (x - eye.X) / eye.HalfWidth;
        double taper = Math.Sqrt(Math.Max(0, 1 - relativeX * relativeX));
        double middle = eye.Y + eye.CornerSlope * (x - eye.X);
        double upper = (3.45 * taper + .45), lower = (4.55 * taper + .15);
        double top = middle - upper, bottom = middle + lower;
        double area = Smooth((eye.HalfWidth + .7 - Math.Abs(x - eye.X)) / 1.35) *
            Smooth((y - top + 1.1) / .95) * Smooth((bottom - y + 1.05) / .9);
        if (area <= .001)
            return original;

        double openness = pose.EyeOpen;
        double closedY = middle + .8 + taper * .58;
        double targetMiddle = middle * openness + closedY * (1 - openness);
        double rawY = middle + (y - targetMiddle) / Math.Max(.14, openness);
        uint skin = Read(x, eye.SkinY + .42 * (y - middle));
        uint feature = skin;
        if (openness > .035)
        {
            double inside = Smooth((rawY - top + .55) / .72) * Smooth((bottom - rawY + .64) / .85);
            if (inside > .002)
            {
                // The gaze only moves the iris area. The outline and corners
                // stay attached to the face instead of translating with it.
                double iris = Smooth((1 - Math.Abs(relativeX)) / .48) *
                    Smooth((rawY - top - .64) / 1.6) * Smooth((bottom - rawY + .30) / 1.4);
                feature = Mix(skin, Read(x - pose.Gaze.X * 2.15 * iris,
                    rawY - pose.Gaze.Y * 1.18 * iris), inside);
            }
        }
        double lash = Smooth((.34 - openness) / .28) *
            Smooth((1.0 - Math.Abs(y - closedY)) / .74);
        feature = Mix(feature, 0xFF4E3359, lash * .94);
        double applied = area * (openness > .99 ?
            Math.Min(1, pose.Gaze.Length * 2.5) * Smooth((y - top - .95) / .9) : 1);
        return Mix(original, feature, applied);
    }

    private uint Read(double x, double y)
    {
        x = Math.Clamp(x, 0, Width - 1.001);
        y = Math.Clamp(y, 0, Height - 1.001);
        int xi = (int)x, yi = (int)y, index = yi * Width + xi;
        double xr = x - xi, yr = y - yi;
        return Mix(Mix(neutral[index], neutral[index + 1], xr),
            Mix(neutral[index + Width], neutral[index + Width + 1], xr), yr);
    }

    internal static uint Mix(uint first, uint second, double mix)
    {
        const uint channels = 0x00FF00FF;
        uint q = (uint)(Math.Clamp(mix, 0, 1) * 256 + .5), p = 256 - q;
        uint color = (((first & channels) * p + (second & channels) * q) >> 8) & channels;
        uint other = ((((first >> 8) & channels) * p + ((second >> 8) & channels) * q) >> 8) & channels;
        return color | (other << 8);
    }

    private static double Smooth(double value)
    {
        double t = Math.Clamp(value, 0, 1);
        return t * t * (3 - 2 * t);
    }
}
