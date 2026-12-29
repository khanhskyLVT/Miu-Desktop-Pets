using System;

namespace MiuDesktop;

internal sealed partial class GemmaMotion
{
    // Half extents measured on the unmirrored 384x416 drawings. A guarded
    // panel follows the wine-red fabric only, behind any foreground prop.
    internal readonly record struct Zone(double X,double Y,double Width=36,double Height=24,
        double Gain=1,bool Side=false,bool Guard=false);

    // Sample the same fractional key as the Cubism pose. Integer keys turn
    // a smooth rising shoulder into a sequence of artificial impacts.
    static Zone SampleZone(GeminiAction action,PetPose pose,double key,bool left,double t,bool heldPreview)
    {
        Zone At(int k)=>heldPreview
            ? Track(k,[(0,233,135),(5,235,146),(10,230,136),(14,233,136)],32,20)
            : Region(action,pose,k,left,t);
        int i=(int)key;
        var a=At(i);
        double f=key-i;
        if(f<=0 || a.Width<=0)return a;
        int wrap=action switch{
            GeminiAction.Dash or GeminiAction.Chase or GeminiAction.GoingToBed or
                GeminiAction.ReminderApproach or GeminiAction.ReminderReturn=>17,
            GeminiAction.Climb or GeminiAction.WindowClimb or GeminiAction.Slide or GeminiAction.Ceiling=>13,
            GeminiAction.Held=>15, GeminiAction.LowBattery=>24, GeminiAction.Ribbon=>36,
            _=>0
        };
        var b=At(i+1==wrap?0:i+1);
        if(b.Width<=0)return a;
        return a with {
            X=a.X+(b.X-a.X)*f, Y=a.Y+(b.Y-a.Y)*f,
            Width=a.Width+(b.Width-a.Width)*f,Height=a.Height+(b.Height-a.Height)*f,
            Gain=a.Gain+(b.Gain-a.Gain)*f
        };
    }

    static Zone Track(int k,ReadOnlySpan<(int Key,int X,int Y)> keys,
        double w,double h,double gain=1,bool side=false,bool guard=false)
    {
        for(int i=1;i<keys.Length;i++)
        {
            var (a,x,y)=keys[i-1];
            var (b,u,v)=keys[i];
            if(k<=b)
            {
                double t=Math.Clamp((k-a)/(double)(b-a),0,1);
                return new(x+t*(u-x),y+t*(v-y),w,h,gain,side,guard);
            }
        }
        return new(keys[^1].X,keys[^1].Y,w,h,gain,side,guard);
    }

    static Zone RunZone(int k,bool left) => left
        ? Track(k,[(0,158,156),(2,158,162),(5,164,154),(6,164,150),(8,158,160),
            (11,160,166),(15,160,146),(16,159,151)],23,18,1,true)
        : Track(k,[(0,234,154),(2,230,165),(6,231,145),(8,231,157),(11,231,164),
            (15,234,145),(16,234,149)],23,19,1,true);

    static Zone Climbing(int k)=>Track(k,[(0,293,163),(2,300,156),(5,300,129),
        (6,297,120),(7,294,133),(10,294,142),(12,292,154)],18,15,.89,true,true);

    static Zone Reading => new(198,235,42,11,.7,Guard:true);
    static Zone Sleeping => new(189,240,21,19,.9,Side:true,Guard:true);

    static Zone Daily(PetPose pose,int k)=>pose switch
    {
        PetPose.Idle => new(192,131),
        PetPose.Skincare => Track(k,[(0,187,126),(27,182,126),(51,183,127),(71,188,127)],27,17,.9,guard:true),
        PetPose.Selfie => Track(k,[(0,180,128),(8,179,127),(29,188,126),(44,186,127),(70,179,128)],30,20,.95),
        PetPose.Coding => new(187,238,37,21,.86),
        PetPose.Tea => new(190,122,26,12,.78,Guard:true),
        PetPose.Eating => Track(k,[(0,188,125),(34,192,126),(57,184,125)],26,17,.88,guard:true),
        PetPose.Sleeping => Sleeping,
        PetPose.Reading => Reading,
        // Classic fallback uses eight samples of each 17-frame run.
        PetPose.RunRight or PetPose.RunLeft => RunZone((k%8)*17/8,pose==PetPose.RunLeft),
        PetPose.Jump => Track(k%8,[(0,192,131),(1,198,149),(2,186,104),(3,196,155),(4,200,192)],29,19,.8),
        _ => default
    };

    static Zone Recovery(int k)
    {
        if(k<=11)return Track(k,[(0,200,192),(4,197,206),(6,198,217),(8,196,263),(11,199,270)],26,16,.9,guard:true);
        if(k<25)return default; // Lying face down. Only the back and hair are visible.
        return Track(k,[(25,187,289),(28,185,279),(30,186,256),(32,193,226),
            (33,194,213),(34,193,206),(35,192,175),(36,191,143),(37,192,131)],24,16,.85,guard:true);
    }

    static Zone StandUp(int k)
    {
        if(k<6)return Reading;
        if(k<13)return default; // The book is raised to the collar.
        if(k<20)return Track(k,[(13,224,249),(18,226,258),(19,226,260)],12,11,.55,guard:true);
        return Track(k,[(20,210,265),(23,210,266),(28,210,259),(30,208,263),
            (32,205,245),(34,203,237),(36,202,226),(38,199,205),(42,197,177),
            (51,193,140),(58,193,144),(64,193,139),(68,194,141),(79,192,131)],29,18,.94,guard:true);
    }

    static Zone WakeUp(int k)
    {
        if(k<=8)return Sleeping;
        if(k<22)return default; // Arms and knees overlap while sitting up.
        return Track(k,[(22,184,251),(26,186,240),(30,187,222),(34,192,213),
            (38,194,213),(42,195,178),(44,194,169),(46,193,156),(48,192,139),
            (50,192,129),(56,192,131)],30,19,.91,guard:true);
    }

    static Zone Pounce(int k)=>k switch
    {
        0 => new(239,180,24,17,.8,Guard:true),
        <=3 => Track(k,[(1,235,276),(2,240,292),(3,242,279)],20,15,.75,guard:true),
        <=8 => Track(k,[(4,208,212),(5,203,199),(6,205,213),(7,198,250),(8,203,261)],15,11,.74,true,true),
        <=10 => Track(k,[(9,246,309),(10,243,328)],18,12,.73,guard:true),
        _ => new(244,366,17,16,.68,Guard:true)
    };

    static Zone Region(GeminiAction action,PetPose pose,int k,bool leftward,double elapsed)
    {
        switch(action)
        {
            case GeminiAction.None:return Daily(pose,k);
            case GeminiAction.Look:
            case GeminiAction.Sulking:
            case GeminiAction.Angry:
            case GeminiAction.Poke:return new(192,131);
            case GeminiAction.Wave:
            case GeminiAction.Reminder:
            case GeminiAction.Clone:return new(192,129,33,22);
            case GeminiAction.Magic:return new(184,122,31,20);
            case GeminiAction.Glide:
            case GeminiAction.Held:return new(269,145,35,22);
            case GeminiAction.Dash:
            case GeminiAction.Chase:
            case GeminiAction.ReminderApproach:
            case GeminiAction.ReminderReturn:
            case GeminiAction.GoingToBed:return RunZone(k,leftward);
            case GeminiAction.Walk:
                return Track(k,[(0,192,131),(2,220,128),(4,218,124),(8,231,124),
                    (12,227,139),(15,230,142),(20,231,130),(24,232,135),(28,230,137),
                    (32,231,131),(36,227,139),(38,229,142),(42,223,124),(44,218,127),
                    (46,196,129),(47,192,131)],k<5||k>42?29:22,19,1,k>=5&&k<=42);
            case GeminiAction.Jump:
                return Track(k,[(0,192,131),(2,196,166),(4,200,192),(5,195,160),(6,192,136),(8,182,141)],32,21);
            case GeminiAction.Fall:
                return Track(k,[(0,182,141),(3,193,145),(7,197,172),(10,199,201),(13,200,192)],31,21);
            case GeminiAction.Land:
                return Track(k,[(0,200,192),(3,193,206),(5,191,189),(8,189,162),(10,192,131)],31,21);
            case GeminiAction.Splat:return Recovery(k);
            case GeminiAction.Perch:
                if(elapsed>=GeminiBehavior.PerchApproachSeconds)return new(195,135,30,20,.82);
                return Track(k,[(0,192,131),(6,195,145),(8,195,159),(10,195,179),
                    (12,196,193),(14,195,183),(16,193,168),(20,193,150),(25,195,136)],30,20);
            case GeminiAction.Climb:
            case GeminiAction.WindowClimb:
            case GeminiAction.Slide:return Climbing(k);
            case GeminiAction.Ceiling:return elapsed<1.25?new(269,145,35,22):Climbing(k);
            case GeminiAction.Lean:
                return Track(k,[(0,192,131),(3,197,129),(6,218,126),(9,250,123),
                    (12,286,124),(15,319,125),(18,340,125),(21,345,124),(43,344,127),
                    (48,344,126),(51,340,126),(54,320,125),(57,290,125),(60,256,125),
                    (63,225,123),(66,201,126),(69,192,131)],27,16,.85,guard:true);
            case GeminiAction.Peek:
                // Match the displacement baked by PeekAt. The middle portion
                // shows only a head and fingertips at the screen boundary.
                double exit=Smooth(k/14d)*Smooth((69-k)/15d);
                return exit>.64 ? default : new(192+341*exit,131,34,22,.9);
            case GeminiAction.Groom:
            case GeminiAction.Orb:
            case GeminiAction.Pat:
            case GeminiAction.Horn:
            case GeminiAction.Tail:return new(185,127,30,19,.96);
            case GeminiAction.Stretch:return new(190,145,28,18,.98);
            case GeminiAction.Yawn:return new(186,132,28,19,.92);
            case GeminiAction.Sneeze:
                return Track(k,[(0,192,131),(5,191,127),(10,183,126),(13,193,148),
                    (17,193,148),(24,195,133),(35,192,131)],27,16,1,guard:true);
            case GeminiAction.Typing:return new(195,129,30,18,.8,Guard:true);
            case GeminiAction.Ribbon:
                return Track(k,[(0,194,244),(12,201,241),(21,203,243),(30,193,246),(35,194,244)],32,15,.8,guard:true);
            case GeminiAction.Pounce:return Pounce(k);
            case GeminiAction.PointerRest:return new(245,365,17,16,.68,Guard:true);
            case GeminiAction.LowBattery:return Track(k,[(0,208,134),(5,218,138),
                (10,215,143),(16,212,142),(20,206,143),(23,208,136)],26,17,.9,guard:true);
            case GeminiAction.Waking:return WakeUp(k);
            case GeminiAction.ReadingAngry:return StandUp(k);
            default:return default;
        }
    }
}
