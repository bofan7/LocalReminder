using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace LocalReminder {
// 设计系统：暖中性色 + 单一陶土橙强调色（参考 Claude / ChatGPT 桌面端的克制风格）
// 所有窗体使用 AutoScaleMode.None，尺寸统一通过 Theme.Px 换算为物理像素，避免重复缩放。
public static class Theme {
 static Icon appIcon;
 [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);
 [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint action,uint param,out int value,uint flags);
 [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd,int attribute,ref int value,int size);

 public const string UiFont="Microsoft YaHei UI";

 // 文字
 public static readonly Color Ink=Color.FromArgb(31,30,29);
 public static readonly Color Body=Color.FromArgb(61,59,55);
 public static readonly Color Muted=Color.FromArgb(112,109,102);
 public static readonly Color Subtle=Color.FromArgb(156,152,144);
 // 表面
 public static readonly Color Canvas=Color.FromArgb(251,250,248);
 public static readonly Color Sidebar=Color.FromArgb(244,243,239);
 public static readonly Color Line=Color.FromArgb(232,230,223);
 public static readonly Color LineStrong=Color.FromArgb(214,211,203);
 public static readonly Color Hover=Color.FromArgb(236,234,228);
 public static readonly Color Selected=Color.FromArgb(229,226,218);
 public static readonly Color Tile=Color.FromArgb(243,241,236);
 public static readonly Color RowHover=Color.FromArgb(250,249,246);
 public static readonly Color RowSelected=Color.FromArgb(246,244,239);
 // 强调色
 public static readonly Color Accent=Color.FromArgb(201,100,66);
 public static readonly Color AccentHover=Color.FromArgb(184,88,56);
 public static readonly Color AccentPress=Color.FromArgb(165,77,48);
 public static readonly Color AccentWash=Color.FromArgb(250,238,232);
 public static readonly Color AccentLine=Color.FromArgb(239,206,191);
 public static readonly Color Danger=Color.FromArgb(180,62,50);
 public static readonly Color DangerWash=Color.FromArgb(250,236,233);

 // 多尺寸图标：窗口标题栏、Alt+Tab、任务栏按系统尺寸各取最合适的一帧
 public static Icon AppIcon {get{
  if(appIcon==null)using(var stream=new System.IO.MemoryStream(Logo.IcoBytes()))appIcon=new Icon(stream);
  return appIcon;
 }}
 static Icon trayIcon;
 public static Icon TrayIcon {get{
  if(trayIcon==null)trayIcon=new Icon(AppIcon,SystemInformation.SmallIconSize);
  return trayIcon;
 }}
 public static bool AnimationsEnabled {get{int enabled;return SystemParametersInfo(0x1042,0,out enabled,0)&&enabled!=0&&!SystemInformation.HighContrast;}}

 public static readonly float DpiScale=ReadScale();
 static float ReadScale(){using(var g=Graphics.FromHwnd(IntPtr.Zero))return g.DpiX/96f;}
 public static int Px(float value){return (int)Math.Round(value*DpiScale);}
 public static int Logical(int value){return (int)Math.Round(value/DpiScale);}
 public static Rectangle Logical(Rectangle r){return new Rectangle(Logical(r.X),Logical(r.Y),Logical(r.Width),Logical(r.Height));}
 public static void CanvasGraphics(Graphics g){g.ScaleTransform(DpiScale,DpiScale);g.SmoothingMode=SmoothingMode.AntiAlias;}

 public static GraphicsPath Round(Rectangle r,int radius){var p=new GraphicsPath();int d=Math.Min(radius*2,Math.Min(r.Width,r.Height));if(d<1){p.AddRectangle(r);return p;}p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;}
 public static void Fill(Graphics g,Rectangle r,Color color,int radius){using(var p=Round(r,radius))using(var b=new SolidBrush(color))g.FillPath(b,p);}
 public static void Stroke(Graphics g,Rectangle r,Color color,int radius){using(var p=Round(r,radius))using(var pen=new Pen(color))g.DrawPath(pen,p);}
 public static Color Mix(Color a,Color b,float amount){amount=Math.Max(0,Math.Min(1,amount));return Color.FromArgb(a.R+(int)((b.R-a.R)*amount),a.G+(int)((b.G-a.G)*amount),a.B+(int)((b.B-a.B)*amount));}

 // Win11：标题栏颜色与圆角跟随界面；旧系统调用失败时静默忽略
 public static void Chrome(Form form,Color caption){
  form.HandleCreated+=(s,e)=>{try{
   int corner=2;DwmSetWindowAttribute(form.Handle,33,ref corner,4);
   int color=caption.R|(caption.G<<8)|(caption.B<<16);DwmSetWindowAttribute(form.Handle,35,ref color,4);
   int text=Ink.R|(Ink.G<<8)|(Ink.B<<16);DwmSetWindowAttribute(form.Handle,36,ref text,4);
  }catch{}};
 }
 public static void FitWindow(Form form){form.Load+=(sender,args)=>{var area=Screen.FromControl(form).WorkingArea;var limit=new Size(Math.Max(300,area.Width-24),Math.Max(300,area.Height-24));form.MinimumSize=new Size(Math.Min(form.MinimumSize.Width,limit.Width),Math.Min(form.MinimumSize.Height,limit.Height));form.Size=new Size(Math.Min(form.Width,limit.Width),Math.Min(form.Height,limit.Height));};}

 // 在逻辑坐标中绘制文字，但以物理像素字号渲染，保证高 DPI 下清晰不裁切
 public static void DrawText(Graphics g,string text,Font font,Rectangle rect,Color color,TextFormatFlags flags){
  var points=new[]{new PointF(rect.Left,rect.Top),new PointF(rect.Right,rect.Bottom)};
  using(var matrix=g.Transform)matrix.TransformPoints(points);
  var physical=Rectangle.FromLTRB((int)Math.Round(points[0].X),(int)Math.Round(points[0].Y),(int)Math.Round(points[1].X),(int)Math.Round(points[1].Y));
  var saved=g.Save();
  // BufferedGraphics 的原生 HDC 裁剪区可能仍使用逻辑坐标；GDI TextRenderer
  // 会再次套用该裁剪区，导致 150% 缩放时右侧和底部文字消失。
  // 使用同一 GDI+ 绘图管线绘制文字、图标和背景，统一处理变换及裁剪。
  try {
   g.ResetTransform();g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
   using(var pixels=new Font(font.FontFamily,font.SizeInPoints*96f/72f*DpiScale,font.Style,GraphicsUnit.Pixel))
   using(var format=new StringFormat(StringFormat.GenericDefault)){
    format.FormatFlags=StringFormatFlags.NoWrap;
    format.Alignment=(flags&TextFormatFlags.HorizontalCenter)!=0?StringAlignment.Center:(flags&TextFormatFlags.Right)!=0?StringAlignment.Far:StringAlignment.Near;
    format.LineAlignment=(flags&TextFormatFlags.VerticalCenter)!=0?StringAlignment.Center:(flags&TextFormatFlags.Bottom)!=0?StringAlignment.Far:StringAlignment.Near;
    format.Trimming=(flags&TextFormatFlags.EndEllipsis)!=0?StringTrimming.EllipsisCharacter:StringTrimming.None;
    using(var brush=new SolidBrush(color))g.DrawString(text,pixels,brush,physical,format);
   }
  }finally{g.Restore(saved);}
 }
 public static void Text(Graphics g,string text,Rectangle rect,float size,Color color,bool bold=false,TextFormatFlags flags=TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis){
  using(var font=new Font(UiFont,size,bold?FontStyle.Bold:FontStyle.Regular))DrawText(g,text,font,rect,color,flags);
 }
 public static void Text(Graphics g,string text,Rectangle rect,string family,float size,Color color,TextFormatFlags flags){
  using(var font=new Font(family,size,FontStyle.Regular))DrawText(g,text,font,rect,color,flags);
 }
 // 逻辑像素下的文字宽度
 public static int Measure(string text,float size,bool bold=false){
  using(var font=new Font(UiFont,size,bold?FontStyle.Bold:FontStyle.Regular))return Logical(TextRenderer.MeasureText(text,font,Size.Empty,TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix).Width);
 }
 // 友好的时间描述：今天 / 明天 / 后天 / 月日
 public static string When(DateTime time,DateTime now){
  int days=(time.Date-now.Date).Days;
  string prefix=days==0?"今天":days==1?"明天":days==2?"后天":time.ToString("M月d日");
  return prefix+" "+time.ToString("HH:mm");
 }

 public static void Glyph(Graphics g,string name,Rectangle box,Color color){Glyph(g,name,box,color,1.8f);}
 public static void Glyph(Graphics g,string name,Rectangle box,Color color,float weight){
  var previous=g.Save();g.TranslateTransform(box.X,box.Y);g.ScaleTransform(box.Width/24f,box.Height/24f);
  using(var p=new Pen(color,weight)){p.StartCap=p.EndCap=LineCap.Round;p.LineJoin=LineJoin.Round;
  if(name=="plus"){g.DrawLine(p,12,5,12,19);g.DrawLine(p,5,12,19,12);}
  else if(name=="pause"){g.DrawLine(p,9,6,9,18);g.DrawLine(p,15,6,15,18);}
  else if(name=="play"){g.DrawPolygon(p,new[]{new Point(8,5),new Point(18,12),new Point(8,19)});}
  else if(name=="edit"){g.DrawLines(p,new[]{new Point(5,16),new Point(5,19),new Point(8,19),new Point(19,8),new Point(16,5),new Point(5,16)});g.DrawLine(p,13,8,16,11);}
  else if(name=="trash"){g.DrawLine(p,4,7,20,7);g.DrawLines(p,new[]{new Point(7,7),new Point(8,20),new Point(16,20),new Point(17,7)});g.DrawLines(p,new[]{new Point(9,7),new Point(9,4),new Point(15,4),new Point(15,7)});}
  else if(name=="bell"){g.DrawArc(p,6,4,12,14,180,180);g.DrawLines(p,new[]{new Point(6,11),new Point(6,15),new Point(4,18),new Point(20,18),new Point(18,15),new Point(18,11)});g.DrawArc(p,10,18,4,4,0,180);}
  else if(name=="grid"){g.DrawRectangle(p,4,4,6,6);g.DrawRectangle(p,14,4,6,6);g.DrawRectangle(p,4,14,6,6);g.DrawRectangle(p,14,14,6,6);}
  else if(name=="search"){g.DrawEllipse(p,4,4,12,12);g.DrawLine(p,15,15,20,20);}
  else if(name=="check"){g.DrawLines(p,new[]{new Point(5,12),new Point(10,17),new Point(19,7)});}
  else {g.DrawEllipse(p,3,3,18,18);g.DrawLines(p,new[]{new Point(12,7),new Point(12,12),new Point(15,14)});}}
  g.Restore(previous);
 }
 public static void StopMotion(Control parent){
  var button=parent as SoftButton;if(button!=null)button.StopMotion();
  var toggle=parent as SlideSwitch;if(toggle!=null)toggle.StopMotion();
  var list=parent as ReminderList;if(list!=null)list.StopMotion();
  foreach(Control child in parent.Controls)StopMotion(child);
 }
 public static void Fade(Form form){
  var t=new Timer{Interval=16};var watch=new System.Diagnostics.Stopwatch();
  form.VisibleChanged+=(s,e)=>{t.Stop();if(form.Visible&&AnimationsEnabled){form.Opacity=0;watch.Restart();t.Start();}else{StopMotion(form);form.Opacity=1;}};
  t.Tick+=(s,e)=>{double x=Math.Min(1,watch.Elapsed.TotalMilliseconds/180);form.Opacity=1-Math.Pow(1-x,3);if(x>=1)t.Stop();};
  form.Disposed+=(s,e)=>t.Dispose();
 }
}

// 按钮：Primary（强调色）、默认（白底描边）、Quiet（幽灵按钮/侧栏项）、Chip（可切换标签）
public class SoftButton:Button {
 readonly Timer animation=new Timer{Interval=16};readonly System.Diagnostics.Stopwatch rippleWatch=new System.Diagnostics.Stopwatch();float hover,press;bool over,pressed;
 public bool Primary,Active,Quiet,AlignLeft,Chip,Danger;public string GlyphName="",Badge="";
 public bool AnimationRunning {get{return animation.Enabled;}}
 public void StopMotion(){animation.Stop();over=pressed=false;hover=press=0;rippleWatch.Reset();}
 public override Size GetPreferredSize(Size proposedSize){
  var text=TextRenderer.MeasureText(Text,Font,Size.Empty,TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix);
  int width=text.Width+Theme.Px(GlyphName==""?28:50);
  return new Size(Math.Max(MinimumSize.Width,width),Math.Max(MinimumSize.Height,Theme.Px(32)));
 }
 public SoftButton(){
  SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);
  Cursor=Cursors.Hand;FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;Height=Theme.Px(34);BackColor=Color.White;Font=new Font(Theme.UiFont,10f);
  animation.Tick+=(s,e)=>{
   hover+=((over?1:0)-hover)*.3f;press+=((pressed?1:0)-press)*.4f;
   if(Math.Abs((over?1:0)-hover)<.02f&&Math.Abs((pressed?1:0)-press)<.02f&&(!rippleWatch.IsRunning||rippleWatch.ElapsedMilliseconds>=240)){hover=over?1:0;press=pressed?1:0;rippleWatch.Reset();animation.Stop();}
   Invalidate();
  };
 }
 void Animate(){if(Visible&&Theme.AnimationsEnabled)animation.Start();else{hover=over?1:0;press=pressed?1:0;Invalidate();}}
 protected override void OnVisibleChanged(EventArgs e){base.OnVisibleChanged(e);if(!Visible)StopMotion();}
 protected override void OnEnabledChanged(EventArgs e){base.OnEnabledChanged(e);if(!Enabled)StopMotion();Invalidate();}
 protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);over=true;Animate();}
 protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);over=pressed=false;Animate();}
 protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);if(e.Button!=MouseButtons.Left)return;pressed=true;rippleWatch.Restart();Animate();}
 protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);pressed=false;Animate();}
 protected override void OnPaint(PaintEventArgs e){
  if(SystemInformation.HighContrast){base.OnPaint(e);return;}
  var g=e.Graphics;Color back=Parent==null?Theme.Canvas:Parent.BackColor;g.Clear(back);
  Theme.CanvasGraphics(g);int width=Theme.Logical(Width),height=Theme.Logical(Height);
  var r=new Rectangle(0,0,width-1,height-1);
  Color fill,ink,border=Color.Empty;bool bold=false;
  if(Primary){
   fill=Enabled?Theme.Mix(Theme.Mix(Theme.Accent,Theme.AccentHover,hover),Theme.AccentPress,press):Theme.LineStrong;ink=Color.White;
  } else if(Chip&&Active){
   fill=Theme.Mix(Theme.AccentWash,Theme.AccentLine,press*.5f);border=Theme.Mix(Theme.AccentLine,Theme.Accent,hover*.4f);ink=Theme.Accent;bold=true;
  } else if(Quiet&&Active){
   fill=Theme.Selected;ink=Theme.Ink;bold=true;
  } else if(Quiet){
   Color target=Danger?Theme.DangerWash:Theme.Hover;
   fill=Theme.Mix(Theme.Mix(back,target,hover),Theme.Selected,press*.5f);
   ink=!Enabled?Theme.Subtle:Danger&&hover>.05f?Theme.Danger:hover>.05f?Theme.Ink:Theme.Body;
  } else {
   fill=Enabled?Theme.Mix(Theme.Mix(Color.White,Theme.RowSelected,hover),Theme.Hover,press*.6f):Color.White;
   border=Enabled?Theme.Mix(Theme.Line,Theme.LineStrong,hover):Theme.Line;ink=Enabled?Theme.Ink:Theme.Subtle;
  }
  Theme.Fill(g,r,fill,8);
  if(border!=Color.Empty)Theme.Stroke(g,r,border,8);

  using(var font=new Font(Font.FontFamily,Font.SizeInPoints,bold?FontStyle.Bold:FontStyle.Regular)){
   int textWidth=Theme.Logical(TextRenderer.MeasureText(Text,font,Size.Empty,TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix).Width);
   int icon=GlyphName==""?0:16,gap=icon>0?8:0;
   int left=AlignLeft?12:Math.Max(6,(width-icon-gap-textWidth)/2);
   if(icon>0)Theme.Glyph(g,GlyphName,new Rectangle(left,(height-icon)/2,icon,icon),ink);
   int textX=left+icon+gap,badgeWidth=0;
   if(Badge!=""){badgeWidth=Theme.Measure(Badge,9f)+12;Theme.Text(g,Badge,new Rectangle(width-badgeWidth-12,0,badgeWidth,height),9f,Active?Theme.Body:Theme.Subtle,false,TextFormatFlags.Right|TextFormatFlags.VerticalCenter);}
   // 文字区域延伸到右边缘，不会被截断；放不下时显示省略号
   Theme.DrawText(g,Text,font,new Rectangle(textX,0,Math.Max(1,width-textX-4-badgeWidth),height),ink,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPadding);
  }
  if(Focused&&ShowFocusCues){
   using(var pen=new Pen(Color.FromArgb(150,Theme.Accent),1.5f))using(var path=Theme.Round(Rectangle.Inflate(r,-1,-1),7))g.DrawPath(pen,path);
  }
 }
 protected override void Dispose(bool disposing){if(disposing)animation.Dispose();base.Dispose(disposing);}
}

public class SearchInput:TextBox {
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr handle,int message,IntPtr w,string text);
 protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);SendMessage(Handle,0x1501,new IntPtr(1),"搜索提醒");}
}

// 圆角容器；内部单行 TextBox 自动垂直居中
public class Surface:Panel {
 public Color FillColor=Color.White,BorderColor=Theme.Line;public int Radius=12;public bool Outline=true;public string GlyphName="";public int InsetLeft=12,InsetRight=12;
 public Surface(){DoubleBuffered=true;BackColor=Color.White;ResizeRedraw=true;}
 protected override void OnPaintBackground(PaintEventArgs e){
  var g=e.Graphics;g.Clear(Parent==null?Theme.Canvas:Parent.BackColor);
  var saved=g.Save();Theme.CanvasGraphics(g);int width=Theme.Logical(Width),height=Theme.Logical(Height);
  var r=new Rectangle(0,0,width-1,height-1);
  Theme.Fill(g,r,SystemInformation.HighContrast?SystemColors.Window:FillColor,Radius);
  if(Outline)Theme.Stroke(g,r,BorderColor,Radius);
  if(GlyphName!="")Theme.Glyph(g,GlyphName,new Rectangle(12,(height-16)/2,16,16),Theme.Subtle);
  g.Restore(saved);
 }
 protected override void OnLayout(LayoutEventArgs e){
  base.OnLayout(e);
  foreach(Control c in Controls){var box=c as TextBox;if(box!=null&&!box.Multiline&&box.Dock==DockStyle.None){int left=Theme.Px(InsetLeft),right=Theme.Px(InsetRight);box.SetBounds(left,Math.Max(0,(Height-box.Height)/2),Math.Max(10,Width-left-right),box.Height);}}
 }
}

// 圆角浅底说明文字
public class NoteLabel:Label {
 public NoteLabel(){AutoSize=true;Padding=new Padding(Theme.Px(12),Theme.Px(9),Theme.Px(12),Theme.Px(9));ForeColor=Theme.Body;BackColor=Theme.Tile;}
 protected override void OnPaintBackground(PaintEventArgs e){
  var g=e.Graphics;g.Clear(Parent==null?Color.White:Parent.BackColor);
  var saved=g.Save();Theme.CanvasGraphics(g);Theme.Fill(g,new Rectangle(0,0,Theme.Logical(Width)-1,Theme.Logical(Height)-1),BackColor,8);g.Restore(saved);
 }
}

public class SlideSwitch:CheckBox {
 readonly Timer animation=new Timer{Interval=16};float position;
 public bool AnimationRunning {get{return animation.Enabled;}}
 public void StopMotion(){animation.Stop();position=Checked?1:0;}
 public SlideSwitch(){
  AutoSize=false;Width=Theme.Px(180);Height=Theme.Px(28);Cursor=Cursors.Hand;
  SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);
  animation.Tick+=(s,e)=>{position+=((Checked?1:0)-position)*.3f;if(Math.Abs((Checked?1:0)-position)<.01f){position=Checked?1:0;animation.Stop();}Invalidate();};
 }
 protected override void OnCheckedChanged(EventArgs e){base.OnCheckedChanged(e);if(Visible&&Theme.AnimationsEnabled)animation.Start();else position=Checked?1:0;Invalidate();}
 protected override void OnVisibleChanged(EventArgs e){base.OnVisibleChanged(e);if(!Visible){animation.Stop();position=Checked?1:0;}}
 protected override void OnPaint(PaintEventArgs e){
  if(SystemInformation.HighContrast){base.OnPaint(e);return;}
  var g=e.Graphics;g.Clear(Parent==null?Theme.Canvas:Parent.BackColor);
  Theme.CanvasGraphics(g);int width=Theme.Logical(Width),height=Theme.Logical(Height);
  int top=(height-20)/2;var track=new Rectangle(0,top,36,20);
  Theme.Fill(g,track,Enabled?Theme.Mix(Theme.LineStrong,Theme.Accent,position):Theme.Line,10);
  float knob=3+position*16;
  using(var shadow=new SolidBrush(Color.FromArgb(30,0,0,0)))g.FillEllipse(shadow,knob,top+3.6f,14,14);
  using(var b=new SolidBrush(Color.White))g.FillEllipse(b,knob,top+3,14,14);
  Theme.DrawText(g,Text,Font,new Rectangle(46,0,Math.Max(1,width-46),height),Enabled?Theme.Body:Theme.Subtle,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
  if(Focused&&ShowFocusCues)using(var pen=new Pen(Color.FromArgb(150,Theme.Accent),1.5f))using(var path=Theme.Round(Rectangle.Inflate(track,2,2),12))g.DrawPath(pen,path);
 }
 protected override void Dispose(bool disposing){if(disposing)animation.Dispose();base.Dispose(disposing);}
}

public class BrandPanel:Control {
 public BrandPanel(){SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint|ControlStyles.UserPaint|ControlStyles.ResizeRedraw,true);Height=Theme.Px(68);Dock=DockStyle.Top;}
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;g.Clear(Parent==null?Theme.Sidebar:Parent.BackColor);Theme.CanvasGraphics(g);int width=Theme.Logical(Width);
  Logo.Draw(g,new RectangleF(20,22,28,28));
  Theme.Text(g,"本地提醒",new Rectangle(58,18,Math.Max(1,width-64),36),11.5f,Theme.Ink,true);
 }
}

public class UpcomingItem {
 public string Title="",TimeText="",DetailText="";
 public bool Enabled=true;
}

// 概览卡片：左侧当前时间，右侧接下来的提醒
public class Overview:Control {
 public string ClockText="",DateText="",Signature="";
 public int Total,EnabledCount;
 public List<UpcomingItem> UpcomingList=new List<UpcomingItem>();
 public Overview(){SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint|ControlStyles.UserPaint|ControlStyles.ResizeRedraw,true);Dock=DockStyle.Fill;}
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;g.Clear(BackColor);if(Width<Theme.Px(80)||Height<Theme.Px(80))return;
  Theme.CanvasGraphics(g);int width=Theme.Logical(Width),height=Theme.Logical(Height);
  var card=new Rectangle(0,0,width-1,height-1);Theme.Fill(g,card,Color.White,12);Theme.Stroke(g,card,Theme.Line,12);
  int split=Math.Min(300,Math.Max(210,(int)(width*.3)));

  Theme.Text(g,"现在",new Rectangle(24,16,split-40,22),9f,Theme.Subtle);
  Theme.Text(g,ClockText,new Rectangle(20,36,split-36,60),"Segoe UI Light",30f,Theme.Ink,TextFormatFlags.Left|TextFormatFlags.VerticalCenter);
  Theme.Text(g,DateText,new Rectangle(24,98,split-40,24),9.5f,Theme.Muted);
  using(var pen=new Pen(Theme.Line))g.DrawLine(pen,split,20,split,height-20);

  int rx=split+28,rw=width-rx-24;
  Theme.Text(g,"接下来",new Rectangle(rx,14,120,26),10f,Theme.Ink,true);
  Theme.Text(g,Total+" 个提醒 · "+EnabledCount+" 个启用",new Rectangle(rx,14,rw,26),9f,Theme.Subtle,false,TextFormatFlags.Right|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
  if(UpcomingList==null||UpcomingList.Count==0){
   Theme.Text(g,"没有即将到来的提醒",new Rectangle(rx,54,rw,26),10f,Theme.Muted);
   Theme.Text(g,"新建一个提醒，它会出现在这里。",new Rectangle(rx,82,rw,24),9f,Theme.Subtle);
   return;
  }
  int timeWidth=Math.Min(130,Math.Max(100,rw/3)),detailWidth=rw>420?96:0;
  for(int i=0;i<Math.Min(3,UpcomingList.Count);i++){
   var item=UpcomingList[i];int y=48+i*30;
   using(var dot=new SolidBrush(i==0?Theme.Accent:Theme.LineStrong))g.FillEllipse(dot,rx,y+11,7,7);
   Theme.Text(g,item.TimeText,new Rectangle(rx+18,y,timeWidth,28),9.5f,i==0?Theme.Ink:Theme.Body,i==0);
   Theme.Text(g,item.Title,new Rectangle(rx+18+timeWidth,y,Math.Max(1,rw-18-timeWidth-detailWidth),28),9.5f,i==0?Theme.Ink:Theme.Body,false);
   if(detailWidth>0)Theme.Text(g,item.DetailText,new Rectangle(rx+rw-detailWidth,y,detailWidth,28),9f,Theme.Subtle,false,TextFormatFlags.Right|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
  }
 }
}

public class EmptyState:Control {
 public string Heading="还没有提醒",Description="新建你的第一个提醒，让每一天更从容。";
 public EmptyState(){SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint|ControlStyles.UserPaint|ControlStyles.ResizeRedraw,true);Dock=DockStyle.Fill;BackColor=Color.White;}
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;g.Clear(BackColor);Theme.CanvasGraphics(g);int width=Theme.Logical(Width),height=Theme.Logical(Height);
  int x=width/2,y=Math.Max(12,height/2-70);
  using(var b=new SolidBrush(Theme.Tile))g.FillEllipse(b,x-28,y,56,56);
  Theme.Glyph(g,"bell",new Rectangle(x-13,y+15,26,26),Theme.Muted);
  Theme.Text(g,Heading,new Rectangle(10,y+70,width-20,30),12f,Theme.Ink,true,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
  Theme.Text(g,Description,new Rectangle(10,y+102,width-20,26),9.5f,Theme.Muted,false,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
 }
}

public class ReminderList:ListView {
 int hot=-1;float selection=1;readonly Timer animation=new Timer{Interval=16};readonly System.Diagnostics.Stopwatch watch=new System.Diagnostics.Stopwatch();
 public bool AnimationRunning {get{return animation.Enabled;}}
 public ReminderList(){DoubleBuffered=true;OwnerDraw=true;HeaderStyle=ColumnHeaderStyle.None;animation.Tick+=(s,e)=>{float x=Math.Min(1,watch.ElapsedMilliseconds/160f);selection=1-(float)Math.Pow(1-x,3);Invalidate();if(x>=1)animation.Stop();};}
 public void StopMotion(){animation.Stop();selection=1;hot=-1;}
 protected override void OnSelectedIndexChanged(EventArgs e){base.OnSelectedIndexChanged(e);if(Visible&&SelectedItems.Count>0&&Theme.AnimationsEnabled){selection=0;watch.Restart();animation.Start();}else{animation.Stop();selection=1;Invalidate();}}
 protected override void OnVisibleChanged(EventArgs e){base.OnVisibleChanged(e);if(!Visible){animation.Stop();selection=1;hot=-1;}}
 protected override void Dispose(bool disposing){if(disposing)animation.Dispose();base.Dispose(disposing);}
 protected override void OnMouseMove(MouseEventArgs e){base.OnMouseMove(e);var item=GetItemAt(e.X,e.Y);int next=item==null?-1:item.Index;if(next!=hot){hot=next;Invalidate();}}
 protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hot=-1;Invalidate();}
 protected override void OnDrawItem(DrawListViewItemEventArgs e){if(View!=View.Details)e.DrawDefault=true;}
 protected override void OnDrawSubItem(DrawListViewSubItemEventArgs e){
  if(SystemInformation.HighContrast){e.DrawDefault=true;return;}
  var g=e.Graphics;Theme.CanvasGraphics(g);
  var bounds=Theme.Logical(e.Bounds);var rule=(Rule)e.Item.Tag;bool selected=e.Item.Selected;
  Color bg=selected?Theme.Mix(Color.White,Theme.RowSelected,selection):hot==e.ItemIndex?Theme.RowHover:Color.White;
  using(var b=new SolidBrush(bg))g.FillRectangle(b,bounds.X,bounds.Y,bounds.Width+1,bounds.Height);
  if(e.ItemIndex<Items.Count-1)using(var pen=new Pen(Color.FromArgb(240,238,233)))g.DrawLine(pen,bounds.Left+(e.ColumnIndex==0?16:0),bounds.Bottom-1,bounds.Right,bounds.Bottom-1);
  int x=bounds.Left,y=bounds.Top,w=bounds.Width,h=bounds.Height;

  if(e.ColumnIndex==0){
   if(selected)Theme.Fill(g,new Rectangle(x+3,y+18,3,h-36),Theme.Accent,2);
   var tile=new Rectangle(x+18,y+(h-36)/2,36,36);
   Theme.Fill(g,tile,rule.Enabled?Theme.AccentWash:Theme.Tile,10);
   Theme.Glyph(g,rule.Enabled?"clock":"pause",new Rectangle(tile.X+9,tile.Y+9,18,18),rule.Enabled?Theme.Accent:Theme.Subtle);
  }
  else if(e.ColumnIndex==1){
   Theme.Text(g,rule.Title,new Rectangle(x+4,y+10,w-12,24),10.5f,rule.Enabled?Theme.Ink:Theme.Muted,true);
   Theme.Text(g,e.Item.SubItems[2].Text,new Rectangle(x+4,y+35,w-12,20),9f,Theme.Muted);
  }
  else if(e.ColumnIndex==3){
   Theme.Text(g,"时间",new Rectangle(x+8,y+11,w-16,20),9f,Theme.Subtle);
   Theme.Text(g,e.SubItem.Text,new Rectangle(x+8,y+33,w-16,22),10f,rule.Enabled?Theme.Body:Theme.Muted);
  }
  else if(e.ColumnIndex==4){
   bool upcoming=rule.Enabled&&e.SubItem.Text!="—";
   string text=!rule.Enabled?"已暂停":upcoming?e.SubItem.Text:"无后续安排";
   Theme.Text(g,rule.Enabled?"下次提醒":"状态",new Rectangle(x+8,y+11,w-16,20),9f,Theme.Subtle);
   int pill=Math.Min(w-16,Theme.Measure(text,9f,upcoming)+22);
   var badge=new Rectangle(x+8,y+34,Math.Max(10,pill),22);
   Theme.Fill(g,badge,upcoming?Theme.AccentWash:Theme.Tile,11);
   Theme.Text(g,text,badge,9f,upcoming?Theme.Accent:Theme.Muted,upcoming,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
  }
 }
}
}
