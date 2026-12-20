// Build-time artwork. No rendering code is linked into the resident application.
using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
class IconMaker {
 static Bitmap Master(){
  var canvas=new Bitmap(1024,1024,PixelFormat.Format32bppArgb);
  using(var g=Graphics.FromImage(canvas)){
   g.SmoothingMode=SmoothingMode.AntiAlias;
   g.ScaleTransform(10.24f,10.24f);
   using(var shape=new GraphicsPath()){
    shape.AddBezier(50,2,90,2,98,10,98,50);
    shape.AddBezier(98,50,98,90,90,98,50,98);
    shape.AddBezier(50,98,10,98,2,90,2,50);
    shape.AddBezier(2,50,2,10,10,2,50,2);
    shape.CloseFigure();
    using(var bg=new LinearGradientBrush(new PointF(50,2),new PointF(50,98),Color.FromArgb(95,142,255),Color.FromArgb(60,98,222)))g.FillPath(bg,shape);
    using(var rim=new Pen(Color.FromArgb(65,255,255,255),.9f))g.DrawPath(rim,shape);
   }
   using(var glyph=new GraphicsPath()){
    glyph.StartFigure();
    glyph.AddLine(22,68,22,33);
    glyph.AddBezier(22,33,22,25,33,25,33,33);
    glyph.AddBezier(33,33,37,26,47,25,52,33);
    glyph.AddBezier(52,33,60,23,78,26,78,43);
    glyph.AddLine(78,43,78,68);
    glyph.AddBezier(78,68,78,75,67,75,67,68);
    glyph.AddLine(67,68,67,44);
    glyph.AddBezier(67,44,67,35,55.5f,35,55.5f,45);
    glyph.AddLine(55.5f,45,55.5f,68);
    glyph.AddBezier(55.5f,68,55.5f,75,44.5f,75,44.5f,68);
    glyph.AddLine(44.5f,68,44.5f,44);
    glyph.AddBezier(44.5f,44,44.5f,35,33,35,33,45);
    glyph.AddLine(33,45,33,68);
    glyph.AddBezier(33,68,33,75,22,75,22,68);
    glyph.CloseFigure();g.FillPath(Brushes.White,glyph);
   }
  }
  return canvas;
 }
 static Bitmap Resize(Bitmap img,int n){
  var small=new Bitmap(n,n,PixelFormat.Format32bppArgb);using(var g=Graphics.FromImage(small)){
   g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
   g.DrawImage(img,0,0,n,n);
  }return small;
 }
 static void Main(){
  using(var img=Master()){
   using(var mark=Resize(img,128))mark.Save("Mark.png",ImageFormat.Png);
   int[] sizes={16,20,24,32,40,48,64,96,128,256};
   using(var bw=new BinaryWriter(File.Create("mibattety.ico"))){
    bw.Write((short)0);bw.Write((short)1);bw.Write((short)sizes.Length);
    int offset=6+16*sizes.Length;using(var blob=new MemoryStream()){
     foreach(int n in sizes)using(var mip=Resize(img,n)){
      int start=(int)blob.Position;mip.Save(blob,ImageFormat.Png);
      bw.Write((byte)n);bw.Write((byte)n);bw.Write((short)0);bw.Write((short)1);bw.Write((short)32);
      bw.Write((int)blob.Position-start);bw.Write(start+offset);
     }
     bw.Write(blob.ToArray());
    }
   }
  }
 }
}
