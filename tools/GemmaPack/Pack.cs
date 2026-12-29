using System;
using System.IO;
using System.Collections.Generic;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// Offline conversion only. The original PNGs and atlas UV coordinates remain
// authoritative. Store the exact WPF premultiplied pixels, skipping empty runs.
// Offsets allow the player to fetch a pose without inflating the whole sheet.
internal static class Pack
{
    record Rect(int u,int v,int w,int h);
    record Sheet(int width,int height,int[] times,Rect[] drawn,string? source=null);

    [STAThread]
    static void Main(string[] args)
    {
        if(args[0]=="--chan")
        {
            foreach(var skin in new[]{"Scholar","Gemini","DeepSeek"})
                Main(new[]{Path.Combine(args[1],"chan-live2d",skin),Path.Combine(args[2],skin+".cells"),args[1]});
            return;
        }
        var source=Path.GetFullPath(args[0]);
        var dest=Path.GetFullPath(args[1]);
        var sheets=JsonSerializer.Deserialize<Dictionary<string,Sheet>>(File.ReadAllBytes(Path.Combine(source,"motions.json")))!;
        if(args.Length==3 && Path.GetFileName(source)!="Scholar")
            sheets.Add("stand",new Sheet(3072,2496,new[]{0},new[]{new Rect(0,0,384,416)},
                Path.GetFileName(source).ToLowerInvariant()+"-24/idle.png"));
        Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
        using(var f=File.Create(dest+".tmp"))
        using(var writer=new BinaryWriter(f)){
            writer.Write(0x31414D47);
            writer.Write(sheets.Count);
            long offset=f.Position;writer.Write(0L);
            var book=new List<(string,Sheet,long[])>();
            foreach(var (name,sheet) in sheets)
            {
                var offsets=new long[sheet.drawn.Length];
                var positions=new Dictionary<Rect,long>();
                using var file=File.OpenRead(sheet.source==null ? Path.Combine(source,name+".png") :
                    Path.Combine(args[2],sheet.source));
                var png=BitmapFrame.Create(file,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
                if(sheet.drawn.Length!=sheet.times.Length || sheet.width!=png.PixelWidth || sheet.height!=png.PixelHeight)
                    throw new InvalidDataException(name);
                var bitmap=new FormatConvertedBitmap(png,PixelFormats.Pbgra32,null,0);
                var pixels=new byte[sheet.width*sheet.height*4];
                bitmap.CopyPixels(pixels,sheet.width*4,0);
                for(int i=0;i<sheet.drawn.Length;i++)
                {
                    Rect rect=sheet.drawn[i];
                    if(positions.TryGetValue(rect,out var existing)){offsets[i]=existing;continue;}
                    positions[rect]=offsets[i]=f.Position;
                    // Include a two-pixel gutter to preserve texture filtering.
                    int width=rect.w+4,height=rect.h+4;
                    var tile=new byte[width*height*4];
                    // A source sprite can meet the edge of its own 384x416
                    // tile. The gutter must never sample a neighbouring pose.
                    int left=sheet.source==null?0:rect.u/384*384;
                    int top=sheet.source==null?0:rect.v/416*416;
                    int right=sheet.source==null?sheet.width:left+384;
                    int bottom=sheet.source==null?sheet.height:top+416;
                    int first=Math.Max(rect.u-2,left),lastX=Math.Min(rect.u+rect.w+2,right);
                    for(int y=0;y<height;y++)
                    {
                        int row=rect.v+y-2;
                        if(row>=top && row<bottom)
                            Buffer.BlockCopy(pixels,(row*sheet.width+first)*4,tile,
                                (y*width+first-rect.u+2)*4,(lastX-first)*4);
                    }
                    int pos=0;
                    while(pos<tile.Length){
                        while(pos<tile.Length && tile[pos+3]==0)pos+=4;
                        if(pos==tile.Length)break;
                        int start=pos,last=pos;
                        while(pos<tile.Length && pos-last<48){
                            if(tile[pos+3]!=0)last=pos;
                            pos+=4;
                        }
                        int n=last+4-start;
                        writer.Write(start);writer.Write(n);writer.Write(tile,start,n);
                    }
                    writer.Write(-1);
                }
                book.Add((name,sheet,offsets));
            }
            var index=f.Position;
            foreach(var (name,sheet,offsets) in book){
                writer.Write(name);writer.Write(sheet.width);writer.Write(sheet.height);
                writer.Write(offsets.Length);
                for(int i=0;i<offsets.Length;i++){
                    var r=sheet.drawn[i];
                    writer.Write(sheet.times[i]);writer.Write(r.u-2);writer.Write(r.v-2);
                    writer.Write(r.w+4);writer.Write(r.h+4);writer.Write(offsets[i]);
                }
            }
            Console.WriteLine($"Packed {book.Count} motions into {Path.GetFileName(dest)}, {f.Length/1048576} MiB");
            f.Position=offset;writer.Write(index);
        }
        File.Move(dest+".tmp",dest,true);
    }
}
