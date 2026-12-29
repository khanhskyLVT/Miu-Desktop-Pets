using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static System.Math;
using static MiuDesktop.GeminiIdleRig;
using static MiuDesktop.ScholarRig;

namespace MiuDesktop;

// Layer order matches gemma-seethrough/Pack.cs. Only the packed textures are
// needed at runtime. The original drawing supplies the ears and fine edges.
internal sealed class GemmaLayers
{
    const int Hair=0,Tail=1,Body=2,Fringe=3,Face=4,White=5,Iris=6,Lash=7;
    static readonly uint[][] art=Load();
    static uint[][] Load()
    {
        var sheet=Sprites.LoadSheet("Miu.Gemma.Rig.png",Width*4,Height*2);
        var src=new FormatConvertedBitmap(sheet,PixelFormats.Pbgra32,null,0);
        var parts=new uint[8][];
        for(int i=0;i<parts.Length;i++)
        {
            parts[i]=new uint[Width*Height];
            src.CopyPixels(new Int32Rect(i%4*Width,i/4*Height,Width,Height),parts[i],Width*4,0);
        }
        return parts;
    }

    static double Ease(double x,double a,double b)
    {
        double v=Clamp((x-a)/(b-a),0,1);
        return v*v*(3-2*v);
    }

    // Restore the hidden part of the long hair and tail behind the sleeves.
    // The eye, bangs, collar and ears are never taken from this rear plane.
    readonly uint[] rear=new uint[Width*Height];
    readonly float[] cover=new float[Width*268];

    public GemmaLayers(uint[] neutral)
    {
        for(int y=56;y<268;y++)for(int x=68;x<345;x++)
        {
            int i=y*Width+x;
            double front=Max(art[Body][i]>>24,Max(art[Fringe][i]>>24,art[Face][i]>>24))/255d;
            uint backing=Over(art[Hair][i],art[Tail][i]);
            double under=(backing>>24)/255d;
            // Opaque sleeves remain stationary. Hidden material is sampled
            // only where a moving lock actually emerges from behind a sleeve.
            cover[i]=(float)Ease(front,.08,.87);
            rear[i]=Mix(neutral[i],backing,Ease(front,.16,.97));
            if(under<.02 && front>.8)rear[i]=0;
        }
    }

    internal static double FringeWeight(double x,double y) =>
        (Sample(art[Fringe],x,y)>>24)/255d;

    internal static uint IrisAt(int x,int y,double sx,double sy,uint fallback)
    {
        int i=y*Width+x;
        var white=Over(0xfffef7f6,art[White][i]);
        var iris=Sample(art[Iris],sx,sy);
        var eye=Over(Over(white,iris),art[Lash][i]);
        return Mix(fallback,eye,.76);
    }

    internal static uint SkinAt(int x,int y,uint fallback) =>
        Mix(fallback,Over(fallback,art[Face][y*Width+x]),.62);

    // Move the white locks independently across the face. Under the
    // original silhouette the PSD supplies skin or hair instead of a hole.
    internal static uint Bangs(uint color,double sx,double sy,double dx,double dy)
    {
        if(sx<151||sx>231||sy<32||sy>107)return color;
        double arc=Ease(sy,32,66);
        double side=Ease(Abs(sx-191.5),10,24);
        double end=Ease(sy,63,102);
        double shift=arc*(.28+.34*side+.38*end);
        double u=sx-dx*shift,v=sy-dy*shift;
        double amount=Ease(Abs(sx-u)+Abs(sy-v),0,.85);
        if(amount<.002)return color;
        uint moved=Sample(art[Fringe],u,v);
        double old=(Sample(art[Fringe],sx,sy)>>24)/255d;
        if(old==0 && moved==0)return color;
        uint behind=Over(Sample(art[Hair],sx,sy),Sample(art[Face],sx,sy));
        uint exposed=Mix(color,Over(color,behind),old);
        return Mix(color,Over(exposed,moved),amount);
    }

    internal uint Behind(uint color,int x,int y,double sx,double sy,Vector tail,
        double root,double tip,double lift,double bow)
    {
        if(y<71||y>=260||x<72||x>=340)return color;
        double side=Abs(x-192);
        double reach=Ease(y,71,114)*Ease(side,23,60);
        if(reach<=0)return color;
        double keep=cover[y*Width+x];
        if(keep>=1)return color;
        // The blue bow trails the tail. Both rotate around its base rather
        // than dragging the adjacent sleeve and fingers sideways.
        double bend=Ease(y,89,200);
        double swing=root+(tip-root)*bend;
        double dx=swing*(.45+.36*bend),dy=lift*.62+Sign(x-192)*swing*.24;
        double feather=Ease(y,194,223);
        if(x>240 && y>156)
        {
            double t=Ease(x,250,286)*Ease(y,156,192);
            double a=tail.X*.006+bow*.014;
            dx+=(tail.X*.73-(y-228)*a-dx)*t;
            dy+=(tail.Y+(x-249)*a-dy)*t;
            feather*=1-t;
        }
        reach*=1-feather;
        double u=sx-dx*reach,v=sy-dy*reach;
        double weight=(1-keep)*Ease(Abs(u-sx)+Abs(v-sy),0,.82);
        if(weight<.001)return color;
        return Mix(color,Sample(rear,u,v),weight);
    }
}
