using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;

namespace MiuDesktop;

internal sealed partial class GemmaCubism
{
    private readonly record struct Cell(int X,int Y,int Width,int Height,long Offset);
    private sealed record Sheet(int Width,int Height,int[] Times,Cell[] Cells);
    private sealed class Art(string name,Sheet sheet)
    {
        internal readonly string Name=name;
        internal readonly Sheet Sheet=sheet;
        internal ModelData? Native;
        internal TextureWindow? Window;
        internal readonly DiffuseMaterial[] Materials=new DiffuseMaterial[sheet.Cells.Length];
        internal volatile int Ready;
        internal long Bytes;

        // Pose ownership changes at the midpoint. The two overlapping
        // drawings for peek are prepared together before entering the clip.
        internal bool Covers(double key)
        {
            int n=Ready;
            return n==Materials.Length || (n>0 && Name!="peek" &&
                key*2<Sheet.Times[n-1]+Sheet.Times[n]-.001);
        }
    }

    // Artwork is indexed per skin, even when two actions have identical names.
    // Single-file builds keep the three larger banks beside the Core licenses.
    private static Stream OpenPack(string id)
    {
        if(id=="Gemma")return typeof(GemmaCubism).Assembly.GetManifestResourceStream("Miu.Gemma.Cells")
            ?? throw new InvalidDataException("Missing Gemma artwork");
        return new FileStream(DataFile(id+".cells"),FileMode.Open,
            FileAccess.Read,FileShare.Read,32768,FileOptions.None);
    }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string,Dictionary<string,Sheet>>
        indexes=new(StringComparer.Ordinal);
    private static Dictionary<string,Sheet> ReadIndex(string id)
    {
        using var reader=new BinaryReader(OpenPack(id));
        if(reader.ReadInt32()!=0x31414D47)throw new InvalidDataException("Invalid Gemma pack");
        int count=reader.ReadInt32();
        reader.BaseStream.Position=reader.ReadInt64();
        var result=new Dictionary<string,Sheet>(count,StringComparer.Ordinal);
        for(int i=0;i<count;i++)
        {
            string name=reader.ReadString();
            int width=reader.ReadInt32(),height=reader.ReadInt32(),length=reader.ReadInt32();
            var sheet=new Sheet(width,height,new int[length],new Cell[length]);
            for(int j=0;j<length;j++)
            {
                sheet.Times[j]=reader.ReadInt32();
                sheet.Cells[j]=new Cell(reader.ReadInt32(),reader.ReadInt32(),
                    reader.ReadInt32(),reader.ReadInt32(),reader.ReadInt64());
            }
            result.Add(name,sheet);
        }
        return result;
    }

    private static DiffuseMaterial Material(BitmapSource texture)
    {
        var brush=new ImageBrush(texture) { Stretch=Stretch.Fill,
            ViewportUnits=BrushMappingMode.Absolute,Viewport=new Rect(0,0,1,1) };
        RenderOptions.SetCachingHint(brush,CachingHint.Cache);
        var material=new DiffuseMaterial(brush);
        material.Freeze();
        return material;
    }

    // Only immutable pixel data and frozen WPF objects cross dispatchers.
    // The UI never waits for IO, decompression or a worker holding this lock.
    private static void Load(string id,string name,Entry entry)
    {
        var sheet=indexes.GetOrAdd(id,ReadIndex)[name];
        var art=new Art(name,sheet);
        if(id!="Gemma" && name!="stand")
        {
            art.Native=LoadModel(id,name);
            art.Window=new TextureWindow(id,name,sheet);
            art.Bytes=art.Native.Length+art.Window.Budget;
            art.Window.Prime();
            entry.Art=art;
            return;
        }
        entry.Art=art;
        var unique=new Dictionary<long,DiffuseMaterial>();
        using var reader=new BinaryReader(OpenPack(id));
        for(int i=0;i<art.Materials.Length;i++)
        {
            var tile=sheet.Cells[i];
            if(!unique.TryGetValue(tile.Offset,out var material))
            {
                int size=checked(tile.Width*tile.Height*4);
                var pixels=ArrayPool<byte>.Shared.Rent(size);
                try
                {
                    ReadTile(reader,tile,pixels,size);
                    material=Texture(tile.Width,tile.Height,pixels);
                    unique.Add(tile.Offset,material);
                    art.Bytes+=size;
                }
                finally { ArrayPool<byte>.Shared.Return(pixels); }
            }
            art.Materials[i]=material;
            art.Ready=i+1;
        }
    }

    private sealed class Entry
    {
        internal volatile Art? Art;
        internal Task Work=Task.CompletedTask;
        internal LinkedListNode<string>? Node;
    }

    // Frozen materials are shared by clones. Only completed sets count
    // toward the LRU. The current model owns its textures even after eviction.
    private const long CacheLimit=72L*1024*1024;
    private static readonly Dictionary<string,Entry> cache=new(StringComparer.Ordinal);
    private static readonly LinkedList<string> recent=new();
    private static long cachedBytes;

    // Keep takeoff available even if a large reading clip pushes less
    // recent entries out. All pets of a profile share the bounded window.
    private static readonly Dictionary<string,Entry> takeoffs=new(StringComparer.Ordinal);

    private static Entry Request(string id,string clip)
    {
        string name=id+"/"+clip;
        lock(cache)
        {
            bool takeoff=clip=="jump" && id!="Gemma";
            if(takeoff && takeoffs.TryGetValue(id,out var prepared))return prepared;
            if(cache.TryGetValue(name,out var hit))
            {
                if(hit.Node is { } node && node!=recent.First)
                {
                    recent.Remove(node);
                    recent.AddFirst(node);
                }
                return hit;
            }
            var entry=new Entry();
            entry.Work=Task.Run(() =>
            {
                Load(id,clip,entry);
                if(takeoff)return;
                lock(cache)
                {
                    entry.Node=recent.AddFirst(name);
                    cachedBytes+=entry.Art!.Bytes;
                    while(cachedBytes>CacheLimit && recent.Count>1)
                    {
                        string key=recent.Last!.Value;
                        recent.RemoveLast();
                        cachedBytes-=cache[key].Art!.Bytes;
                        cache.Remove(key);
                    }
                }
            });
            if(takeoff)return takeoffs[id]=entry;
            return cache[name]=entry;
        }
    }
    internal static void Prepare(string id,string? name)
    {
        if(name!=null)_=Request(id,name);
    }
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string,Task> warmup=new();
    private static async Task Prime(string id)
    {
        // Move one-time compilation of the action path off the first
        // transition. No dispatcher-owned model is created on the worker.
        const BindingFlags methods=BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.DeclaredOnly;
        foreach(var type in new[]{typeof(GemmaCubism),typeof(GemmaActionPose),typeof(GemmaPage),typeof(GeminiSprites),typeof(GeminiBehavior),typeof(Layer)})
            foreach(var method in type.GetMethods(methods))
                if(!method.ContainsGenericParameters && (method.Name is nameof(ActionFrame) or nameof(Bind)
                    or nameof(TryBind) or "Apply" or "Sample" or "PinSeam" or "Begin" or "Action" or "Frame"))
                    RuntimeHelpers.PrepareMethod(method.MethodHandle);
        if(id!="Gemma")Prepare(id,"jump");
        string[] preload=["glide","walk","wave","reading","jump"];
        foreach(string name in preload)
        {
            try { await Request(id,name).Work.ConfigureAwait(false); }
            catch(Exception) { /* TryBind reports errors for requested actions. */ }
        }
    }

    private GemmaClip lastClip;
    internal GemmaClip? LastVisibleClip => root.Content==scene ? null : lastClip;

    // On cold entry, the first complete texture may be ready while the
    // time-based player has already reached key 1 or 2. Show a matching
    // pose and mesh immediately. Never rewind an already visible action.
    internal bool TryPresent(ref GemmaClip request)
    {
        if(TryBind(request))return true;
        if(profile=="Gemma" || request.Key<=0 || request.Key>3 ||
            LastVisibleClip?.Name==request.Name)return false;
        var first=request with {Key=0};
        if(!TryBind(first))return false;
        request=first;
        return true;
    }

    internal bool TryBind(GemmaClip request)
    {
        string name=request.Name;
        var art=activeArt;
        if(art==null || art.Name!=name)
        {
            var load=Request(profile,name);
            if(load.Work.IsFaulted)
                throw new InvalidDataException(name,load.Work.Exception?.GetBaseException());
            art=load.Art;
            if(art==null)return false;
        }
        var texture=art.Window?.Seek(request.Key);
        if(art.Window!=null ? texture==null : !art.Covers(request.Key))return false;
        if(activeArt!=art)Bind(art);
        activity!.currentTexture=texture;
        return true;
    }
}
