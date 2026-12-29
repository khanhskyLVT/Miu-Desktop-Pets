using System.Windows;
using static System.Math;

namespace MiuDesktop;

// Secondary constraints on the output of the Cubism keyforms. Coordinates in
// this pass are logical stage pixels, independent of texture and display DPI.
internal sealed class GemmaActionPose
{
    readonly string name;
    readonly string profile;
    double eyeX,eyeY,open,smile,annoyance,headTilt,shift,lean,reveal,nod;
    double pitch,swing,flick,slope,eyeSpacing,scan;
    Vector gaze,hair,ribbon,knees,pin;
    bool carried;
    GemmaMotion.Panel panel;
    internal double Breath {get;private set;}
    internal double Breeze {get;private set;}

    internal GemmaActionPose(string name,string profile="Gemma")
    {
        this.profile=profile;
        // Only Gemma's source poses are centred for these two actions.
        // The other three already contain the edge approach in the art.
        this.name=profile!="Gemma" && name is ("lean" or "peek") ? "edge" : name;
    }
    static double S(double v){v=Clamp(v,0,1);return v*v*(3-2*v);}
    static double Square(double a)=>a*a;
    static double Falloff(double dx,double dy)
    {
        double q=1-dx*dx-dy*dy;
        return q<=0?0:q*q;
    }
    internal void Sample(double k,double t,double dt,GemmaMotion? motion,Vector reading,
        bool sulking,GeminiFollowThrough? fabric,Vector legs,Point? grip,GeminiCarryExpression? expression)
    {
        carried=grip.HasValue;
        if(grip is { } point)pin=new Vector(point.X*384,point.Y*416);
        knees=legs;
        ribbon=fabric?.RibbonOffset??default;
        hair=fabric?.HairOffset??default;
        panel=motion?.Fabric??default;
        double scale=name switch{
            "sleeping"=>.87, "glide"=>1, "reading" or "coding" or "tea" or "eating"=>.72,
            "peek" or "lean"=>.4, _=>.29};
        Breath=scale*Sin((name=="sleeping"?1.34:1.82)*t);
        Breeze=.67*Sin(t*1.91-.5)+.23*Sin(t*3.44-.83);
        if(name=="lean"){
            shift=152*S((k-1)/19)*S((69-k)/20);
            lean=S((k-8)/12)*S((58-k)/9);
        }
        if(name=="peek"){
            shift=341*S(k/14)*S((69-k)/15);
            reveal=S((k-7)/15)*S((62-k)/16);
            nod=Sin((k-17)*.23);
        }
        (eyeX,eyeY)=profile!="Gemma" ? name switch{
            "reading"=>(profile=="Gemini"?208:204,173),
            "glide"=>profile=="Gemini"?(231.55,71.2):profile=="DeepSeek"?(248.75,69.7):(248.7,70.6),
            _=>(0d,0d)} : name switch{
            "reading"=>(204,173),"coding"=>(187,162),"typing"=>(192,70),"glide"=>(285,73),
            "wave"=>(191,65),"magic"=>(190,66),_=>(0,0)};
        if(eyeX==0)return;
        bool drawn=name is "wave" or "magic";
        slope=name switch{"reading"=>-.16,"coding"=>-.065,"wave"=>-.24,"magic"=>-.32,_=>-.05};
        eyeSpacing=name switch{"reading"=>10.85,"coding"=>10.45,"typing"=>8.5,_=>10};
        if(profile!="Gemma")
        {
            slope=name=="reading"?0:profile=="DeepSeek"?-.134:-.028;
            eyeSpacing=name=="reading" ? profile=="Gemini"?11.25:profile=="DeepSeek"?13.6:11.75 :
                profile=="Gemini"?9.15:profile=="DeepSeek"?10.45:8;
        }
        double line=t/(name=="reading"?2.5:1.85);
        double progress=line-Floor(line);
        scan=drawn||carried||name=="glide"?0:name=="typing"?.63*Sin(t*6.3):
            (2*(S(progress/.83)-S((progress-.85)/.15))-1)*(name=="reading"?1.23:1.02);
        double envelope=S(t/.26);
        pitch=envelope*(drawn?1.28*Sin(t*4.7):.62*Sin(2.15*t));
        swing=envelope*((drawn?1.4:.78)*Sin(2.78*t-.53)+.47*Sin(4.4*t));
        flick=envelope*Sin(t*9.7)*Exp(-Square(((t+.8)%2.4-1.31)/.23));
        double a=1-Exp(-dt*12);
        annoyance+=((sulking?1:0)-annoyance)*a;
        var target=expression is { } face ? new Vector(face.GazeX,face.GazeY) :
            name=="reading"?reading:default;
        if(target.LengthSquared>1)target.Normalize();
        gaze+=(target-gaze)*a;
        headTilt=.041*gaze.X+.055*annoyance;
        smile=expression is { } mouth?mouth.Smile-mouth.Surprise:0;
        double phase=(t+1.28)%4.55;
        open=drawn?1:expression is { } eyes?Clamp(eyes.EyeOpen+.05*eyes.Surprise,.11,1.08):
            1-.76*Square(Max(0,1-Abs(phase-.1)/.108))-.14*annoyance;
    }

    const double unit=1.28/416;
    float[] freedom=[];

    // A moving vertex influences whole triangles, even when their other
    // vertices are fixed. Pin any triangle touching or crossing the seam.
    // Ramp down before contact to avoid a pop as a pose changes.
    void PinSeam(float[] pairs,int[] indices)
    {
        if(freedom.Length<pairs.Length/2)freedom=new float[pairs.Length/2];
        System.Array.Fill(freedom,1f,0,pairs.Length/2);
        double line=(208-panel.SeamY)*unit;
        for(int i=0;i<indices.Length;i+=3){
            int a=indices[i],b=indices[i+1],c=indices[i+2];
            double bottom=Min(pairs[a*2+1],Min(pairs[b*2+1],pairs[c*2+1]));
            if(bottom>=line+3*unit)continue;
            float amount=(float)S((bottom-line)/(3*unit));
            freedom[a]=Min(freedom[a],amount);
            freedom[b]=Min(freedom[b],amount);
            freedom[c]=Min(freedom[c],amount);
        }
    }
    internal bool NeedsSeam=>panel.Area.Width>0 && panel.Area.Height>0;
    internal void Apply(float[] pairs,int index,int[] indices)
    {
        bool loose=carried||hair.LengthSquared+ribbon.LengthSquared>.001;
        var contact=panel.Area;
        bool spring=contact.Width>0 && contact.Height>0;
        if(spring)PinSeam(pairs,indices);
        for(int n=0;n<pairs.Length;n+=2){
            double x=192+pairs[n]/unit,y=208-pairs[n+1]/unit;
            double dx=0,dy=0;
            if(name=="lean")
                dx+=shift+lean*(-12+13*S((y-66)/50)-57*S((y-133)/217));
            if(name=="peek"){
                if(index==0)dx+=shift;
                else{
                    double edge=S((374-x)/67);
                    // Pivot about the gripping hand. The lower hem turns
                    // outside the screen instead of collapsing to a line.
                    double u=x-301,v=y-137;
                    dx+=84+88*(1-reveal)+edge*(3*nod-3)-.134*u+.50*v;
                    dy+=edge*nod*2-.50*u-.134*v;
                }
            }
            if(eyeX!=0 && Abs(y-eyeY)<63 && Abs(x-eyeX)<61){
                double ex=x-eyeX,ey=y-eyeY;
                double weight=Falloff(ex/60,ey/62);
                dx+=weight*(swing+gaze.X*2.35-headTilt*ey);
                dy+=weight*(pitch+gaze.Y*2-2.4*annoyance+headTilt*ex);
                dy+=1.3*flick*Falloff((Abs(ex)-22)/18,(ey+38)/16);
                double localY=ey-slope*ex;
                double iris=Falloff((Abs(ex)-eyeSpacing)/9.4,localY/8.5);
                dx+=iris*(scan*(1-gaze.LengthSquared)+1.38*gaze.X);
                dy+=iris*(gaze.Y-.91*(1-open)*localY);
                dy+=Falloff(ex/10,(ey-11)/6)*(annoyance+smile)*.85;
            }
            if(spring && freedom[n/2]>0){
                double cx=(x+dx-contact.X)/contact.Width,cy=(y+dy-contact.Y)/contact.Height;
                if(Abs(cx)<1 && Abs(cy)<1){
                    Vector delta=panel.At(cx,cy)*freedom[n/2];
                    dx+=delta.X;
                    dy+=delta.Y;
                }
            }
            if(loose){
                double fringe=S((y-76)/138)*S((335-y)/85)*S((Abs(x-218)-18)/55);
                double tip=S((y-145)/94)*S((128-x)/83);
                double knee=S((y-213)/117)*S((x-70)/65);
                double ax=hair.X*fringe+ribbon.X*tip+knees.X*knee;
                double ay=hair.Y*fringe+ribbon.Y*tip+knees.Y*knee;
                dx+=ax;
                dy+=ay;
                if(carried){
                    double free=S((Square(x-pin.X)+Square(y-pin.Y))/2000);
                    dx*=free;dy*=free;
                }
            }
            pairs[n]+=(float)(dx*unit);
            pairs[n+1]-=(float)(dy*unit);
        }
    }
}
