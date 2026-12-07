using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

namespace LocalReminder {
// 构建时生成 app.ico；可选第二个参数输出预览 PNG
public static class IconTool {
 public static int Main(string[] args){
  if(args.Length<1){Console.Error.WriteLine("usage: IconTool <out.ico> [preview.png]");return 2;}
  File.WriteAllBytes(args[0],Logo.IcoBytes());
  if(args.Length>1){
   int[] sizes={16,24,32,48,256};int width=0;foreach(int s in sizes)width+=s+24;
   using(var sheet=new Bitmap(width+24,256+48))using(var g=Graphics.FromImage(sheet)){
    g.Clear(Color.FromArgb(244,243,239));int x=24;
    foreach(int s in sizes){using(var b=Logo.Render(s))g.DrawImage(b,x,24+256-s,s,s);x+=s+24;}
    sheet.Save(args[1],ImageFormat.Png);
   }
  }
  return 0;
 }
}
}
