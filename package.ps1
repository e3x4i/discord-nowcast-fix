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
$version='2.1.0'
$dist = Join-Path $PSScriptRoot "dist/$version"
New-Item -ItemType Directory -Force -Path $dist | Out-Null
& $InnoCompiler "$PSScriptRoot/installer.iss"
if ($LASTEXITCODE) { throw 'Installer compilation failed.' }
foreach ($language in @('en','ru')) {
  $archive = Join-Path $dist "Discord-Nowcast-Fix-$version-$language-portable.zip"
  Add-Type -AssemblyName System.IO.Compression
  Add-Type -AssemblyName System.IO.Compression.FileSystem
  if(Test-Path -LiteralPath $archive){Remove-Item -LiteralPath $archive -Force}
  $base=(Resolve-Path -LiteralPath "$PSScriptRoot/build/Nowcast-$language").Path
  $zip=[IO.Compression.ZipFile]::Open($archive,[IO.Compression.ZipArchiveMode]::Create)
  try {
    $files=@(Get-Item -LiteralPath "$base/Nowcast.Fix.exe","$base/LICENSE","$base/language.txt")
    foreach($folder in @('assets','integrations','third-party','theme','locales')){$files+=Get-ChildItem -LiteralPath (Join-Path $base $folder) -File -Recurse}
    foreach($file in $files){$relative=$file.FullName.Substring($base.Length+1).Replace('\','/');[IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,$file.FullName,$relative,[IO.Compression.CompressionLevel]::Optimal)|Out-Null}
  } finally {$zip.Dispose()}
}
$source=Join-Path $dist "Discord-Nowcast-Fix-$version-source.zip"
& git -C $PSScriptRoot archive --format=zip -o $source HEAD
if($LASTEXITCODE){throw 'Source archive failed.'}
$hashes = Get-ChildItem -LiteralPath $dist -File | Where-Object Extension -in '.exe','.zip' | Sort-Object Name | ForEach-Object { (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant() + '  ' + $_.Name }
[IO.File]::WriteAllLines((Join-Path $dist 'SHA256SUMS.txt'), $hashes)
