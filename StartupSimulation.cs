using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using LocalReminder;

// Uses the shipped executable in an isolated data directory; never edits real reminders.
public static class StartupSimulation {
 static void Check(bool value,string name){if(!value)throw new Exception("FAIL: "+name);Console.WriteLine("PASS: "+name);}
 [STAThread] public static void Main(){
  // build.ps1 stages LocalReminder.new.exe then renames it; load that exact binary.
  string binary=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"LocalReminder.exe");
  string assemblyName=AssemblyName.GetAssemblyName(binary).Name;
  AppDomain.CurrentDomain.AssemblyResolve+=(s,e)=>new AssemblyName(e.Name).Name==assemblyName?Assembly.LoadFrom(binary):null;
  try{Run();}catch(Exception ex){Console.WriteLine("FAIL: "+ex.GetType().Name+": "+ex.Message);Environment.ExitCode=1;}
 }
 [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)] static void Run(){
  Disk.Folder=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"startup-simulation-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(Disk.Folder);
  Startup.ShortcutPath=Path.Combine(Disk.Folder,"unused.lnk");
  string silence=Path.Combine(Disk.Folder,"silence.wav");
  using(var writer=new BinaryWriter(File.Create(silence))){
   writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));writer.Write(8036);writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));writer.Write(16);writer.Write((short)1);writer.Write((short)1);writer.Write(8000);writer.Write(8000);writer.Write((short)1);writer.Write((short)8);writer.Write(System.Text.Encoding.ASCII.GetBytes("data"));writer.Write(8000);for(int i=0;i<8000;i++)writer.Write((byte)128);
  }
  DateTime now=DateTime.Now,due=now.Date.AddMinutes(now.Hour*60+now.Minute);
  var state=new Store{LastScan=due.AddSeconds(-2)};
  var rule=new Rule{Title="启动模拟测试",Start=due.Date,Mode=3,Times=new List<int>{due.Hour*60+due.Minute},Sound=silence};
  state.Rules.Add(rule);Disk.Save(state);
  Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
  var flags=BindingFlags.NonPublic|BindingFlags.Instance;
  using(var main=new MainWindow(Disk.Read(),true)){
   main.Show();var watch=Stopwatch.StartNew();while(watch.ElapsedMilliseconds<2300){Application.DoEvents();Thread.Sleep(20);}
   var current=(Store)typeof(MainWindow).GetField("state",flags).GetValue(main);
   var alerts=(Dictionary<string,AlertWindow>)typeof(MainWindow).GetField("active",flags).GetValue(main);
   var timer=(System.Windows.Forms.Timer)typeof(MainWindow).GetField("timer",flags).GetValue(main);
   Check(!main.Visible&&timer.Enabled,"Shortcut background mode keeps main window hidden and scheduler alive");
   Check(current.LastScan>now.AddSeconds(1),"Scheduler continues ticking after main window is hidden");
   Check(alerts.Count==1&&current.Pending.Count==1,"Missed reminder is recovered into an alert after startup");
   Check(current.Delivered.Count==1,"Repeated timer ticks do not deliver duplicate reminders");
   var alert=new List<AlertWindow>(alerts.Values)[0];Check(alert.Visible&&alert.TopMost,"Recovered reminder window is visible and topmost");
   var saved=Disk.Read();Check(saved.Pending.Count==1&&saved.Delivered.Count==1,"Alert is saved before user interaction");
   typeof(AlertWindow).GetMethod("Complete",flags).Invoke(alert,new object[]{0});
   Check(Disk.Read().Pending.Count==0&&alerts.Count==0,"Completing recovered alert persists and stops the notification");
  }
  Console.WriteLine("Simulation passed. Isolated data: "+Disk.Folder);
 }
}
