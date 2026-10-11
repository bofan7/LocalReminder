$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$root = $PSScriptRoot
& $compiler /nologo /target:exe /codepage:65001 /out:"$root\dist\StartupSimulation.exe" /reference:"$root\dist\LocalReminder.exe" /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Core.dll "$root\StartupSimulation.cs"
if ($LASTEXITCODE -ne 0) { throw 'Simulation build failed' }
& "$root\dist\StartupSimulation.exe"
if ($LASTEXITCODE -ne 0) { throw 'Startup simulation failed' }
