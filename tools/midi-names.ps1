# Writes src\MidiList.cs: the music brands and their devices from the USB ID list, for better MIDI device names.
# Run it before a release, then look at what changed. From the repo folder:
#   powershell -ExecutionPolicy Bypass -File tools\midi-names.ps1
# Give it a file to use that one instead of downloading the list.
param([string]$From)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot

# Focusrite and Novation share a number, so a device that isn't listed gets neither name: that is what the ? is for.
$brands = [ordered]@{
    '0499' = 'Yamaha'; '0582' = 'Roland'; '0763' = 'M-Audio'; '07cf' = 'Casio'; '07fd' = 'MOTU'; '08e4' = 'Pioneer'; '0944' = 'Korg'; '09e8' = 'Akai'
    '0a3f' = 'Swissonic'; '0a4d' = 'Evolution'; '0a73' = 'Mackie'; '0a92' = 'ESI'; '0e41' = 'Line 6'; '0f54' = 'Kawai'; '0ffc' = 'Nord'
    '1235' = '?'; '12e6' = 'Waldorf'; '1397' = 'Behringer'; '13b2' = 'Alesis'; '15e4' = 'Numark'; '170b' = 'Swissonic'; '17a0' = 'Samson'; '17cc' = 'Native Instruments'
    '1935' = 'Elektron'; '194f' = 'PreSonus'; '1acc' = 'Midiplus'; '1c75' = 'Arturia'; '1d03' = 'iCON'; '2367' = 'Teenage Engineering'; '2573' = 'ESI'; '2662' = 'Moog'
    '2af4' = 'ROLI'; '4752' = 'Miditech'; '7104' = 'CME'; '9516' = 'Studiologic'
}
$skip = 'camera|exilim|digicam|cassiopeia|router|printer|speaker|CD-RW|DVD|watch|card reader|TV|tuner|webcam|DVB|cinergy|headset|microphone|DFU|loader|firmware|^fx-|^cw|^Steinberg|^USB[- ]|^Digital Piano$|unknown|prototype|\bhub\b|xbox|\bmic\b|GoMic|monitors|wireless|Power A|^Audio for|Video 2 PC'
$filler = '(^|\s+)(MIDI (Studio |Pad )?Controller( Unit)?|(Pad|Studio) Controller|Controller|MIDI Keyboard|Digital Keyboard|Keyboard/Music Synthesizer|Synthesizer|MIDI I/F|MIDI Interface|MIDI|WAVE|Driver)$'

if (-not $From) {
    [Net.ServicePointManager]::SecurityProtocol = 'Tls12'
    $From = Join-Path ([IO.Path]::GetTempPath()) 'usb.ids'
    Invoke-WebRequest 'https://raw.githubusercontent.com/usbids/usbids/master/usb.ids' -OutFile $From -UseBasicParsing
}
$lines = [IO.File]::ReadAllLines((Resolve-Path $From).Path)
if ($lines.Length -lt 10000) { throw 'That is not the whole list' }
$date = ($lines | Select-String '^# Version: (\S+)' | Select-Object -First 1).Matches[0].Groups[1].Value

$out = New-Object Collections.Generic.List[string]
$brand = $null; $found = 0; $devices = 0
foreach ($line in $lines) {
    if ($line -match '^([0-9a-f]{4})  ') {
        $brand = $brands[$Matches[1]]
        if ($brand) { $out.Add($Matches[1] + ' ' + $brand); $found++ }
    }
    elseif ($line -match '^\S') { $brand = $null }
    elseif ($brand -and $line -match '^\t([0-9a-f]{4})  (.+)$') {
        $id = $Matches[1]; $name = $Matches[2].Trim()
        if ($name -match $skip) { continue }
        $name = ($name -split ' / ')[-1]
        if ($brand -ne '?') { $name = $name -replace ('^' + [regex]::Escape($brand) + '( Corp\.)? |^M Audio '), '' }
        $name = $name -replace '\s*[\(\[][^\)\]]*[\)\]]$', ''
        do { $was = $name; $name = $name -replace $filler, '' } while ($name -ne $was)
        if ($brand -eq '?' -and $name) {
            if ($name -match 'Saffire|Scarlett|VRM|iTrack|Forte|Clarett') { $name = 'Focusrite|' + ($name -replace '^Focusrite ', '') } else { $name = 'Novation|' + $name }
        }
        if ($name.Length -lt 2 -or $name -match '["\\]|[^\x20-\x7e]') { continue }
        $out.Add(' ' + $id + ' ' + $name); $devices++
    }
}
if ($found -ne $brands.Count) { throw "Only $found of $($brands.Count) brands are in the list" }

$text = @(
    '// Written by tools\midi-names.ps1. Change that instead of this.'
    "// From the USB ID list, version $date, kept by its volunteers at http://www.linux-usb.org/usb-ids.html under the 3-clause BSD license or the GPL."
    'namespace SampCheck'
    '{'
    '    static class MidiList'
    '    {'
    '        // A brand with its number, then its devices with theirs.'
    '        public const string Text = @"'
) + $out + @('";', '    }', '}', '')
[IO.File]::WriteAllText("$root\src\MidiList.cs", ($text -join "`r`n"))
"$found brands and $devices devices, from version $date"
