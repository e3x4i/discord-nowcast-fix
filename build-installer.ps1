param([string]$Compiler)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot

if (-not $Compiler) {
    $command = Get-Command ISCC.exe -ErrorAction SilentlyContinue
    if ($command) { $Compiler = $command.Source }
    else { $Compiler = Join-Path $env:ProgramFiles 'Inno Setup 6\ISCC.exe' }
    if (-not (Test-Path -LiteralPath $Compiler -PathType Leaf)) {
        $Compiler = Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Inno Setup 6\ISCC.exe'
    }
}
if (-not (Test-Path -LiteralPath $Compiler -PathType Leaf)) {
    throw 'Install Inno Setup 6 or pass -Compiler with the full path to ISCC.exe.'
}

$source = Get-Content -LiteralPath (Join-Path $root 'src\Program.cs') -Raw
$version = [regex]::Match($source, 'const string Version = "([^"]+)"').Groups[1].Value
if (-not $version) { throw 'Could not read the version from src\Program.cs.' }

& (Join-Path $root 'build.ps1')
& $Compiler "/DAppVersion=$version" (Join-Path $root 'installer.iss')
if ($LASTEXITCODE -ne 0) { throw "Inno Setup failed with exit code $LASTEXITCODE." }
