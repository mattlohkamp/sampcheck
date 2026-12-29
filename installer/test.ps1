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

$setup = (Get-Item "$dist\*-setup.exe").FullName
function Install-App($options) {
    $p = Start-Process $setup "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART $options" -PassThru -Wait
    Assert-That ($p.ExitCode -eq 0) "installs with $options"
}
Install-App '/CURRENTUSER /TASKS=explorermenu'
Assert-That ((Test-Path "$app\SampCheck.exe") -and (Test-Path $menu)) 'app and Start menu entry are there'
Assert-That ((Get-ItemProperty "$classes\command").'(default)' -eq "`"$app\SampCheck.exe`" `"%V\.`"") 'SampCheck Here is in the folder menu'
Invoke-App "$app\SampCheck.exe"
Assert-That (Test-Path $roaming) 'installed settings are in AppData'
Assert-That (-not (Test-Path "$app\settings.txt")) 'and not beside the exe'

# Upgrades must still ask, so open the real windows and read them.
Add-Type @'
using System; using System.Text; using System.Collections.Generic; using System.Runtime.InteropServices;
public static class Windows {
    delegate bool Each(IntPtr h, IntPtr p);
    [DllImport("user32.dll")] static extern bool EnumWindows(Each e, IntPtr p);
    [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr h, Each e, IntPtr p);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessageTimeout(IntPtr h, int m, IntPtr w, StringBuilder s, int flags, int ms, out IntPtr r);
    static string Text(IntPtr h) { var s = new StringBuilder(500); IntPtr r; SendMessageTimeout(h, 13, (IntPtr)500, s, 2, 500, out r); return s.ToString(); }
    public static string All() {
        var found = new List<string>();
        EnumWindows((h, p) => { if (IsWindowVisible(h)) { found.Add(Text(h)); EnumChildWindows(h, (c, q) => { if (IsWindowVisible(c)) found.Add(Text(c)); return true; }, p); } return true; }, IntPtr.Zero);
        return string.Join("|", found.ToArray());
    }
}
'@
function Assert-Asks($options, $text) {
    $p = Start-Process $setup $options -PassThru
    for ($i = 0; $i -lt 60 -and -not ([Windows]::All()).Contains($text); $i++) { Start-Sleep -Milliseconds 250 }
    $seen = [Windows]::All()
    taskkill /f /t /pid $p.Id | Out-Null
    if (-not $seen.Contains($text)) { "windows: $seen" }
    Assert-That $seen.Contains($text) "an upgrade shows '$text'"
}
Assert-Asks '' 'Select Setup Install Mode'
Assert-Asks '/CURRENTUSER' 'Select Destination Location'

# Upgrading in place keeps the folder and settings. Switching to all users leaves one copy, in Program Files.
Set-Content $roaming 'volume=17'
Install-App '/CURRENTUSER'
Assert-That ((Test-Path "$app\SampCheck.exe") -and (Get-Content $roaming) -eq 'volume=17') 'an upgrade keeps the folder and settings'
Install-App '/ALLUSERS'
Assert-That (Test-Path "$env:ProgramFiles\SampCheck\SampCheck.exe") 'all users goes in Program Files'
Assert-That (-not (Test-Path "$app\SampCheck.exe") -and (Get-Content $roaming) -eq 'volume=17') 'the other copy is gone and the settings stay'
Install-App "/CURRENTUSER /DIR=`"$app`" /TASKS=explorermenu"
Assert-That (-not (Test-Path "$env:ProgramFiles\SampCheck\SampCheck.exe") -and (Test-Path $classes)) 'and the same the other way round'

Start-Process "$app\unins000.exe" '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART' -Wait
for ($i = 0; $i -lt 40 -and (Test-Path "$app\SampCheck.exe"); $i++) { Start-Sleep -Milliseconds 250 }
Assert-That (-not (Test-Path "$app\SampCheck.exe") -and -not (Test-Path $menu)) 'uninstaller removes both'
Assert-That (-not (Test-Path $classes)) 'and the folder menu item'
