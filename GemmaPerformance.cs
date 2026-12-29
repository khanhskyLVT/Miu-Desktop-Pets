using System;
using static MiuDesktop.GeminiIdleRig;
using static System.Math;

namespace MiuDesktop;

// Register the standing layers to existing near-frontal keyframes. Keep the
// hand-drawn expression, props and pose; carry only the local joint motion.
internal static class GemmaPerformance
{
    static double Ease(double x,double a,double b)
    {
        double t=Clamp((x-a)/(b-a),0,1);
        return t*t*(3-2*t);
    }

    internal static bool Supports(GeminiAction action,PetPose pose) =>
        action is GeminiAction.Wave or GeminiAction.Clone or GeminiAction.Reminder
            or GeminiAction.Magic or GeminiAction.Typing ||
        action==GeminiAction.None && pose is PetPose.Coding or PetPose.Reading;

    internal static void Draw(uint[] src,uint[] dst,GeminiAction action,PetPose pose,int key,
        double t,bool distracted)
    {
        bool reading=action==GeminiAction.None && pose==PetPose.Reading;
        bool coding=action==GeminiAction.None && pose==PetPose.Coding;
        bool typing=action==GeminiAction.Typing;
        bool work=coding||reading||typing;
        bool spell=action==GeminiAction.Magic;
        // Follow the same breathing curve as the source sheet, not the
        // wall clock. Long activities can repeat only a subset of the keys.
        double x0=reading?203.7:coding?187.5:typing?192.1:spell?190:191.3;
        double y0=reading?172.7+1.55*Sin(Tau*key/81):coding?162.2+.48*Sin(Tau*key/67):
            typing?70.55:spell?66:65.2;
        double scale=reading?1.14:coding?1.1:typing?.91:.96;
        double slope=reading?-.16:coding?-.065:typing?-.05:spell?-.32:-.24;
        double envelope=Ease(t,0,.26)*(spell?Ease(key,31,24):1);
        if(envelope<=0)return;
        // The wave has a drawn closed-eye smile and magic already has an
        // expression. Preserve both. Glancing away from the book takes priority.
        double blinkTime=(t+1.22) % (reading?3.89:coding?3.37:2.92);
        double closed=work&&!distracted?Ease(blinkTime,2.06,2.13)*Ease(blinkTime,2.28,2.17):0;
        double line=t/(reading?2.5:1.85);
        double phase=line-Floor(line);
        double scan=(Ease(phase,0,.83)-Ease(phase,.85,1))*2-1;
        double look=typing?.63*Sin(t*6.3):scan*(reading?1.23:1.02);
        double pulse=typing?Sin(4*PI*t):Sin(2.15*t);
        double swing=(work?.85:1.44)*Sin(t*2.78-.53)+.55*Sin(t*4.4);
        double pitch=work?.65*pulse:1.36*Sin(4.7*t);
        double flick=Sin(9.7*t)*Exp(-Pow(((t+.8)%2.4-1.31)/.23,2));
        int top=(int)y0-65, bottom=(int)y0+(int)(37*scale);
        for(int y=Max(2,top);y<bottom;y++)
        for(int x=(int)x0-50;x<=x0+50;x++)
        {
            double u=(x-x0)/scale,v=(y-y0)/scale-u*slope;
            double side=Abs(u);
            int i=y*Width+x;
            // The ear tips were absent in the PSD. Pivot the original ears
            // above the crown, outside the front hair matte.
            double ear=Ease(-v,24,47)*Ease(-v,63,53)*Ease(side,10,21)*Ease(side,42,30);
            double fringe=GemmaLayers.FringeWeight(191.5+u,64+v);
            double lockMotion=fringe*Ease(v,-30,9)*Ease(side,9,20);
            double nod=Ease(side,37,20)*Ease(v,31,10)*Ease(v,-55,-34);
            double dx=envelope*(ear*Sign(u)*(1.75*flick+.47*pulse)+lockMotion*swing);
            double dy=envelope*(nod*pitch+ear*(1.34*flick+.54*pulse)+lockMotion*.42*pulse);
            if(Abs(dx)+Abs(dy)<.01)continue;
            dst[i]=side<22 && Abs(v)<10
                ? ScholarRig.FaceSample(src,x-dx,y-dy)
                : ScholarRig.Sample(src,x-dx,y-dy);
        }
        if(!work||distracted)return;
        // Separate eyelids from iris motion. Each eye has its own baseline,
        // including the stronger downward angle while looking at the book.
        for(int side=-1;side<=1;side+=2)
        {
            double cx=x0+side*(reading?10.85:coding?10.45:8.5);
            double cy=y0+(cx-x0)*slope+pitch*envelope;
            double modelX=side<0?181.3:200.9;
            double modelY=side<0?64.65:63.7;
            for(int y=(int)cy-7;y<=cy+5;y++)
            for(int x=(int)cx-7;x<=cx+7;x++)
            {
                double u=(x-cx)/scale,v=(y-cy-(x-cx)*slope)/scale;
                double arch=Sqrt(Max(0,1-u*u/34));
                double upper=-3.6*arch-.14*side*u,lower=1.86*arch;
                double lid=upper+(lower-upper)*closed;
                double edge=Ease(Abs(u),6.5,4.1);
                int at=y*Width+x;
                uint color=dst[at];
                double inside=edge*Ease(v,upper+.85,upper+1.79)*Ease(v,lower+.2,lower-.65);
                if(inside>0 && closed<.99)
                {
                    double sx=modelX+u,sy=modelY+v+.56;
                    uint iris=GemmaLayers.IrisAt((int)Round(sx),(int)Round(sy),sx-look,sy-.44,color);
                    color=Mix(color,iris,inside*.86*envelope);
                }
                if(closed>0)
                {
                    uint skin=GemmaLayers.SkinAt((int)Round(modelX+u),(int)modelY,src[(int)(cy+4)*Width+x]);
                    double cover=edge*Ease(v,upper-2,upper-.18)*
                        Max(Ease(v,lid+.8,lid-.44),Ease(closed,.56,.94)*Ease(v,3.5,1.85));
                    color=Mix(color,skin,cover*Ease(closed,0,.31));
                    color=Mix(color,0xff48202d,edge*Ease(Abs(v-lid),1.27,.16)*Ease(closed,.08,.45));
                }
                dst[at]=color;
            }
        }
    }
}
