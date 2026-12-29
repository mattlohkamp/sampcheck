# Installs, runs and uninstalls SampCheck, and tries the standalone zip. Meant for GitHub's build machines, as it changes the PC it runs on.
$ErrorActionPreference = 'Stop'
$dist = Join-Path (Split-Path $PSScriptRoot) 'dist'
$app = "$env:LOCALAPPDATA\Programs\SampCheck"
$roaming = "$env:APPDATA\SampCheck\settings.txt"
$classes = 'HKCU:\Software\Classes\Directory\shell\SampCheck'
$menu = "$env:APPDATA\Microsoft\Windows\Start Menu\Programs\SampCheck.lnk"

function Assert-That($condition, $what) { if (-not $condition) { throw "FAILED: $what" }; "ok   $what" }
function Invoke-App($exe) {
    $p = Start-Process $exe -PassThru
    for ($i = 0; $i -lt 60 -and -not $p.HasExited -and -not $p.MainWindowTitle; $i++) { Start-Sleep -Milliseconds 250; $p.Refresh() }
    $state = if ($p.HasExited) { "exited with code $($p.ExitCode)" } else { "window title '$($p.MainWindowTitle)'" }
    Assert-That ($p.MainWindowTitle -eq 'SampCheck') "$exe opens ($state)"
    Start-Sleep 1
    [void]$p.CloseMainWindow()
    Assert-That $p.WaitForExit(10000) 'and closes'
}

$zip = Join-Path ([IO.Path]::GetTempPath()) 'SampCheck standalone'
Expand-Archive (Get-Item "$dist\*-standalone.zip") $zip -Force
$named = (Get-Item "$dist\*-standalone.zip").Name -replace '^SampCheck-(.+)-standalone\.zip$', '$1'
$inside = (Get-Item "$zip\SampCheck.exe").VersionInfo.ProductVersion
Assert-That ($inside -eq $named) "version is $named, in the file name and in the exe"
Invoke-App "$zip\SampCheck.exe"
Assert-That (Test-Path "$zip\settings.txt") 'standalone settings are beside the exe'
Assert-That (-not (Test-Path $roaming)) 'and not in AppData'

$p = Start-Process (Get-Item "$dist\*-setup.exe") '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /CURRENTUSER /TASKS=explorermenu' -PassThru -Wait
Assert-That ($p.ExitCode -eq 0) 'installer succeeds'
Assert-That ((Test-Path "$app\SampCheck.exe") -and (Test-Path $menu)) 'app and Start menu entry are there'
Assert-That ((Get-ItemProperty "$classes\command").'(default)' -eq "`"$app\SampCheck.exe`" `"%V\.`"") 'SampCheck Here is in the folder menu'
Invoke-App "$app\SampCheck.exe"
Assert-That (Test-Path $roaming) 'installed settings are in AppData'
Assert-That (-not (Test-Path "$app\settings.txt")) 'and not beside the exe'

Start-Process "$app\unins000.exe" '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART' -Wait
for ($i = 0; $i -lt 40 -and (Test-Path "$app\SampCheck.exe"); $i++) { Start-Sleep -Milliseconds 250 }
Assert-That (-not (Test-Path "$app\SampCheck.exe") -and -not (Test-Path $menu)) 'uninstaller removes both'
Assert-That (-not (Test-Path $classes)) 'and the folder menu item'
