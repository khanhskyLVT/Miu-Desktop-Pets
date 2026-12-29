using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using static System.Math;

namespace MiuDesktop;

internal readonly record struct GemmaClip(string Name,double Key);

internal sealed partial class GemmaCubism
{
    private GemmaCubism? activity;
    private Art? activeArt;
    private GemmaActionPose? poseDriver;
    private int[]? drivers;
    private GemmaPage? leaf;
    private GemmaCubism CreateActionRig(Art art)
    {
        var rig=new GemmaCubism(profile,art);
        if(rig.layers.Length!=art.Sheet.Times.Length) {
            rig.Dispose();throw new InvalidDataException(art.Name);
        }
        rig.drivers=new int[rig.layers.Length];
        for(int i=0;i<rig.layers.Length;i++)rig.drivers[i]=rig.slots["ParamPose"+i];
        if(profile=="Gemma" && art.Name=="reading")
            rig.leaf=new GemmaPage(rig.scene);
        return rig;
    }

    private void Bind(Art art)
    {
        string name=art.Name;
        var rig=CreateActionRig(art);
        activity?.Dispose();
        activity=rig;
        activeArt=art;
        poseDriver=new GemmaActionPose(name,profile);
    }

    internal void ActionFrame(GemmaClip clip,double now,GemmaMotion? motion,
        Vector reading,bool sulking,GeminiFollowThrough? fabric=null,Vector legs=default,
        Point? grip=null,GeminiCarryExpression? expression=null)
    {
        if(activeArt?.Name!=clip.Name)throw new InvalidOperationException("Unprepared pose");
        lastClip=clip;
        var rig=activity!;
        bool entering=root.Content!=rig.scene;
        if(entering)rig.Suspend();
        if(!rig.Due(now,Composing))return;
        double t=now-rig.start;
        var pose=poseDriver!;
        pose.Sample(clip.Key,t,Clamp(now-rig.last,0,.10),motion,reading,sulking,fabric,legs,grip,expression);
        rig.last=now;
        var times=activeArt.Sheet.Times;
        // Each mesh has incoming and outgoing keyforms measured from its own
        // drawing. Handoff occurs at their common halfway pose. No global fade.
        for(int i=0;i<times.Length;i++){
            double d=clip.Key-times[i];
            int j=Clamp(i+Sign(d),0,times.Length-1);
            double u=j==i?0:d/Abs(times[j]-times[i]);
            if(profile=="Gemma" && clip.Name=="peek"){
                if(i==0){rig.values[rig.drivers![i]]=clip.Key<14 || clip.Key>55?0:1.08f;continue;}
                if(i==times.Length-1 || clip.Key<7 || clip.Key>62){
                    rig.values[rig.drivers![i]]=1.08f;continue;
                }
            }
            // Meet at the common half-key. Only one full-opacity drawing
            // owns that pose, so hair and eyes never fade into the desktop.
            bool owner=u>=-.5 && u<.5;
            rig.values[rig.drivers![i]]=owner?(float)(2*u):1.08f;
        }
        rig.Set("ParamBreath",pose.Breath);
        rig.Set("ParamBodyAngleZ",pose.Breeze);
        Marshal.Copy(rig.values,0,rig.parameters,rig.values.Length);
        Core.csmResetDrawableDynamicFlags(rig.model);
        Core.csmUpdateModel(rig.model);
        rig.ReadMeshes(pose);
        rig.leaf?.Apply(clip.Key,pose.Breath);
        if(entering)root.Content=rig.scene;
        Samples++;
    }

    // A separate, double-sided sheet attached at the book spine. The outside
    // edge follows a raised arc and the inside edge never leaves the binding.
    private sealed class GemmaPage
    {
        readonly GeometryModel3D page;
        readonly MeshGeometry3D mesh=new();
        readonly Point3DCollection pts=new();
        internal GemmaPage(Model3DGroup scene)
        {
            var paper=new LinearGradientBrush(Color.FromRgb(255,251,247),Color.FromRgb(172,176,207),90);
            var mat=new DiffuseMaterial(paper);
            mat.Freeze();
            var uv=new PointCollection();
            var tri=new Int32Collection();
            for(int i=0;i<=12;i++){
                pts.Add(default);pts.Add(default);
                uv.Add(new Point(i/12d,0));uv.Add(new Point(i/12d,1));
                int j=i*2;
                if(i>0)foreach(int k in new[]{j-2,j-1,j,j,j-1,j+1}) tri.Add(k);
            }
            mesh.TextureCoordinates=uv;mesh.TriangleIndices=tri;
            page=new GeometryModel3D(null,mat){BackMaterial=mat};
            scene.Children.Add(page);
        }
        internal void Apply(double key,double breath)
        {
            double f=(key-14)/52;
            if(f<=0 || f>=1){page.Geometry=null;return;}
            double angle=PI*f*f*(3-2*f), c=Cos(angle),s=Sin(angle);
            mesh.Positions=null;
            for(int i=0;i<=12;i++){
                double q=i/12d,x=194+c*37*q;
                double y=252+breath-10*q-s*(31*q+7*Sin(PI*q));
                pts[i*2]=new Point3D((x-192)*1.28/416,(208-y)*1.28/416,.07);
                pts[i*2+1]=new Point3D((x-192-4*q*c)*1.28/416,(208-y-5-s*13*q)*1.28/416,.07);
            }
            mesh.Positions=pts;page.Geometry=mesh;
        }
    }
}
