using System;
using System.Buffers;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;

namespace MiuDesktop;

// Two polyphase passes in premultiplied BGRA. Pixel centres stay at the
// same normalized UV coordinates. WPF samples once more when drawing the
// mesh; compensate for that footprint without ringing at hair silhouettes.
internal static class ChanTexture
{
    // The old sheets contain a few remnants of the green or magenta
    // mattes in fine strands. Work in premultiplied space and keep alpha.
    internal static void Despill(string id, Span<byte> pixels)
    {
        bool scholar=id=="Scholar";
        for(int p=0;p<pixels.Length;p+=4)
        {
            int a=pixels[p+3];
            if(a==0)continue;
            int b=pixels[p],g=pixels[p+1],r=pixels[p+2];
            if(scholar)
            {
                // Preserve green embroidery, eyes, blush and skin highlights.
                int excess=Math.Min(b,r)-g;
                if(excess<=a*.115)continue;
                pixels[p+1]=(byte)(Math.Min(b,r)-a*17/255);
            }
            else
            {
                // Hair and ribbons in the two blue palettes have B >= G >= R.
                // Unlike the green backing, their green is close to (R+B)/2.
                int excess=g-((b+r)>>1);
                if(excess<=a/25 || g<=r)continue;
                int light=(b+g*2+r)>>2;
                int cool=Math.Min(a/5,Math.Max(b-r,excess)/2);
                pixels[p]=(byte)Math.Min(a,light+cool);
                pixels[p+1]=(byte)Math.Max(0,light-cool/3);
                pixels[p+2]=(byte)Math.Max(0,light-(id=="Gemini"?cool/4:cool/2));
            }
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector4 Expand(uint pixel)
    {
        if(Sse41.IsSupported)
            return Sse2.ConvertToVector128Single(
                Sse41.ConvertToVector128Int32(Vector128.CreateScalar(pixel).AsByte())).AsVector4();
        return new(pixel&255,(pixel>>8)&255,(pixel>>16)&255,pixel>>24);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static uint Pack(Vector4 value)
    {
        if(Sse2.IsSupported)
        {
            var v=value.AsVector128();
            v=Sse.Min(v,Sse.Shuffle(v,v,255));
            var i=Sse2.ConvertToVector128Int32(v);
            var p=Sse2.PackSignedSaturate(i,i);
            return Sse2.PackUnsignedSaturate(p,p).AsUInt32().ToScalar();
        }
        var a=(uint)Math.Clamp(value.W+.5f,0,255);
        return (a<<24)|((uint)Math.Clamp(value.Z+.5f,0,a)<<16)|
               ((uint)Math.Clamp(value.Y+.5f,0,a)<<8)|(uint)Math.Clamp(value.X+.5f,0,a);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void Pair(Vector4 a,Vector4 b,Vector4 c,Vector4 d,out Vector4 l,out Vector4 r)
    {
        var min=Vector4.Min(b,c)-new Vector4(9f,9f,9f,0f);
        var max=Vector4.Max(b,c)+new Vector4(9f,9f,9f,0f);
        var mid=(b+c)*.615f-(a+d)*.115f;
        var side=(b-c)*.425f+(d-a)*.05833f;
        l=Vector4.Min(max,Vector4.Max(min,mid+side));
        r=Vector4.Min(max,Vector4.Max(min,mid-side));
    }

    // Four horizontally filtered rows suffice for the entire frame.
    private static void Row(ReadOnlySpan<uint> src,Span<Vector4> dest)
    {
        var a=Expand(src[0]);var b=a;var c=a;
        for(int x=0;x<src.Length;x++)
        {
            var d=Expand(src[Math.Min(x+1,src.Length-1)]);
            if(x==0)dest[0]=c;
            else Pair(a,b,c,d,out dest[x*2-1],out dest[x*2]);
            a=b;b=c;c=d;
        }
        dest[^1]=b;
    }

    internal static void Reconstruct(ReadOnlySpan<byte> input,Span<byte> output,int w,int h)
    {
        var src=MemoryMarshal.Cast<byte,uint>(input);
        var dst=MemoryMarshal.Cast<byte,uint>(output);
        int pitch=2*w;
        var rows=ArrayPool<Vector4>.Shared.Rent(pitch*4);
        try
        {
            Row(src[..w],rows.AsSpan(0,pitch));
            for(int x=0;x<pitch;x++)dst[x]=Pack(rows[x]);
            for(int y=0;y<h-1;y++)
            {
                int first=(Math.Max(y-1,0)%4)*pitch,second=(y%4)*pitch;
                int third=((y+1)%4)*pitch,fourth=(Math.Min(y+2,h-1)%4)*pitch;
                if(y==0)Row(src.Slice(w,w),rows.AsSpan(third,pitch));
                if(y+2<h)Row(src.Slice((y+2)*w,w),rows.AsSpan(fourth,pitch));
                var up=dst.Slice((2*y+1)*pitch,pitch);
                var down=dst.Slice((2*y+2)*pitch,pitch);
                for(int x=0;x<pitch;x++)
                {
                    Pair(rows[first+x],rows[second+x],rows[third+x],rows[fourth+x],out var p,out var q);
                    up[x]=Pack(p);down[x]=Pack(q);
                }
            }
            int last=((h-1)%4)*pitch;
            for(int x=0;x<pitch;x++)dst[(h*2-1)*pitch+x]=Pack(rows[last+x]);
        }
        finally { ArrayPool<Vector4>.Shared.Return(rows); }
    }
}
