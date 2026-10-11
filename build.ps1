$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$root = $PSScriptRoot
New-Item -ItemType Directory -Force -Path (Join-Path $root 'dist') | Out-Null
& $compiler /nologo /target:winexe /optimize+ /codepage:65001 /win32manifest:"$root\app.manifest" /out:"$root\dist\LocalReminder.new.exe" /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Xml.dll /reference:System.Core.dll "$root\Reminder.cs" "$root\Design.cs"
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
$target = Join-Path $root 'dist\LocalReminder.exe'
if (Test-Path -LiteralPath $target) {
    $backup = Join-Path $root ('dist\LocalReminder.previous.' + [Guid]::NewGuid().ToString('N') + '.exe')
    Move-Item -LiteralPath $target -Destination $backup
}
Move-Item -LiteralPath (Join-Path $root 'dist\LocalReminder.new.exe') -Destination $target
Write-Output 'Built dist\LocalReminder.exe'
