using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Text;
using System.Windows.Media.Imaging;

namespace Nowcast {
 internal static class PngAnimation {
  sealed class Frame { internal int W,H,X,Y,Delay,Dispose,Blend; internal readonly MemoryStream Data=new MemoryStream(); }
  internal static bool IsAnimated(byte[] bytes) {
   if(bytes==null||bytes.Length<33||bytes[0]!=137||bytes[1]!=80||bytes[2]!=78||bytes[3]!=71)return false;
   for(int p=8;p+12<=bytes.Length;) {int size=Number(bytes,p);if(size<0||size>bytes.Length-p-12)return false;
    string type=Encoding.ASCII.GetString(bytes,p+4,4);if(type=="acTL")return true;if(type=="IDAT")return false;p+=size+12;}
   return false;
  }
  internal static List<DiscordBannerMotion.Frame> Decode(byte[] bytes,int budget) {
   if(bytes.Length>8388608||!IsAnimated(bytes))throw new InvalidDataException("Invalid APNG");
   byte[] header=null;int width=0,height=0;var globals=new List<KeyValuePair<string,byte[]>>();var frames=new List<Frame>();Frame frame=null;
   for(int p=8;p+12<=bytes.Length;) {
    int size=Number(bytes,p);if(size<0||size>bytes.Length-p-12)throw new InvalidDataException("Truncated PNG");
    string type=Encoding.ASCII.GetString(bytes,p+4,4);var data=new byte[size];Buffer.BlockCopy(bytes,p+8,data,0,size);p+=size+12;
    if(type=="IHDR") {if(size!=13)throw new InvalidDataException();header=data;width=Number(data,0);height=Number(data,4);if(width<1||height<1||width>4096||height>4096)throw new InvalidDataException("APNG dimensions");}
    else if(type=="fcTL") {
     if(size!=26||frames.Count>=600)throw new InvalidDataException("APNG frame count");
     frame=new Frame { W=Number(data,4),H=Number(data,8),X=Number(data,12),Y=Number(data,16),Dispose=data[24],Blend=data[25] };
     if(frame.W<1||frame.H<1||frame.X<0||frame.Y<0||(long)frame.X+frame.W>width||(long)frame.Y+frame.H>height||frame.Dispose>2||frame.Blend>1)throw new InvalidDataException("APNG frame bounds");
     int numerator=data[20]*256+data[21],denominator=data[22]*256+data[23];frame.Delay=Math.Max(10,Math.Min(10000,(int)Math.Round(1000.0*numerator/(denominator==0?100:denominator))));frames.Add(frame);
    } else if(type=="IDAT"&&frame!=null)frame.Data.Write(data,0,data.Length);
    else if(type=="fdAT") {if(frame==null||size<4)throw new InvalidDataException();frame.Data.Write(data,4,size-4);}
    else if(type=="PLTE"||type=="tRNS"||type=="gAMA"||type=="sRGB"||type=="cHRM")globals.Add(new KeyValuePair<string,byte[]>(type,data));
    else if(type=="IEND")break;
   }
   if(header==null||frames.Count==0)throw new InvalidDataException("APNG missing frames");
   long pixels=0;foreach(var f in frames)pixels+=(long)f.W*f.H;if(pixels>180000000)throw new InvalidDataException("APNG decode budget");
   var result=new List<DiscordBannerMotion.Frame>();int stride=Math.Max(1,(int)Math.Ceiling(frames.Count/120.0));int count=(frames.Count+stride-1)/stride;
   int outputW=Math.Max(1,Math.Min(Math.Min(480,width),(int)Math.Sqrt((double)budget*width/height/count))),outputH=Math.Max(1,(int)((double)height*outputW/width));
   using(var canvas=new Bitmap(width,height,PixelFormat.Format32bppArgb)) {
    int elapsed=0;
    for(int i=0;i<frames.Count;i++) {
     var f=frames[i];using(var previous=f.Dispose==2?(Bitmap)canvas.Clone():null) {
      using(var png=new MemoryStream()) {
       png.Write(bytes,0,8);var ihdr=(byte[])header.Clone();Put(ihdr,0,f.W);Put(ihdr,4,f.H);Chunk(png,"IHDR",ihdr);
       foreach(var global in globals)Chunk(png,global.Key,global.Value);Chunk(png,"IDAT",f.Data.ToArray());Chunk(png,"IEND",new byte[0]);png.Position=0;
       using(var image=Image.FromStream(png))using(var graphics=Graphics.FromImage(canvas)) {graphics.CompositingMode=f.Blend==0?CompositingMode.SourceCopy:CompositingMode.SourceOver;graphics.DrawImage(image,new Rectangle(f.X,f.Y,f.W,f.H),0,0,f.W,f.H,GraphicsUnit.Pixel);}
      }
      elapsed+=f.Delay;
      if(i%stride==0) {
       using(var scaled=new Bitmap(outputW,outputH))using(var graphics=Graphics.FromImage(scaled))using(var stream=new MemoryStream()) {
        graphics.CompositingMode=CompositingMode.SourceCopy;graphics.InterpolationMode=InterpolationMode.HighQualityBilinear;graphics.DrawImage(canvas,0,0,outputW,outputH);scaled.Save(stream,ImageFormat.Png);stream.Position=0;
        var image=new BitmapImage();image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;image.StreamSource=stream;image.EndInit();image.Freeze();
        result.Add(new DiscordBannerMotion.Frame {Image=image,Delay=elapsed});elapsed=0;
       }
      } else if(result.Count>0) {result[result.Count-1].Delay+=elapsed;elapsed=0;}
      if(f.Dispose==1)using(var graphics=Graphics.FromImage(canvas)){graphics.CompositingMode=CompositingMode.SourceCopy;using(var brush=new SolidBrush(Color.Transparent))graphics.FillRectangle(brush,f.X,f.Y,f.W,f.H);}
      else if(f.Dispose==2)using(var graphics=Graphics.FromImage(canvas)){graphics.CompositingMode=CompositingMode.SourceCopy;graphics.DrawImageUnscaled(previous,0,0);}
     }
    }
   }
   foreach(var f in frames)f.Data.Dispose();return result;
  }
  internal static int Number(byte[] data,int index) { return unchecked((int)((uint)data[index]<<24|(uint)data[index+1]<<16|(uint)data[index+2]<<8|data[index+3])); }
  static void Put(byte[] data,int index,int value) {for(int i=3;i>=0;i--){data[index+i]=(byte)value;value>>=8;}}
  internal static void Chunk(Stream output,string name,byte[] bytes) {
   var length=new byte[4];Put(length,0,bytes.Length);output.Write(length,0,4);var type=Encoding.ASCII.GetBytes(name);output.Write(type,0,4);output.Write(bytes,0,bytes.Length);
   uint crc=0xffffffff;foreach(byte b in type)crc=Crc(crc,b);foreach(byte b in bytes)crc=Crc(crc,b);Put(length,0,unchecked((int)(crc^0xffffffff)));output.Write(length,0,4);
  }
  static uint Crc(uint crc,byte value) {crc^=value;for(int i=0;i<8;i++)crc=(crc&1)!=0?(crc>>1)^0xedb88320:crc>>1;return crc;}
 }
}
