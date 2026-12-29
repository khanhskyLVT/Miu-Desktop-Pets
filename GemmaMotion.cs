using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MiuDesktop;

// Coordinates belong to Gemma's unmirrored 384 x 416 artwork, before the
// window transform. The secondary pass is never fed back into the next pose.
internal sealed partial class GemmaMotion
{
    const int W = 384, H = 416;
    uint[] source = [], output = [];
    WriteableBitmap? target;
    Zone zone;
    Point previous;
    BitmapSource? cached;
    // A mutable output is reused on every render. Preserve the identity of
    // the underlying frozen clip for frame timing and playback diagnostics.
    internal CroppedBitmap? SourceOf(ImageSource image) =>
        ReferenceEquals(image,target) ? cached as CroppedBitmap : null;
    Vector speed,poseSpeed;
    double lastTime = double.NaN, previousTouch = -1;
    GeminiAction lastAction;
    PetPose lastPose;
    bool lastMirror, canTap;
    internal Zone Contact => zone;

    // Both renderers use the same delayed bend and smooth attachments.
    // The center follows the shoulders first, the lower seam follows later.
    internal readonly record struct Panel(Zone Area,Vector Move,double Lower,double Tilt,double Twist)
    {
        // Contact ellipses extend into the midriff to allow easy grabbing.
        // The moving fabric ends well above the lower edge of a hit area.
        const double Bottom=.44;
        internal double SeamY=>Area.Y+Area.Height*Bottom;
        internal Vector At(double u,double v)
        {
            if(v>=Bottom || v<=-.84 || Math.Abs(u)>=.9)return default;
            double bias=Area.Side?0:2*Smooth(.5+.94*u)-1;
            double blend=Smooth(.55+.54*v+.13*(Math.Abs(u)-.42));
            double vertical=(Move.Y+bias*Tilt)*(1-blend)+(Lower+bias*Twist)*blend;
            if(Area.Side)vertical*=.86;
            double dx=Move.X+.07*bias*vertical;
            double w=(1-Smooth((Math.Abs(u)-.38)/.52))*Smooth((v+.84)/.62)*Smooth((Bottom-v)/.62);
            if(!Area.Side)w*=.40+.60*Smooth(Math.Abs(u)/.45);
            return new Vector(w*dx,w*vertical);
        }
    }
    internal Panel Fabric
    {
        get
        {
            var d=Displacement;
            if(lastPose==PetPose.Sleeping)d.X=-.39*d.Y;
            double gain=zone.Gain*(zone.Guard?.54:1);
            // The mesh must remain invertible even in narrow profile poses.
            double ymax=zone.Height*.30;
            double peak=Math.Max(Math.Abs(d.Y)+Math.Abs(Roll),Math.Abs(Follow)+Math.Abs(Twist));
            double scale=gain*Math.Min(1,ymax/Math.Max(.001,peak));
            return new Panel(zone,new Vector(d.X*gain,d.Y*scale),Follow*scale,Roll*scale,Twist*scale);
        }
    }

    static double Saturate(double value,double range) => range*Math.Tanh(value/range);
    static double Smooth(double v)
    {
        v=Math.Clamp(v,0,1);
        return v*v*(3-2*v);
    }

    struct Spring
    {
        public double Offset, Speed;
        // Exact damped solution for a constant target over one sample. No
        // position clipping or velocity reversal at the amplitude limit.
        public void Step(double dt, double goal, double frequency, double decay)
        {
            double w=Math.Tau*frequency;
            double omega=Math.Sqrt(w*w-decay*decay);
            double a=Offset-goal, b=(Speed+decay*a)/omega;
            var (s,c)=Math.SinCos(omega*dt);
            double envelope=Math.Exp(-decay*dt);
            double position=a*c+b*s;
            Offset=goal+position*envelope;
            Speed=(omega*(b*c-a*s)-decay*position)*envelope;
        }

        public void Kick(double amount,double maximum) =>
            Speed=Math.Clamp(Speed+amount,-maximum,maximum);
    }

    public static int Key(ImageSource frame) => frame is CroppedBitmap crop
        ? crop.SourceRect.Y / H * 8 + crop.SourceRect.X / W : 0;

    // Offsets are driven by both desktop acceleration and motion inside the
    // drawn clip. Use the actual displayed key for long, repeated activities.
    static (double Lift,double Roll) Drive(GeminiAction action,PetPose pose,
        double clock,double t,double key)
    {
        double breath=.59*Math.Sin(clock*Math.Tau/4.25-.53);
        if(action==GeminiAction.None)
        {
            double cycle=Math.Tau*t;
            switch(pose)
            {
                case PetPose.Sleeping:
                    return (1.64*Math.Sin(clock*Math.Tau/5.3-.32),.29*Math.Sin(clock*Math.Tau/5.3));
                case PetPose.Reading:
                    return (breath*1.36-.65*Math.Sin(key*Math.Tau/81),.42*Math.Sin(key*Math.Tau/81));
                case PetPose.Coding:
                    return (breath+.58*Math.Sin(cycle*2.5),.52*Math.Sin(cycle*1.25));
                case PetPose.Tea:
                case PetPose.Eating:
                case PetPose.Skincare:
                case PetPose.Selfie:
                    return (breath*1.27+.51*Math.Sin(key*.19),.65*Math.Sin(key*.1));
                case PetPose.RunLeft:
                case PetPose.RunRight:action=GeminiAction.Dash;break;
                default:return (breath,0);
            }
        }

        switch(action)
        {
            case GeminiAction.Walk:
            case GeminiAction.Dash:
            case GeminiAction.Chase:
            case GeminiAction.GoingToBed:
            case GeminiAction.ReminderApproach:
            case GeminiAction.ReminderReturn:
                bool walk=action==GeminiAction.Walk;
                double phase=Math.Tau*key/(walk?24:17);
                double weight=walk ? Smooth(Math.Min(key,47-key)/9d) : 1;
                // Vertical movement now comes from the actual stride below.
                // Retain a light left/right transfer, including entry and exit.
                return (breath*(1-.8*weight),.82*weight*Math.Sin(phase));
            case GeminiAction.Glide:
            case GeminiAction.Held:
            case GeminiAction.Ceiling when t<1.25:
                return (1.28*Math.Sin(t*5.8),.48*Math.Sin(t*3.2));
            case GeminiAction.Climb:
            case GeminiAction.WindowClimb:
            case GeminiAction.Ceiling:
            case GeminiAction.Slide:
                double climb=key*Math.Tau/13;
                return (breath*.64+1.68*Math.Sin(climb+.65),.87*Math.Sin(climb));
            case GeminiAction.Perch when t>=GeminiBehavior.PerchApproachSeconds:
                return (breath+.69*Math.Sin(key*Math.Tau/17),.39*Math.Cos(key*Math.Tau/17));
            case GeminiAction.Wave:
            case GeminiAction.Reminder:
            case GeminiAction.Clone:
                return (breath+.92*Math.Sin(key*Math.Tau/22),.95*Math.Cos(key*Math.Tau/22));
            case GeminiAction.Typing:
                return (breath+.96*Math.Sin(key*Math.Tau/6),.87*Math.Sin(key*Math.Tau/12));
            case GeminiAction.LowBattery:
                return (breath*1.46+.85*Math.Sin(key*Math.Tau/24),.5*Math.Cos(key*Math.Tau/24));
            case GeminiAction.Ribbon:
                return (breath+.83*Math.Sin(key*Math.Tau/36),.76*Math.Cos(key*Math.Tau/36));
            case GeminiAction.Magic:
            case GeminiAction.Stretch:
            case GeminiAction.Yawn:
                return (breath-2.2*Math.Sin(Math.PI*key/(action==GeminiAction.Yawn?43:31)),.4*Math.Sin(t*3));
            case GeminiAction.Groom:
            case GeminiAction.Pat:
            case GeminiAction.Horn:
            case GeminiAction.Tail:
            case GeminiAction.Orb:
                return (breath+.84*Math.Sin(key*Math.Tau/26),.86*Math.Sin(key*Math.PI/26));
            case GeminiAction.Angry:
            case GeminiAction.ReadingAngry when key>43:
                return (breath+1.65*Math.Sin(16*t),1.04*Math.Sin(8*t));
            case GeminiAction.Sulking:
                return (breath-.76*Math.Sin(4*t),-.65*Math.Sin(4*t));
            case GeminiAction.PointerRest:
                return (breath*1.17,.27*Math.Sin(clock*1.5));
            default:return (breath,0);
        }
    }

    // Premultiplied wine-red fabric. A hand, book, cup, keyboard or sleeve
    // passing in front of it must stay attached to the original drawing.
    static double Cloth(uint color)
    {
        int r=(byte)(color>>16),g=(byte)(color>>8),b=(byte)color;
        return Smooth(Math.Min(Math.Min(r-g-40,r-b-22),Math.Min(130-g,133-b))/32d);
    }

    // Include a narrow band of skin just above the top seam. Otherwise a
    // moving highlight on a stationary neckline looks like sliding paint.
    // Fade to zero before reaching foreground objects or the lower hem.
    double Surface(int x,int y,uint color,GeminiAction action,PetPose pose)
    {
        double fabric=Cloth(color);
        if(fabric>=1 || y>zone.Y+2 || y+5>=H ||
           action is GeminiAction.Pounce or GeminiAction.Splat or GeminiAction.ReadingAngry)
            return fabric;
        int r=(byte)(color>>16),g=(byte)(color>>8),b=(byte)color;
        if(r<150 || r-b<19 || g<b-16 || g>233 ||
           (pose==PetPose.Reading && (g>165 || y>=239)))return fabric;
        int i=y*W+x;
        double near=Math.Max(Cloth(source[i+W]),Cloth(source[i+2*W]));
        near=Math.Max(near,.72*Cloth(source[i+3*W]));
        near=Math.Max(near,.33*Cloth(source[i+4*W]));
        return Math.Max(fabric,near*Smooth((r-b-18)/14d));
    }

    public void Reset()
    {
        lastTime=double.NaN;
        cached=null;
        ResetResponse();
        speed=poseSpeed=default;
        zone=default;
        canTap=false;
        previousTouch=-1;
    }

    // Press within the original ellipse. A captured stroke can travel a
    // little farther at a turn without dropping the gesture.
    public bool Hit(Point fraction,bool rubbing=false)
    {
        if(!canTap || zone.Width==0)return false;
        double x=(fraction.X*W-zone.X)/zone.Width;
        double y=(fraction.Y*H-zone.Y)/zone.Height;
        return x*x+y*y<=(rubbing?1.82:.82);
    }

    public bool Tap(Point fraction,double now,bool rubbing=false)
    {
        if(!Hit(fraction,rubbing))return false;
        if(rubbing)return true; // contact velocity is sampled in TraceContact
        double x=(fraction.X*W-zone.X)/zone.Width;
        double y=(fraction.Y*H-zone.Y)/zone.Height;
        if(now-previousTouch>=.065)
        {
            // A mouse-down pauses the pet's sampling clock until release.
            // A long click should not spend its impulse on that paused time.
            lastTime=Math.Max(lastTime,now-1d/60);
            previousTouch=now;
            double bias=Math.Clamp(x*1.9,-1,1);
            // Spread the pressure over several integration steps. A new
            // stroke adds to the existing response without restarting it.
            double impulse=141-20*y;
            pendingLift=Math.Clamp(pendingLift+impulse,-181,181);
            pendingRoll=Math.Clamp(pendingRoll+.74*impulse*bias,-126,126);
            pendingSway=Math.Clamp(pendingSway-47*x,-72,72);
        }
        return true;
    }

    public ImageSource Apply(ImageSource frame, GeminiAction action, PetPose pose, double key,
        double now, double elapsed, Point position, double canvasWidth, bool mirror=false,
        bool leftward=false, Point? grip=null, bool perform=false, bool distracted=false, bool meshOnly=false)
    {
        // A live mouse drag uses the glide rig. The separate "held"
        // clip is used by the action preview and has its own center.
        Zone next=SampleZone(action,pose,key,leftward,elapsed,
            action==GeminiAction.Held && (meshOnly || frame is CroppedBitmap) && grip is null);
        if(frame is not BitmapSource bitmap || bitmap.PixelWidth!=W || bitmap.PixelHeight!=H)
        {
            Reset();
            return frame;
        }
        bool resume=double.IsNaN(lastTime)||now<lastTime||now-lastTime>.22;
        double dt=resume ? 0 : now-lastTime;
        bool entering=resume || lastAction!=action || (action==GeminiAction.None && pose!=lastPose);
        if(resume) Reset();
        if(mirror!=lastMirror)
        {
            MirrorResponse();
            speed.X=-speed.X;poseSpeed.X=-poseSpeed.X;
        }
        if(entering)
        {
            speed=poseSpeed=default;
            double impulse=action switch{
                GeminiAction.Land=>157,
                GeminiAction.Jump=>-78,
                GeminiAction.Held=>72,
                GeminiAction.Fall=>-48,
                GeminiAction.Splat=>146,
                GeminiAction.Poke=>137,
                GeminiAction.Pounce=>-92,
                GeminiAction.Angry=>82,
                GeminiAction.Typing=>45,
                _=>0
            };
            pendingLift=Math.Clamp(pendingLift+impulse,-210,210);
            pendingRoll=Math.Clamp(pendingRoll+impulse*.09,-90,90);
        }

        if(dt>.0001)
        {
            Vector observed=entering?default:(position-previous)*(W/Math.Max(1,canvasWidth)/dt);
            observed.X=Saturate(observed.X,1500)*(mirror?-1:1);
            observed.Y=Saturate(observed.Y,1500);
            // Integrate acceleration at a fixed maximum step so a brief
            // cursor flick has comparable momentum at 30, 60 and 144 Hz.
            int steps=(int)Math.Ceiling(dt*240);
            double h=dt/steps;
            double response=1-Math.Exp(-18*h);
            // Inertia is driven by changes in velocity, not a constant sine
            // wave or a kick for each pixel travelled. Ignore cuts and flips.
            bool continuous=!entering && zone.Width>0 && next.Width>0 && mirror==lastMirror &&
                Math.Abs(next.Y-zone.Y)<28 && Math.Abs(next.X-zone.X)<22;
            if(!continuous)poseSpeed=default;
            Vector local=continuous?new Vector(Saturate((next.X-zone.X)/dt,155),
                Saturate((next.Y-zone.Y)/dt,285)):default;
            double bodyFilter=1-Math.Exp(-24*h);
            bool stride=action is GeminiAction.Walk or GeminiAction.Dash or GeminiAction.Chase
                or GeminiAction.GoingToBed or GeminiAction.ReminderApproach or GeminiAction.ReminderReturn;
            for(int i=0;i<steps;i++)
            {
                double lag=dt-(i+.5)*h;
                double t=elapsed-lag;
                Vector change=(observed-speed)*response;
                speed+=change;
                Vector relative=(local-poseSpeed)*bodyFilter;
                poseSpeed+=relative;
                var (drive,roll)=Drive(action,pose,now-lag,t,key);
                Integrate(h,now-lag,drive,roll,change,relative,stride);
            }
        }
        zone=next;
        // The visual pass must never replace sleep, book disturbances or meal handling.
        canTap=zone.Width>0 && (action==GeminiAction.None && pose==PetPose.Idle ||
            action is GeminiAction.Look or GeminiAction.Wave or GeminiAction.Walk or GeminiAction.Magic);
        lastPose=pose;
        lastAction=action;
        lastTime=now;
        previous=position;
        lastMirror=mirror;
        // Continue integrating behind the book, screen edge or a prone pose,
        // but never move the occluding artwork.
        if(meshOnly || zone.Width<=0)return frame;
        Panel panel=Fabric;
        bool acting=perform && GemmaPerformance.Supports(action,pose);
        bool moving=Math.Abs(panel.Move.X)+Math.Abs(panel.Move.Y)+Math.Abs(panel.Lower)+
                    Math.Abs(panel.Tilt)+Math.Abs(panel.Twist)>=.025;
        if(!acting && !moving)
            return frame;
        if(target==null){
            source=new uint[W*H];output=new uint[W*H];
            target=new WriteableBitmap(W,H,96,96,PixelFormats.Pbgra32,null);
        }
        if (!ReferenceEquals(cached,bitmap))
        {
            var pixels=bitmap.Format==PixelFormats.Pbgra32?bitmap:new FormatConvertedBitmap(bitmap,PixelFormats.Pbgra32,null,0);
            pixels.CopyPixels(source,W*4,0);
            cached=bitmap.IsFrozen?bitmap:null;
        }
        Array.Copy(source,output,source.Length);
        if(acting)GemmaPerformance.Draw(source,output,action,pose,(int)key,elapsed,distracted);
        if(!moving)
        {
            target.WritePixels(new Int32Rect(0,0,W,H),output,W*4,0);
            return target;
        }
        int top=Math.Max(0,(int)(zone.Y-zone.Height)),bottom=Math.Min(H,(int)(zone.Y+zone.Height+1));
        int start=Math.Max(0,(int)(zone.X-zone.Width)),end=Math.Min(W,(int)(zone.X+zone.Width+1));
        for(int y=top;y<bottom;y++)for(int x=start;x<end;x++)
        {
            double u=(x-zone.X)/zone.Width,v=(y-zone.Y)/zone.Height;
            // Carry the two panels together, with a soft attachment at
            // the collar, sides and lower seam. Keep the middle nearly rigid.
            var delta=panel.At(u,v);
            if(delta==default)continue;
            double w=1;
            int pixel=y*W+x;
            if(zone.Guard)w*=Surface(x,y,source[pixel],action,pose);
            if(w<.001 || (source[pixel]>>24)<255)continue;
            if(grip is { } lockPoint)
            {
                double dx=x-lockPoint.X*W,dy=y-lockPoint.Y*H;
                w*=Smooth((Math.Sqrt(dx*dx+dy*dy)-5)/23);
            }
            double sx=x-w*delta.X,sy=y-w*delta.Y;
            if(sx<0 || sx>=W-1 || sy<0 || sy>=H-1)continue;
            int ix=(int)sx,iy=(int)sy,idx=iy*W+ix;
            int fx=(int)((sx-ix)*256),fy=(int)((sy-iy)*256);
            uint sampled=Mix(Mix(source[idx],source[idx+1],fx),Mix(source[idx+W],source[idx+W+1],fx),fy);
            if((sampled>>24)!=255)continue;
            output[pixel]=zone.Guard ?
                Mix(source[pixel],sampled,(int)(Surface(ix,iy,sampled,action,pose)*256)) : sampled;
        }
        target.WritePixels(new Int32Rect(0,0,W,H),output,W*4,0);
        return target;
    }

    static uint Mix(uint a,uint b,int amount)
    {
        const uint mask=0x00ff00ff;
        uint p=(uint)amount,q=256-p;
        return (((a&mask)*q+(b&mask)*p)>>8&mask) |
            ((((a>>8&mask)*q+(b>>8&mask)*p)>>8&mask)<<8);
    }
}
