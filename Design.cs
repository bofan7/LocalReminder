using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace LocalReminder {
public static class Theme {
 static Icon appIcon;
 [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);
 public static Icon AppIcon {get{if(appIcon==null)using(var bitmap=new Bitmap(64,64)){using(var g=Graphics.FromImage(bitmap)){g.SmoothingMode=SmoothingMode.AntiAlias;Fill(g,new Rectangle(1,1,62,62),Blue,19);Glyph(g,"clock",new Rectangle(15,15,34,34),Color.White);}var handle=bitmap.GetHicon();try{using(var icon=Icon.FromHandle(handle))appIcon=(Icon)icon.Clone();}finally{DestroyIcon(handle);}}return appIcon;}}
 [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SystemParametersInfo(uint action,uint param,out int value,uint flags);
 public static bool AnimationsEnabled {get{int enabled;return SystemParametersInfo(0x1042,0,out enabled,0)&&enabled!=0&&!SystemInformation.HighContrast;}}
 public static readonly Color Ink=Color.FromArgb(28,35,38),Muted=Color.FromArgb(83,96,99),Blue=Color.FromArgb(26,104,98),Canvas=Color.FromArgb(245,246,246),Line=Color.FromArgb(220,225,225);
 public static GraphicsPath Round(Rectangle r,int radius){var p=new GraphicsPath();int d=Math.Min(radius*2,Math.Min(r.Width,r.Height));if(d<1){p.AddRectangle(r);return p;}p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;}
 public static void Fill(Graphics g,Rectangle r,Color color,int radius){using(var p=Round(r,radius))using(var b=new SolidBrush(color))g.FillPath(b,p);}
 public static readonly float DpiScale=ReadScale();
 static float ReadScale(){using(var g=Graphics.FromHwnd(IntPtr.Zero))return g.DpiX/96f;}
 public static int Px(float value){return (int)Math.Round(value*DpiScale);}
 public static int Logical(int value){return (int)Math.Round(value/DpiScale);}
 public static Rectangle Logical(Rectangle r){return new Rectangle(Logical(r.X),Logical(r.Y),Logical(r.Width),Logical(r.Height));}
 public static void FitWindow(Form form){form.Load+=(sender,args)=>{var area=Screen.FromControl(form).WorkingArea;var limit=new Size(Math.Max(300,area.Width-24),Math.Max(300,area.Height-24));form.MinimumSize=new Size(Math.Min(form.MinimumSize.Width,limit.Width),Math.Min(form.MinimumSize.Height,limit.Height));form.Size=new Size(Math.Min(form.Width,limit.Width),Math.Min(form.Height,limit.Height));};}
 public static void CanvasGraphics(Graphics g){g.ScaleTransform(DpiScale,DpiScale);g.SmoothingMode=SmoothingMode.AntiAlias;}
 // GDI text does not inherit GDI+ transforms: map bounds explicitly and draw at native pixel size.
 public static void DrawText(Graphics g,string text,Font font,Rectangle rect,Color color,TextFormatFlags flags){var points=new[]{new PointF(rect.Left,rect.Top),new PointF(rect.Right,rect.Bottom)};using(var matrix=g.Transform)matrix.TransformPoints(points);var physical=Rectangle.FromLTRB((int)Math.Round(points[0].X),(int)Math.Round(points[0].Y),(int)Math.Round(points[1].X),(int)Math.Round(points[1].Y));var saved=g.Save();g.ResetTransform();using(var pixels=new Font(font.FontFamily,font.SizeInPoints*96f/72f*DpiScale,font.Style,GraphicsUnit.Pixel))TextRenderer.DrawText(g,text,pixels,physical,color,flags|TextFormatFlags.NoPrefix|TextFormatFlags.PreserveGraphicsClipping);g.Restore(saved);}
 public static void Text(Graphics g,string text,Rectangle rect,float size,Color color,bool bold=false,TextFormatFlags flags=TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis){using(var font=new Font("Microsoft YaHei UI",Math.Max(9.5f,size),bold?FontStyle.Bold:FontStyle.Regular))DrawText(g,text,font,rect,color,flags);}

 public static Color Mix(Color a,Color b,float amount){return Color.FromArgb(a.R+(int)((b.R-a.R)*amount),a.G+(int)((b.G-a.G)*amount),a.B+(int)((b.B-a.B)*amount));}
 public static void Glyph(Graphics g,string name,Rectangle box,Color color){
  var previous=g.Save();g.TranslateTransform(box.X,box.Y);g.ScaleTransform(box.Width/24f,box.Height/24f);using(var p=new Pen(color,1.8f)){p.StartCap=p.EndCap=LineCap.Round;p.LineJoin=LineJoin.Round;
  if(name=="plus"){g.DrawLine(p,12,5,12,19);g.DrawLine(p,5,12,19,12);}
  else if(name=="pause"){g.DrawLine(p,8,6,8,18);g.DrawLine(p,16,6,16,18);}
  else if(name=="play"){g.DrawPolygon(p,new[]{new Point(8,5),new Point(18,12),new Point(8,19)});}
  else if(name=="edit"){g.DrawLines(p,new[]{new Point(5,16),new Point(5,20),new Point(9,20),new Point(20,9),new Point(16,5),new Point(5,16)});g.DrawLine(p,13,8,17,12);}
  else if(name=="trash"){g.DrawLine(p,4,6,20,6);g.DrawLines(p,new[]{new Point(7,6),new Point(8,20),new Point(16,20),new Point(17,6)});g.DrawLines(p,new[]{new Point(9,6),new Point(9,3),new Point(15,3),new Point(15,6)});g.DrawLine(p,10,10,10,16);g.DrawLine(p,14,10,14,16);}
  else if(name=="bell"){g.DrawArc(p,6,4,12,14,180,180);g.DrawLines(p,new[]{new Point(6,11),new Point(6,15),new Point(4,18),new Point(20,18),new Point(18,15),new Point(18,11)});g.DrawArc(p,10,18,4,4,0,180);g.DrawLine(p,12,2,12,4);}
  else if(name=="grid"){g.DrawRectangle(p,4,4,6,6);g.DrawRectangle(p,14,4,6,6);g.DrawRectangle(p,4,14,6,6);g.DrawRectangle(p,14,14,6,6);}
  else if(name=="search"){g.DrawEllipse(p,4,4,12,12);g.DrawLine(p,14,14,20,20);}
  else if(name=="check"){g.DrawLines(p,new[]{new Point(5,12),new Point(10,17),new Point(19,7)});}
  else if(name=="shield"){g.DrawLines(p,new[]{new Point(12,3),new Point(20,6),new Point(19,15),new Point(12,21),new Point(5,15),new Point(4,6),new Point(12,3)});g.DrawLines(p,new[]{new Point(8,12),new Point(11,15),new Point(16,9)});}
  else {g.DrawEllipse(p,3,3,18,18);g.DrawLines(p,new[]{new Point(12,7),new Point(12,12),new Point(16,14)});}}
  g.Restore(previous);
 }
 public static void Style(Control parent){foreach(Control c in parent.Controls){if(!(c is Label))c.ForeColor=Ink;if(c is TextBox){((TextBox)c).BorderStyle=BorderStyle.FixedSingle;c.BackColor=Color.White;}if(c is Button){c.MinimumSize=new Size(0,36);c.Padding=new Padding(8,2,8,2);}Style(c);}}
 public static void StopMotion(Control parent){var button=parent as SoftButton;if(button!=null)button.StopMotion();var toggle=parent as SlideSwitch;if(toggle!=null)toggle.StopMotion();var list=parent as ReminderList;if(list!=null)list.StopMotion();foreach(Control child in parent.Controls)StopMotion(child);}
 public static void Fade(Form form){var t=new Timer{Interval=16};var watch=new System.Diagnostics.Stopwatch();form.VisibleChanged+=(s,e)=>{t.Stop();if(form.Visible&&AnimationsEnabled){form.Opacity=0;watch.Restart();t.Start();}else{StopMotion(form);form.Opacity=1;}};t.Tick+=(s,e)=>{double x=Math.Min(1,watch.Elapsed.TotalMilliseconds/220);form.Opacity=1-Math.Pow(1-x,3);if(x>=1)t.Stop();};form.Disposed+=(s,e)=>t.Dispose();}
}
public class SoftButton:Button {
 readonly Timer animation=new Timer{Interval=16};readonly System.Diagnostics.Stopwatch rippleWatch=new System.Diagnostics.Stopwatch();float hover,press;bool over,pressed;Point ripple;
 public bool Primary,Active,Quiet,AlignLeft;public string GlyphName="";public bool AnimationRunning {get{return animation.Enabled;}}
 public void StopMotion(){animation.Stop();over=pressed=false;hover=press=0;rippleWatch.Reset();}
 public override Size GetPreferredSize(Size proposedSize){var text=TextRenderer.MeasureText(Text,Font);return new Size(Math.Max(MinimumSize.Width,text.Width+Padding.Horizontal+(GlyphName==""?Theme.Px(26):Theme.Px(50))),Math.Max(Theme.Px(40),MinimumSize.Height));}
 public SoftButton(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);Cursor=Cursors.Hand;FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;Height=42;BackColor=Color.White;animation.Tick+=(s,e)=>{hover+=((over?1:0)-hover)*.24f;press+=((pressed?1:0)-press)*.35f;if(Math.Abs((over?1:0)-hover)<.015f&&Math.Abs((pressed?1:0)-press)<.015f&&(!rippleWatch.IsRunning||rippleWatch.ElapsedMilliseconds>=360)){hover=over?1:0;press=pressed?1:0;animation.Stop();}Invalidate();};}
 void Animate(){if(Visible&&Theme.AnimationsEnabled)animation.Start();else{hover=over?1:0;press=pressed?1:0;Invalidate();}}
 protected override void OnVisibleChanged(EventArgs e){base.OnVisibleChanged(e);if(!Visible){animation.Stop();over=pressed=false;hover=press=0;rippleWatch.Reset();}}
 protected override void OnEnabledChanged(EventArgs e){base.OnEnabledChanged(e);if(!Enabled){animation.Stop();over=pressed=false;hover=press=0;rippleWatch.Reset();}Invalidate();}
 protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);over=true;Animate();}protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);over=pressed=false;Animate();}
 protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);if(e.Button!=MouseButtons.Left)return;pressed=true;ripple=e.Location;rippleWatch.Restart();Animate();}protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);pressed=false;Animate();}
 protected override void OnPaint(PaintEventArgs e){if(SystemInformation.HighContrast){base.OnPaint(e);return;}var g=e.Graphics;Theme.CanvasGraphics(g);int width=Theme.Logical(Width),height=Theme.Logical(Height);g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(Parent==null?Theme.Canvas:Parent.BackColor);var r=new Rectangle(1,1+(int)(press*2),width-3,height-4);
  Color fill=Primary?Theme.Mix(Theme.Blue,Color.FromArgb(19,80,76),hover):Active?Color.FromArgb(228,240,237):Quiet?Theme.Mix(BackColor,Color.FromArgb(239,243,242),hover):Theme.Mix(Color.White,Color.FromArgb(242,245,244),hover);Color ink=!Enabled?Color.FromArgb(136,145,147):Primary?Color.White:Active?Theme.Blue:Theme.Ink;
  if(!Enabled)fill=Quiet?BackColor:Color.FromArgb(246,247,247);using(var path=Theme.Round(r,10)){using(var brush=new SolidBrush(fill))g.FillPath(brush,path);if(!Quiet&&!Primary&&!Active)using(var pen=new Pen(Theme.Line))g.DrawPath(pen,path);
   if(Enabled&&Theme.AnimationsEnabled&&rippleWatch.IsRunning&&rippleWatch.ElapsedMilliseconds<360){var clip=g.Save();g.SetClip(path);float x=rippleWatch.ElapsedMilliseconds/360f;float radius=width*x;using(var brush=new SolidBrush(Color.FromArgb((int)(32*(1-x)),Primary?Color.White:Theme.Blue)))g.FillEllipse(brush,Theme.Logical(ripple.X)-radius,Theme.Logical(ripple.Y)-radius,radius*2,radius*2);g.Restore(clip);}}
  int icon=GlyphName==""?0:22;if(icon>0)Theme.Glyph(g,GlyphName,new Rectangle(AlignLeft?15:12,r.Y+(r.Height-20)/2,20,20),ink);var text=new Rectangle(icon>0?icon+19:12,r.Y,width-(icon>0?icon+27:24),r.Height);Theme.DrawText(g,Text,Font,text,ink,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix|(AlignLeft?TextFormatFlags.Left:TextFormatFlags.HorizontalCenter));if(Focused)ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(r,-5,-5));}
 protected override void Dispose(bool disposing){if(disposing)animation.Dispose();base.Dispose(disposing);}
}
public class SearchInput:TextBox {
 [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr handle,int message,IntPtr w,string text);
 protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);SendMessage(Handle,0x1501,new IntPtr(1),"搜索提醒…");}
}
public class Surface:Panel {
 public Color FillColor=Color.White;public int Radius=18;public bool Outline=true;
 public Surface(){DoubleBuffered=true;BackColor=Color.White;}
 protected override void OnPaintBackground(PaintEventArgs e){var saved=e.Graphics.Save();Theme.CanvasGraphics(e.Graphics);int width=Theme.Logical(Width),height=Theme.Logical(Height);e.Graphics.Clear(Parent==null?Theme.Canvas:Parent.BackColor);e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;var r=new Rectangle(0,0,width-1,height-1);Theme.Fill(e.Graphics,r,SystemInformation.HighContrast?SystemColors.Window:FillColor,Radius);if(Outline)using(var p=Theme.Round(r,Radius))using(var pen=new Pen(Theme.Line))e.Graphics.DrawPath(pen,p);e.Graphics.Restore(saved);}
}
public class SlideSwitch:CheckBox {
 readonly Timer animation=new Timer{Interval=16};float position;
 public bool AnimationRunning {get{return animation.Enabled;}}
 public void StopMotion(){animation.Stop();position=Checked?1:0;}
 public SlideSwitch(){AutoSize=false;Width=200;Height=28;Cursor=Cursors.Hand;SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);animation.Tick+=(s,e)=>{position+=((Checked?1:0)-position)*.27f;if(Math.Abs((Checked?1:0)-position)<.01f){position=Checked?1:0;animation.Stop();}Invalidate();};}
 protected override void OnCheckedChanged(EventArgs e){base.OnCheckedChanged(e);if(Visible&&Theme.AnimationsEnabled)animation.Start();else position=Checked?1:0;Invalidate();}
 protected override void OnVisibleChanged(EventArgs e){base.OnVisibleChanged(e);if(!Visible){animation.Stop();position=Checked?1:0;}}
 protected override void OnPaint(PaintEventArgs e){if(SystemInformation.HighContrast){base.OnPaint(e);return;}var g=e.Graphics;Theme.CanvasGraphics(g);int width=Theme.Logical(Width),height=Theme.Logical(Height);g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(Parent==null?Theme.Canvas:Parent.BackColor);int top=(height-20)/2;Theme.Fill(g,new Rectangle(1,top,35,20),Theme.Mix(Color.FromArgb(191,201,201),Theme.Blue,position),10);using(var b=new SolidBrush(Color.White))g.FillEllipse(b,4+position*15,top+3,14,14);Theme.DrawText(g,Text,Font,new Rectangle(46,0,width-48,height),Enabled?Theme.Ink:Theme.Muted,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);if(Focused)ControlPaint.DrawFocusRectangle(g,new Rectangle(0,0,width-1,height-1));}
 protected override void Dispose(bool disposing){if(disposing)animation.Dispose();base.Dispose(disposing);}
}
public class BrandPanel:Control {
 public BrandPanel(){DoubleBuffered=true;Height=110;Dock=DockStyle.Top;}
 protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;Theme.CanvasGraphics(g);int width=Theme.Logical(Width),height=Theme.Logical(Height);g.SmoothingMode=SmoothingMode.AntiAlias;Theme.Fill(g,new Rectangle(24,26,40,40),Theme.Blue,13);Theme.Glyph(g,"clock",new Rectangle(33,35,22,22),Color.White);Theme.Text(g,"本地提醒",new Rectangle(76,26,105,25),13,Theme.Ink,true);Theme.Text(g,"让时间，有条不紊",new Rectangle(76,53,112,20),8,Theme.Muted);}
}
public class Overview:Control {
 public string Summary="",NextText="",ClockText="",NextTitle="暂无待响铃的提醒",NextTime="",NextDetail="留一点时间，给重要的事";public int Total,EnabledCount,PendingCount;
 public Overview(){DoubleBuffered=true;Dock=DockStyle.Fill;Margin=new Padding(0,0,0,20);}
 protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);if(Width<Theme.Px(60)||Height<Theme.Px(60))return;var g=e.Graphics;Theme.CanvasGraphics(g);int width=Theme.Logical(Width),height=Theme.Logical(Height);g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(BackColor);int split=Math.Max(255,(int)(width*.44));Theme.Fill(g,new Rectangle(0,0,split-16,height-1),Color.White,20);using(var p=Theme.Round(new Rectangle(0,0,split-16,height-1),20))using(var pen=new Pen(Theme.Line))g.DrawPath(pen,p);
  Theme.Text(g,"此刻 · "+DateTime.Now.ToString("M月d日 dddd"),new Rectangle(26,15,split-50,26),9,Theme.Muted);using(var f=new Font("Segoe UI",39,FontStyle.Regular))Theme.DrawText(g,ClockText,f,new Rectangle(20,40,split-45,75),Theme.Ink,TextFormatFlags.Left|TextFormatFlags.VerticalCenter);Theme.Text(g,Total+" 个提醒   /   "+EnabledCount+" 个已启用",new Rectangle(26,120,split-50,24),9,Theme.Muted);
  var right=new Rectangle(split,0,width-split-1,height-1);Theme.Fill(g,right,Color.White,20);using(var p=Theme.Round(right,20))using(var pen=new Pen(Theme.Line))g.DrawPath(pen,p);
  Theme.Glyph(g,"bell",new Rectangle(split+25,20,19,19),Theme.Blue);Theme.Text(g,"下一次提醒",new Rectangle(split+52,16,right.Width-80,26),10,Theme.Muted);Theme.Text(g,NextTitle,new Rectangle(split+23,49,right.Width-48,36),17,Theme.Ink,true);Theme.Text(g,NextTime==""?NextDetail:NextTime+"   ·   "+NextDetail,new Rectangle(split+25,92,right.Width-52,28),10.5f,Theme.Blue);Theme.Text(g,PendingCount>0?PendingCount+" 个提醒等待处理":"提醒已就绪",new Rectangle(split+25,124,right.Width-52,24),9.5f,Theme.Muted);
 }
}
public class EmptyState:Control {
 public string Heading="把重要的事，放进日程",Description="新建你的第一个提醒，让每一天更从容。";
 public EmptyState(){DoubleBuffered=true;Dock=DockStyle.Fill;BackColor=Color.White;}
 protected override void OnPaint(PaintEventArgs e){e.Graphics.Clear(BackColor);var g=e.Graphics;Theme.CanvasGraphics(g);int width=Theme.Logical(Width),height=Theme.Logical(Height);g.SmoothingMode=SmoothingMode.AntiAlias;int x=width/2,y=Math.Max(15,height/2-76);Theme.Fill(g,new Rectangle(x-36,y,72,72),Color.FromArgb(234,242,240),24);Theme.Glyph(g,"bell",new Rectangle(x-17,y+18,34,34),Theme.Blue);Theme.Text(g,Heading,new Rectangle(10,y+84,width-20,30),13,Theme.Ink,true,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);Theme.Text(g,Description,new Rectangle(10,y+120,width-20,25),9,Theme.Muted,false,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);}
}
public class ReminderList:ListView {
 int hot=-1;float selection=1;readonly Timer animation=new Timer{Interval=16};readonly System.Diagnostics.Stopwatch watch=new System.Diagnostics.Stopwatch();public bool AnimationRunning {get{return animation.Enabled;}}
 public ReminderList(){DoubleBuffered=true;OwnerDraw=true;HeaderStyle=ColumnHeaderStyle.None;animation.Tick+=(s,e)=>{float x=Math.Min(1,watch.ElapsedMilliseconds/180f);selection=1-(float)Math.Pow(1-x,3);Invalidate();if(x>=1)animation.Stop();};}
 public void StopMotion(){animation.Stop();selection=1;hot=-1;}
 protected override void OnSelectedIndexChanged(EventArgs e){base.OnSelectedIndexChanged(e);if(Visible&&SelectedItems.Count>0&&Theme.AnimationsEnabled){selection=0;watch.Restart();animation.Start();}else{animation.Stop();selection=1;Invalidate();}}
 protected override void OnVisibleChanged(EventArgs e){base.OnVisibleChanged(e);if(!Visible){animation.Stop();selection=1;hot=-1;}}
 protected override void Dispose(bool disposing){if(disposing)animation.Dispose();base.Dispose(disposing);}
 protected override void OnMouseMove(MouseEventArgs e){base.OnMouseMove(e);var item=GetItemAt(e.X,e.Y);int next=item==null?-1:item.Index;if(next!=hot){hot=next;Invalidate();}}
 protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hot=-1;Invalidate();}
 protected override void OnDrawItem(DrawListViewItemEventArgs e){if(View!=View.Details)e.DrawDefault=true;}
 protected override void OnDrawSubItem(DrawListViewSubItemEventArgs e){if(SystemInformation.HighContrast){e.DrawDefault=true;return;}var g=e.Graphics;Theme.CanvasGraphics(g);int width=Theme.Logical(Width),height=Theme.Logical(Height);g.SmoothingMode=SmoothingMode.AntiAlias;var bounds=Theme.Logical(e.Bounds);var rule=(Rule)e.Item.Tag;bool selected=e.Item.Selected;Color bg=selected?Theme.Mix(Color.White,Color.FromArgb(234,242,240),selection):hot==e.ItemIndex?Color.FromArgb(247,249,248):Color.White;using(var b=new SolidBrush(bg))g.FillRectangle(b,bounds);using(var pen=new Pen(Theme.Line))g.DrawLine(pen,bounds.Left,bounds.Bottom-1,bounds.Right,bounds.Bottom-1);int y=bounds.Top,x=bounds.Left,w=bounds.Width;
  if(e.ColumnIndex==0){Theme.Fill(g,new Rectangle(x+12,y+21,40,40),rule.Enabled?Color.FromArgb(235,243,240):Color.FromArgb(245,246,246),13);Theme.Glyph(g,rule.Enabled?"clock":"pause",new Rectangle(x+22,y+31,20,20),rule.Enabled?Theme.Blue:Theme.Muted);}
  else if(e.ColumnIndex==1){Theme.Text(g,rule.Title,new Rectangle(x+4,y+13,w-12,27),11,Theme.Ink,true);string repeat=e.Item.SubItems[2].Text;Theme.Text(g,repeat,new Rectangle(x+4,y+44,w-12,23),8,Theme.Muted);}
  else if(e.ColumnIndex==3){Theme.Text(g,"提醒时间",new Rectangle(x+12,y+13,w-22,24),8,Theme.Muted);Theme.Text(g,e.SubItem.Text,new Rectangle(x+12,y+41,w-22,27),10,Theme.Ink);}
  else if(e.ColumnIndex==4){Theme.Text(g,rule.Enabled?"下次响铃":"已暂停",new Rectangle(x+12,y+13,w-24,24),8,rule.Enabled?Theme.Muted:Color.FromArgb(114,87,41));Theme.Text(g,e.SubItem.Text,new Rectangle(x+12,y+41,w-24,27),10,rule.Enabled?Theme.Blue:Theme.Muted,true);}
  if(selected&&Focused&&e.ColumnIndex==1)ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(bounds,-3,-7));
 }
}
}
