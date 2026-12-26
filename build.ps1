param([ValidateSet('en','ru')][string]$Language = 'en', [ValidatePattern('^[A-Za-z0-9_-]+$')][string]$OutputName = '')
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$framework = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319'
$references = @('System.dll','System.Core.dll','System.Drawing.dll','System.Windows.Forms.dll','System.Net.Http.dll','System.Web.Extensions.dll','System.Security.dll','System.IO.Compression.dll','System.IO.Compression.FileSystem.dll','System.Runtime.dll','System.Runtime.WindowsRuntime.dll','System.Xaml.dll','Microsoft.CSharp.dll') | ForEach-Object { '-r:' + (Join-Path $framework $_) }
$references += @('WindowsBase.dll','PresentationCore.dll','PresentationFramework.dll','UIAutomationClient.dll','UIAutomationTypes.dll') | ForEach-Object { '-r:' + (Join-Path $framework ('WPF/' + $_)) }
$files = Get-ChildItem -LiteralPath (Join-Path $root 'src') -Filter '*.cs' -Recurse | ForEach-Object FullName
$out = Join-Path $root ('build/' + $(if ($OutputName) { $OutputName } else { "Nowcast-$Language" }))
New-Item -ItemType Directory -Force -Path $out | Out-Null
& (Join-Path $framework 'csc.exe') -nologo -target:winexe -unsafe -optimize+ -codepage:65001 "-out:$out/Nowcast.Fix.exe" "-win32icon:$root/src/app.ico" "-win32manifest:$root/src/app.manifest" @references @files
if ($LASTEXITCODE) { throw "C# build failed with $LASTEXITCODE" }
foreach ($folder in @('assets','integrations','third-party','theme','locales')) { Copy-Item -LiteralPath (Join-Path $root $folder) -Destination $out -Recurse -Force }
Copy-Item -LiteralPath "$root/LICENSE" -Destination $out
[IO.File]::WriteAllText((Join-Path $out 'language.txt'), $Language)
Write-Output "Built $out"
