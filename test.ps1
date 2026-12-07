$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$root = $PSScriptRoot
New-Item -ItemType Directory -Force -Path (Join-Path $root 'dist') | Out-Null
& $compiler /nologo /target:exe /main:Tests /codepage:65001 /win32manifest:"$root\app.manifest" /out:"$root\dist\ReminderTests.exe" /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Xml.dll /reference:System.Core.dll "$root\Reminder.cs" "$root\Design.cs" "$root\Logo.cs" "$root\Tests.cs"
if ($LASTEXITCODE -ne 0) { throw 'Test build failed' }
& "$root\dist\ReminderTests.exe"
if ($LASTEXITCODE -ne 0) { throw 'Tests failed' }
