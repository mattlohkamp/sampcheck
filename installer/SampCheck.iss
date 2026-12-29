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
VersionInfoVersion={#Version}
DefaultDirName={autopf}\SampCheck
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog commandline
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
UninstallDisplayIcon={app}\SampCheck.exe
WizardStyle=modern
SolidCompression=yes
OutputDir=..\dist
OutputBaseFilename=SampCheck-{#Version}-setup

[Tasks]
Name: desktopicon; Description: "{cm:CreateDesktopIcon}"; Flags: unchecked

[Files]
Source: "..\SampCheck.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\SampCheck"; Filename: "{app}\SampCheck.exe"
Name: "{autodesktop}\SampCheck"; Filename: "{app}\SampCheck.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\SampCheck.exe"; Description: "{cm:LaunchProgram,SampCheck}"; Flags: nowait postinstall skipifsilent
