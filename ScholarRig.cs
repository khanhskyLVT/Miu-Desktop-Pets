using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static System.Math;

namespace MiuDesktop;

// GPT Chan's layer atlas uses the same cell, origin and planted feet as the
// action clips. It is packed offline from the approved standing PSD.
internal sealed class ScholarRig
{
    private const int W = GeminiIdleRig.Width, H = GeminiIdleRig.Height, Stride = W * 4;
    private const int Ribbon=0, Hair=1, Clothes=2, Head=3, Locks=4, Skin=5, Iris=6, Lashes=7;
    private static readonly Lazy<uint[][]> Art = new(Load);
    private readonly uint[][] part = (uint[][])Art.Value.Clone();
    private readonly uint[] output = new uint[W*H];
    private readonly WriteableBitmap bitmap = new(W,H,96,96,PixelFormats.Pbgra32,null);
    private readonly ScholarMotion motion;
    private double next = double.NegativeInfinity;
    private const int Cell = 4;
    private readonly Vector[] grid = new Vector[(W/Cell+1)*(H/Cell+1)];

    private static uint[][] Load()
    {
        var png = Sprites.LoadSheet("Miu.Scholar.Rig.png", W*4, H*2);
        var source = new FormatConvertedBitmap(png,PixelFormats.Pbgra32,null,0);
        var result = new uint[8][];
        for (int i=0;i<result.Length;i++)
        {
            result[i] = new uint[W*H];
            source.CopyPixels(new Int32Rect(i%4*W,i/4*H,W,H),result[i],Stride,0);
        }
        return result;
    }

    public ScholarRig(Random? random=null)
    {
        motion = new ScholarMotion(random);
        // Lids and pupils change per pet. All other source textures are immutable.
        part[Head]=(uint[])part[Head].Clone();
    }

    internal void Suspend()
    {
        next=double.NegativeInfinity;
        motion.Suspend();
    }

    public BitmapSource Frame(double now,Vector gaze)
    {
        if(now+.0001<next)return bitmap;
        if(now-next>.25)next=now;
        next+=(Floor((now-next+.0001)*30)+1)/30;
        return Render(motion.Sample(now,gaze));
    }

    private static double Ease(double x,double a,double b)
    {
        double t=Clamp((x-a)/(b-a),0,1);
        return t*t*(3-2*t);
    }

    // Independent joints for the fringe, back locks and lower ribbon loops.
    // Only the cloth above the hips is influenced by respiration.
    private static Vector Offset(int layer,double x,double y,in ScholarPose p)
    {
        double r=x-193, side=r<0?-1:1;
        double breath=p.Breath;
        double upper=Ease(y,178,96);
        double shoulder=Ease(y,168,98)*Ease(y,56,91);
        double chestX=upper*p.Head.X*1.35 + shoulder*r*.019*breath;
        double chestY=-breath*(upper*1.45+shoulder*1.05);
        if(layer==Clothes)return new Vector(chestX,chestY);

        if(layer==Ribbon)
        {
            double wrist=Ease(y,154,192)*Ease(y,242,208);
            double outer=Ease(Abs(r),30+27*wrist,94);
            double tip=Ease(y,93,263);
            double follow=p.BowRoot+(p.BowTip-p.BowRoot)*tip;
            double weight=outer*(.68+.32*tip);
            return new Vector(chestX+weight*(follow+side*(1.65*breath+.27*p.Lift)),
                chestY+weight*(p.Lift*.93+side*follow*.44-.4*breath));
        }
        // Rotation about the base of the neck. Near and far sides have
        // different projected depth as the face turns towards the pointer.
        double nod=p.Head.Y;
        double tilt=.077*p.Head.X;
        double yaw=1-.035*p.Head.X*p.Head.X;
        double xHead=(r*yaw*Cos(tilt)-(y-76)*Sin(tilt))-r+4.6*p.Head.X;
        double yHead=(r*yaw*Sin(tilt)+(y-76)*Cos(tilt))-(y-76)+2.8*nod-1.65*breath;
        if(layer==Head)
        {
            double cheek=Ease(Abs(r),20,4)*Ease(y,24,49)*Ease(y,77,59);
            return new Vector(xHead+p.Head.X*cheek*1.55,yHead+nod*cheek*.72);
        }
        if(layer==Locks)
        {
            double tip=Ease(y,57,113);
            double fringe=Ease(y,30,51)*Ease(y,71,49)*Ease(Abs(r),16,6);
            return new Vector(xHead*(1-tip*.8)+tip*(p.HairRoot*.54+chestX)+fringe*p.HairRoot*.21,
                yHead*(1-tip)+tip*(chestY+.34*p.Lift)+fringe*nod*.8);
        }
        double root=Ease(y,77,122);
        double end=Ease(y,89,210);
        double swing=(p.HairRoot+(p.HairTip-p.HairRoot)*end)*(.94-.55*Ease(y,156,205));
        double followX=chestX+swing*(.52+.58*end)+side*(.75*breath+.18*p.Lift);
        double followY=chestY+p.Lift*.56+side*swing*.28;
        return new Vector(xHead+(followX-xHead)*root,yHead+(followY-yHead)*root);
    }

    internal static uint Over(uint below,uint above)
    {
        uint alpha=above>>24;
        if(alpha==0)return below;
        if(alpha==255||below==0)return above;
        const uint mask=0x00ff00ff;
        uint scale=256-alpha;
        return above+((((below&mask)*scale)>>8)&mask)+((((below>>8)&mask)*scale)&0xff00ff00);
    }

    internal static uint Sample(uint[] data,double x,double y)
    {
        if(x<0||y<0||x>=W-1||y>=H-1)return 0;
        int a=(int)x,b=(int)y,idx=b*W+a;
        double dx=x-a;
        return GeminiIdleRig.Mix(GeminiIdleRig.Mix(data[idx],data[idx+1],dx),
            GeminiIdleRig.Mix(data[idx+W],data[idx+W+1],dx),y-b);
    }

    // A cubic reconstruction over the small face region keeps eyelids and
    // highlights crisp when the head falls between two display pixels.
    internal static uint FaceSample(uint[] src, double x, double y)
    {
        int ix=(int)x, iy=(int)y, at=iy*W+ix;
        if ((src[at]>>24)!=255) return Sample(src,x,y);
        static double Cubic(double a,double b,double c,double d,double t) =>
            b+.5*t*(c-a+t*(2*a-5*b+4*c-d+t*(3*(b-c)+d-a)));
        double u=x-ix, v=y-iy;
        double Row(int k,int shift) => Cubic((src[k-1]>>shift)&255,(src[k]>>shift)&255,
            (src[k+1]>>shift)&255,(src[k+2]>>shift)&255,u);
        uint result=0xff000000;
        for(int channel=0;channel<24;channel+=8)
        {
            double value=Cubic(Row(at-W,channel),Row(at,channel),Row(at+W,channel),Row(at+2*W,channel),v);
            result|=(uint)Clamp(value+.5,0,255)<<channel;
        }
        return result;
    }

    private void Draw(int layer,int left,int top,int right,int bottom,in ScholarPose pose)
    {
        const int row=W/Cell+1;
        var src=part[layer];
        for(int y=top;y<=bottom;y+=Cell)
        for(int x=left;x<=right;x+=Cell)
        {
            Vector start=Offset(layer,x,y,pose);
            grid[y/Cell*row+x/Cell]=Offset(layer,x-start.X,y-start.Y,pose);
        }
        for(int y=top;y<bottom;y++)
        {
            double dy=(y%Cell)/(double)Cell;
            int index=(y/Cell)*row+left/Cell;
            Vector a=grid[index]+(grid[index+row]-grid[index])*dy;
            for(int x=left;x<right;x+=Cell)
            {
                index++;
                Vector b=grid[index]+(grid[index+row]-grid[index])*dy;
                Vector step=(b-a)/Cell;
                for(int k=0;k<Cell;k++,a+=step)
                {
                    int at=y*W+x+k;
                    double sx=x+k-a.X, sy=y-a.Y;
                    uint color=layer==Head && sx is > 177 and < 209 && sy is > 46 and < 65
                        ? FaceSample(src,sx,sy) : Sample(src,sx,sy);
                    if(color!=0)output[at]=Over(output[at],color);
                }
                a=b;
            }
        }
    }

    private void Eye(int side,in ScholarPose pose)
    {
        double cx=side<0?184.55:201.45;
        double cy=side<0?54.65:54.2;
        double open=Clamp(pose.Open,0,1);
        double lookX=pose.Gaze.X*1.72,lookY=pose.Gaze.Y*.87;
        var face=Art.Value[Head];
        for(int y=48;y<62;y++)
        for(int x=(int)cx-7;x<=(int)cx+7;x++)
        {
            int at=y*W+x;
            uint original=face[at];
            double u=(x-cx)*side, middle=cy-u*.105;
            double edge=Ease(Abs(u),6.65,4.02);
            double aperture=Sqrt(Max(0,1-u*u/38));
            double shut=middle+1.95*aperture;
            double upper=middle-3.6*aperture;
            double lid=shut+(upper-shut)*open;
            double mask=edge*Ease(y,upper-1.9,upper)*Ease(y,middle+4.7,middle+3.35);
            uint skin=Sample(face,x,60.2+.13*(y-55));
            uint iris=Sample(part[Iris],x-lookX,y-lookY);
            uint white=GeminiIdleRig.Mix(part[Skin][at],0xfff9f6f4,.23);
            uint eye=Over(Over(white,iris),part[Lashes][at]);
            double glint=Ease(Abs(x-cx-lookX-.56),1.04,.06)*Ease(Abs(y-cy-lookY+.12),1.07,.08);
            eye=GeminiIdleRig.Mix(eye,0xfff2fff9,glint*.82);
            double focus=Clamp(Abs(lookX)+Abs(lookY),0,1);
            double inside=Ease(Abs(u),5.3,3.92)*Ease(y,upper+.94,upper+2.05)*Ease(y,middle+3.6,middle+2.3);
            uint looking=GeminiIdleRig.Mix(original,eye,focus*inside*(eye>>24)/255);
            // Slide the lid over a full-size iris. The lash follows a curved
            // path and narrows at both corners as it reaches the lower lid.
            double cover=Ease(y,lid+1,lid-.32)*Ease(open,1,.75);
            uint result=GeminiIdleRig.Mix(looking,skin,cover);
            double line=Ease(Abs(y-lid),1.38,.22)*Ease(open,.99,.48);
            uint lash=Sample(part[Lashes],x,upper+.38);
            result=GeminiIdleRig.Mix(result,0xff503543,line*(.88+.12*(lash>>24)/255));
            part[Head][at]=GeminiIdleRig.Mix(original,result,mask);
        }
    }

    internal BitmapSource Render(in ScholarPose pose)
    {
        Eye(-1,pose);
        Eye(1,pose);
        Array.Clear(output,0,W*308);
        Draw(Ribbon,68,60,316,308,pose);
        Draw(Hair,96,4,296,232,pose);
        Draw(Clothes,88,44,300,264,pose);
        Draw(Head,140,0,240,96,pose);
        Draw(Locks,144,12,244,136,pose);
        // The only shape behind the boots is a ribbon, already composited.
        var clothes=part[Clothes];
        for(int y=264;y<308;y++)
        for(int x=164;x<224;x++)
        {
            int i=y*W+x;
            output[i]=Over(output[i],clothes[i]);
        }
        Array.Copy(clothes,W*308,output,W*308,W*(H-308));
        bitmap.WritePixels(new Int32Rect(0,0,W,H),output,Stride,0);
        return bitmap;
    }
}
