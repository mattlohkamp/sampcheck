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
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, int m, IntPtr w, IntPtr l);
    public static bool Click(string text) {
        bool done = false;
        EnumWindows((h, p) => { if (IsWindowVisible(h)) EnumChildWindows(h, (c, q) => { if (!done && IsWindowVisible(c) && Text(c).Replace("&", "") == text) done = PostMessage(c, 0xF5, IntPtr.Zero, IntPtr.Zero); return !done; }, p); return !done; }, IntPtr.Zero);
        return done;
    }
    public static string All() {
        var found = new List<string>();
        EnumWindows((h, p) => { if (IsWindowVisible(h)) { found.Add(Text(h)); EnumChildWindows(h, (c, q) => { if (IsWindowVisible(c)) found.Add(Text(c)); return true; }, p); } return true; }, IntPtr.Zero);
        return string.Join("|", found.ToArray()).Replace("&", "");
    }
}
'@
# Clicks through the installer. Each step is the text to wait for, then the button to press, if any.
function Test-Wizard($what, $steps) {
    Start-Process $setup '/NORESTART'
    foreach ($step in $steps) {
        $text, $button = $step
        for ($i = 0; $i -lt 60 -and -not ([Windows]::All()).Contains($text); $i++) { Start-Sleep -Milliseconds 250 }
        $seen = [Windows]::All()
        if (-not $seen.Contains($text)) { "windows: $seen" }
        Assert-That $seen.Contains($text) "${what}: shows '$text'"
        if ($button) { Start-Sleep -Milliseconds 700; Assert-That ([Windows]::Click($button)) "${what}: clicks '$button'" }
    }
    Get-Process | Where-Object { $_.Name -like 'SampCheck-*-setup*' } | Stop-Process -Force
    Start-Sleep 1
}
Test-Wizard 'update' @(@('Install in a new location', 'Update'), @('Select Additional Tasks', ''))
Test-Wizard 'new location' @(@('Update', 'Install in a new location'), @('Just me', 'Everyone on this PC'), @("$env:ProgramFiles\SampCheck", ''), @('Select Destination Location', ''))

# Upgrading in place keeps the folder and settings. Switching to all users leaves one copy, in Program Files.
Set-Content $roaming 'volume=17'
Install-App '/CURRENTUSER'
Assert-That ((Test-Path "$app\SampCheck.exe") -and (Get-Content $roaming) -eq 'volume=17') 'an update keeps the folder and settings'

# What the app's own updater does, with the app open: the same arguments as Updates.SetupArguments.
$old = Start-Process "$app\SampCheck.exe" -PassThru
for ($i = 0; $i -lt 60 -and -not $old.MainWindowTitle; $i++) { Start-Sleep -Milliseconds 250; $old.Refresh() }
$p = Start-Process $setup '/SILENT /SUPPRESSMSGBOXES /NORESTART /CHOICE=update /RELAUNCH=1 /CURRENTUSER' -PassThru
$null = $p.Handle
Assert-That $p.WaitForExit(60000) 'an update from inside the app finishes'      # -Wait would also wait for the app it opens
Assert-That ($p.ExitCode -eq 0) 'an update from inside the app succeeds'
Assert-That $old.WaitForExit(5000) 'it closes the running app'
for ($i = 0; $i -lt 60 -and -not ($new = Get-Process SampCheck -ErrorAction SilentlyContinue | Where-Object MainWindowTitle); $i++) { Start-Sleep -Milliseconds 250 }
Assert-That ($new -and $new.Path -eq "$app\SampCheck.exe") 'and opens the new one'
Start-Sleep 1
[void]$new.CloseMainWindow(); Assert-That $new.WaitForExit(10000) 'which closes normally'
Assert-That ((Get-Content $roaming) -contains 'volume=17') 'with the settings kept'
Set-Content $roaming 'volume=17'

Install-App '/ALLUSERS'
Assert-That (Test-Path "$env:ProgramFiles\SampCheck\SampCheck.exe") 'all users goes in Program Files'
Assert-That (-not (Test-Path "$app\SampCheck.exe") -and (Get-Content $roaming) -eq 'volume=17') 'the other copy is gone and the settings stay'
Install-App "/CURRENTUSER /DIR=`"$app`" /TASKS=explorermenu"
Assert-That (-not (Test-Path "$env:ProgramFiles\SampCheck\SampCheck.exe") -and (Test-Path $classes)) 'and the same the other way round'

$moved = "$env:LOCALAPPDATA\SampCheck moved"
Install-App "/CURRENTUSER /DIR=`"$moved`""
Assert-That ((Test-Path "$moved\SampCheck.exe") -and -not (Test-Path "$app\SampCheck.exe")) 'a new location replaces the old one'
Install-App "/CURRENTUSER"
Assert-That (Test-Path "$moved\SampCheck.exe") 'and is remembered'
$app = $moved

Start-Process "$app\unins000.exe" '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART' -Wait
for ($i = 0; $i -lt 40 -and (Test-Path "$app\SampCheck.exe"); $i++) { Start-Sleep -Milliseconds 250 }
Start-Sleep 1
Assert-That (-not (Test-Path "$app\SampCheck.exe") -and -not (Test-Path $menu)) 'uninstaller removes both'
Assert-That (-not (Test-Path $classes)) 'and the folder menu item'
