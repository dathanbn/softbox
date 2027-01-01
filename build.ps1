# Builds dist\Softbox.exe with the C# compiler that ships with Windows. Nothing to install.
param([switch]$Tools)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
New-Item -ItemType Directory -Force "$root\dist" | Out-Null
$refs = 'System.dll','System.Core.dll','System.Drawing.dll','System.Windows.Forms.dll','System.Management.dll','System.Xaml.dll',
        'WPF\PresentationCore.dll','WPF\PresentationFramework.dll','WPF\WindowsBase.dll' | ForEach-Object { "/r:$fw\$_" }
$common = @('/nologo','/optimize+','/platform:anycpu','/warn:4',"/win32manifest:$root\src\app.manifest","/resource:$root\src\Flyout.xaml,Flyout.xaml") + $refs
$src = (Get-ChildItem "$root\src\*.cs").FullName

if ($Tools -or -not (Test-Path "$root\src\softbox.ico")) {
  & "$fw\csc.exe" $common /target:exe /main:Softbox.Studio "/out:$root\dist\studio.exe" $src "$root\tools\Studio.cs"
  if ($LASTEXITCODE) { throw 'Tools build failed' }
}
if (-not (Test-Path "$root\src\softbox.ico")) { & "$root\dist\studio.exe" icon "$root\src\softbox.ico" }
& "$fw\csc.exe" $common /target:winexe /main:Softbox.Program "/win32icon:$root\src\softbox.ico" "/out:$root\dist\Softbox.exe" $src
if ($LASTEXITCODE) { throw 'Build failed' }
Get-Item "$root\dist\Softbox.exe" | Select-Object Name, Length
