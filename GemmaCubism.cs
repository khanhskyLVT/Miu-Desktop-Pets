using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using Microsoft.Win32.SafeHandles;

namespace MiuDesktop;

// Fixed Gemma model, constant paint order. Core owns interpolation
// and vertex deformation. WPF composites the meshes on the transparent pet window.
internal sealed partial class GemmaCubism : IDisposable
{
    internal static bool CoreAvailable { get; } = File.Exists(Path.Combine(AppContext.BaseDirectory, "Live2DCubismCore.dll"));

    private sealed class Buffer : SafeHandleZeroOrMinusOneIsInvalid
    {
        internal readonly IntPtr Address;
        internal Buffer(int length) : base(true)
        {
            SetHandle(Marshal.AllocHGlobal(checked(length+63)));
            Address = (IntPtr)(((long)handle+63) & ~63L);
        }
        protected override bool ReleaseHandle() { Marshal.FreeHGlobal(handle); return true; }
    }

    private readonly Buffer moc, memory;
    private readonly IntPtr model, parameters, positions;
    private readonly Dictionary<string,int> slots = new(StringComparer.Ordinal);
    private readonly float[] values;
    private readonly Layer[] layers;
    private readonly Art? artwork;
    private readonly IntPtr uvs,indices,vertexCounts,indexCounts;
    private readonly ScholarMotion joints = new(new Random());
    internal readonly Viewport3D View = new() { IsHitTestVisible=false, ClipToBounds=true };
    private double next = double.NegativeInfinity;
    private double start, last = double.NegativeInfinity;
    internal long Samples {get;private set;}
    internal bool Composing {get;set;}

    private readonly IntPtr opacities;
    private readonly Model3DGroup scene=new();
    private readonly ModelVisual3D root=new();
    internal GemmaExpression Expression { get; set; }
    internal double Mood { get; set; }
    internal double FabricFollow {get;set;}
    internal double FabricRoll {get;set;}
    internal double FabricTwist {get;set;}
    private readonly string profile;
    internal GemmaCubism() : this("Gemma",null) {}
    internal GemmaCubism(PetSkin skin) : this(skin.CubismId,null) {}
    private sealed record ModelData(Buffer Storage,IntPtr Revived,int Length);
    private static ModelData LoadModel(string id,string? action)
    {
        string resource=action==null && id=="Gemma" ? "Miu.Gemma.moc3" :
            "Miu."+id+".Actions."+(action??"Standing")+".moc3";
        using var input = typeof(GemmaCubism).Assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidDataException(resource);
        int length = checked((int)input.Length);
        var moc = new Buffer(length);
        // A long clip can span several MiB. Keep the shared scratch buffer
        // off the large object heap when paging in an animation.
        var data=System.Buffers.ArrayPool<byte>.Shared.Rent(Math.Min(length,64*1024));
        try
        {
            for(int at=0;at<length;){
                int chunk=Math.Min(data.Length,length-at);
                input.ReadExactly(data.AsSpan(0,chunk));
                Marshal.Copy(data,0,IntPtr.Add(moc.Address,at),chunk);
                at+=chunk;
            }
        }
        finally { System.Buffers.ArrayPool<byte>.Shared.Return(data); }
        if (Core.csmHasMocConsistency(moc.Address,(uint)length) == 0)
            throw new InvalidDataException("Invalid Cubism data "+resource);
        var revived = Core.csmReviveMocInPlace(moc.Address,(uint)length);
        if (revived == IntPtr.Zero) throw new InvalidDataException("Cubism could not load "+resource);
        return new ModelData(moc,revived,length);
    }

    private GemmaCubism(string id,Art? art)
    {
        profile=id;
        // A revived MOC is read-only. Each pet/clone still has independent
        // mutable model memory, parameters, vertex buffers and WPF objects.
        var source=art?.Native??LoadModel(id,art?.Name);
        moc=source.Storage;
        var revived=source.Revived;
        var bytes = Core.csmGetSizeofModel(revived);
        memory = new Buffer(checked((int)bytes));
        model = Core.csmInitializeModelInPlace(revived,memory.Address,bytes);
        if (model == IntPtr.Zero) throw new InvalidDataException("Cubism could not initialise Gemma.");
        values = new float[Core.csmGetParameterCount(model)];
        parameters = Core.csmGetParameterValues(model);
        IntPtr names = Core.csmGetParameterIds(model);
        for (int i=0; i<values.Length; i++)
            slots.Add(Marshal.PtrToStringUTF8(Ptr(names,i))!,i);
        Marshal.Copy(parameters,values,0,values.Length);
        Core.csmUpdateModel(model);
        positions = Core.csmGetDrawableVertexPositions(model);
        opacities = Core.csmGetDrawableOpacities(model);
        artwork=art;
        DiffuseMaterial? material=null;
        if(art==null)
        {
            if(id=="Gemma")material=Material(Sprites.LoadSheet("Miu.Gemma.Texture.png",2048,2048));
            else if(Detail.Stand(id) is { } hd)material=hd;
            else if(id=="Scholar")material=Material(Sprites.LoadSheet("Miu.Scholar.Rig.png",1536,832));
            else
            {
                // One 384x416 neutral cell, never the 42-frame idle strip.
                var neutral=new Entry();
                Load(id,"stand",neutral);
                material=neutral.Art!.Materials[0];
            }
        }
        // The authoring canvas is 1280 square. Its centre 384/416 is the
        // original pet coordinate system, including the pointer hit areas.
        // Edges are already antialiased in the textures' alpha channel.
        // Multisampling the transparent rectangular mesh only adds fill cost.
        RenderOptions.SetEdgeMode(View,EdgeMode.Aliased);
        View.Camera = new OrthographicCamera(new Point3D(0,0,2),new Vector3D(0,0,-1),
            new Vector3D(0,1,0),1.28*384/416) { NearPlaneDistance=.1, FarPlaneDistance=4 };
        scene.Children.Add(new AmbientLight(Colors.White));
        layers = new Layer[Core.csmGetDrawableCount(model)];
        uvs=Core.csmGetDrawableVertexUvs(model);
        indices=Core.csmGetDrawableIndices(model);
        vertexCounts=Core.csmGetDrawableVertexCounts(model);
        indexCounts=Core.csmGetDrawableIndexCounts(model);
        for(int i=0;i<layers.Length;i++)
        {
            scene.Children.Add(new GeometryModel3D());
            if(material!=null) layers[i]=CreateLayer(i,material);
        }
        alpha=new float[layers.Length];
        if(art==null)
        {
            ReadMeshes();
            var ids=Core.csmGetDrawableIds(model);
            for(int i=0;i<layers.Length;i++)
                if(Marshal.PtrToStringUTF8(Ptr(ids,i))=="topwear") layers[i].PinWaist();
            root.Content=scene;
            View.Children.Add(root);
            _=warmup.GetOrAdd(id,static key=>System.Threading.Tasks.Task.Run(()=>Prime(key)));
        }
        GC.KeepAlive(this);
    }

    private Layer CreateLayer(int i,DiffuseMaterial? material) =>
        new(Marshal.ReadInt32(vertexCounts,4*i),Ptr(uvs,i),
            Marshal.ReadInt32(indexCounts,4*i),Ptr(indices,i),i,material,
            (GeometryModel3D)scene.Children[i+1],artwork?.Sheet);

    private static IntPtr Ptr(IntPtr table,int i)=>Marshal.ReadIntPtr(table,i*IntPtr.Size);
    // UVs and connectivity remain constant for each drawable.
    private sealed class Layout
    {
        internal readonly PointCollection UV;
        internal readonly Vector3DCollection Normals;
        internal readonly Int32Collection Indices;
        internal Layout(int count,IntPtr uv,int size,IntPtr indices,int order,Sheet? sheet,float[] pairs)
        {
            Marshal.Copy(uv,pairs,0,2*count);
            UV=new PointCollection(count);
            Normals=new Vector3DCollection(count);
            var cell=sheet?.Cells[order]??default;
            for(int i=0;i<count;i++){
                double u=pairs[2*i],v=1f-pairs[2*i+1];
                if(sheet!=null){
                    u=(u*sheet.Width-cell.X)/cell.Width;
                    v=(v*sheet.Height-cell.Y)/cell.Height;
                }
                UV.Add(new Point(u,v));
                Normals.Add(new Vector3D(0,0,1));
            }
            Indices=new Int32Collection(size);
            for(int i=0;i<size;i++)Indices.Add((ushort)Marshal.ReadInt16(indices,i*2));
            UV.Freeze(); Normals.Freeze(); Indices.Freeze();
        }
    }
    private sealed class Layer
    {
        internal readonly MeshGeometry3D Mesh=new();
        internal readonly GeometryModel3D Object;
        private readonly DiffuseMaterial? fixedMaterial;
        private DiffuseMaterial? partialMaterial;
        private readonly float[] pairs;
        private int[]? triangles;
        private (int Index,float X,float Y)[]? pins;
        private Point3DCollection staging;
        private readonly double depth;
        internal Layer(int count,IntPtr uv,int size,IntPtr indices,int order,DiffuseMaterial? material,
            GeometryModel3D geometry,Sheet? sheet)
        {
            Object=geometry;
            fixedMaterial=material;
            depth=order*.001;
            pairs=new float[2*count];
            var layout=new Layout(count,uv,size,indices,order,sheet,pairs);
            var pool=System.Buffers.ArrayPool<Point3D>.Shared;
            var blank=pool.Rent(count);
            try{
                Array.Clear(blank,0,count);
                var points=new ArraySegment<Point3D>(blank,0,count);
                staging=new Point3DCollection(points);
                Mesh.Positions=new Point3DCollection(points);
            }finally{pool.Return(blank);}
            Mesh.TextureCoordinates=layout.UV; Mesh.TriangleIndices=layout.Indices; Mesh.Normals=layout.Normals;
        }
        internal void PinWaist()
        {
            // Core's floating-point interpolation can still nudge a fixed
            // vertex by a fraction of a texel. Reuse the exact neutral row
            // from the underbust seam down to the belt in the standing rig.
            var locked=new List<(int,float,float)>();
            for(int j=0;j<pairs.Length;j+=2)
            {
                double y=640-1000*pairs[j+1];
                if(y>=431.99 && y<=580)locked.Add((j,pairs[j],pairs[j+1]));
            }
            pins=locked.ToArray();
        }
        internal void Update(IntPtr source,float alpha,GemmaActionPose? pose,int index,DiffuseMaterial? texture)
        {
            if(alpha<.001f)
            {
                if(Object.Geometry!=null) Object.Geometry=null;
                if(fixedMaterial==null && Object.Material!=null)
                {
                    Object.Material=null;
                    partialMaterial=null;
                }
                return;
            }
            var opaque=fixedMaterial??texture??throw new InvalidOperationException("Missing active texture");
            if(alpha>.999f)
            {
                if(Object.Material!=opaque)Object.Material=opaque;
            }
            else
            {
                partialMaterial??=new DiffuseMaterial(opaque.Brush.Clone());
                partialMaterial.Brush.Opacity=Math.Clamp(alpha,0,1);
                if(Object.Material!=partialMaterial)Object.Material=partialMaterial;
            }
            Marshal.Copy(source,pairs,0,pairs.Length);
            if(pins!=null)
                foreach(var pin in pins)
                {
                    pairs[pin.Index]=pin.X;
                    pairs[pin.Index+1]=pin.Y;
                }
            if(pose!=null)
            {
                if(triangles==null && pose.NeedsSeam)
                {
                    triangles=new int[Mesh.TriangleIndices.Count];
                    Mesh.TriangleIndices.CopyTo(triangles,0);
                }
                pose.Apply(pairs,index,triangles??Array.Empty<int>());
            }
            // Populate the detached collection so each mesh is invalidated
            // just once. Reuse both buffers on the next composition tick.
            for(int i=0;i<pairs.Length/2;i++) staging[i]=new Point3D(pairs[2*i],pairs[2*i+1],depth);
            var old=Mesh.Positions;
            Mesh.Positions=staging;
            staging=old;
            if(Object.Geometry==null) Object.Geometry=Mesh;
        }
    }
    private readonly float[] alpha;
    private void ReadMeshes(GemmaActionPose? pose=null)
    {
        Marshal.Copy(opacities,alpha,0,alpha.Length);
        for(int i=0;i<layers.Length;i++)
        {
            // Each action displays just one keyform (sometimes two for peek).
            // Build its mesh on first use, not every keyform during handoff.
            if(layers[i]==null && alpha[i]<.001f)continue;
            var layer=layers[i]??=CreateLayer(i,artwork!.Materials[i]);
            layer.Update(Ptr(positions,i),alpha[i],pose,i,currentTexture);
        }
        GC.KeepAlive(this);
    }

    internal void Suspend()
    {
        next=last=double.NegativeInfinity;
        joints.Suspend();
        activity?.Suspend();
    }
    private void Set(string name,double value,double limit=1)
    {
        // Rigs only declare parameters for features in their own artwork.
        if(slots.TryGetValue(name,out int index))values[index]=(float)Math.Clamp(value,-limit,limit);
    }
    // Preserve fractional deadlines. A delayed compositor callback must not
    // consume the following time slot. Bound the debt to one short interval
    // and never submit a burst of updates for a missed frame.
    private bool Due(double now,bool composing)
    {
        if(now<last || now-last>.25) start=next=now;
        else if(composing) next=now;
        else if(now-last<.006 || now+.006<next) return false;
        next=Math.Max(next+1d/60,now+.003);
        return true;
    }
    internal void Sample(double now,Vector target,Vector offset)
    {
        if(root.Content!=scene){root.Content=scene;Suspend();}
        if(!Due(now,Composing))return;
        last=now;
        double t=now-start;
        ScholarPose p=joints.Sample(now,target);
        double enter=Math.Clamp(t/.45,0,1);
        enter*=enter*(3-2*enter);
        var head=Expression.Head(p.Head);
        var eyes=Expression.Eyes(p.Gaze);
        double open=Expression.Open(p.Open)*(1-.31*Math.Abs(Mood));
        Set("ParamAngleX",head.X*27,30);
        Set("ParamAngleY",-head.Y*24,30);
        Set("ParamAngleZ",head.X*15+enter*3*Math.Sin(1.32*t),30);
        Set("ParamEyeBallX",eyes.X);
        Set("ParamEyeBallY",-eyes.Y);
        Set("ParamEyeLOpen",open);
        Set("ParamEyeROpen",open);
        Set("ParamBlush",Math.Max(.58*Math.Abs(Mood),Expression.Blush*(.71+.29*Expression.Peak)));
        Set("ParamMouthOpenY",Expression.Peak);
        Set("ParamBrowForm",Mood-.6*Expression.Blush);
        Set("ParamPout",Math.Abs(Mood));
        Set("ParamBreath",(.5+.5*p.Breath)*enter);
        // Contact expressions turn the head independently of the torso.
        Set("ParamBodyAngleZ",p.Head.X*16+enter*4*Math.Sin(1.12*t),30);
        Set("ParamHairBack",p.HairTip/7);
        Set("ParamHairFront",p.HairRoot/6);
        Set("ParamCoat",p.BowTip/9);
        Set("ParamEar",enter*(.12*p.Breath+.73*Math.Exp(-Math.Pow((t%5.8-3.9)/.105,2))));
        Set("ParamTail",enter*(.69*Math.Sin(1.73*t)+.21*Math.Sin(3.46*t-.43))+.09*p.Head.X);
        Set("ParamSway",offset.X/4.5);
        Set("ParamLift",offset.Y/7.8);
        Set("ParamFabricFollow",FabricFollow/7.8);
        Set("ParamFabricRoll",FabricRoll/2.85);
        Set("ParamFabricTwist",FabricTwist/2.85);
        Marshal.Copy(values,0,parameters,values.Length);
        Core.csmResetDrawableDynamicFlags(model);
        Core.csmUpdateModel(model);
        ReadMeshes();
        Samples++;
        GC.KeepAlive(this);
    }
    public void Dispose()
    {
        activity?.Dispose();
        memory.Dispose();
        // Cached MOCs can still be in use by a clone. The shared SafeHandle
        // owns the allocation until its final model and LRU entry go away.
        if(artwork?.Native==null)moc.Dispose();
    }

    private static class Core
    {
        private const string Dll="Live2DCubismCore.dll";
        static Core()
        {
            NativeLibrary.SetDllImportResolver(typeof(Core).Assembly,(name,assembly,path) =>
                name==Dll ? NativeLibrary.Load(Path.Combine(AppContext.BaseDirectory,Dll)) : IntPtr.Zero);
        }
        [DllImport(Dll)] internal static extern int csmHasMocConsistency(IntPtr address,uint size);
        [DllImport(Dll)] internal static extern IntPtr csmReviveMocInPlace(IntPtr address,uint size);
        [DllImport(Dll)] internal static extern uint csmGetSizeofModel(IntPtr moc);
        [DllImport(Dll)] internal static extern IntPtr csmInitializeModelInPlace(IntPtr moc,IntPtr address,uint size);
        [DllImport(Dll)] internal static extern int csmGetParameterCount(IntPtr m);
        [DllImport(Dll)] internal static extern IntPtr csmGetParameterIds(IntPtr m);
        [DllImport(Dll)] internal static extern IntPtr csmGetParameterValues(IntPtr m);
        [DllImport(Dll)] internal static extern int csmGetDrawableCount(IntPtr m);
        [DllImport(Dll)] internal static extern IntPtr csmGetDrawableVertexCounts(IntPtr m);
        [DllImport(Dll)] internal static extern IntPtr csmGetDrawableVertexPositions(IntPtr m);
        [DllImport(Dll)] internal static extern IntPtr csmGetDrawableVertexUvs(IntPtr m);
        [DllImport(Dll)] internal static extern IntPtr csmGetDrawableIds(IntPtr m);
        [DllImport(Dll)] internal static extern IntPtr csmGetDrawableIndexCounts(IntPtr m);
        [DllImport(Dll)] internal static extern IntPtr csmGetDrawableIndices(IntPtr m);
        [DllImport(Dll)] internal static extern IntPtr csmGetDrawableOpacities(IntPtr m);
        [DllImport(Dll)] internal static extern void csmUpdateModel(IntPtr m);
        [DllImport(Dll)] internal static extern void csmResetDrawableDynamicFlags(IntPtr m);
    }
}
