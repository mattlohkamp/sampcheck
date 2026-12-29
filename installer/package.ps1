# Builds SampCheck, then writes the standalone zip and the installer to dist.
# The installer needs Inno Setup 6. Without it, only the zip is made.
param([string]$Tag)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$dist = Join-Path $root 'dist'

$found = Select-String -Path "$root\src\MainForm.cs" -Pattern 'AssemblyVersion\("(\d+\.\d+\.\d+)\.0"\)'
if (-not $found) { throw 'No version in src\MainForm.cs' }
$version = $found.Matches[0].Groups[1].Value
if (-not (Select-String -Path "$root\src\app.manifest" -SimpleMatch "version=`"$version.0`" name=`"SampCheck`"" -Quiet)) { throw 'The version in src\app.manifest differs from src\MainForm.cs' }
if ($Tag -and $Tag -ne "v$version") { throw "Tag $Tag does not match version $version" }

& "$root\build.cmd"
if ($LASTEXITCODE) { throw 'Build failed' }
New-Item -ItemType Directory -Force $dist | Out-Null

$work = Join-Path $dist 'zip'
New-Item -ItemType Directory -Force $work | Out-Null
Copy-Item "$root\SampCheck.exe" $work
Copy-Item "$root\LICENSE" "$work\LICENSE.txt"
Compress-Archive -Path "$work\*" -DestinationPath "$dist\SampCheck-$version-standalone.zip" -Force
Remove-Item -Recurse -Force $work

$iscc = @((Get-Command iscc -ErrorAction SilentlyContinue).Source, "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe", "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe") |
    Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
if ($iscc) {
    & $iscc /Qp "/DVersion=$version" "$PSScriptRoot\SampCheck.iss"
    if ($LASTEXITCODE) { throw 'Installer failed' }
}
else { Write-Warning 'Inno Setup 6 was not found, so there is no installer.' }
Get-ChildItem $dist | Format-Table Name, Length
