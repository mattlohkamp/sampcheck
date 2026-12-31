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
; The code at the end asks who it is for, so that it can offer an update first. A silent install is for this user unless /ALLUSERS is given.
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=commandline
UsePreviousPrivileges=no
DisableDirPage=no
UsedUserAreasWarning=no
; Makes Explorer look again, or it can keep showing an old icon
ChangesAssociations=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
UninstallDisplayIcon={app}\SampCheck.exe
WizardStyle=modern
SetupIconFile=..\src\SampCheck.ico
SolidCompression=yes
OutputDir=..\dist
OutputBaseFilename=SampCheck-{#Version}-setup

[Messages]
; The last page. An update from inside the app doesn't show it.
FinishedLabel=SampCheck is ready. Have fun digging through your samples!%n%nThanks to the people whose work the NES and SNES modes learned from:%n%nFamiTracker and Dn-FamiTracker%nNSFPlay%nThe NESdev, SNESdev and Super Famicom Development wikis
FinishedLabelNoIcons=SampCheck is ready. Have fun digging through your samples!%n%nThanks to the people whose work the NES and SNES modes learned from:%n%nFamiTracker and Dn-FamiTracker%nNSFPlay%nThe NESdev, SNESdev and Super Famicom Development wikis

[Tasks]
Name: desktopicon; Description: "{cm:CreateDesktopIcon}"; Flags: unchecked
Name: explorermenu; Description: "Add ""SampCheck Here"" to the right-click menu for folders"; Flags: unchecked

[Files]
Source: "..\SampCheck.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion
Source: "..\SampCheckSamples\*"; DestDir: "{app}\SampCheckSamples"; Flags: ignoreversion recursesubdirs skipifsourcedoesntexist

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
; The app's own updater asks for this
Filename: "{app}\SampCheck.exe"; Flags: nowait runasoriginaluser skipifnotsilent; Check: Relaunch

[Code]
const
  Key = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{7D0E5A52-3C0B-4B57-9A54-2C6B1C7F9E13}_is1';

var
  Choice: String;      // 'update', 'new', or empty if nothing was asked

// Inno's own ShellExec refuses to start Setup itself.
function ShellExecute(Window: HWND; Verb, FileName, Params, Dir: String; Show: Integer): THandle;
  external 'ShellExecuteW@shell32.dll stdcall';

function Given(Name: String): Boolean;
var
  I: Integer;
begin
  Result := False;
  for I := 1 to ParamCount do
    if CompareText(ParamStr(I), Name) = 0 then Result := True;
end;

function Who(Root: Integer): String;
begin
  if Root = HKCU then Result := 'just for you' else Result := 'for everyone';
end;

// The folder of a copy installed for everyone (HKLM64) or for this user (HKCU).
function FindCopy(Root: Integer; var Dir, Version: String): Boolean;
begin
  Result := RegQueryStringValue(Root, Key, 'InstallLocation', Dir);
  Dir := RemoveBackslashUnlessRoot(Dir);
  Result := Result and FileExists(AddBackslash(Dir) + 'SampCheck.exe');
  if not RegQueryStringValue(Root, Key, 'DisplayVersion', Version) then Version := '';
end;

function Relaunch: Boolean;
begin
  Result := ExpandConstant('{param:relaunch|0}') = '1';
end;

function InitializeSetup: Boolean;
var
  Dir, Version, Mode, Params: String;
  Root, I: Integer;
begin
  Result := True;
  Choice := ExpandConstant('{param:choice}');
  if WizardSilent or (Choice <> '') then Exit;

  Mode := '';
  if Given('/ALLUSERS') then Mode := '/ALLUSERS';
  if Given('/CURRENTUSER') then Mode := '/CURRENTUSER';

  Root := HKLM64;
  if not FindCopy(Root, Dir, Version) then Root := HKCU;
  Choice := 'new';
  if FindCopy(Root, Dir, Version) then
    case TaskDialogMsgBox('SampCheck is already installed',
      'Version ' + Version + ' is installed ' + Who(Root) + ', in:' + #13#10 + Dir + #13#10#13#10 + 'This is version {#Version}.',
      mbInformation, MB_YESNOCANCEL, ['&Update', 'Install in a &new location'], 0) of
      IDYES:
        begin
          Choice := 'update';
          if Root = HKCU then Mode := '/CURRENTUSER' else Mode := '/ALLUSERS';
        end;
      IDCANCEL: begin Result := False; Exit; end;
    end;

  if Mode = '' then
    case TaskDialogMsgBox('Who should be able to use SampCheck?', 'Installing for everyone puts it in Program Files, unless you pick another folder. It needs administrator rights.',
      mbInformation, MB_YESNOCANCEL, ['&Everyone on this PC', 'Just &me'], IDYES) of
      IDYES: Mode := '/ALLUSERS';
      IDNO: Mode := '/CURRENTUSER';
      IDCANCEL: begin Result := False; Exit; end;
    end;

  // Setup can't change who it is for once it is running, so start it again if need be.
  if (Mode = '/ALLUSERS') = IsAdminInstallMode then Exit;
  Result := False;
  Params := Mode + ' /CHOICE=' + Choice;
  for I := 1 to ParamCount do Params := Params + ' "' + ParamStr(I) + '"';
  if ShellExecute(0, 'open', ExpandConstant('{srcexe}'), Params, '', SW_SHOWNORMAL) <= 32 then
    MsgBox('Setup could not continue. Try running it again.', mbError, MB_OK);
end;

procedure InitializeWizard;
begin
  if Choice = 'new' then WizardForm.DirEdit.Text := ExpandConstant('{param:dir|{autopf}\SampCheck}');
end;

function ShouldSkipPage(PageID: Integer): Boolean;
begin
  Result := (PageID = wpSelectDir) and (Choice = 'update');
end;

// Offers to remove a copy that this install is not replacing. Returns what went wrong, if anything did.
// Any program can change what the registry says about a copy that is just for this user. So as administrator, Setup must never run that
// copy's uninstaller: it could be anything, and it would get administrator rights.
function RemoveCopy(Root: Integer): String;
var
  Dir, Version, Uninstaller: String;
  Same: Boolean;
  Code, I: Integer;
begin
  Result := '';
  if not FindCopy(Root, Dir, Version) then Exit;
  Same := (Root = HKCU) <> IsAdminInstallMode;
  if Same and (CompareText(Dir, RemoveBackslashUnlessRoot(WizardDirValue)) = 0) then Exit;
  if (Root = HKCU) and IsAdmin then
  begin
    if Same then
      Result := 'SampCheck is already installed just for you, in:' + #13#10 + Dir + #13#10#13#10 + 'To move it, run Setup again without "Run as administrator".'
    else
      SuppressibleMsgBox('There is another copy of SampCheck, installed just for you, in:' + #13#10 + Dir + #13#10#13#10 +
        'If you only want one, you can uninstall that copy in Windows Settings, under Apps.', mbInformation, MB_OK, IDOK);
    Exit;
  end;
  if not RegQueryStringValue(Root, Key, 'UninstallString', Uninstaller) then Exit;
  Uninstaller := RemoveQuotes(Uninstaller);
  if not FileExists(Uninstaller) then Exit;
  if SuppressibleMsgBox('There is another copy of SampCheck, installed ' + Who(Root) + ', in:' + #13#10 + Dir + #13#10#13#10 +
    'Remove it, so you only have one? Your settings are kept.', mbConfirmation, MB_YESNO, IDYES) <> IDYES then Exit;
  if not ShellExec('', Uninstaller, '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART', '', SW_SHOW, ewWaitUntilTerminated, Code) then
  begin
    Result := 'The other copy could not be removed. Try again, or keep both copies.';
    Exit;
  end;
  // The uninstaller finishes in a second process, and must be done before new files go in.
  for I := 1 to 120 do
    if FileExists(Uninstaller) then Sleep(250);
  if FileExists(Uninstaller) then Result := 'The other copy is still being removed. Wait a moment and try again.';
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := '';
  if Choice = 'update' then Exit;      // an update leaves any other copy alone
  Result := RemoveCopy(HKLM64);
  if Result = '' then Result := RemoveCopy(HKCU);
end;
