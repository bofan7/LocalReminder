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
 ComboBox mode=new ComboBox();CheckBox hasEnd=new SlideSwitch();CheckedListBox week=new CheckedListBox();
 NumericUpDown interval=new NumericUpDown(),count=new NumericUpDown(),advance=new NumericUpDown();
 TableLayoutPanel root;Control weekOptions,endOptions;Label ruleHelp=new Label{AutoSize=true,MaximumSize=new Size(510,0),ForeColor=Color.FromArgb(40,80,135)};
 public Rule Result; Rule original;
 public Editor(Rule rule){
  SuspendLayout();AutoScaleMode=AutoScaleMode.Dpi;AutoScaleDimensions=new SizeF(96,96);Theme.FitWindow(this);
  original=rule;Icon=Theme.AppIcon;Text=rule==null?"新建提醒":"编辑提醒";ClientSize=new Size(730,800);MinimumSize=new Size(710,720);StartPosition=FormStartPosition.CenterParent;Font=new Font("Microsoft YaHei UI",10);BackColor=Theme.Canvas;
  var heading=new Panel{Dock=DockStyle.Top,Height=98,Padding=new Padding(26,15,20,10),BackColor=Theme.Canvas};heading.Controls.Add(new Label{Text=rule==null?"安排一个重要时刻":"调整你的提醒",Font=new Font(Font.FontFamily,19,FontStyle.Bold),AutoSize=true,Location=new Point(25,16),ForeColor=Theme.Ink});heading.Controls.Add(new Label{Text="设定日期与时间，剩下的交给本地提醒。",ForeColor=Theme.Muted,AutoSize=true,Location=new Point(27,58)});Controls.Add(heading);
  root=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,Padding=new Padding(26,14,26,22),BackColor=Color.White,AutoScroll=true};root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,105));root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));Controls.Add(root);root.BringToFront();
  Add(root,"提醒事项",title);title.MaxLength=150;
  Add(root,"备注",notes);notes.Multiline=true;notes.Height=55;
  start.Format=end.Format=DateTimePickerFormat.Custom;start.CustomFormat=end.CustomFormat="yyyy-MM-dd";
  Add(root,"开始日期",start);
  var ends=new FlowLayoutPanel{AutoSize=true,Dock=DockStyle.Fill};hasEnd.Text="截止日期";hasEnd.Width=130;ends.Controls.Add(hasEnd);ends.Controls.Add(end);end.Width=160;Add(root,"结束范围",ends);
  endOptions=ends;
  mode.DropDownStyle=ComboBoxStyle.DropDownList;mode.Items.AddRange(new object[]{"每天","每周指定星期","每 N 天一次","仅开始日期当天"});mode.SelectedIndex=0;Add(root,"重复方式",mode);
  interval.Minimum=1;interval.Maximum=3650;interval.Value=1;Add(root,"每几天一次",interval);
  week.CheckOnClick=true;week.MultiColumn=true;week.ColumnWidth=Theme.Px(74);week.Height=55;week.Items.AddRange(new object[]{"周日","周一","周二","周三","周四","周五","周六"});
  var weekPanel=new TableLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,ColumnCount=1};week.Dock=DockStyle.Fill;weekPanel.Controls.Add(week);
  var presets=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoSize=true};weekPanel.Controls.Add(presets);
  string[] presetNames={"每天","工作日","周末"};int[] masks={127,62,65};
  for(int p=0;p<3;p++){int mask=masks[p];var preset=new SoftButton{Text=presetNames[p],AutoSize=true};presets.Controls.Add(preset);preset.Click+=(s,e)=>{mode.SelectedIndex=1;for(int i=0;i<7;i++)week.SetItemChecked(i,(mask&(1<<i))!=0);};}
  Add(root,"每周哪天",weekPanel);
  weekOptions=weekPanel;Add(root,"生效规则",ruleHelp);
  times.Text="09:00";Add(root,"当天时间",times);
  Add(root,"",new Label{Text="多个时间用逗号分隔，例如 09:00, 14:00, 20:30",AutoSize=true});
  var gen=new FlowLayoutPanel{AutoSize=true,Dock=DockStyle.Fill};count.Minimum=1;count.Maximum=48;count.Value=3;count.Width=48;
  first.Format=last.Format=DateTimePickerFormat.Custom;first.CustomFormat=last.CustomFormat="HH:mm";first.ShowUpDown=last.ShowUpDown=true;first.Width=76;last.Width=76;first.Value=DateTime.Today.AddHours(9);last.Value=DateTime.Today.AddHours(21);
  gen.Controls.Add(new Label{Text="当天",AutoSize=true,Padding=new Padding(0,5,0,0)});gen.Controls.Add(count);gen.Controls.Add(new Label{Text="次，从",AutoSize=true,Padding=new Padding(0,5,0,0)});gen.Controls.Add(first);gen.Controls.Add(new Label{Text="到",AutoSize=true,Padding=new Padding(0,5,0,0)});gen.Controls.Add(last);
  var generate=new SoftButton{Text="生成时间",AutoSize=true};gen.Controls.Add(generate);Add(root,"快捷分配",gen);
  generate.Click+=(s,e)=>{int a=first.Value.Hour*60+first.Value.Minute,b=last.Value.Hour*60+last.Value.Minute,n=(int)count.Value;if(b<a || (n>1 && b-a<n-1)){MessageBox.Show("结束时间不能早于开始时间，且时间范围须容纳所选次数。");return;}var values=new List<int>();for(int i=0;i<n;i++)values.Add(n==1?a:a+(int)Math.Round((b-a)*i/(double)(n-1)));times.Text=Schedule.TimeText(values);};
  advance.Maximum=10080;Add(root,"提前几分钟",advance);
  var sounds=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,AutoSize=true};sounds.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));sounds.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,70));sounds.Controls.Add(sound);sound.Dock=DockStyle.Fill;var browse=new SoftButton{Text="选择"};sounds.Controls.Add(browse);Add(root,"铃声 WAV",sounds);
  browse.Click+=(s,e)=>{using(var d=new OpenFileDialog{Filter="WAV 铃声|*.wav"})if(d.ShowDialog()==DialogResult.OK)sound.Text=d.FileName;};
  Add(root,"",new Label{Text="当天时间仅用于符合上方规则的日期；铃声留空使用系统音。",AutoSize=true});
  var buttons=new FlowLayoutPanel{AutoSize=true,FlowDirection=FlowDirection.RightToLeft,Dock=DockStyle.Fill};var save=new SoftButton{Text="保存提醒",AutoSize=false,Width=120,Height=40,BackColor=Color.FromArgb(215,232,255)};var cancel=new SoftButton{Text="取消",AutoSize=false,Width=120,Height=40,DialogResult=DialogResult.Cancel};buttons.Controls.Add(save);buttons.Controls.Add(cancel);buttons.Dock=DockStyle.Bottom;buttons.Padding=new Padding(12,14,24,14);buttons.BackColor=Color.White;Controls.Add(buttons);AcceptButton=save;CancelButton=cancel;
  mode.SelectedIndexChanged+=(s,e)=>UpdateMode();hasEnd.CheckedChanged+=(s,e)=>{end.Enabled=hasEnd.Checked;UpdateHelp(-1,false);};
  interval.ValueChanged+=(s,e)=>UpdateHelp(-1,false);start.ValueChanged+=(s,e)=>UpdateHelp(-1,false);end.ValueChanged+=(s,e)=>UpdateHelp(-1,false);
  week.ItemCheck+=(s,e)=>UpdateHelp(e.Index,e.NewValue==CheckState.Checked);
  if(rule!=null){title.Text=rule.Title;notes.Text=rule.Notes;start.Value=rule.Start;end.Value=rule.End;hasEnd.Checked=rule.HasEnd;mode.SelectedIndex=rule.Mode;interval.Value=rule.Interval;times.Text=Schedule.TimeText(rule.Times);advance.Value=rule.Advance;sound.Text=rule.Sound;for(int i=0;i<7;i++)week.SetItemChecked(i,(rule.WeekDays&(1<<i))!=0);}
  else for(int i=1;i<=5;i++)week.SetItemChecked(i,true);
  Theme.Style(this);foreach(var box in new[]{title,notes,times})box.BorderStyle=BorderStyle.None;ruleHelp.ForeColor=Theme.Blue;save.BackColor=Theme.Blue;((SoftButton)save).Primary=true;Theme.Fade(this);end.Enabled=hasEnd.Checked;UpdateMode();save.Click+=(s,e)=>SaveRule();ResumeLayout(true);
 }
 void SetRowVisible(Control c,bool visible){int row=root.GetRow(c);root.GetControlFromPosition(0,row).Visible=visible;c.Visible=visible;root.RowStyles[row].SizeType=visible?SizeType.AutoSize:SizeType.Absolute;root.RowStyles[row].Height=0;}
 void UpdateMode(){root.SuspendLayout();SetRowVisible(interval,mode.SelectedIndex==2);SetRowVisible(weekOptions,mode.SelectedIndex==1);SetRowVisible(endOptions,mode.SelectedIndex!=3);UpdateHelp(-1,false);root.ResumeLayout(true);}
 void UpdateHelp(int changed,bool isChecked){
  string rule;
  if(mode.SelectedIndex==0)rule="每天都提醒，包括周六、周日。";
  else if(mode.SelectedIndex==1){var days=Enumerable.Range(0,7).Where(i=>i==changed?isChecked:week.GetItemChecked(i)).Select(i=>new[]{"周日","周一","周二","周三","周四","周五","周六"}[i]);string selected=string.Join("、",days);rule=selected==""?"请选择至少一个星期。":"仅在每周"+selected+"提醒，其他星期不提醒。";}
  else if(mode.SelectedIndex==2){int n=(int)interval.Value;rule=n==1?"每 1 天一次 = 每天提醒，不跳过任何一天。":"每 "+n+" 天一次 = 提醒一天后，跳过 "+(n-1)+" 天。";rule+=" 以开始日期为第一天";if(start.Value.Date<=DateTime.MaxValue.Date.AddDays(-n*2))rule+="，例如 "+start.Value.ToString("M月d日")+"、"+start.Value.AddDays(n).ToString("M月d日")+"、"+start.Value.AddDays(n*2).ToString("M月d日");rule+="。";}
  else rule="只在 "+start.Value.ToString("yyyy年M月d日")+" 提醒，不重复。";
  if(mode.SelectedIndex!=3)rule+="\n"+start.Value.ToString("yyyy-MM-dd")+" 起，"+(hasEnd.Checked?"至 "+end.Value.ToString("yyyy-MM-dd")+"（含当天）。":"持续重复，直到你暂停或删除。");
  ruleHelp.Text=rule;
 }
 void Add(TableLayoutPanel p,string label,Control c){int row=p.RowCount++;p.RowStyles.Add(new RowStyle(SizeType.AutoSize));p.Controls.Add(new Label{Text=label,ForeColor=Theme.Muted,AutoSize=true,Margin=new Padding(0,13,0,9)},0,row);c.Dock=DockStyle.Fill;c.Margin=new Padding(0,7,0,7);if(c is TextBox){var field=new Surface{Height=c.Height+18,MinimumSize=new Size(0,((TextBox)c).Multiline?74:40),Dock=DockStyle.Fill,Padding=new Padding(11,8,11,8),Radius=8,Margin=c.Margin};c.Margin=new Padding(0);field.Controls.Add(c);p.Controls.Add(field,1,row);}else p.Controls.Add(c,1,row);}
 void SaveRule(){try{
  if(string.IsNullOrWhiteSpace(title.Text))throw new Exception("请填写提醒事项。");
  if(hasEnd.Checked && mode.SelectedIndex!=3 && end.Value.Date<start.Value.Date)throw new Exception("截止日期不能早于开始日期。");
  int mask=0;for(int i=0;i<7;i++)if(week.GetItemChecked(i))mask|=1<<i;
  if(mode.SelectedIndex==1 && mask==0)throw new Exception("请至少选择一个星期。");
  if(sound.Text.Trim()!="" && !File.Exists(sound.Text.Trim()))throw new Exception("所选铃声文件不存在。");
  Result=new Rule{Id=original==null?Guid.NewGuid().ToString("N"):original.Id,Enabled=original==null||original.Enabled,Title=title.Text.Trim(),Notes=notes.Text.Trim(),Start=start.Value.Date,End=end.Value.Date,HasEnd=hasEnd.Checked && mode.SelectedIndex!=3,Mode=mode.SelectedIndex,Interval=(int)interval.Value,WeekDays=mask,Times=Schedule.ParseTimes(times.Text),Advance=(int)advance.Value,Sound=sound.Text.Trim()};DialogResult=DialogResult.OK;
 }catch(Exception ex){MessageBox.Show(ex.Message,"请检查设置",MessageBoxButtons.OK,MessageBoxIcon.Information);}}
}
public class AlertWindow:Form {
 SoundPlayer player;Timer beep=new Timer();Action<int> finish;bool done;
 public AlertWindow(Alert a,Action<int> callback){
  SuspendLayout();AutoScaleMode=AutoScaleMode.Dpi;AutoScaleDimensions=new SizeF(96,96);Theme.FitWindow(this);
  finish=callback;Icon=Theme.AppIcon;Text="到点提醒 · "+a.Title;ClientSize=new Size(560,355);MinimumSize=new Size(510,355);Font=new Font("Microsoft YaHei UI",10);TopMost=true;StartPosition=FormStartPosition.CenterScreen;BackColor=Theme.Canvas;
  var panel=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(28),RowCount=5,ColumnCount=1};panel.RowStyles.Add(new RowStyle(SizeType.Absolute,36));panel.RowStyles.Add(new RowStyle(SizeType.Absolute,54));panel.RowStyles.Add(new RowStyle(SizeType.Absolute,30));panel.RowStyles.Add(new RowStyle(SizeType.Percent,100));panel.RowStyles.Add(new RowStyle(SizeType.Absolute,52));Controls.Add(panel);
  panel.Controls.Add(new Label{Text="●  重要时刻到了",ForeColor=Theme.Blue,AutoSize=true,Font=new Font(Font.FontFamily,10,FontStyle.Bold)});
  panel.Controls.Add(new Label{Text=a.Title,ForeColor=Theme.Ink,Font=new Font(Font.FontFamily,21,FontStyle.Bold),Dock=DockStyle.Fill,AutoEllipsis=true});
  panel.Controls.Add(new Label{Text=a.Due.ToString("yyyy年M月d日  HH:mm"),ForeColor=Theme.Muted,AutoSize=true});
  panel.Controls.Add(new TextBox{Text=a.Notes,Multiline=true,ReadOnly=true,TabStop=false,Dock=DockStyle.Fill,BorderStyle=BorderStyle.None,BackColor=BackColor,ForeColor=Theme.Muted,ScrollBars=ScrollBars.Vertical});
  var actions=new FlowLayoutPanel{AutoSize=true,Dock=DockStyle.Fill,Padding=new Padding(0,8,0,0)};var snooze=new NumericUpDown{Minimum=1,Maximum=1440,Value=10,Width=60,Margin=new Padding(0,7,8,0)};var later=new SoftButton{Text="分钟后提醒",GlyphName="clock",Width=146,Height=40};var stop=new SoftButton{Text="完成提醒",GlyphName="check",Primary=true,Width=150,Height=40};actions.Controls.Add(snooze);actions.Controls.Add(later);actions.Controls.Add(stop);panel.Controls.Add(actions);later.Click+=(s,e)=>Complete((int)snooze.Value);stop.Click+=(s,e)=>Complete(0);AcceptButton=stop;
  Theme.Fade(this);beep.Interval=4000;beep.Tick+=(s,e)=>SystemSounds.Exclamation.Play();
  Shown+=(s,e)=>{try{if(a.Sound!=""){player=new SoundPlayer(a.Sound);player.Load();player.PlayLooping();}else{SystemSounds.Exclamation.Play();beep.Start();}}catch{SystemSounds.Exclamation.Play();beep.Start();}};
  FormClosing+=(s,e)=>{if(!done){e.Cancel=true;Complete(10);}};ResumeLayout(true);
 }
 void Complete(int minutes){try{finish(minutes);done=true;Close();}catch(Exception e){MessageBox.Show("无法保存提醒状态，请重试："+e.Message);}}
 protected override void Dispose(bool disposing){if(disposing){beep.Stop();beep.Dispose();if(player!=null){player.Stop();player.Dispose();player=null;}}base.Dispose(disposing);}
}
public class MainWindow:Form {
 Store state;NotifyIcon tray;ListView list=new ReminderList();Label status=new Label();Overview overview=new Overview();EmptyState empty=new EmptyState();TextBox search=new SearchInput();Label listCaption=new Label();SoftButton[] navigation;int viewFilter;string feedback="";DateTime feedbackUntil;Timer timer=new Timer();Dictionary<string,AlertWindow> active=new Dictionary<string,AlertWindow>();bool quitting,saveError;DateTime lastRefresh;

 public MainWindow(Store data,bool hidden){
  SuspendLayout();AutoScaleMode=AutoScaleMode.Dpi;AutoScaleDimensions=new SizeF(96,96);Theme.FitWindow(this);
  state=data;Icon=Theme.AppIcon;Text="本地提醒 · 闹钟与日程";ClientSize=new Size(1120,720);MinimumSize=new Size(1000,650);Font=new Font("Microsoft YaHei UI",10);BackColor=Theme.Canvas;ForeColor=Theme.Ink;StartPosition=FormStartPosition.CenterScreen;
  var shell=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=new Padding(0)};shell.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,210));shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));Controls.Add(shell);
  var sidebar=new Panel{Dock=DockStyle.Fill,BackColor=Color.White,Margin=new Padding(0)};shell.Controls.Add(sidebar,0,0);sidebar.Controls.Add(new BrandPanel());
  var nav=new FlowLayoutPanel{Location=new Point(18,125),Size=new Size(175,200),FlowDirection=FlowDirection.TopDown,WrapContents=false};sidebar.Controls.Add(nav);navigation=new SoftButton[3];string[] labels={"全部提醒","正在启用","已暂停"};string[] icons={"grid","bell","pause"};for(int i=0;i<3;i++){int index=i;navigation[i]=new SoftButton{Text=labels[i],GlyphName=icons[i],Width=174,Height=46,Quiet=true,AlignLeft=true,Active=i==0,Margin=new Padding(0,0,0,8)};nav.Controls.Add(navigation[i]);navigation[i].Click+=(s,e)=>{viewFilter=index;foreach(var b in navigation)b.Active=false;navigation[index].Active=true;foreach(var b in navigation)b.Invalidate();RefreshList();};}
  var sideFooter=new Panel{Dock=DockStyle.Bottom,Height=92,Padding=new Padding(25,12,15,14),BackColor=Color.White};sidebar.Controls.Add(sideFooter);sideFooter.Controls.Add(new Label{Text="本地存储 · 随时提醒\n给每一天，多一点从容",Dock=DockStyle.Fill,ForeColor=Theme.Muted,Font=new Font(Font.FontFamily,9.5f)});
  var layout=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(30,24,30,16),RowCount=5,ColumnCount=1,Margin=new Padding(0)};layout.RowStyles.Add(new RowStyle(SizeType.Absolute,88));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,180));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,43));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,24));shell.Controls.Add(layout,1,0);
  var heading=new Panel{Dock=DockStyle.Fill,Margin=new Padding(0)};heading.Controls.Add(new Label{Text="提醒日程",Font=new Font(Font.FontFamily,22,FontStyle.Bold),AutoSize=true,Location=new Point(0,0)});heading.Controls.Add(new Label{Text="安排好每一个重要时刻",ForeColor=Theme.Muted,AutoSize=true,Location=new Point(2,45)});var add=new SoftButton{Text="新建提醒",GlyphName="plus",Primary=true,Width=132,Height=44,Anchor=AnchorStyles.Top|AnchorStyles.Right};heading.Controls.Add(add);heading.Resize+=(s,e)=>add.Location=new Point(heading.ClientSize.Width-add.Width,Theme.Px(8));layout.Controls.Add(heading);overview.BackColor=Theme.Canvas;layout.Controls.Add(overview);
  var listHost=new Surface{Dock=DockStyle.Fill,Padding=new Padding(14,12,14,12),Margin=new Padding(0)};layout.Controls.Add(listHost);var listLayout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,BackColor=Color.White,Margin=new Padding(0)};listLayout.RowStyles.Add(new RowStyle(SizeType.Absolute,48));listLayout.RowStyles.Add(new RowStyle(SizeType.Absolute,51));listLayout.RowStyles.Add(new RowStyle(SizeType.Percent,100));listHost.Controls.Add(listLayout);
  var listHeading=new Panel{Dock=DockStyle.Fill,Margin=new Padding(0),BackColor=Color.White};listCaption.Font=new Font(Font.FontFamily,11,FontStyle.Bold);listCaption.AutoSize=true;listCaption.Location=new Point(8,8);listHeading.Controls.Add(listCaption);var searchHost=new Surface{Width=215,Height=34,Radius=9,FillColor=Color.FromArgb(248,249,249),BackColor=Color.FromArgb(248,249,249),Anchor=AnchorStyles.Top|AnchorStyles.Right,Padding=new Padding(30,7,9,5)};searchHost.Paint+=(s,e)=>Theme.Glyph(e.Graphics,"search",new Rectangle(Theme.Px(9),Theme.Px(9),Theme.Px(16),Theme.Px(16)),Theme.Muted);search.BorderStyle=BorderStyle.None;search.BackColor=searchHost.FillColor;search.Dock=DockStyle.Fill;searchHost.Controls.Add(search);listHeading.Controls.Add(searchHost);listHeading.Resize+=(s,e)=>searchHost.Location=new Point(listHeading.Width-searchHost.Width-Theme.Px(6),Theme.Px(2));var tip=new ToolTip();tip.SetToolTip(search,"搜索提醒名称或备注");Disposed+=(s,e)=>tip.Dispose();search.TextChanged+=(s,e)=>RefreshList();listLayout.Controls.Add(listHeading);
  var bar=new FlowLayoutPanel{Dock=DockStyle.Fill,BackColor=Color.White,Margin=new Padding(0),Padding=new Padding(6,0,0,0)};listLayout.Controls.Add(bar);Button edit=Button(bar,"编辑"),toggle=Button(bar,"暂停"),remove=Button(bar,"删除"),test=Button(bar,"测试响铃");((SoftButton)edit).GlyphName="edit";((SoftButton)toggle).GlyphName="pause";((SoftButton)remove).GlyphName="trash";((SoftButton)test).GlyphName="bell";test.Width=112;
  var listBody=new Panel{Dock=DockStyle.Fill,BackColor=Color.White,Margin=new Padding(0)};listLayout.Controls.Add(listBody);list.Dock=DockStyle.Fill;list.Font=Font;list.ShowItemToolTips=true;list.View=View.Details;list.FullRowSelect=true;list.MultiSelect=false;list.HideSelection=false;list.BorderStyle=BorderStyle.None;list.Columns.Add("状态",68);list.Columns.Add("提醒事项",270);list.Columns.Add("重复 / 日期范围",0);list.Columns.Add("当天时间",185);list.Columns.Add("下次响铃",145);listBody.Controls.Add(list);listBody.Controls.Add(empty);
  var rowImages=new ImageList{ImageSize=new Size(1,Theme.Px(82))};list.SmallImageList=rowImages;list.Disposed+=(s,e)=>rowImages.Dispose();Action resizeColumns=()=>{list.BeginUpdate();int available=Math.Max(100,list.ClientSize.Width-SystemInformation.VerticalScrollBarWidth-2);list.Columns[0].Width=Theme.Px(64);list.Columns[2].Width=0;list.Columns[3].Width=(int)(available*.26);list.Columns[4].Width=(int)(available*.23);list.Columns[1].Width=available-list.Columns[0].Width-list.Columns[3].Width-list.Columns[4].Width;list.EndUpdate();};list.Resize+=(s,e)=>resizeColumns();Shown+=(s,e)=>resizeColumns();
  Action selection=()=>{var selected=Selected();edit.Enabled=toggle.Enabled=remove.Enabled=selected!=null;toggle.Text=selected!=null&&!selected.Enabled?"启用":"暂停";((SoftButton)toggle).GlyphName=selected!=null&&!selected.Enabled?"play":"pause";};list.SelectedIndexChanged+=(s,e)=>selection();selection();
  var options=new FlowLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(0,9,0,0),Margin=new Padding(0)};var startup=new SlideSwitch{Text="登录后自动启动",Width=175,Height=25};startup.Checked=Startup.IsRegistered();options.Controls.Add(startup);options.Controls.Add(new Label{Text="关闭窗口后继续在托盘提醒",ForeColor=Theme.Muted,AutoSize=true,Padding=new Padding(16,1,0,0)});layout.Controls.Add(options);status.Dock=DockStyle.Fill;status.ForeColor=Theme.Muted;status.Font=new Font(Font.FontFamily,9.5f);status.Margin=new Padding(0);layout.Controls.Add(status);Theme.Fade(this);
  bool updatingStartup=false;startup.CheckedChanged+=(s,e)=>{if(updatingStartup)return;try{Startup.SetEnabled(startup.Checked);}catch(Exception ex){updatingStartup=true;startup.Checked=Startup.IsRegistered();updatingStartup=false;MessageBox.Show("自启设置失败："+ex.Message);}};
  add.Click+=(s,e)=>Edit(null);edit.Click+=(s,e)=>{var r=Selected();if(r!=null)Edit(r);};list.DoubleClick+=(s,e)=>{var r=Selected();if(r!=null)Edit(r);};toggle.Click+=(s,e)=>{var r=Selected();if(r!=null){r.Enabled=!r.Enabled;Persist();RefreshList();}};
  remove.Click+=(s,e)=>{var r=Selected();if(r!=null&&MessageBox.Show("删除“"+r.Title+"”？已弹出或稍后提醒的通知也将取消。","删除提醒",MessageBoxButtons.YesNo)==DialogResult.Yes){state.Rules.Remove(r);foreach(var a in state.Pending.Where(a=>a.Key.StartsWith(r.Id+"|")).ToList()){AlertWindow w;if(active.TryGetValue(a.Key,out w)){w.Dispose();active.Remove(a.Key);}state.Pending.Remove(a);}Persist();RefreshList();}};
  test.Click+=(s,e)=>{Rule r=Selected();var a=new Alert{Key="test|"+Guid.NewGuid(),Title=r==null?"这是一条测试提醒":r.Title,Notes="测试通知。可停止响铃或选择稍后提醒。",Sound=r==null?"":r.Sound,Due=DateTime.Now,ShowAt=DateTime.Now};state.Pending.Add(a);Persist();ShowPending();};
  var menu=new ContextMenuStrip();menu.Items.Add("打开本地提醒",null,(s,e)=>Reveal());menu.Items.Add("退出（停止提醒）",null,(s,e)=>Quit());tray=new NotifyIcon{Icon=Theme.AppIcon,Text="本地提醒 · 正在运行",Visible=true,ContextMenuStrip=menu};tray.DoubleClick+=(s,e)=>Reveal();
  FormClosing+=(s,e)=>{if(e.CloseReason==CloseReason.WindowsShutDown || e.CloseReason==CloseReason.TaskManagerClosing){try{Disk.Save(state);}catch{}quitting=true;}if(!quitting){e.Cancel=true;Hide();tray.ShowBalloonTip(2500,"本地提醒仍在运行","到点会响铃。双击托盘图标可打开；右键可退出。",ToolTipIcon.Info);}};
  FormClosed+=(s,e)=>{timer.Stop();tray.Dispose();};
  timer.Interval=1000;timer.Tick+=(s,e)=>Scan();Shown+=(s,e)=>{if(hidden)Hide();Scan();timer.Start();AppLog.Write("Ready; background="+hidden+"; tray="+tray.Visible+"; scheduler="+timer.Enabled);};RefreshList();ResumeLayout(true);
 }
 Button Button(FlowLayoutPanel p,string text){var b=new SoftButton{Text=text,AutoSize=false,Width=93,Height=36,MinimumSize=new Size(0,36),FlatStyle=FlatStyle.Flat,BackColor=Color.White,Margin=new Padding(0,0,10,0)};p.Controls.Add(b);return b;}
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
  if(Visible)UpdateOverview();status.Text=saveError?"⚠ 数据保存失败，请检查磁盘空间与权限。":now<feedbackUntil?feedback:"● 提醒服务正常   ·   数据仅保存在本机";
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
 void RefreshList(){string id=Selected()==null?null:Selected().Id;list.BeginUpdate();list.Items.Clear();foreach(var r in state.Rules.Where(r=>(viewFilter==0||(viewFilter==1?r.Enabled:!r.Enabled))&&(search.Text.Trim()==""||(r.Title+" "+r.Notes).IndexOf(search.Text.Trim(),StringComparison.CurrentCultureIgnoreCase)>=0))){
  string repeat=r.Mode==0?"每天":r.Mode==1?"每周 "+string.Join("、",Enumerable.Range(0,7).Where(i=>(r.WeekDays&(1<<i))!=0).Select(i=>new[]{"日","一","二","三","四","五","六"}[i])):r.Mode==2?"每 "+r.Interval+" 天一次":"仅当天";
  string range=r.Start.ToString("yyyy-MM-dd")+(r.Mode==3?"":r.HasEnd?" 至 "+r.End.ToString("yyyy-MM-dd"):" 起");DateTime? next=Schedule.Next(r,DateTime.Now);
  var item=new ListViewItem(new[]{r.Enabled?"启用":"暂停",r.Title,repeat+" / "+range,Schedule.TimeText(r.Times),next.HasValue?next.Value.AddMinutes(-r.Advance).ToString("MM-dd HH:mm"):"—"}){Tag=r,ToolTipText=r.Title+"\n"+repeat+" / "+range+"\n"+Schedule.TimeText(r.Times)};list.Items.Add(item);if(r.Id==id)item.Selected=true;
 }list.EndUpdate();empty.Visible=list.Items.Count==0;list.Visible=list.Items.Count!=0;empty.Heading=state.Rules.Count==0?"把重要的事，放进日程":"这里暂时没有提醒";empty.Description=state.Rules.Count==0?"点击右上角「新建提醒」，开始安排你的日常。":"试试其他分类，或换一个搜索关键词。";empty.Invalidate();if(list.Items.Count==0)empty.BringToFront();listCaption.Text=(viewFilter==0?"全部提醒":viewFilter==1?"正在启用":"已暂停")+"  ·  "+list.Items.Count;UpdateOverview();}
 void UpdateOverview(){var now=DateTime.Now;string clock=now.ToString("HH:mm");string summary=state.Rules.Count+" 个提醒   ·   "+state.Rules.Count(r=>r.Enabled)+" 个已启用   ·   "+state.Pending.Count+" 个待处理";var next=state.Rules.Select(r=>new {Rule=r,Due=Schedule.Next(r,now)}).Where(x=>x.Due.HasValue).OrderBy(x=>x.Due.Value.AddMinutes(-x.Rule.Advance)).FirstOrDefault();string upcoming=next==null?"下一次提醒  /  暂无安排，享受当下":"下一次提醒  /  "+next.Due.Value.AddMinutes(-next.Rule.Advance).ToString("MM-dd HH:mm")+"  ·  "+next.Rule.Title;if(overview.ClockText!=clock||overview.Summary!=summary||overview.NextText!=upcoming){overview.ClockText=clock;overview.Summary=summary;overview.NextText=upcoming;overview.Total=state.Rules.Count;overview.EnabledCount=state.Rules.Count(r=>r.Enabled);overview.PendingCount=state.Pending.Count;overview.NextTitle=next==null?"暂无待响铃的提醒":next.Rule.Title;overview.NextTime=next==null?"":next.Due.Value.AddMinutes(-next.Rule.Advance).ToString("MM-dd  HH:mm");overview.NextDetail=next==null?"留一点时间，给重要的事":next.Rule.Advance>0?"提前 "+next.Rule.Advance+" 分钟提醒":"准时提醒";if(Visible)overview.Invalidate();}}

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
