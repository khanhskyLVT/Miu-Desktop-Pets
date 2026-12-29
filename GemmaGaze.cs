using System;
using System.Windows;
using static System.Math;
using static MiuDesktop.GeminiIdleRig;

namespace MiuDesktop;

// Same eye/head/hair timing as GPT Chan, with landmarks measured on Gemma's
// standing drawing. Keep a pristine copy of each eye to avoid cumulative blur.
internal sealed class GemmaGaze
{
    readonly uint[] art;
    readonly uint[] face=new uint[Width*88];
    internal readonly ScholarMotion Motion;

    public GemmaGaze(uint[] neutral,Random random)
    {
        Motion=new ScholarMotion(random);
        art=neutral;
        Array.Copy(art,face,face.Length);
    }

    static double Ease(double x,double a,double b)
    {
        double t=Clamp((x-a)/(b-a),0,1);
        return t*t*(3-2*t);
    }

    // Translate the original two-colour irises under fixed eyelashes first,
    // then project the head once. Each sample starts from the original skin.
    public void Prepare(Vector eyes,double open,GemmaExpression emotion=default)
    {
        for(int y=66;y<=79;y++)
            Array.Copy(art,y*Width+175,face,y*Width+175,33);
        eyes=emotion.Eyes(eyes);
        open=emotion.Open(open);
        PaintEye(181.3,64.65,181.95,.12,eyes,open);
        PaintEye(200.9,63.70,200.18,-.12,eyes,open);
        if(emotion.Visible)Expression(emotion);
    }

    private void Expression(GemmaExpression emotion)
    {
        // Model-space coordinates, before the neck and head projection. Work
        // from a clean plate each sample, including the first neutral frame.
        double warm=emotion.Blush, peak=emotion.Peak;
        for(int y=66;y<=79;y++)
        for(int x=175;x<=207;x++)
        {
            int i=y*Width+x;
            double u=x-191.2,v=y-70.1+.05*u;
            double d=Abs(u);
            double edge=Ease(v,-3.65,-1)*Ease(v,5.1,2.2)*Ease(d,15.7,12.5);
            double cheek=Exp(-Pow((d-10.45)/4.87,2)-Pow((v+.65)/2.38,2));
            double tint=warm*edge*((.45+.23*peak)*cheek+.075*Exp(-.19*v*v));
            uint c=Mix(face[i],0xffff6477,tint);
            // Short diagonal cheek marks under the lower lids.
            double h=Abs(d+.44*v-10.6);
            double stripe=Min(h,Abs(h-2.32));
            c=Mix(c,0xffca3655,edge*warm*Ease(stripe,.75,.07)*Ease(Abs(v+.45),1.38,.38)*.48);
            double glint=Ease(Abs(d-12.65),1.14,.12)*Ease(Abs(v+1.14),.95,.1);
            c=Mix(c,0xfffff7ed,glint*warm*(.28+.48*peak));
            if(d<6 && y>=71)
            {
                double mouth=y-74.72+.045*u+.73*(1-peak)*Pow(d/4,2);
                double arc=Sqrt(Max(0,1-u*u/16.5));
                double top=-.23-1.63*peak*arc+.08*Cos(1.3*u);
                double bottom=.24+peak*arc*2.24;
                double lip=Ease(d,4.65,3.32)*Ease(mouth,top-.5,top+.36)*Ease(mouth,bottom+.4,bottom-.46);
                c=Mix(c,0xff782139,warm*lip*(.64+.36*peak));
                double tip=mouth-2.13;
                double tongue=Ease(Pow(u/2.86,2)+Pow(tip/2.45,2),1.13,.69)*Ease(mouth,-.34,.55);
                uint pink=Mix(0xffd44261,0xffff93a3,Ease(tip,-1.6,1.17));
                pink=Mix(pink,0xffffc0bb,.68*Ease(Abs(u+1.27),1.2,.1)*Ease(Abs(tip-.4),.99,.13));
                c=Mix(c,pink,peak*tongue);
            }
            face[i]=c;
        }
    }

    void PaintEye(double cx,double cy,double pupil,double slope,Vector eyes,double open)
    {
        double dx=eyes.X*1.75+(cx-pupil)*.65*Abs(eyes.X),dy=eyes.Y*1.12;
        double closure=Ease(open,.4,.035);
        double focus=Ease(Abs(dx)+Abs(dy),0,.6);
        for(int x=(int)cx-6;x<=cx+6;x++)
        {
            double u=x-cx;
            double edge=Ease(Abs(u),6.15,4.3);
            double arc=Sqrt(Max(0,1-u*u/33));
            double line=cy+slope*u;
            double top=line-2.62*arc;
            double bottom=line+2.93*arc;
            double lid=top+(line+1.4*arc-top)*(1-open);
            uint skin=GemmaLayers.SkinAt(x,(int)cy,art[69*Width+x]);
            for(int y=58;y<=69;y++)
            {
                int at=y*Width+x;
                uint original=art[at];
                double window=edge*Ease(y,top+.02,top+1.18)*Ease(y,bottom+.35,bottom-.64);
                uint result=original;
                if(window>0 && focus>0 && open>0)
                {
                    double sx=x-dx,sy=Clamp(y-dy,cy-1.8,cy+2.46+Max(0,-dy-1.12)*2.5);
                    double du=(sx-pupil)/3.42,dv=(sy-cy)/3.32;
                    double iris=Ease(du*du+dv*dv,1.18,.67);
                    uint white=Mix(skin,0xfffdf9f7,.84);
                    uint tint=ScholarRig.FaceSample(art,sx,sy);
                    uint translated=GemmaLayers.IrisAt(x,y,sx,sy,Mix(white,tint,iris));
                    double up=Ease(dy,-1.12,-2.01);
                    if(up>0)
                    {
                        translated=Mix(translated,white,up*Ease(y,cy-.18,cy+1.42));
                        double shine=Ease(Abs(sx-pupil+.72),1.15,.1)*Ease(Abs(y-cy+.64),1.02,.06);
                        translated=Mix(translated,0xfffcfaff,up*shine*.9);
                    }
                    result=Mix(original,translated,window*focus);
                }
                if(open<1)
                {
                    double sweep=Ease(y,lid+.93,lid-.28)*Ease(open,1,.68);
                    double cover=edge*Ease(y,top-2.4,top-.7)*
                        Max(sweep,closure*Ease(y,bottom+1.3,bottom-.17));
                    result=Mix(result,skin,cover);
                    double lash=edge*Ease(Abs(y-lid),1.41,.23)*Ease(open,1,.54);
                    result=Mix(result,0xff492231,lash);
                }
                face[at]=result;
            }
        }
    }

    public uint Sample(double x,double y)=>ScholarRig.FaceSample(face,x,y);

    // An inverse rigid turn about the neck, followed by slight foreshortening.
    // The bangs and ears move with the skull. The tips lag behind the turn.
    internal readonly struct Projection(Vector head,double breath,double roots,double tips)
    {
        readonly double c=Cos(.065*head.X),s=Sin(.065*head.X);
        readonly double invYaw=1/(1-.029*head.X*head.X);

        public Vector Offset(int x,int y)
        {
            double u=x-191.5,v=y-84;
            double side=Ease(Abs(u),19,44);
            double tip=side*Ease(y,45,100);
            double follow=roots+(tips-roots)*tip;
            double px=u-4.25*head.X-.42*tip*follow;
            double py=v-2.65*head.Y+.64*breath;
            double rx=(c*px+s*py)*invYaw;
            double ry=c*py-s*px;
            double cheek=Ease(Abs(rx),26,11)*Ease(Abs(ry+21),24,10);
            return new(rx-u-1.12*cheek*head.X,ry-v-.58*cheek*head.Y);
        }
    }
}
