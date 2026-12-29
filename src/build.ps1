# Builds "DJI Vibe Mic.exe" with the C# compiler that ships with Windows. Does nothing if it is already up to date.
# With -Test it builds and runs the tests instead.
param([switch]$Test)
$ErrorActionPreference = 'Stop'
$names = 'Receiver.cs', 'Keys.cs', 'Mic.cs', 'Power.cs', 'Driver.cs', 'Send.cs', 'Stop.cs', 'Widget.cs'
$root = Split-Path $PSScriptRoot
$exe = Join-Path $root 'DJI Vibe Mic.exe'
$sources = @($names | ForEach-Object { Join-Path $PSScriptRoot $_ })
$manifest = Join-Path $PSScriptRoot 'app.manifest'
$options = '/target:winexe', '/main:Widget'
if ($Test) {
  $exe = Join-Path $root 'test\Tests.exe'
  $sources += Join-Path $root 'test\Tests.cs'
  $options = '/target:exe', '/main:Tests'
}
$changed = $sources + $manifest | Where-Object { -not (Test-Path $exe) -or (Get-Item $_).LastWriteTime -gt (Get-Item $exe).LastWriteTime }
if ($changed) {
  $net = 'Framework64', 'FrameworkArm64', 'Framework' | ForEach-Object { Join-Path $env:WINDIR "Microsoft.NET\$_\v4.0.30319" } |
    Where-Object { Test-Path "$_\WPF\PresentationFramework.dll" } | Select-Object -First 1
  if (-not $net) { throw 'The .NET Framework 4 compiler that comes with Windows was not found.' }
  & "$net\csc.exe" /nologo /codepage:65001 /optimize+ /nowarn:0649 $options "/out:$exe" "/win32manifest:$manifest" "/lib:$net,$net\WPF" `
    /r:PresentationFramework.dll /r:PresentationCore.dll /r:WindowsBase.dll /r:System.Xaml.dll /r:System.Web.Extensions.dll /r:Microsoft.CSharp.dll $sources
  if ($LASTEXITCODE) { exit $LASTEXITCODE }
}
if ($Test) { & $exe; exit $LASTEXITCODE }
exit 0
