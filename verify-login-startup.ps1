$ErrorActionPreference = 'Stop'
$exePath = Join-Path $PSScriptRoot 'dist\LocalReminder.exe'
$shortcutPath = Join-Path ([Environment]::GetFolderPath('Startup')) 'LocalReminder.lnk'
$dataPath = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'LocalReminder\reminders.xml'
$logPath = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'LocalReminder\startup.log'
if (!(Test-Path -LiteralPath $shortcutPath)) { throw 'Startup shortcut is missing' }
$shell = New-Object -ComObject WScript.Shell
$link = $shell.CreateShortcut($shortcutPath)
if ($link.TargetPath -ne $exePath -or $link.Arguments -ne '--background') { throw 'Startup shortcut target or arguments do not match' }
$diagSource = @'
using System;
using System.Runtime.InteropServices;
public static class LoginTrayDiagnostic {
 [StructLayout(LayoutKind.Sequential)] struct Identifier {public uint size;public IntPtr window;public uint id;public Guid guid;}
 [StructLayout(LayoutKind.Sequential)] struct Rect {public int left,top,right,bottom;}
 delegate bool Callback(IntPtr window,IntPtr value);
 [DllImport("user32.dll")] static extern bool EnumWindows(Callback callback,IntPtr value);
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window,out uint process);
 [DllImport("shell32.dll")] static extern int Shell_NotifyIconGetRect(ref Identifier icon,out Rect rect);
 public static bool HasIcon(uint pid){bool found=false;EnumWindows((window,value)=>{uint owner;GetWindowThreadProcessId(window,out owner);if(owner==pid){for(uint id=1;id<=4;id++){var icon=new Identifier{size=(uint)Marshal.SizeOf(typeof(Identifier)),window=window,id=id};Rect rect;if(Shell_NotifyIconGetRect(ref icon,out rect)==0)found=true;}}return true;},IntPtr.Zero);return found;}
}
'@
if (!('LoginTrayDiagnostic' -as [type])) { Add-Type -TypeDefinition $diagSource }
function Get-ReminderProcess { @(Get-Process -Name LocalReminder -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exePath }) }
try {
    foreach ($cycle in 1..2) {
        $before = Get-ReminderProcess
        if ($before.Count -gt 0) {
            $exitProcess = Start-Process -FilePath $exePath -ArgumentList '--exit-for-update' -WindowStyle Hidden -PassThru -Wait
            if ($exitProcess.ExitCode -ne 0) { throw 'Graceful stop command failed' }
            foreach ($old in $before) { $old.WaitForExit(8000) | Out-Null; if (!$old.HasExited) { throw 'Program did not stop safely' } }
        }
        $launchTime = Get-Date
        Start-Process -FilePath $shortcutPath -WindowStyle Hidden
        Start-Sleep -Seconds 3
        $running = Get-ReminderProcess
        if ($running.Count -ne 1) { throw 'Expected exactly one reminder process after shortcut launch' }
        $current = $running[0]
        if ($current.StartTime -lt $launchTime.AddSeconds(-1)) { throw 'Old process survived launch test' }
        $ready = Get-Content -LiteralPath $logPath | Where-Object { $_ -like "*PID=$($current.Id) Ready; background=True; tray=True; scheduler=True*" }
        if (!$ready) { throw 'Background readiness log is missing' }
        if (![LoginTrayDiagnostic]::HasIcon([uint32]$current.Id)) { throw 'Windows shell did not register a tray icon' }
        Write-Output "PASS: Cycle $cycle - shortcut starts a fresh process, scheduler ready, shell tray icon registered (PID $($current.Id))"
    }
    [xml]$beforeSave = Get-Content -LiteralPath $dataPath
    $previousScan = [DateTime]$beforeSave.Store.LastScan
    Start-Sleep -Seconds 33
    [xml]$afterSave = Get-Content -LiteralPath $dataPath
    $latestScan = [DateTime]$afterSave.Store.LastScan
    $running = Get-ReminderProcess
    if ($running.Count -ne 1 -or $running[0].Id -ne $current.Id) { throw 'Reminder process exited during observation' }
    if ($latestScan -le $previousScan.AddSeconds(20)) { throw 'Persisted scheduler checkpoint did not advance' }
    if (![LoginTrayDiagnostic]::HasIcon([uint32]$current.Id)) { throw 'Tray icon disappeared during observation' }
    Write-Output 'PASS: After 33 seconds - same process alive, tray icon registered, scheduler checkpoint advances'
    Write-Output 'RESULT: Login shortcut simulation passed; program remains running. Actual Windows sign-in dispatch is not simulated.'
} finally {
    if ((Get-ReminderProcess).Count -eq 0) { Start-Process -FilePath $shortcutPath -WindowStyle Hidden }
}
