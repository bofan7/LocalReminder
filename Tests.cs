using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using LocalReminder;
public class Tests {
 [System.Runtime.InteropServices.DllImport("shcore.dll")] static extern int GetProcessDpiAwareness(IntPtr process,out int awareness);
 static int passed;
 static void Check(bool value,string name){if(!value)throw new Exception("FAIL: "+name);passed++;Console.WriteLine("PASS: "+name);}
 [STAThread] public static void Main(){
  int awareness;Check(GetProcessDpiAwareness(IntPtr.Zero,out awareness)==0&&awareness==1,"Executable manifest enables native system DPI rendering");Console.WriteLine("Display scale: "+Theme.DpiScale);
  var day=new DateTime(2026,10,4);var r=new Rule{Start=day,HasEnd=true,End=day.AddDays(2),Times=Schedule.ParseTimes("09:00，14：30, 20:00,09:00")};
  Check(r.Times.Count==3,"Parse and deduplicate multiple times");
  Check(!Schedule.OnDay(r,day.AddDays(-1))&&Schedule.OnDay(r,day)&&Schedule.OnDay(r,day.AddDays(2))&&!Schedule.OnDay(r,day.AddDays(3)),"Inclusive start and end dates");
  Check(Schedule.Between(r,day,day.AddDays(3)).Count()==9,"Three reminders per day across inclusive range");
  Check(Schedule.Between(r,day.AddHours(9),day.AddHours(14.5)).Count()==1,"Exclusive lower bound avoids duplicate delivery");
  r.Mode=1;r.WeekDays=1<<1;Check(!Schedule.OnDay(r,day)&&Schedule.OnDay(r,day.AddDays(1)),"Selected weekday");
  r.HasEnd=false;r.WeekDays=(1<<1)|(1<<3)|(1<<5);Check(Schedule.Between(r,day,day.AddDays(7)).Count()==9,"Monday Wednesday Friday at three times");r.HasEnd=true;
  r.Mode=2;r.Interval=2;Check(Schedule.OnDay(r,day)&&!Schedule.OnDay(r,day.AddDays(1))&&Schedule.OnDay(r,day.AddDays(2)),"Every N days anchored to start");
  r.Mode=3;r.HasEnd=false;Check(Schedule.OnDay(r,day)&&!Schedule.OnDay(r,day.AddDays(1)),"Single day");
  r.Mode=0;r.Times=Schedule.ParseTimes("00:10");r.Advance=30;
  Check(Schedule.Between(r,day.AddDays(-1).AddHours(23),day).Single()==day.AddMinutes(10),"Advance notification crossing midnight");
  Check(Schedule.Next(r,day.AddDays(-10))==day.AddMinutes(10),"Future start date");
  r.Enabled=false;Check(!Schedule.Next(r,day).HasValue,"Paused reminders never schedule");r.Enabled=true;
  bool invalid=false;try{Schedule.ParseTimes("25:00");}catch{invalid=true;}Check(invalid,"Reject invalid clock time");
  invalid=false;try{Schedule.ParseTimes("");}catch{invalid=true;}Check(invalid,"Reject missing clock time");
  r.Mode=2;r.Interval=3650;r.Start=day;r.Advance=0;Check(Schedule.Next(r,day.AddDays(1))==day.AddDays(3650).AddMinutes(10),"Long repeat interval");
  Disk.Folder=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"test-data-"+Guid.NewGuid().ToString("N"));
  var state=new Store();state.Rules.Add(r);state.Delivered.Add("known-key");state.Pending.Add(new Alert{Key="pending",Title="Persisted snooze",Due=day,ShowAt=day.AddMinutes(10)});
  Disk.Save(state);state.Rules[0].Title="Updated";Disk.Save(state);var restored=Disk.Read();
  Check(restored.Rules[0].Title=="Updated"&&restored.Delivered[0]=="known-key"&&restored.Pending[0].ShowAt==day.AddMinutes(10),"Atomic persistence restores rules, deduplication and snooze");
  Check(File.Exists(Disk.FilePath+".bak")&&Disk.ReadFile(Disk.FilePath+".bak").Rules.Count==1,"Readable previous-version backup");
  string shortcut=Path.Combine(Disk.Folder,"LocalReminder-test.lnk");
  Startup.CreateShortcut(shortcut,Application.ExecutablePath);
  Check(Startup.ShortcutMatches(shortcut,Application.ExecutablePath),"Startup shortcut preserves target with spaces and background argument");
  Check(!Startup.ShortcutMatches(shortcut,Path.Combine(Disk.Folder,"missing.exe")),"Missing executable never counts as valid startup");
  Check(!Startup.ShortcutMatches(Path.Combine(Disk.Folder,"missing.lnk"),Application.ExecutablePath),"Missing shortcut is not registered");
  Application.EnableVisualStyles();using(var editor=new Editor(null)){Check(editor.Controls.Count>0,"New reminder editor constructs");}using(var editor=new Editor(r)){Check(editor.Controls.Count>0,"Existing reminder editor constructs");}
  using(var alert=new AlertWindow(new Alert{Title="Smoke test",Due=day},x=>{})){Check(alert.TopMost,"Alert window is topmost");}
  using(var editor=new Editor(null)){editor.Show();Application.DoEvents();using(var bitmap=new System.Drawing.Bitmap(editor.Width,editor.Height)){editor.DrawToBitmap(bitmap,new System.Drawing.Rectangle(0,0,editor.Width,editor.Height));bitmap.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"editor-preview.png"));}editor.Close();}
  foreach(int selectedMode in new[]{0,1,2,3})using(var editor=new Editor(new Rule{Mode=selectedMode,Interval=2,Times=Schedule.ParseTimes("09:00")})){
   editor.Show();Application.DoEvents();var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
   var weekly=(Control)typeof(Editor).GetField("weekOptions",flags).GetValue(editor);var every=(Control)typeof(Editor).GetField("interval",flags).GetValue(editor);var ending=(Control)typeof(Editor).GetField("endOptions",flags).GetValue(editor);var explanation=(Label)typeof(Editor).GetField("ruleHelp",flags).GetValue(editor);
   Check(weekly.Visible==(selectedMode==1)&&every.Visible==(selectedMode==2)&&ending.Visible==(selectedMode!=3),"Relevant fields only for mode "+selectedMode);
   if(selectedMode==2){Check(explanation.Text.Contains("跳过 1 天"),"Two-day interval explained");((NumericUpDown)every).Value=1;Check(explanation.Text.Contains("每天提醒"),"One-day interval explained live");}
   using(var bitmap=new System.Drawing.Bitmap(editor.Width,editor.Height)){editor.DrawToBitmap(bitmap,new System.Drawing.Rectangle(0,0,editor.Width,editor.Height));bitmap.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"editor-mode-"+selectedMode+".png"));}editor.Close();
  }
  using(var main=new MainWindow(new Store(),false)){main.Show();Application.DoEvents();Check(main.Width<=Screen.FromControl(main).WorkingArea.Width&&main.Height<=Screen.FromControl(main).WorkingArea.Height,"Scaled main window fits the working area");using(var bitmap=new System.Drawing.Bitmap(main.Width,main.Height)){main.DrawToBitmap(bitmap,new System.Drawing.Rectangle(0,0,main.Width,main.Height));bitmap.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"main-preview.png"));}Check(main.Visible,"Main window and scheduler start");}
  var display=new Store();display.Rules.Add(new Rule{Title="喝水，休息一下",Start=DateTime.Today,Times=Schedule.ParseTimes("09:00, 14:00, 20:30")});display.Rules.Add(new Rule{Title="整理今日计划",Enabled=false,Start=DateTime.Today,Times=Schedule.ParseTimes("18:00")});
  using(var main=new MainWindow(display,false)){main.Show();Application.DoEvents();var field=typeof(MainWindow).GetField("list",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);var view=(ListView)field.GetValue(main);Check(view.Visible&&view.Items.Count==2,"Populated reminders remain visible");view.Items[0].Selected=true;main.Size=main.MinimumSize;Application.DoEvents();Check(view.Columns.Cast<ColumnHeader>().Sum(c=>c.Width)<=view.ClientSize.Width,"Columns fit minimum window width");using(var bitmap=new System.Drawing.Bitmap(main.Width,main.Height)){main.DrawToBitmap(bitmap,new System.Drawing.Rectangle(0,0,main.Width,main.Height));bitmap.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"main-populated-preview.png"));}}
  using(var main=new MainWindow(new Store(),true)){main.Show();Application.DoEvents();var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;var clock=(Timer)typeof(MainWindow).GetField("timer",flags).GetValue(main);var tray=(NotifyIcon)typeof(MainWindow).GetField("tray",flags).GetValue(main);Check(!main.Visible&&tray.Visible&&clock.Enabled,"Background startup hides window while tray and scheduler stay active");}
  using(var main=new MainWindow(display,false)){
   main.Show();Application.DoEvents();var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;var view=(ReminderList)typeof(MainWindow).GetField("list",flags).GetValue(main);var search=(TextBox)typeof(MainWindow).GetField("search",flags).GetValue(main);var nav=(SoftButton[])typeof(MainWindow).GetField("navigation",flags).GetValue(main);
   nav[1].PerformClick();Check(view.Items.Count==1&&((Rule)view.Items[0].Tag).Enabled,"Enabled filter returns active reminders");nav[2].PerformClick();Check(view.Items.Count==1&&!((Rule)view.Items[0].Tag).Enabled,"Paused filter returns paused reminders");nav[0].PerformClick();search.Text="休息";Check(view.Items.Count==1,"Search filters matching reminders");search.Text="no matching reminder";var empty=(EmptyState)typeof(MainWindow).GetField("empty",flags).GetValue(main);Check(empty.Visible&&!view.Visible,"Search with no results shows empty state");search.Clear();view.Items[0].Selected=true;main.Hide();Application.DoEvents();Check(!view.AnimationRunning&&!nav.Any(b=>b.AnimationRunning),"Hidden window stops navigation and selection motion");
  }
  using(var form=new Form())using(var button=new SoftButton{Text="Motion test",Primary=true})using(var toggle=new SlideSwitch{Text="Switch test"}){
   Theme.Fade(form);form.Controls.Add(button);toggle.Top=60;form.Controls.Add(toggle);form.Show();Application.DoEvents();var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;typeof(SoftButton).GetMethod("OnMouseEnter",flags).Invoke(button,new object[]{EventArgs.Empty});toggle.Checked=true;var watch=System.Diagnostics.Stopwatch.StartNew();while(watch.ElapsedMilliseconds<900){Application.DoEvents();System.Threading.Thread.Sleep(15);}Check(!button.AnimationRunning&&!toggle.AnimationRunning,"Hover and switch motion settle without continuous timers");typeof(SoftButton).GetMethod("OnMouseDown",flags).Invoke(button,new object[]{new MouseEventArgs(MouseButtons.Left,1,30,20,0)});form.Hide();Application.DoEvents();Check(!button.AnimationRunning&&!toggle.AnimationRunning,"Hiding during a ripple stops motion immediately");
  }
  var preview=new Store();preview.Rules.Add(new Rule{Title="喝水，休息一下",Notes="离开屏幕，活动一下肩颈",Start=DateTime.Today,Times=Schedule.ParseTimes("11:30, 14:00, 16:30")});preview.Rules.Add(new Rule{Title="阅读 20 分钟",Start=DateTime.Today,Times=Schedule.ParseTimes("21:00")});preview.Rules.Add(new Rule{Title="整理一周计划",Start=DateTime.Today,Mode=1,WeekDays=62,Times=Schedule.ParseTimes("09:00")});preview.Rules.Add(new Rule{Title="晚间散步",Start=DateTime.Today,Enabled=false,Times=Schedule.ParseTimes("19:30")});
  using(var main=new MainWindow(preview,false)){main.Show();Application.DoEvents();Check(main.Width<=Screen.FromControl(main).WorkingArea.Width&&main.Height<=Screen.FromControl(main).WorkingArea.Height,"Scaled main window fits the working area");using(var bitmap=new System.Drawing.Bitmap(main.Width,main.Height)){main.DrawToBitmap(bitmap,new System.Drawing.Rectangle(0,0,main.Width,main.Height));bitmap.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"design-preview.png"));}}
  using(var alert=new AlertWindow(new Alert{Title="喝水，休息一下",Notes="离开屏幕，活动一下肩颈。给自己一个小小的休息。",Due=DateTime.Now},x=>{})){alert.Show();Application.DoEvents();using(var bitmap=new System.Drawing.Bitmap(alert.Width,alert.Height)){alert.DrawToBitmap(bitmap,new System.Drawing.Rectangle(0,0,alert.Width,alert.Height));bitmap.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"alert-preview.png"));}}
  Console.WriteLine("All "+passed+" tests passed. Test data: "+Disk.Folder);
 }
}
