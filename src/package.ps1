# Build an unpublished alpha archive from reviewed inputs. All outputs are local.
param([string]$OutputDirectory = (Join-Path (Split-Path $PSScriptRoot) 'artifacts'))
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$version = '1.0.0-alpha.1'
$output = [IO.Directory]::CreateDirectory($OutputDirectory).FullName
$tempRoot = [IO.Path]::GetFullPath([IO.Path]::GetTempPath())
$stage = Join-Path $tempRoot ('dji-viber-release-' + [guid]::NewGuid())
$bundle = Join-Path $stage 'bundle'
New-Item -ItemType Directory -Path $bundle | Out-Null
try {
  & "$PSScriptRoot/build.ps1" -Test -Force -OutputDirectory $stage
  if ($LASTEXITCODE) { throw 'Tests failed.' }
  & "$PSScriptRoot/build.ps1" -Force -OutputDirectory $bundle
  if ($LASTEXITCODE) { throw 'Application compilation failed.' }
  $exe = Get-Item (Join-Path $bundle 'DJI Vibe Mic.exe')
  if ($exe.VersionInfo.ProductVersion -ne $version) { throw 'Unexpected candidate version.' }
  $files = 'README.md','LICENSE','THIRD-PARTY-NOTICES.md','CHANGELOG.md','CONTRIBUTING.md','SECURITY.md','ROADMAP.md','widget.bat',
    'docs/*.md','docs/*.png','src/*.cs','src/*.ps1','src/app.manifest','test/Tests.cs','experiments/bluetooth/Probe.ps1'
  foreach ($pattern in $files) {
    $parent = Split-Path $pattern
    $destination = if ($parent) { Join-Path $bundle $parent } else { $bundle }
    [IO.Directory]::CreateDirectory($destination) | Out-Null
    Copy-Item -Path (Join-Path $root $pattern) -Destination $destination
  }
  $name = "dji-viber-mic-v$version-windows.zip"
  $zip = Join-Path $stage $name
  Compress-Archive -Path (Join-Path $bundle '*') -DestinationPath $zip -CompressionLevel Optimal
  $unpacked = Join-Path $stage 'verify'
  Expand-Archive -LiteralPath $zip -DestinationPath $unpacked
  if ((Get-FileHash $exe.FullName).Hash -ne (Get-FileHash (Join-Path $unpacked $exe.Name)).Hash) { throw 'Archived executable differs.' }
  $sum = (Get-FileHash -Algorithm SHA256 -LiteralPath $zip).Hash.ToLowerInvariant()
  Copy-Item -LiteralPath $zip -Destination (Join-Path $output $name) -Force
  [IO.File]::WriteAllText((Join-Path $output "$name.sha256"), "$sum  $name" + [Environment]::NewLine)
  Write-Output "$sum  $name"
} finally {
  $resolved = [IO.Path]::GetFullPath($stage)
  if ([IO.Path]::GetDirectoryName($resolved).TrimEnd('\') -eq $tempRoot.TrimEnd('\') -and
      [IO.Path]::GetFileName($resolved) -match '^dji-viber-release-[0-9a-f-]{36}$') {
    Remove-Item -LiteralPath $resolved -Recurse -Force
  }
}
