$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$root = $PSScriptRoot
New-Item -ItemType Directory -Force -Path (Join-Path $root 'dist') | Out-Null
# 先生成多尺寸 app.ico，嵌入 exe 资源，任务栏、资源管理器和快捷方式才会显示应用图标
& $compiler /nologo /target:exe /optimize+ /codepage:65001 /out:"$root\dist\IconTool.exe" /reference:System.Drawing.dll "$root\Logo.cs" "$root\IconTool.cs"
if ($LASTEXITCODE -ne 0) { throw 'Icon tool build failed' }
& "$root\dist\IconTool.exe" "$root\dist\app.ico" "$root\dist\logo-preview.png"
if ($LASTEXITCODE -ne 0) { throw 'Icon generation failed' }
& $compiler /nologo /target:winexe /optimize+ /codepage:65001 /win32manifest:"$root\app.manifest" /win32icon:"$root\dist\app.ico" /out:"$root\dist\LocalReminder.new.exe" /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Xml.dll /reference:System.Core.dll "$root\Reminder.cs" "$root\Design.cs" "$root\Logo.cs"
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
$target = Join-Path $root 'dist\LocalReminder.exe'
if (Test-Path -LiteralPath $target) {
    $backup = Join-Path $root ('dist\LocalReminder.previous.' + [Guid]::NewGuid().ToString('N') + '.exe')
    Move-Item -LiteralPath $target -Destination $backup
}
Move-Item -LiteralPath (Join-Path $root 'dist\LocalReminder.new.exe') -Destination $target
Write-Output 'Built dist\LocalReminder.exe'
