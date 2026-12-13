#ifndef AppVersion
  #define AppVersion "1.20.0"
#endif

#define AppExeName "AhBi_WimToolkit-v" + AppVersion + ".exe"

[Setup]
AppId={{E1A71D67-7B71-4F9A-B33C-1EBB607615AF}
AppName=AhBi_WimToolkit
AppVersion={#AppVersion}
VersionInfoVersion={#AppVersion}.0
VersionInfoProductVersion={#AppVersion}
AppVerName=AhBi_WimToolkit {#AppVersion}
AppPublisher=AhBiYout
VersionInfoCompany=AhBiYout
VersionInfoCopyright=Copyright (c) 2026 AhBiYout
VersionInfoProductName=AhBi_WimToolkit
AppPublisherURL=https://github.com/ahbiyout-all/AhBi_WimToolkit
AppSupportURL=https://github.com/ahbiyout-all/AhBi_WimToolkit/issues
AppUpdatesURL=https://github.com/ahbiyout-all/AhBi_WimToolkit/releases
DefaultDirName={autopf}\AhBi_WimToolkit
DefaultGroupName=AhBi_WimToolkit
UninstallDisplayName=AhBi_WimToolkit
UninstallDisplayIcon={app}\{#AppExeName}
OutputDir=..\dist\release
OutputBaseFilename=AhBi_WimToolkit-Setup-v{#AppVersion}
SetupIconFile=..\app.ico
PrivilegesRequired=admin
CloseApplications=yes
RestartApplications=no
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
ArchitecturesInstallIn64BitMode=x64compatible
Uninstallable=yes

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Additional shortcuts:"; Flags: unchecked

[Files]
Source: "..\dist\{#AppExeName}"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\THIRD-PARTY-NOTICES.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\wimlib\x64\wimlib-imagex.exe"; DestDir: "{app}\wimlib\x64"; Flags: ignoreversion
Source: "..\wimlib\x64\libwim-15.dll"; DestDir: "{app}\wimlib\x64"; Flags: ignoreversion
Source: "..\wimlib\x86\wimlib-imagex.exe"; DestDir: "{app}\wimlib\x86"; Flags: ignoreversion
Source: "..\wimlib\x86\libwim-15.dll"; DestDir: "{app}\wimlib\x86"; Flags: ignoreversion
Source: "..\wimlib\README.txt"; DestDir: "{app}\wimlib"; Flags: ignoreversion
Source: "..\wimlib\licenses\*"; DestDir: "{app}\wimlib\licenses"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\wimlib\source\wimlib-1.14.5.tar.gz"; DestDir: "{app}\wimlib\source"; Flags: ignoreversion

[Icons]
Name: "{group}\AhBi_WimToolkit"; Filename: "{app}\{#AppExeName}"
Name: "{autodesktop}\AhBi_WimToolkit"; Filename: "{app}\{#AppExeName}"; Tasks: desktopicon
Name: "{group}\Uninstall AhBi_WimToolkit"; Filename: "{uninstallexe}"

[Run]
Filename: "{app}\{#AppExeName}"; Description: "Launch AhBi_WimToolkit"; Flags: postinstall nowait skipifsilent runascurrentuser

[Code]
const
  AppUninstallKey = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{E1A71D67-7B71-4F9A-B33C-1EBB607615AF}_is1';

function FindExistingUninstallCommand(): string;
begin
  Result := '';
  if RegQueryStringValue(HKLM, AppUninstallKey, 'UninstallString', Result) then
    Exit;
  RegQueryStringValue(HKCU, AppUninstallKey, 'UninstallString', Result);
end;

function SplitUninstallCommand(const CommandLine: string; var ExePath, Parameters: string): Boolean;
var
  Value: string;
  QuotePosition: Integer;
  SpacePosition: Integer;
begin
  Value := Trim(CommandLine);
  ExePath := '';
  Parameters := '';
  Result := False;
  if Value = '' then
    Exit;

  if Copy(Value, 1, 1) = '"' then
  begin
    Delete(Value, 1, 1);
    QuotePosition := Pos('"', Value);
    if QuotePosition = 0 then
      Exit;
    ExePath := Copy(Value, 1, QuotePosition - 1);
    Parameters := Trim(Copy(Value, QuotePosition + 1, MaxInt));
  end
  else
  begin
    SpacePosition := Pos(' ', Value);
    if SpacePosition = 0 then
      ExePath := Value
    else
    begin
      ExePath := Copy(Value, 1, SpacePosition - 1);
      Parameters := Trim(Copy(Value, SpacePosition + 1, MaxInt));
    end;
  end;
  Result := ExePath <> '';
end;

function InitializeSetup(): Boolean;
var
  UninstallCommand: string;
  UninstallerPath: string;
  UninstallerParameters: string;
  ResultCode: Integer;
  Answer: Integer;
begin
  Result := True;
  UninstallCommand := FindExistingUninstallCommand();
  if UninstallCommand = '' then
    Exit;

  if WizardSilent then
    Answer := IDYES
  else
    Answer := MsgBox(
      'AhBi_WimToolkit is already installed. Replace the existing application files? User settings and logs will be kept.',
      mbConfirmation, MB_YESNO or MB_DEFBUTTON2);
  if Answer <> IDYES then
  begin
    Result := False;
    Exit;
  end;

  if not SplitUninstallCommand(UninstallCommand, UninstallerPath, UninstallerParameters) then
  begin
    MsgBox('The existing uninstaller command could not be read. Setup has stopped without changing files.',
      mbError, MB_OK);
    Result := False;
    Exit;
  end;

  if not Exec(UninstallerPath,
    Trim(UninstallerParameters + ' /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP-'),
    '', SW_HIDE, ewWaitUntilTerminated, ResultCode) or (ResultCode <> 0) then
  begin
    MsgBox('The existing installation could not be removed safely. Setup has stopped.',
      mbError, MB_OK);
    Result := False;
  end;
end;
