using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MiuDesktop;

// Gemma's throat and collar sit behind the independent jaw and the two
// front locks. The top follows the skull. The zipper is attached to the coat.
internal static class GemmaNeck
{
    // Slight oversampling at the final sprite scale keeps the clasp visible
    // while filtering the painted outline when the neck bends.
    private const int Side=72;
    private static readonly uint[] map=Load();

    private static uint[] Load()
    {
        using var stream=typeof(GemmaNeck).Assembly.GetManifestResourceStream("Miu.Gemma.Neck.png")
            ?? throw new InvalidOperationException("Missing Gemma neck layer.");
        var art=new BitmapImage();
        art.BeginInit();
        art.CacheOption=BitmapCacheOption.OnLoad;
        art.StreamSource=stream;
        art.DecodePixelWidth=Side;
        art.EndInit();
        var layer=new FormatConvertedBitmap(art,PixelFormats.Pbgra32,null,0);
        var pixels=new uint[Side*Side];
        layer.CopyPixels(pixels,Side*4,0);
        return pixels;
    }

    private static double Fade(double x)
    {
        x=Math.Clamp(x,0,1);
        return x*x*(3-2*x);
    }

    private static uint Sample(double u,double v) =>
        GeminiIdleRig.Mix(GeminiIdleRig.Mix(Texel(u-9,v-9),Texel(u+9,v-9),.5),
            GeminiIdleRig.Mix(Texel(u-9,v+9),Texel(u+9,v+9),.5),.5);

    private static uint Texel(double u,double v)
    {
        // Texel landmarks on the 1254 px painting. Sample premultiplied colour
        // so transparent margins do not introduce a dark outline.
        u=Math.Clamp(u*Side/1254-.5,0,Side-1.001);
        v=Math.Clamp(v*Side/1254-.5,0,Side-1.001);
        int col=(int)u,row=(int)v,i=col+Side*row;
        return GeminiIdleRig.Mix(
            GeminiIdleRig.Mix(map[i],map[i+1],u-col),
            GeminiIdleRig.Mix(map[i+Side],map[i+Side+1],u-col),v-row);
    }

    internal static uint Paint(uint original,int x,double bodyY,double faceX,double faceY,Vector turn)
    {
        // Distance to the lower edge of the chin, in unturned face coordinates.
        // Occlusion and the cast shadow must follow the face, not the collar.
        double d=Math.Abs(faceX-191.55);
        double jaw=82.57-.36*d-.019*d*d;
        double gap=faceY-jaw;
        // The old neck is part of the face texture. Restore the dark hair
        // exposed at the trailing edge when the head turns past the throat.
        double backing=Fade((6.9-d)/1.9)*Fade((87.6-faceY)/2.3)*Fade((gap+.06)/1.18);
        original=GeminiIdleRig.Mix(original,0xFF742139,backing);
        double move=Fade((87.5-bodyY)/10);
        double local=x-191.5-2.15*move*turn.X;
        double weight=Fade((gap+.35)/1.14)*Fade((bodyY-73)/4)*Fade((97-bodyY)/2.5)*
            Fade((10.75-Math.Abs(local))/2.25);
        if(weight<=0)return original;

        double u=624+local*(35.5-3.5*Fade((bodyY-87)/4));
        double v=870+(bodyY-93.5-1.5*move*turn.Y)*38;
        uint sample=Sample(u,v);
        double alpha=(sample>>24)/255d;
        if(alpha<.003)return original;
        // Blend onto the burgundy hair behind the neck, under the front locks.
        uint layer=0xFF000000;
        for(int shift=0;shift<=16;shift+=8)
        {
            double fg=(sample>>shift)&255;
            double bg=(original>>shift)&255;
            layer|=(uint)Math.Min(255,fg+bg*(1-alpha)+.5)<<shift;
        }
        double shade=alpha*(1-Fade((gap-.1)/4.7))*.54;
        layer=GeminiIdleRig.Mix(layer,0xFF802D37,shade);
        return GeminiIdleRig.Mix(original,layer,weight);
    }
}
