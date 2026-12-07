using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Media;
using System.Windows.Forms;
using System.Xml.Serialization;
using Microsoft.Win32;
using System.Drawing.Drawing2D;

namespace LocalReminder {
public class Rule {
 public string Id=Guid.NewGuid().ToString("N"), Title="", Notes="", Sound="";
 public DateTime Start=DateTime.Today, End=DateTime.Today;
 public bool HasEnd=false, Enabled=true;
 public int Mode=0, Interval=1, WeekDays=127, Advance=0;
 public List<int> Times=new List<int>();
 public override string ToString(){return Title;}
}
public class Alert {
 public string Key="", Title="", Notes="", Sound="";
 public DateTime Due, ShowAt;
}
public class Store {
 public List<Rule> Rules=new List<Rule>();
 public List<string> Delivered=new List<string>();
 public List<Alert> Pending=new List<Alert>();
 public DateTime LastScan=DateTime.Now;
}
public static class Schedule {
 public static bool OnDay(Rule r,DateTime day) {
  day=day.Date;
  if(!r.Enabled || day<r.Start.Date || (r.HasEnd && day>r.End.Date)) return false;
  if(r.Mode==1) return (r.WeekDays & (1<<(int)day.DayOfWeek))!=0;
  if(r.Mode==2) return (day-r.Start.Date).Days % Math.Max(1,r.Interval)==0;
  if(r.Mode==3) return day==r.Start.Date;
  return true;
 }
 public static IEnumerable<DateTime> Between(Rule r,DateTime from,DateTime to) {
  for(DateTime day=from.AddMinutes(r.Advance).Date;day<=to.AddMinutes(r.Advance).Date;day=day.AddDays(1))
   if(OnDay(r,day)) foreach(int t in r.Times.Distinct().OrderBy(x=>x)) {
    DateTime due=day.AddMinutes(t); DateTime trigger=due.AddMinutes(-r.Advance);
    if(trigger>from && trigger<=to) yield return due;
   }
 }
 public static DateTime? Next(Rule r,DateTime now) {
  DateTime first=now.AddMinutes(r.Advance).Date;
  if(first<r.Start.Date) first=r.Start.Date;
  int limit=r.Mode==2?Math.Max(8,r.Interval+1):8;
  for(int i=0;i<=limit;i++) {DateTime day=first.AddDays(i);
   if(r.HasEnd && day>r.End.Date)break;
   if(OnDay(r,day)) foreach(int t in r.Times.OrderBy(x=>x)) {
    DateTime due=day.AddMinutes(t);if(due.AddMinutes(-r.Advance)>now)return due;
   }
  } return null;
 }
 public static List<int> ParseTimes(string input) {
  var result=new List<int>();
  foreach(string part in input.Replace('：',':').Split(new char[]{',','，',';','；',' ','\r','\n'},StringSplitOptions.RemoveEmptyEntries)) {
   string[] pieces=part.Split(':');int h,m;
   if(pieces.Length!=2 || !int.TryParse(pieces[0],out h) || !int.TryParse(pieces[1],out m) || h<0 || h>23 || m<0 || m>59)
    throw new Exception("时间请使用 24 小时制，例如 09:00, 14:30, 20:00。");
   result.Add(h*60+m);
  }
  if(result.Count==0)throw new Exception("请至少填写一个提醒时间。");
  return result.Distinct().OrderBy(x=>x).ToList();
 }
 public static string TimeText(IEnumerable<int> times){return string.Join(", ",times.Select(t=>string.Format("{0:00}:{1:00}",t/60,t%60)));}
}
public static class Disk {
 public static string Folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LocalReminder");
 public static string FilePath {get{return Path.Combine(Folder,"reminders.xml");}}
 public static Store Read(){
  Directory.CreateDirectory(Folder);
  if(!File.Exists(FilePath))return new Store();
  try{return ReadFile(FilePath);}catch {
   if(File.Exists(FilePath+".bak")) {
    Store recovered=ReadFile(FilePath+".bak");
    File.Copy(FilePath,FilePath+".damaged-"+DateTime.Now.ToString("yyyyMMddHHmmss"),true);
    File.Delete(FilePath);
    MessageBox.Show("数据文件损坏，已从上一份备份恢复。损坏文件已保留。","本地提醒");return recovered;
   }
   throw new Exception("提醒数据无法读取。为保护已有数据，程序不会覆盖它。数据位置："+FilePath);
  }
 }
 public static Store ReadFile(string path){using(var s=File.OpenRead(path))return (Store)new XmlSerializer(typeof(Store)).Deserialize(s);}
 public static void Save(Store s){
  Directory.CreateDirectory(Folder);string temp=FilePath+".tmp";
  using(var f=new FileStream(temp,FileMode.Create,FileAccess.Write,FileShare.None)) {new XmlSerializer(typeof(Store)).Serialize(f,s);f.Flush(true);}
  if(File.Exists(FilePath))File.Replace(temp,FilePath,FilePath+".bak");else File.Move(temp,FilePath);
 }
}
public static class Startup {
 public const string RunKey="Software\\Microsoft\\Windows\\CurrentVersion\\Run";
 public static string ShortcutPath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup),"LocalReminder.lnk");
 static object Invoke(object obj,string member,System.Reflection.BindingFlags flags,params object[] args){return obj.GetType().InvokeMember(member,flags,null,obj,args);}
 static object Shell(){return Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true));}
 static void Release(object obj){if(obj!=null&&System.Runtime.InteropServices.Marshal.IsComObject(obj))System.Runtime.InteropServices.Marshal.FinalReleaseComObject(obj);}
 public static void CreateShortcut(string path,string exe){
  if(!File.Exists(exe))throw new IOException("程序文件不存在："+exe);
  Directory.CreateDirectory(Path.GetDirectoryName(path));object shell=null,link=null;
  try{shell=Shell();link=Invoke(shell,"CreateShortcut",System.Reflection.BindingFlags.InvokeMethod,path);Invoke(link,"TargetPath",System.Reflection.BindingFlags.SetProperty,exe);Invoke(link,"Arguments",System.Reflection.BindingFlags.SetProperty,"--background");Invoke(link,"WorkingDirectory",System.Reflection.BindingFlags.SetProperty,Path.GetDirectoryName(exe));Invoke(link,"Description",System.Reflection.BindingFlags.SetProperty,"本地提醒 · 登录后在托盘运行");Invoke(link,"Save",System.Reflection.BindingFlags.InvokeMethod);}finally{Release(link);Release(shell);}
  if(!ShortcutMatches(path,exe))throw new IOException("启动快捷方式校验失败。");
 }
 public static bool ShortcutMatches(string path,string exe){
  if(!File.Exists(path)||!File.Exists(exe))return false;object shell=null,link=null;
  try{shell=Shell();link=Invoke(shell,"CreateShortcut",System.Reflection.BindingFlags.InvokeMethod,path);string target=(string)Invoke(link,"TargetPath",System.Reflection.BindingFlags.GetProperty);string args=(string)Invoke(link,"Arguments",System.Reflection.BindingFlags.GetProperty);return string.Equals(Path.GetFullPath(target),Path.GetFullPath(exe),StringComparison.OrdinalIgnoreCase)&&args=="--background";}finally{Release(link);Release(shell);}
 }
 public static bool IsRegistered(){try{if(ShortcutMatches(ShortcutPath,Application.ExecutablePath))return true;using(var key=Registry.CurrentUser.OpenSubKey(RunKey))return key!=null&&string.Equals(key.GetValue("LocalReminder") as string,"\""+Application.ExecutablePath+"\" --background",StringComparison.OrdinalIgnoreCase);}catch{return false;}}
 public static void SetEnabled(bool enabled){
  if(enabled)CreateShortcut(ShortcutPath,Application.ExecutablePath);
  using(var key=Registry.CurrentUser.OpenSubKey(RunKey,true))if(key!=null)key.DeleteValue("LocalReminder",false);
  if(!enabled&&File.Exists(ShortcutPath))File.Delete(ShortcutPath);
  AppLog.Write(enabled?"Login startup shortcut registered":"Login startup removed");
 }
}
public static class AppLog {
 public static void Write(string message){try{Directory.CreateDirectory(Disk.Folder);string file=Path.Combine(Disk.Folder,"startup.log");if(File.Exists(file)&&new FileInfo(file).Length>131072)File.Move(file,file+"."+DateTime.Now.ToString("yyyyMMddHHmmssfff"));File.AppendAllText(file,DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+" PID="+System.Diagnostics.Process.GetCurrentProcess().Id+" "+message+Environment.NewLine);}catch{}}
}
public class Editor:Form {
 TextBox title=new TextBox(),notes=new TextBox(),times=new TextBox(),sound=new TextBox();
 DateTimePicker start=new DateTimePicker(),end=new DateTimePicker(),first=new DateTimePicker(),last=new DateTimePicker();
 ComboBox mode=new ComboBox();CheckBox hasEnd=new SlideSwitch();SoftButton[] days=new SoftButton[7];
 NumericUpDown interval=new NumericUpDown(),count=new NumericUpDown(),advance=new NumericUpDown();
 TableLayoutPanel root;Control weekOptions,endOptions;Label ruleHelp=new NoteLabel();
 public Rule Result; Rule original;
 static readonly string[] DayNames={"周日","周一","周二","周三","周四","周五","周六"};

 public Editor(Rule rule){
  SuspendLayout();AutoScaleMode=AutoScaleMode.None;Theme.FitWindow(this);Theme.Chrome(this,Color.White);
  original=rule;Icon=Theme.AppIcon;Text=rule==null?"新建提醒":"编辑提醒";
  ClientSize=new Size(Theme.Px(640),Theme.Px(740));MinimumSize=new Size(Theme.Px(580),Theme.Px(540));
  StartPosition=FormStartPosition.CenterParent;MinimizeBox=false;ShowInTaskbar=false;
  Font=new Font(Theme.UiFont,10);BackColor=Color.White;ForeColor=Theme.Ink;

  var heading=new Panel{Dock=DockStyle.Top,Height=Theme.Px(92),BackColor=Color.White};
  heading.Controls.Add(new Label{Text=rule==null?"安排一个重要时刻":"调整你的提醒",Font=new Font(Theme.UiFont,16,FontStyle.Bold),ForeColor=Theme.Ink,AutoSize=true,Location=new Point(Theme.Px(30),Theme.Px(22))});
  heading.Controls.Add(new Label{Text="设定日期与时间，到点会在本机响铃提醒。",ForeColor=Theme.Muted,AutoSize=true,Location=new Point(Theme.Px(32),Theme.Px(58))});

  root=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,Padding=new Padding(Theme.Px(30),0,Theme.Px(30),Theme.Px(16)),BackColor=Color.White,AutoScroll=true};
  root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,Theme.Px(100)));root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
  Controls.Add(root);

  title.MaxLength=150;Add(root,"提醒事项",title);
  notes.Multiline=true;Add(root,"备注",notes);

  mode.DropDownStyle=ComboBoxStyle.DropDownList;mode.Items.AddRange(new object[]{"每天","每周指定星期","每 N 天一次","仅开始日期当天"});mode.SelectedIndex=0;mode.Width=Theme.Px(220);
  Add(root,"重复方式",mode);
  interval.Minimum=1;interval.Maximum=3650;interval.Value=1;interval.Width=Theme.Px(96);
  Add(root,"每几天一次",interval);

  // 星期选择：可切换的标签，按中国习惯从周一排到周日
  var weekPanel=new FlowLayoutPanel{AutoSize=true,WrapContents=true,Margin=new Padding(0)};
  foreach(int i in new[]{1,2,3,4,5,6,0}){
   int day=i;var chip=new SoftButton{Text=DayNames[i],Chip=true,AutoSize=false,Size=new Size(Theme.Px(54),Theme.Px(32)),Margin=new Padding(0,0,Theme.Px(6),Theme.Px(6))};
   chip.Click+=(s,e)=>{days[day].Active=!days[day].Active;days[day].Invalidate();UpdateHelp();};
   days[i]=chip;weekPanel.Controls.Add(chip);
  }
  weekPanel.SetFlowBreak(days[0],true);
  string[] presetNames={"每天","工作日","周末"};int[] masks={127,62,65};
  for(int p=0;p<3;p++){
   int mask=masks[p];var preset=new SoftButton{Text=presetNames[p],Quiet=true,AutoSize=false,Size=new Size(Theme.Px(64),Theme.Px(30)),Margin=new Padding(0,0,Theme.Px(4),0)};
   weekPanel.Controls.Add(preset);
   preset.Click+=(s,e)=>{mode.SelectedIndex=1;for(int i=0;i<7;i++){days[i].Active=(mask&(1<<i))!=0;days[i].Invalidate();}UpdateHelp();};
  }
  Add(root,"每周哪天",weekPanel);weekOptions=weekPanel;

  start.Format=end.Format=DateTimePickerFormat.Custom;start.CustomFormat=end.CustomFormat="yyyy-MM-dd";start.Width=end.Width=Theme.Px(160);
  Add(root,"开始日期",start);
  var ends=new FlowLayoutPanel{AutoSize=true,WrapContents=false,Margin=new Padding(0)};
  hasEnd.Text="设置截止日期";hasEnd.Size=new Size(Theme.Px(150),Theme.Px(30));hasEnd.Margin=new Padding(0,0,Theme.Px(8),0);ends.Controls.Add(hasEnd);
  end.Margin=new Padding(0,Math.Max(0,(Theme.Px(30)-end.Height)/2),0,0);ends.Controls.Add(end);
  Add(root,"结束",ends);endOptions=ends;
  ruleHelp.MaximumSize=new Size(Theme.Px(460),0);Add(root,"生效规则",ruleHelp);

  times.Text="09:00";Add(root,"当天时间",times);
  AddHint("多个时间用逗号分隔，例如 09:00, 14:00, 20:30");

  var gen=new FlowLayoutPanel{AutoSize=true,WrapContents=false,Margin=new Padding(0)};
  count.Minimum=1;count.Maximum=48;count.Value=3;count.Width=Theme.Px(56);
  first.Format=last.Format=DateTimePickerFormat.Custom;first.CustomFormat=last.CustomFormat="HH:mm";first.ShowUpDown=last.ShowUpDown=true;first.Width=last.Width=Theme.Px(80);
  first.Value=DateTime.Today.AddHours(9);last.Value=DateTime.Today.AddHours(21);
  var generate=new SoftButton{Text="生成",AutoSize=false,Size=new Size(Theme.Px(64),Theme.Px(30)),Margin=new Padding(Theme.Px(6),0,0,0)};
  foreach(Control c in new Control[]{Inline("均分"),count,Inline("次，从"),first,Inline("到"),last,generate}){if(!(c is Label)&&!(c is Button))c.Margin=new Padding(0,Math.Max(0,(Theme.Px(30)-c.Height)/2),Theme.Px(6),0);gen.Controls.Add(c);}
  Add(root,"快捷分配",gen);
  generate.Click+=(s,e)=>{int a=first.Value.Hour*60+first.Value.Minute,b=last.Value.Hour*60+last.Value.Minute,n=(int)count.Value;if(b<a || (n>1 && b-a<n-1)){MessageBox.Show("结束时间不能早于开始时间，且时间范围须容纳所选次数。");return;}var values=new List<int>();for(int i=0;i<n;i++)values.Add(n==1?a:a+(int)Math.Round((b-a)*i/(double)(n-1)));times.Text=Schedule.TimeText(values);};

  var adv=new FlowLayoutPanel{AutoSize=true,WrapContents=false,Margin=new Padding(0)};
  advance.Maximum=10080;advance.Width=Theme.Px(96);advance.Margin=new Padding(0,0,Theme.Px(6),0);adv.Controls.Add(advance);adv.Controls.Add(Inline("分钟"));
  Add(root,"提前提醒",adv);

  // 铃声：输入框 + 选择按钮，按宽度手动布局
  var sounds=new Panel{Height=Theme.Px(38),Anchor=AnchorStyles.Left|AnchorStyles.Right|AnchorStyles.Top,BackColor=Color.White};
  var soundField=Field(sound);var browse=new SoftButton{Text="选择…",AutoSize=false,Size=new Size(Theme.Px(76),Theme.Px(38))};
  sounds.Controls.Add(soundField);sounds.Controls.Add(browse);
  sounds.Resize+=(s,e)=>{browse.Location=new Point(sounds.Width-browse.Width,0);soundField.SetBounds(0,0,Math.Max(Theme.Px(60),sounds.Width-browse.Width-Theme.Px(8)),sounds.Height);};
  Add(root,"铃声",sounds);
  AddHint("仅支持 WAV 文件；留空使用系统提示音。");
  browse.Click+=(s,e)=>{using(var d=new OpenFileDialog{Filter="WAV 铃声|*.wav"})if(d.ShowDialog()==DialogResult.OK)sound.Text=d.FileName;};

  var footer=new Panel{Dock=DockStyle.Bottom,Height=Theme.Px(68),BackColor=Color.White};
  footer.Paint+=(s,e)=>{using(var pen=new Pen(Theme.Line))e.Graphics.DrawLine(pen,0,0,footer.Width,0);};
  var save=new SoftButton{Text="保存提醒",Primary=true,AutoSize=false,Size=new Size(Theme.Px(108),Theme.Px(36))};
  var cancel=new SoftButton{Text="取消",AutoSize=false,Size=new Size(Theme.Px(84),Theme.Px(36)),DialogResult=DialogResult.Cancel};
  footer.Controls.Add(save);footer.Controls.Add(cancel);
  footer.Resize+=(s,e)=>{save.Location=new Point(footer.Width-Theme.Px(30)-save.Width,(footer.Height-save.Height)/2);cancel.Location=new Point(save.Left-Theme.Px(10)-cancel.Width,save.Top);};
  Controls.Add(footer);Controls.Add(heading);root.BringToFront();
  AcceptButton=save;CancelButton=cancel;

  mode.SelectedIndexChanged+=(s,e)=>UpdateMode();hasEnd.CheckedChanged+=(s,e)=>{end.Enabled=hasEnd.Checked;UpdateHelp();};
  interval.ValueChanged+=(s,e)=>UpdateHelp();start.ValueChanged+=(s,e)=>UpdateHelp();end.ValueChanged+=(s,e)=>UpdateHelp();
  if(rule!=null){title.Text=rule.Title;notes.Text=rule.Notes;start.Value=rule.Start;end.Value=rule.End;hasEnd.Checked=rule.HasEnd;mode.SelectedIndex=rule.Mode;interval.Value=rule.Interval;times.Text=Schedule.TimeText(rule.Times);advance.Value=rule.Advance;sound.Text=rule.Sound;for(int i=0;i<7;i++)days[i].Active=(rule.WeekDays&(1<<i))!=0;}
  else for(int i=1;i<=5;i++)days[i].Active=true;
  Theme.Fade(this);end.Enabled=hasEnd.Checked;UpdateMode();save.Click+=(s,e)=>SaveRule();ResumeLayout(true);
 }
 static Label Inline(string text){return new Label{Text=text,AutoSize=true,ForeColor=Theme.Body,Margin=new Padding(0,Theme.Px(6),Theme.Px(6),0)};}
 void AddHint(string text){var hint=new Label{Text=text,AutoSize=true,ForeColor=Theme.Subtle,Font=new Font(Theme.UiFont,9f)};Add(root,"",hint);hint.Margin=new Padding(Theme.Px(2),0,0,Theme.Px(6));}
 // 圆角输入框；获得焦点时边框变为强调色
 static Surface Field(TextBox box){
  box.BorderStyle=BorderStyle.None;box.BackColor=Color.White;box.ForeColor=Theme.Ink;
  var field=new Surface{Radius=8,BorderColor=Theme.LineStrong,Height=Theme.Px(box.Multiline?76:38),Cursor=Cursors.IBeam};
  if(box.Multiline){field.Padding=new Padding(Theme.Px(12),Theme.Px(9),Theme.Px(8),Theme.Px(8));box.Dock=DockStyle.Fill;}
  field.Controls.Add(box);field.Click+=(s,e)=>box.Focus();
  box.Enter+=(s,e)=>{field.BorderColor=Theme.Accent;field.Invalidate();};box.Leave+=(s,e)=>{field.BorderColor=Theme.LineStrong;field.Invalidate();};
  return field;
 }
 void SetRowVisible(Control c,bool visible){int row=root.GetRow(c);root.GetControlFromPosition(0,row).Visible=visible;c.Visible=visible;root.RowStyles[row].SizeType=visible?SizeType.AutoSize:SizeType.Absolute;root.RowStyles[row].Height=0;}
 void UpdateMode(){root.SuspendLayout();SetRowVisible(interval,mode.SelectedIndex==2);SetRowVisible(weekOptions,mode.SelectedIndex==1);SetRowVisible(endOptions,mode.SelectedIndex!=3);UpdateHelp();root.ResumeLayout(true);}
 void UpdateHelp(){
  string rule;
  if(mode.SelectedIndex==0)rule="每天都提醒，包括周六、周日。";
  else if(mode.SelectedIndex==1){var selected=string.Join("、",new[]{1,2,3,4,5,6,0}.Where(i=>days[i].Active).Select(i=>DayNames[i]));rule=selected==""?"请选择至少一个星期。":"仅在每"+selected+"提醒，其他日子不提醒。";}
  else if(mode.SelectedIndex==2){int n=(int)interval.Value;rule=n==1?"每 1 天一次 = 每天提醒，不跳过任何一天。":"每 "+n+" 天一次 = 提醒一天后，跳过 "+(n-1)+" 天。";rule+=" 以开始日期为第一天";if(start.Value.Date<=DateTime.MaxValue.Date.AddDays(-n*2))rule+="，例如 "+start.Value.ToString("M月d日")+"、"+start.Value.AddDays(n).ToString("M月d日")+"、"+start.Value.AddDays(n*2).ToString("M月d日");rule+="。";}
  else rule="只在 "+start.Value.ToString("yyyy年M月d日")+" 提醒，不重复。";
  if(mode.SelectedIndex!=3)rule+="\n"+start.Value.ToString("yyyy-MM-dd")+" 起，"+(hasEnd.Checked?"至 "+end.Value.ToString("yyyy-MM-dd")+"（含当天）。":"持续重复，直到你暂停或删除。");
  ruleHelp.Text=rule;
 }
 void Add(TableLayoutPanel p,string label,Control c){
  int row=p.RowCount++;p.RowStyles.Add(new RowStyle(SizeType.AutoSize));
  var box=c as TextBox;Control cell=box!=null?Field(box):c;
  if(box!=null)cell.Anchor=AnchorStyles.Left|AnchorStyles.Right|AnchorStyles.Top;
  var caption=new Label{Text=label,ForeColor=Theme.Muted,AutoSize=true};
  p.Controls.Add(caption,0,row);p.Controls.Add(cell,1,row);
  cell.Margin=new Padding(0,Theme.Px(8),0,Theme.Px(8));
  // 标签与控件第一行垂直居中对齐
  int line=box!=null?Theme.Px(38):Math.Min(cell.Height,Theme.Px(32));
  caption.Margin=new Padding(0,Math.Max(0,Theme.Px(8)+(line-caption.PreferredHeight)/2),Theme.Px(8),0);
 }
 void SaveRule(){try{
  if(string.IsNullOrWhiteSpace(title.Text))throw new Exception("请填写提醒事项。");
  if(hasEnd.Checked && mode.SelectedIndex!=3 && end.Value.Date<start.Value.Date)throw new Exception("截止日期不能早于开始日期。");
  int mask=0;for(int i=0;i<7;i++)if(days[i].Active)mask|=1<<i;
  if(mode.SelectedIndex==1 && mask==0)throw new Exception("请至少选择一个星期。");
  if(sound.Text.Trim()!="" && !File.Exists(sound.Text.Trim()))throw new Exception("所选铃声文件不存在。");
  Result=new Rule{Id=original==null?Guid.NewGuid().ToString("N"):original.Id,Enabled=original==null||original.Enabled,Title=title.Text.Trim(),Notes=notes.Text.Trim(),Start=start.Value.Date,End=end.Value.Date,HasEnd=hasEnd.Checked && mode.SelectedIndex!=3,Mode=mode.SelectedIndex,Interval=(int)interval.Value,WeekDays=mask,Times=Schedule.ParseTimes(times.Text),Advance=(int)advance.Value,Sound=sound.Text.Trim()};DialogResult=DialogResult.OK;
 }catch(Exception ex){MessageBox.Show(ex.Message,"请检查设置",MessageBoxButtons.OK,MessageBoxIcon.Information);}}
}
public class AlertWindow:Form {
 SoundPlayer player;Timer beep=new Timer();Action<int> finish;bool done;
 public AlertWindow(Alert a,Action<int> callback){
  SuspendLayout();AutoScaleMode=AutoScaleMode.None;Theme.FitWindow(this);Theme.Chrome(this,Color.White);
  finish=callback;Icon=Theme.AppIcon;Text="到点提醒 · "+a.Title;
  ClientSize=new Size(Theme.Px(480),Theme.Px(300));MinimumSize=new Size(Theme.Px(420),Theme.Px(290));
  Font=new Font(Theme.UiFont,10);TopMost=true;StartPosition=FormStartPosition.CenterScreen;BackColor=Color.White;ForeColor=Theme.Ink;MaximizeBox=false;
  var panel=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(Theme.Px(28),Theme.Px(24),Theme.Px(28),Theme.Px(20)),ColumnCount=1,RowCount=5,BackColor=Color.White};
  panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));panel.RowStyles.Add(new RowStyle(SizeType.Absolute,Theme.Px(52)));panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));panel.RowStyles.Add(new RowStyle(SizeType.Percent,100));panel.RowStyles.Add(new RowStyle(SizeType.Absolute,Theme.Px(40)));
  Controls.Add(panel);
  panel.Controls.Add(new NoteLabel{Text="到点提醒",BackColor=Theme.AccentWash,ForeColor=Theme.Accent,Font=new Font(Theme.UiFont,9f,FontStyle.Bold),Padding=new Padding(Theme.Px(10),Theme.Px(3),Theme.Px(10),Theme.Px(3)),Margin=new Padding(0)});
  panel.Controls.Add(new Label{Text=a.Title,ForeColor=Theme.Ink,Font=new Font(Theme.UiFont,17,FontStyle.Bold),Dock=DockStyle.Fill,AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft,Margin=new Padding(0,Theme.Px(8),0,0)});
  panel.Controls.Add(new Label{Text=a.Due.ToString("yyyy年M月d日 dddd  HH:mm"),ForeColor=Theme.Muted,AutoSize=true,Margin=new Padding(Theme.Px(2),0,0,Theme.Px(12))});
  string note=a.Notes??"";
  panel.Controls.Add(new TextBox{Text=note,Multiline=true,ReadOnly=true,TabStop=false,Dock=DockStyle.Fill,BorderStyle=BorderStyle.None,BackColor=Color.White,ForeColor=Theme.Body,ScrollBars=note.Length>140||note.Split('\n').Length>4?ScrollBars.Vertical:ScrollBars.None,Margin=new Padding(Theme.Px(2),0,0,0)});
  var actions=new Panel{Dock=DockStyle.Fill,Margin=new Padding(0),BackColor=Color.White};
  var snooze=new NumericUpDown{Minimum=1,Maximum=1440,Value=10,Width=Theme.Px(64)};
  var later=new SoftButton{Text="分钟后再提醒",AutoSize=false,Size=new Size(Theme.Px(128),Theme.Px(36))};
  var stop=new SoftButton{Text="完成",GlyphName="check",Primary=true,AutoSize=false,Size=new Size(Theme.Px(104),Theme.Px(36))};
  actions.Controls.Add(snooze);actions.Controls.Add(later);actions.Controls.Add(stop);
  actions.Resize+=(s,e)=>{int y=Math.Max(0,actions.Height-later.Height);stop.Location=new Point(actions.Width-stop.Width,y);snooze.Location=new Point(0,y+(later.Height-snooze.Height)/2);later.Location=new Point(snooze.Right+Theme.Px(8),y);};
  panel.Controls.Add(actions);later.Click+=(s,e)=>Complete((int)snooze.Value);stop.Click+=(s,e)=>Complete(0);AcceptButton=stop;
  Theme.Fade(this);beep.Interval=4000;beep.Tick+=(s,e)=>SystemSounds.Exclamation.Play();
  Shown+=(s,e)=>{try{if(a.Sound!=""){player=new SoundPlayer(a.Sound);player.Load();player.PlayLooping();}else{SystemSounds.Exclamation.Play();beep.Start();}}catch{SystemSounds.Exclamation.Play();beep.Start();}};
  FormClosing+=(s,e)=>{if(!done){e.Cancel=true;Complete(10);}};ResumeLayout(true);
 }
 void Complete(int minutes){try{finish(minutes);done=true;Close();}catch(Exception e){MessageBox.Show("无法保存提醒状态，请重试："+e.Message);}}
 protected override void Dispose(bool disposing){if(disposing){beep.Stop();beep.Dispose();if(player!=null){player.Stop();player.Dispose();player=null;}}base.Dispose(disposing);}
}
public class MainWindow:Form {
 Store state;NotifyIcon tray;ListView list=new ReminderList();Label status=new Label();Overview overview=new Overview();EmptyState empty=new EmptyState();TextBox search=new SearchInput();Label listCaption=new Label();SoftButton[] navigation;int viewFilter;string feedback="";DateTime feedbackUntil;Timer timer=new Timer();Dictionary<string,AlertWindow> active=new Dictionary<string,AlertWindow>();bool quitting,saveError;DateTime lastRefresh;
 static readonly string[] ViewNames={"全部提醒","正在启用","已暂停"};

 public MainWindow(Store data,bool hidden){
  SuspendLayout();AutoScaleMode=AutoScaleMode.None;Theme.FitWindow(this);Theme.Chrome(this,Theme.Sidebar);
  state=data;Icon=Theme.AppIcon;Text="本地提醒 · 闹钟与日程";
  ClientSize=new Size(Theme.Px(1080),Theme.Px(700));MinimumSize=new Size(Theme.Px(920),Theme.Px(620));
  Font=new Font(Theme.UiFont,10);BackColor=Theme.Canvas;ForeColor=Theme.Ink;StartPosition=FormStartPosition.CenterScreen;

  // ---------- 侧栏 ----------
  var sidebar=new Panel{Dock=DockStyle.Left,Width=Theme.Px(240),BackColor=Theme.Sidebar,Padding=new Padding(0,0,1,0)};
  sidebar.Paint+=(s,e)=>{using(var pen=new Pen(Theme.Line))e.Graphics.DrawLine(pen,sidebar.Width-1,0,sidebar.Width-1,sidebar.Height);};
  sidebar.Resize+=(s,e)=>sidebar.Invalidate();
  var add=new SoftButton{Text="新建提醒",GlyphName="plus",AlignLeft=true,AutoSize=false,Location=new Point(Theme.Px(14),Theme.Px(74)),Size=new Size(Theme.Px(211),Theme.Px(38))};
  sidebar.Controls.Add(add);
  sidebar.Controls.Add(new Label{Text="视图",ForeColor=Theme.Subtle,Font=new Font(Theme.UiFont,9f),AutoSize=true,Location=new Point(Theme.Px(24),Theme.Px(132))});
  navigation=new SoftButton[3];string[] icons={"grid","bell","pause"};
  for(int i=0;i<3;i++){
   int index=i;
   navigation[i]=new SoftButton{Text=ViewNames[i],GlyphName=icons[i],Quiet=true,AlignLeft=true,Active=i==0,AutoSize=false,BackColor=Theme.Sidebar,Location=new Point(Theme.Px(14),Theme.Px(156)+i*Theme.Px(40)),Size=new Size(Theme.Px(211),Theme.Px(36))};
   sidebar.Controls.Add(navigation[i]);
   navigation[i].Click+=(s,e)=>{viewFilter=index;foreach(var b in navigation){b.Active=b==navigation[index];b.Invalidate();}RefreshList();};
  }
  var sideFooter=new Panel{Dock=DockStyle.Bottom,Height=Theme.Px(112),BackColor=Theme.Sidebar};
  sideFooter.Paint+=(s,e)=>{using(var pen=new Pen(Theme.Line))e.Graphics.DrawLine(pen,Theme.Px(16),0,sideFooter.Width-Theme.Px(16),0);};
  var startup=new SlideSwitch{Text="登录后自动启动",Location=new Point(Theme.Px(20),Theme.Px(16)),Size=new Size(Theme.Px(200),Theme.Px(30))};
  startup.Checked=Startup.IsRegistered();sideFooter.Controls.Add(startup);
  sideFooter.Controls.Add(new Label{Text="关闭窗口后仍在托盘提醒",ForeColor=Theme.Subtle,Font=new Font(Theme.UiFont,9f),AutoSize=true,Location=new Point(Theme.Px(20),Theme.Px(50))});
  status.Location=new Point(Theme.Px(20),Theme.Px(76));status.Size=new Size(Theme.Px(204),Theme.Px(24));status.AutoEllipsis=true;status.ForeColor=Theme.Muted;status.Font=new Font(Theme.UiFont,9f);
  sideFooter.Controls.Add(status);
  sidebar.Controls.Add(sideFooter);sidebar.Controls.Add(new BrandPanel());

  // ---------- 主区域 ----------
  var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Padding=new Padding(Theme.Px(32),Theme.Px(24),Theme.Px(32),Theme.Px(24)),BackColor=Theme.Canvas,Margin=new Padding(0)};
  layout.RowStyles.Add(new RowStyle(SizeType.Absolute,Theme.Px(68)));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,Theme.Px(160)));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
  Controls.Add(sidebar);Controls.Add(layout);layout.BringToFront();

  var heading=new Panel{Dock=DockStyle.Fill,Margin=new Padding(0),BackColor=Theme.Canvas};
  heading.Controls.Add(new Label{Text="提醒日程",Font=new Font(Theme.UiFont,17,FontStyle.Bold),ForeColor=Theme.Ink,AutoSize=true,Location=new Point(0,0)});
  heading.Controls.Add(new Label{Text="安排好每一个重要时刻",ForeColor=Theme.Muted,AutoSize=true,Location=new Point(Theme.Px(2),Theme.Px(38))});
  var searchHost=new Surface{Size=new Size(Theme.Px(260),Theme.Px(38)),Radius=10,GlyphName="search",InsetLeft=38,InsetRight=12,BorderColor=Theme.LineStrong,Cursor=Cursors.IBeam};
  search.BorderStyle=BorderStyle.None;search.BackColor=Color.White;search.ForeColor=Theme.Ink;searchHost.Controls.Add(search);searchHost.Click+=(s,e)=>search.Focus();
  search.Enter+=(s,e)=>{searchHost.BorderColor=Theme.Accent;searchHost.Invalidate();};search.Leave+=(s,e)=>{searchHost.BorderColor=Theme.LineStrong;searchHost.Invalidate();};
  heading.Controls.Add(searchHost);heading.Resize+=(s,e)=>searchHost.Location=new Point(heading.ClientSize.Width-searchHost.Width,Theme.Px(6));
  layout.Controls.Add(heading,0,0);
  overview.BackColor=Theme.Canvas;overview.Margin=new Padding(0,0,0,Theme.Px(16));layout.Controls.Add(overview,0,1);

  var listHost=new Surface{Dock=DockStyle.Fill,Radius=12,Padding=new Padding(Theme.Px(6),Theme.Px(2),Theme.Px(6),Theme.Px(8)),Margin=new Padding(0)};layout.Controls.Add(listHost,0,2);
  var listLayout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,BackColor=Color.White,Margin=new Padding(0)};
  listLayout.RowStyles.Add(new RowStyle(SizeType.Absolute,Theme.Px(56)));listLayout.RowStyles.Add(new RowStyle(SizeType.Percent,100));listHost.Controls.Add(listLayout);

  // 列表工具栏：标题在左，操作在右
  var toolbar=new Panel{Dock=DockStyle.Fill,Margin=new Padding(0),BackColor=Color.White};
  toolbar.Paint+=(s,e)=>{using(var pen=new Pen(Theme.Line))e.Graphics.DrawLine(pen,Theme.Px(10),toolbar.Height-1,toolbar.Width-Theme.Px(10),toolbar.Height-1);};
  listCaption.Font=new Font(Theme.UiFont,10.5f,FontStyle.Bold);listCaption.ForeColor=Theme.Ink;listCaption.AutoSize=true;toolbar.Controls.Add(listCaption);
  var edit=ToolAction(toolbar,"编辑","edit");var toggle=ToolAction(toolbar,"暂停","pause");var remove=ToolAction(toolbar,"删除","trash");var test=ToolAction(toolbar,"测试响铃","bell");remove.Danger=true;
  var actions=new[]{edit,toggle,remove,test};
  Action layoutToolbar=()=>{int x=toolbar.Width-Theme.Px(10);for(int i=actions.Length-1;i>=0;i--){x-=actions[i].Width;actions[i].Location=new Point(x,(toolbar.Height-actions[i].Height)/2);x-=Theme.Px(4);}listCaption.Location=new Point(Theme.Px(14),(toolbar.Height-listCaption.Height)/2);toolbar.Invalidate();};
  toolbar.Resize+=(s,e)=>layoutToolbar();listCaption.SizeChanged+=(s,e)=>layoutToolbar();
  listLayout.Controls.Add(toolbar,0,0);
  var tip=new ToolTip();tip.SetToolTip(search,"搜索提醒名称或备注");tip.SetToolTip(test,"立即弹出一次提醒，试听铃声");Disposed+=(s,e)=>tip.Dispose();search.TextChanged+=(s,e)=>RefreshList();

  var listBody=new Panel{Dock=DockStyle.Fill,BackColor=Color.White,Margin=new Padding(0)};listLayout.Controls.Add(listBody,0,1);
  list.Dock=DockStyle.Fill;list.Font=Font;list.ShowItemToolTips=true;list.View=View.Details;list.FullRowSelect=true;list.MultiSelect=false;list.HideSelection=false;list.BorderStyle=BorderStyle.None;list.BackColor=Color.White;
  list.Columns.Add("状态",Theme.Px(68));list.Columns.Add("提醒事项",Theme.Px(250));list.Columns.Add("重复 / 日期范围",0);list.Columns.Add("当天时间",Theme.Px(200));list.Columns.Add("下次提醒",Theme.Px(140));
  listBody.Controls.Add(list);listBody.Controls.Add(empty);
  var rowImages=new ImageList{ImageSize=new Size(1,Math.Min(256,Theme.Px(66)))};list.SmallImageList=rowImages;list.Disposed+=(s,e)=>rowImages.Dispose();
  Action resizeColumns=()=>{list.BeginUpdate();int available=Math.Max(100,list.ClientSize.Width-SystemInformation.VerticalScrollBarWidth-2);list.Columns[0].Width=Theme.Px(68);list.Columns[2].Width=0;list.Columns[3].Width=(int)(available*.28);list.Columns[4].Width=(int)(available*.22);list.Columns[1].Width=Math.Max(10,available-list.Columns[0].Width-list.Columns[3].Width-list.Columns[4].Width);list.EndUpdate();};
  list.Resize+=(s,e)=>resizeColumns();Shown+=(s,e)=>{resizeColumns();layoutToolbar();};

  Action selection=()=>{var selected=Selected();edit.Enabled=toggle.Enabled=remove.Enabled=selected!=null;toggle.Text=selected!=null&&!selected.Enabled?"启用":"暂停";toggle.GlyphName=selected!=null&&!selected.Enabled?"play":"pause";toggle.Invalidate();};
  list.SelectedIndexChanged+=(s,e)=>selection();selection();
  Theme.Fade(this);

  bool updatingStartup=false;startup.CheckedChanged+=(s,e)=>{if(updatingStartup)return;try{Startup.SetEnabled(startup.Checked);}catch(Exception ex){updatingStartup=true;startup.Checked=Startup.IsRegistered();updatingStartup=false;MessageBox.Show("自启设置失败："+ex.Message);}};
  add.Click+=(s,e)=>Edit(null);edit.Click+=(s,e)=>{var r=Selected();if(r!=null)Edit(r);};list.DoubleClick+=(s,e)=>{var r=Selected();if(r!=null)Edit(r);};toggle.Click+=(s,e)=>{var r=Selected();if(r!=null){r.Enabled=!r.Enabled;Persist();RefreshList();}};
  remove.Click+=(s,e)=>{var r=Selected();if(r!=null&&MessageBox.Show("删除“"+r.Title+"”？已弹出或稍后提醒的通知也将取消。","删除提醒",MessageBoxButtons.YesNo)==DialogResult.Yes){state.Rules.Remove(r);foreach(var a in state.Pending.Where(a=>a.Key.StartsWith(r.Id+"|")).ToList()){AlertWindow w;if(active.TryGetValue(a.Key,out w)){w.Dispose();active.Remove(a.Key);}state.Pending.Remove(a);}Persist();RefreshList();}};
  test.Click+=(s,e)=>{Rule r=Selected();var a=new Alert{Key="test|"+Guid.NewGuid(),Title=r==null?"这是一条测试提醒":r.Title,Notes="测试通知。可停止响铃或选择稍后提醒。",Sound=r==null?"":r.Sound,Due=DateTime.Now,ShowAt=DateTime.Now};state.Pending.Add(a);Persist();ShowPending();};
  var menu=new ContextMenuStrip();menu.Items.Add("打开本地提醒",null,(s,e)=>Reveal());menu.Items.Add("退出（停止提醒）",null,(s,e)=>Quit());tray=new NotifyIcon{Icon=Theme.TrayIcon,Text="本地提醒 · 正在运行",Visible=true,ContextMenuStrip=menu};tray.DoubleClick+=(s,e)=>Reveal();
  FormClosing+=(s,e)=>{if(e.CloseReason==CloseReason.WindowsShutDown || e.CloseReason==CloseReason.TaskManagerClosing){try{Disk.Save(state);}catch{}quitting=true;}if(!quitting){e.Cancel=true;Hide();tray.ShowBalloonTip(2500,"本地提醒仍在运行","到点会响铃。双击托盘图标可打开；右键可退出。",ToolTipIcon.Info);}};
  FormClosed+=(s,e)=>{timer.Stop();tray.Dispose();};
  status.Text="● 提醒服务运行中";
  timer.Interval=1000;timer.Tick+=(s,e)=>Scan();Shown+=(s,e)=>{if(hidden)Hide();Scan();timer.Start();AppLog.Write("Ready; background="+hidden+"; tray="+tray.Visible+"; scheduler="+timer.Enabled);};RefreshList();ResumeLayout(true);
 }
 static SoftButton ToolAction(Control parent,string text,string glyph){var b=new SoftButton{Text=text,GlyphName=glyph,Quiet=true,AutoSize=false,BackColor=Color.White};b.Size=new Size(b.GetPreferredSize(Size.Empty).Width,Theme.Px(32));parent.Controls.Add(b);return b;}
 protected override void WndProc(ref Message m){if(m.Msg==0x8000+93){Reveal();return;}if(m.Msg==0x8000+92){try{Disk.Save(state);}catch(Exception ex){AppLog.Write("Upgrade shutdown refused: "+ex);return;}AppLog.Write("Stopped for upgrade");quitting=true;foreach(var w in active.Values.ToList())w.Dispose();tray.Visible=false;Close();return;}base.WndProc(ref m);}
 Rule Selected(){return list.SelectedItems.Count==0?null:(Rule)list.SelectedItems[0].Tag;}
 void Edit(Rule r){using(var dialog=new Editor(r))if(dialog.ShowDialog(this)==DialogResult.OK){if(r!=null)state.Rules.Remove(r);state.Rules.Add(dialog.Result);Persist();RefreshList();}}
 void Reveal(){UpdateOverview();Show();WindowState=FormWindowState.Normal;Activate();}
 void Quit(){if(MessageBox.Show("退出后将停止响铃和日程提醒。确定退出？","退出本地提醒",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;Persist();quitting=true;foreach(var w in active.Values.ToList())w.Dispose();tray.Visible=false;Application.Exit();}
 void Persist(){try{Disk.Save(state);saveError=false;feedback="✓ 已保存，新的安排已生效";feedbackUntil=DateTime.Now.AddSeconds(4);}catch(Exception ex){saveError=true;MessageBox.Show("保存失败，修改尚未可靠写入磁盘："+ex.Message,"数据保存错误");}}
 void Scan(){
  DateTime now=DateTime.Now,from=state.LastScan;
  if(from>now)from=now.AddSeconds(-1);
  if(from<now.AddHours(-24))from=now.AddHours(-24);
  var seen=new HashSet<string>(state.Delivered);bool changed=false;
  foreach(var r in state.Rules)foreach(DateTime due in Schedule.Between(r,from,now)){
   string key=r.Id+"|"+due.ToString("yyyyMMddHHmm");if(seen.Add(key)){state.Delivered.Add(key);state.Pending.Add(new Alert{Key=key,Title=r.Title,Notes=r.Notes,Sound=r.Sound,Due=due,ShowAt=now});changed=true;}
  }
  state.LastScan=now;
  if(changed || (now-lastRefresh).TotalSeconds>=30){try{Disk.Save(state);saveError=false;}catch{saveError=true;}}
  ShowPending();if(changed || (now-lastRefresh).TotalSeconds>=30){RefreshList();lastRefresh=now;}
  if(Visible)UpdateOverview();
  string text=saveError?"⚠ 数据保存失败，请检查磁盘":now<feedbackUntil?feedback:"● 提醒服务运行中 · 数据存于本机";
  if(status.Text!=text){status.Text=text;status.ForeColor=saveError?Theme.Danger:Theme.Muted;}
 }
 void ShowPending(){foreach(var a in state.Pending.Where(x=>x.ShowAt<=DateTime.Now).OrderBy(x=>x.ShowAt).ToList()){
  if(active.ContainsKey(a.Key))continue;if(active.Count>=3)break;
  var alert=a;var w=new AlertWindow(a,minutes=>{
   DateTime previous=alert.ShowAt;int index=state.Pending.IndexOf(alert);
   if(minutes==0)state.Pending.Remove(alert);else alert.ShowAt=DateTime.Now.AddMinutes(minutes);
   try{Disk.Save(state);}catch{if(minutes==0)state.Pending.Insert(index,alert);else alert.ShowAt=previous;throw;}
   active.Remove(alert.Key);
  });active.Add(a.Key,w);w.Show();
 }}
 void RefreshList(){
  string id=Selected()==null?null:Selected().Id;DateTime now=DateTime.Now;string query=search.Text.Trim();
  list.BeginUpdate();list.Items.Clear();
  foreach(var r in state.Rules.Where(r=>(viewFilter==0||(viewFilter==1?r.Enabled:!r.Enabled))&&(query==""||(r.Title+" "+r.Notes).IndexOf(query,StringComparison.CurrentCultureIgnoreCase)>=0))){
   string repeat=r.Mode==0?"每天":r.Mode==1?"每周"+string.Join("、",new[]{1,2,3,4,5,6,0}.Where(i=>(r.WeekDays&(1<<i))!=0).Select(i=>new[]{"日","一","二","三","四","五","六"}[i])):r.Mode==2?"每 "+r.Interval+" 天一次":"仅一次";
   string range=r.Mode==3?r.Start.ToString("yyyy-MM-dd"):r.HasEnd?r.Start.ToString("M月d日")+" 至 "+r.End.ToString("M月d日"):r.Start.ToString("M月d日")+" 起";
   DateTime? next=Schedule.Next(r,now);
   var item=new ListViewItem(new[]{r.Enabled?"启用":"暂停",r.Title,repeat+" · "+range,Schedule.TimeText(r.Times),next.HasValue?Theme.When(next.Value.AddMinutes(-r.Advance),now):"—"}){Tag=r,ToolTipText=r.Title+"\n"+repeat+" · "+range+"\n"+Schedule.TimeText(r.Times)};
   list.Items.Add(item);if(r.Id==id)item.Selected=true;
  }
  list.EndUpdate();
  empty.Visible=list.Items.Count==0;list.Visible=list.Items.Count!=0;
  empty.Heading=state.Rules.Count==0?"还没有提醒":"没有匹配的提醒";
  empty.Description=state.Rules.Count==0?"点击左上角「新建提醒」，开始安排你的日常。":"试试其他分类，或换一个搜索关键词。";
  empty.Invalidate();if(list.Items.Count==0)empty.BringToFront();
  listCaption.Text=ViewNames[viewFilter]+"  "+list.Items.Count;
  int[] counts={state.Rules.Count,state.Rules.Count(r=>r.Enabled),state.Rules.Count(r=>!r.Enabled)};
  for(int i=0;i<3;i++){string badge=counts[i].ToString();if(navigation[i].Badge!=badge){navigation[i].Badge=badge;navigation[i].Invalidate();}}
  UpdateOverview();
 }
 void UpdateOverview(){
  var now=DateTime.Now;
  var upcoming=state.Rules.Select(r=>new {Rule=r,Due=Schedule.Next(r,now)}).Where(x=>x.Due.HasValue).Select(x=>new {Rule=x.Rule,At=x.Due.Value.AddMinutes(-x.Rule.Advance)}).OrderBy(x=>x.At).Take(3)
   .Select(x=>new UpcomingItem{Title=x.Rule.Title,TimeText=Theme.When(x.At,now),DetailText=x.Rule.Advance>0?"提前 "+x.Rule.Advance+" 分钟":"准时",Enabled=x.Rule.Enabled}).ToList();
  string clock=now.ToString("HH:mm"),date=now.ToString("M月d日 dddd");int total=state.Rules.Count,enabled=state.Rules.Count(r=>r.Enabled);
  string signature=clock+"|"+date+"|"+total+"|"+enabled+"|"+string.Join("|",upcoming.Select(u=>u.TimeText+"/"+u.Title+"/"+u.DetailText));
  if(signature==overview.Signature)return;
  overview.Signature=signature;overview.ClockText=clock;overview.DateText=date;overview.Total=total;overview.EnabledCount=enabled;overview.UpcomingList=upcoming;
  if(Visible)overview.Invalidate();
 }

 protected override void Dispose(bool disposing){if(disposing){timer.Stop();timer.Dispose();if(tray!=null)tray.Dispose();foreach(var w in active.Values.ToList())w.Dispose();}base.Dispose(disposing);}
}
public static class Program {
 [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)] static extern IntPtr FindWindow(string className,string title);
 [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool PostMessage(IntPtr handle,int message,IntPtr w,IntPtr l);

 [STAThread] public static void Main(string[] args){
  AppLog.Write("Launch; exe="+Application.ExecutablePath+"; args="+string.Join(" ",args));
  if(args.Contains("--enable-startup")){try{Startup.SetEnabled(true);}catch(Exception ex){AppLog.Write("Startup registration failed: "+ex);Environment.ExitCode=1;}return;}
  if(args.Contains("--exit-for-update")){var h=FindWindow(null,"本地提醒 · 闹钟与日程");if(h!=IntPtr.Zero)PostMessage(h,0x8000+92,IntPtr.Zero,IntPtr.Zero);return;}
  Application.ThreadException+=(s,e)=>{AppLog.Write("UI exception: "+e.Exception);MessageBox.Show("运行出现错误："+e.Exception.Message+"\n请查看 startup.log。","本地提醒");};
  AppDomain.CurrentDomain.UnhandledException+=(s,e)=>AppLog.Write("Unhandled exception: "+e.ExceptionObject);
  Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
  bool created;using(var mutex=new System.Threading.Mutex(true,"Local\\LocalReminderDesktop",out created)){
   if(!created){AppLog.Write("Duplicate instance");if(!args.Contains("--background")){var handle=FindWindow(null,"本地提醒 · 闹钟与日程");if(handle!=IntPtr.Zero)PostMessage(handle,0x8000+93,IntPtr.Zero,IntPtr.Zero);else MessageBox.Show("本地提醒正在启动，请稍后重试。","本地提醒");}return;}
   try{Application.Run(new MainWindow(Disk.Read(),args.Contains("--background")));}catch(Exception e){AppLog.Write("Startup failed: "+e);MessageBox.Show(e.Message,"本地提醒启动失败",MessageBoxButtons.OK,MessageBoxIcon.Error);}
  }
 }
}
}
