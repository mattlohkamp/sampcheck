; Inno Setup script. Run it through package.ps1, which passes the version.
#ifndef Version
  #error Run package.ps1 instead
#endif

[Setup]
AppId={{7D0E5A52-3C0B-4B57-9A54-2C6B1C7F9E13}
AppName=SampCheck
AppVersion={#Version}
AppVerName=SampCheck {#Version}
AppPublisher=Matt Lohkamp
AppPublisherURL=https://github.com/mattlohkamp/sampcheck
AppSupportURL=https://github.com/mattlohkamp/sampcheck/issues
VersionInfoVersion={#FileVersion}
DefaultDirName={autopf}\SampCheck
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
UsedUserAreasWarning=no
; Makes Explorer look again, or it can keep showing an old icon
ChangesAssociations=yes
PrivilegesRequiredOverridesAllowed=dialog commandline
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
UninstallDisplayIcon={app}\SampCheck.exe
WizardStyle=modern
SetupIconFile=..\src\SampCheck.ico
SolidCompression=yes
OutputDir=..\dist
OutputBaseFilename=SampCheck-{#Version}-setup

[Tasks]
Name: desktopicon; Description: "{cm:CreateDesktopIcon}"; Flags: unchecked
Name: explorermenu; Description: "Add ""SampCheck Here"" to the right-click menu for folders"; Flags: unchecked

[Files]
Source: "..\SampCheck.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\SampCheck"; Filename: "{app}\SampCheck.exe"
Name: "{autodesktop}\SampCheck"; Filename: "{app}\SampCheck.exe"; Tasks: desktopicon

[Registry]
; The same entries as src\ExplorerMenu.cs
Root: HKA; Subkey: "Software\Classes\Directory\shell\SampCheck"; ValueType: string; ValueData: "SampCheck Here"; Flags: uninsdeletekey; Tasks: explorermenu
Root: HKA; Subkey: "Software\Classes\Directory\shell\SampCheck"; ValueType: string; ValueName: "Icon"; ValueData: """{app}\SampCheck.exe"""; Tasks: explorermenu
Root: HKA; Subkey: "Software\Classes\Directory\shell\SampCheck\command"; ValueType: string; ValueData: """{app}\SampCheck.exe"" ""%V\."""; Tasks: explorermenu
Root: HKA; Subkey: "Software\Classes\Directory\Background\shell\SampCheck"; ValueType: string; ValueData: "SampCheck Here"; Flags: uninsdeletekey; Tasks: explorermenu
Root: HKA; Subkey: "Software\Classes\Directory\Background\shell\SampCheck"; ValueType: string; ValueName: "Icon"; ValueData: """{app}\SampCheck.exe"""; Tasks: explorermenu
Root: HKA; Subkey: "Software\Classes\Directory\Background\shell\SampCheck\command"; ValueType: string; ValueData: """{app}\SampCheck.exe"" ""%V\."""; Tasks: explorermenu
Root: HKA; Subkey: "Software\Classes\Drive\shell\SampCheck"; ValueType: string; ValueData: "SampCheck Here"; Flags: uninsdeletekey; Tasks: explorermenu
Root: HKA; Subkey: "Software\Classes\Drive\shell\SampCheck"; ValueType: string; ValueName: "Icon"; ValueData: """{app}\SampCheck.exe"""; Tasks: explorermenu
Root: HKA; Subkey: "Software\Classes\Drive\shell\SampCheck\command"; ValueType: string; ValueData: """{app}\SampCheck.exe"" ""%V\."""; Tasks: explorermenu
; Clean up if it was switched on inside the app instead
Root: HKCU; Subkey: "Software\Classes\Directory\shell\SampCheck"; Flags: dontcreatekey uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\Directory\Background\shell\SampCheck"; Flags: dontcreatekey uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\Drive\shell\SampCheck"; Flags: dontcreatekey uninsdeletekey

[Run]
Filename: "{app}\SampCheck.exe"; Description: "{cm:LaunchProgram,SampCheck}"; Flags: nowait postinstall skipifsilent
