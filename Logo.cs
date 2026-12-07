using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace LocalReminder {
// 应用标志：酒红底 + 米白几何闹钟（八角表盘、折角铃耳、楔形刻度、V 形指针）。
// 几何在 1024 网格中定义；小尺寸使用简化版本，保证任务栏与托盘中依然清晰。
public static class Logo {
 public static readonly Color Wine=Color.FromArgb(94,16,31);
 public static readonly Color Cream=Color.FromArgb(246,236,220);
 public static readonly int[] IconSizes={16,20,24,32,40,48,64,96,128,256};

 // 在 box 中绘制完整标志（含底板）
 public static void Draw(Graphics g,RectangleF box){
  float size=Math.Min(box.Width,box.Height);
  var saved=g.Save();
  g.SmoothingMode=SmoothingMode.AntiAlias;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
  g.TranslateTransform(box.X+(box.Width-size)/2,box.Y+(box.Height-size)/2);
  using(var tile=Tile(size))using(var b=new SolidBrush(Wine))g.FillPath(b,tile);
  float pixels;using(var m=g.Transform)pixels=size*Math.Abs(m.Elements[0]);
  int level=pixels>=46?2:pixels>=30?1:0;
  float zoom=level==0?1.16f:level==1?1.08f:1f;
  g.TranslateTransform(size/2,size/2);g.ScaleTransform(size/1024f*zoom,size/1024f*zoom);g.TranslateTransform(-512,-532);
  using(var b=new SolidBrush(Cream))Mark(g,b,level);
  g.Restore(saved);
 }

 static GraphicsPath Tile(float size){
  var p=new GraphicsPath();float d=Math.Max(2f,size*.32f);
  if(size<20){p.AddRectangle(new RectangleF(0,0,size,size));return p;}
  p.AddArc(0,0,d,d,180,90);p.AddArc(size-d,0,d,d,270,90);p.AddArc(size-d,size-d,d,d,0,90);p.AddArc(0,size-d,d,d,90,90);p.CloseFigure();return p;
 }

 static PointF[] Pts(params float[] v){var r=new PointF[v.Length/2];for(int i=0;i<r.Length;i++)r[i]=new PointF(v[i*2],v[i*2+1]);return r;}
 static PointF[] Mirror(PointF[] src){var r=new PointF[src.Length];for(int i=0;i<src.Length;i++)r[i]=new PointF(1024-src[i].X,src[i].Y);return r;}
 static PointF[] Octagon(float apothem){
  float half=apothem*(float)Math.Tan(Math.PI/8);const float cx=512,cy=560;
  return Pts(cx-half,cy-apothem,cx+half,cy-apothem,cx+apothem,cy-half,cx+apothem,cy+half,cx+half,cy+apothem,cx-half,cy+apothem,cx-apothem,cy+half,cx-apothem,cy-half);
 }

 static void Mark(Graphics g,Brush ink,int level){
  float ring=level==2?46:level==1?62:80;
  // 表盘：八角环
  using(var p=new GraphicsPath(FillMode.Alternate)){p.AddPolygon(Octagon(258));p.AddPolygon(Octagon(258-ring));g.FillPath(ink,p);}
  // 表冠
  float stem=level==2?18:26;
  g.FillRectangle(ink,512-stem,244,stem*2,64);
  g.FillPolygon(ink,Pts(452,206,572,206,556,252,468,252));
  // 铃耳：大尺寸带折角镂空
  var bell=Pts(222,252,338,188,436,262,204,386);var cut=Pts(224,357,373,278,232,294);
  foreach(var mirror in new[]{false,true})using(var p=new GraphicsPath(FillMode.Alternate)){
   p.AddPolygon(mirror?Mirror(bell):bell);if(level==2)p.AddPolygon(mirror?Mirror(cut):cut);g.FillPath(ink,p);
  }
  // 支脚：沿八角左下/右下斜边伸出
  var foot=Pts(322,723,372,773,324,852,264,852);
  g.FillPolygon(ink,foot);g.FillPolygon(ink,Mirror(foot));
  // 刻度：四个指向圆心的楔形
  if(level==2){
   g.FillPolygon(ink,Pts(495,362,529,362,512,436));
   g.FillPolygon(ink,Pts(495,758,529,758,512,684));
   g.FillPolygon(ink,Pts(314,543,314,577,388,560));
   g.FillPolygon(ink,Pts(710,543,710,577,636,560));
  }
  // 指针：V 形，短针指向十点，长针指向一点半
  if(level==2)g.FillPolygon(ink,Pts(400,476,511,536,638,430,513,592));
  else g.FillPolygon(ink,Pts(392,468,511,522,648,420,513,606));
 }

 public static Bitmap Render(int size){
  var bitmap=new Bitmap(size,size,PixelFormat.Format32bppArgb);
  using(var g=Graphics.FromImage(bitmap)){g.Clear(Color.Transparent);Draw(g,new RectangleF(0,0,size,size));}
  return bitmap;
 }

 // 多尺寸 ICO：256 使用 PNG 压缩，其余为 32 位 DIB（兼容所有 Windows 版本）
 public static byte[] IcoBytes(){
  var images=new List<byte[]>();
  foreach(int size in IconSizes)using(var bitmap=Render(size))images.Add(size>=256?Png(bitmap):Dib(bitmap));
  using(var ms=new MemoryStream())using(var w=new BinaryWriter(ms)){
   w.Write((short)0);w.Write((short)1);w.Write((short)IconSizes.Length);
   int offset=6+16*IconSizes.Length;
   for(int i=0;i<IconSizes.Length;i++){
    int s=IconSizes[i];w.Write((byte)(s>=256?0:s));w.Write((byte)(s>=256?0:s));w.Write((byte)0);w.Write((byte)0);
    w.Write((short)1);w.Write((short)32);w.Write(images[i].Length);w.Write(offset);offset+=images[i].Length;
   }
   foreach(var image in images)w.Write(image);
   w.Flush();return ms.ToArray();
  }
 }
 static byte[] Png(Bitmap bitmap){using(var ms=new MemoryStream()){bitmap.Save(ms,ImageFormat.Png);return ms.ToArray();}}
 static byte[] Dib(Bitmap bitmap){
  int s=bitmap.Width,maskStride=((s+31)/32)*4;
  using(var ms=new MemoryStream())using(var w=new BinaryWriter(ms)){
   w.Write(40);w.Write(s);w.Write(s*2);w.Write((short)1);w.Write((short)32);w.Write(0);w.Write(s*s*4+maskStride*s);w.Write(0);w.Write(0);w.Write(0);w.Write(0);
   var data=bitmap.LockBits(new Rectangle(0,0,s,s),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
   try{
    var row=new byte[s*4];
    for(int y=s-1;y>=0;y--){System.Runtime.InteropServices.Marshal.Copy(new IntPtr(data.Scan0.ToInt64()+(long)y*data.Stride),row,0,row.Length);w.Write(row);}
   }finally{bitmap.UnlockBits(data);}
   w.Write(new byte[maskStride*s]);
   w.Flush();return ms.ToArray();
  }
 }
}
}
