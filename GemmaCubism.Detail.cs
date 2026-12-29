using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;

namespace MiuDesktop;

internal sealed partial class GemmaCubism
{
    private static string DataFile(string file)
    {
        var assembly=typeof(GemmaCubism).Assembly.Location;
        var folder=string.IsNullOrEmpty(assembly)?AppContext.BaseDirectory:Path.GetDirectoryName(assembly)!;
        return Path.Combine(folder,"Live2D",file);
    }

    // A small spatial detail channel made from the higher-resolution sources.
    // Only the original drawing determines coverage and the animation's UVs.
    private static class Detail
    {
        private readonly record struct Plane(string File,int Size,long Position);
        private static readonly Lazy<Dictionary<(string,string,int),Plane>> index=new(ReadIndex);
        private static Dictionary<(string,string,int),Plane> ReadIndex()
        {
            var result=new Dictionary<(string,string,int),Plane>();
            foreach(var id in new[]{"Gemini","Scholar","DeepSeek"})
            {
                var path=DataFile(id+".detail.bin");
                if(!File.Exists(path))continue;
                using var r=new BinaryReader(File.OpenRead(path));
                if(r.ReadInt32()!=0x31444843)throw new InvalidDataException("Invalid texture bank for "+id);
                r.BaseStream.Position=r.ReadInt64();
                int count=r.ReadInt32();
                for(int i=0;i<count;i++)
                {
                    if(r.ReadString()!=id)throw new InvalidDataException("Unexpected skin in "+path);
                    var key=(id,r.ReadString(),r.ReadInt32());
                    result.Add(key,new Plane(path,r.ReadInt32(),r.ReadInt64()));
                }
            }
            return result;
        }
        private static void Read(Plane plane,byte[] output,int count)
        {
            if(plane.Size!=count)throw new InvalidDataException("Texture dimensions");
            using var stream=File.OpenRead(plane.File);
            stream.Position=plane.Position;
            using var data=new DeflateStream(stream,CompressionMode.Decompress);
            data.ReadExactly(output.AsSpan(0,count));
        }
        internal static DiffuseMaterial? Stand(string id)
        {
            if(!index.Value.TryGetValue((id,"stand",0),out var plane))return null;
            int w=id=="Scholar"?3072:776,h=id=="Scholar"?1664:840;
            var data=GC.AllocateUninitializedArray<byte>(w*h*4);
            Read(plane,data,data.Length);
            return Texture(w,h,data);
        }
        internal static void Apply(string id,string name,int pose,byte[] dest,int pixels)
        {
            if(!index.Value.TryGetValue((id,name,pose),out var plane))return;
            var scratch=ArrayPool<byte>.Shared.Rent(pixels);
            try
            {
                Read(plane,scratch,pixels);
                for(int j=0;j<pixels;j++)
                {
                    int add=(sbyte)scratch[j];
                    if(add==0)continue;
                    int k=j*4,alpha=dest[k+3];
                    dest[k]=(byte)Math.Clamp(dest[k]+add,0,alpha);
                    dest[k+1]=(byte)Math.Clamp(dest[k+1]+add,0,alpha);
                    dest[k+2]=(byte)Math.Clamp(dest[k+2]+add,0,alpha);
                }
            }
            finally { ArrayPool<byte>.Shared.Return(scratch); }
        }
    }

    private static DiffuseMaterial Texture(int width,int height,byte[] pixels)
    {
        var bitmap=BitmapSource.Create(width,height,96,96,PixelFormats.Pbgra32,null,pixels,width*4);
        bitmap.Freeze();
        return Material(bitmap);
    }

    // A 133-key clip can exceed 130 MB at 2x. Keep only a moving window of
    // frozen materials. The active pose remains pinned if a seek is pending.
    private sealed class TextureWindow
    {
        private const int Capacity=10;
        private static readonly TaskScheduler workers=new ConcurrentExclusiveSchedulerPair(
            TaskScheduler.Default,2).ConcurrentScheduler;
        private readonly string id,name;
        private readonly Sheet sheet;
        private readonly int[] source;
        private readonly Dictionary<int,Task<DiffuseMaterial>> work=new();
        private readonly Queue<int> order=new(Capacity);
        private int previous=-1;
        internal long Budget { get; }

        internal TextureWindow(string id,string name,Sheet sheet)
        {
            this.id=id;
            this.name=name;
            this.sheet=sheet;
            // Loops and holds reference the same drawing more than once.
            // The detail pack stores one correction for that drawing. Map
            // every repeat to it so the loop seam cannot lose sharpness.
            var originals=new Dictionary<long,int>();
            source=new int[sheet.Cells.Length];
            long max=0;
            for(int i=0;i<source.Length;i++)
            {
                var tile=sheet.Cells[i];
                originals.TryAdd(tile.Offset,i);
                source[i]=originals[tile.Offset];
                max=Math.Max(max,(long)tile.Width*tile.Height*16);
            }
            Budget=Math.Min(Capacity,originals.Count)*max;
        }
        private DiffuseMaterial Decode(int index)
        {
            var tile=sheet.Cells[index];
            int size=checked(tile.Width*tile.Height*4);
            var data=ArrayPool<byte>.Shared.Rent(size);
            var output=ArrayPool<byte>.Shared.Rent(size*4);
            try
            {
                using(var reader=new BinaryReader(OpenPack(id)))ReadTile(reader,tile,data,size);
                ChanTexture.Reconstruct(data.AsSpan(0,size),output.AsSpan(0,size*4),tile.Width,tile.Height);
                Detail.Apply(id,name,index,output,size);
                ChanTexture.Despill(id,output.AsSpan(0,size*4));
                return Texture(tile.Width*2,tile.Height*2,output);
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(data);
                ArrayPool<byte>.Shared.Return(output);
            }
        }
        // Called by the primer before publishing the window to the UI.
        internal void Prime()
        {
            work.Add(0,Task.FromResult(Decode(0)));
            order.Enqueue(0);
            // An entire takeoff can be over in 120 ms. Have the first
            // few keys queued before the first request on the dispatcher.
            int ahead=name is "jump" or "fall" or "land" or "splat"?4:2;
            for(int i=1;i<Math.Min(ahead,sheet.Cells.Length);i++)QueuePose(i);
        }
        private Task<DiffuseMaterial> QueuePose(int pose,bool active=false)
        {
            int i=source[pose];
            if(work.TryGetValue(i,out var job))
            {
                // A clone can be playing a different part of the clip.
                // Keep the requested pose ahead of speculative look-ahead.
                if(active && order.Count==Capacity)
                {
                    for(int n=0;n<Capacity;n++)
                    {
                        int first=order.Dequeue();
                        if(first!=i)order.Enqueue(first);
                    }
                    order.Enqueue(i);
                }
                return job;
            }
            if(order.Count==Capacity)work.Remove(order.Dequeue());
            job=Task.Factory.StartNew(()=>Decode(i),default,TaskCreationOptions.DenyChildAttach,workers);
            order.Enqueue(i);
            work.Add(i,job);
            return job;
        }
        internal DiffuseMaterial? Seek(double key)
        {
            var times=sheet.Times;
            int i=Array.BinarySearch(times,(int)Math.Floor(key));
            if(i<0)i=Math.Max(0,~i-1);
            if(i+1<times.Length && key*2>=times[i]+times[i+1])i++;
            lock(work)
            {
                var wanted=QueuePose(i,previous!=i);
                if(previous!=i)
                {
                    int direction=(previous<0 && i==times.Length-1) ||
                        (previous>i && previous-i<8 && i>0)?-1:1;
                    previous=i;
                    for(int j=1;j<Math.Min(4,times.Length);j++)
                        QueuePose((i+j*direction+times.Length)%times.Length);
                }
                if(wanted.IsFaulted)throw new InvalidDataException(name,wanted.Exception?.GetBaseException());
                return wanted.IsCompletedSuccessfully?wanted.Result:null;
            }
        }
    }
    private DiffuseMaterial? currentTexture;

    private static void ReadTile(BinaryReader reader,Cell tile,byte[] output,int size)
    {
        Array.Clear(output,0,size);
        reader.BaseStream.Position=tile.Offset;
        int start;
        while((start=reader.ReadInt32())!=-1)
        {
            int length=reader.ReadInt32();
            reader.BaseStream.ReadExactly(output.AsSpan(0,size).Slice(start,length));
        }
    }
}
