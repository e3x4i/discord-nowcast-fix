param([string]$InnoCompiler = '')
$ErrorActionPreference = 'Stop'
& "$PSScriptRoot/build.ps1" -Language en
& "$PSScriptRoot/build.ps1" -Language ru
if (!$InnoCompiler) {
  $command = Get-Command ISCC.exe -ErrorAction SilentlyContinue
  if ($command) { $InnoCompiler = $command.Source }
  else { $InnoCompiler = "${env:ProgramFiles(x86)}/Inno Setup 6/ISCC.exe" }
}
if (!(Test-Path -LiteralPath $InnoCompiler)) { throw 'Pass -InnoCompiler with the path to ISCC.exe.' }
$dist = Join-Path $PSScriptRoot 'dist/2.0.2'
New-Item -ItemType Directory -Force -Path $dist | Out-Null
& $InnoCompiler "$PSScriptRoot/installer.iss"
if ($LASTEXITCODE) { throw 'Installer compilation failed.' }
foreach ($language in @('en','ru')) {
  $archive = Join-Path $dist "Discord-Nowcast-Fix-2.0.2-$language-portable.zip"
  Compress-Archive -Path "$PSScriptRoot/build/Nowcast-$language/*" -DestinationPath $archive -Force
}
$hashes = Get-ChildItem -LiteralPath $dist -File | Where-Object Extension -in '.exe','.zip' | Sort-Object Name | ForEach-Object { (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant() + '  ' + $_.Name }
[IO.File]::WriteAllLines((Join-Path $dist 'SHA256SUMS.txt'), $hashes)
