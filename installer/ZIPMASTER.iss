; ============================================================================
;  ZIPMASTER 1.0.0 — Inno Setup script
;  Build:  ISCC.exe installer\ZIPMASTER.iss   (after dotnet publish, see build\build.ps1)
; ============================================================================

#define MyAppName "ZIPMASTER"
#define MyAppVersion "1.0.0"
#define MyAppPublisher "ZIPMASTER Software"
#define MyAppExeName "ZIPMASTER.exe"
#define MyAppId "{{8F3C2A71-5D4B-4E9A-9C1F-2B7E6A1D4C90}"
#ifndef PublishDir
  #define PublishDir "..\artifacts\publish\win-x64"
#endif

[Setup]
AppId={#MyAppId}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppCopyright=Copyright (C) 2026 {#MyAppPublisher}
AppComments=File compression and archive management
VersionInfoVersion=1.0.0.0
VersionInfoCompany={#MyAppPublisher}
VersionInfoDescription={#MyAppName} Setup
VersionInfoProductName={#MyAppName}
VersionInfoProductVersion={#MyAppVersion}
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
LicenseFile=LICENSE.txt
OutputDir=..\artifacts\installer
OutputBaseFilename=ZIPMASTER_Setup
SetupIconFile=..\src\ZipMaster.App\Assets\ZIPMASTER.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
UninstallDisplayName={#MyAppName}
WizardStyle=modern
WizardImageFile=assets\WizardImage100.bmp,assets\WizardImage150.bmp,assets\WizardImage200.bmp
WizardSmallImageFile=assets\WizardSmall100.bmp,assets\WizardSmall150.bmp,assets\WizardSmall200.bmp
Compression=lzma2/max
SolidCompression=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
PrivilegesRequired=admin
PrivilegesRequiredOverridesAllowed=dialog
ChangesAssociations=yes
CloseApplications=yes
RestartApplications=no
AppMutex=ZIPMASTER.Running
UsedUserAreasWarning=no
ShowLanguageDialog=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Create a &desktop shortcut"; GroupDescription: "Shortcuts:"
Name: "contextmenu"; Description: "Add ZIPMASTER to the File Explorer &right-click menu"; GroupDescription: "Windows integration:"
Name: "sendto"; Description: "Add ""ZIPMASTER - Add to ZIP"" to the &Send to menu"; GroupDescription: "Windows integration:"
Name: "associate"; Description: "&Open archive files (.zip, .rar, .7z, .tar, .gz, .tgz, .bz2, .xz) with ZIPMASTER"; GroupDescription: "File associations (optional):"; Flags: unchecked

[Files]
Source: "{#PublishDir}\{#MyAppExeName}"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#PublishDir}\ZIPMASTER-Archive.ico"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#PublishDir}\Docs\*"; DestDir: "{app}\Docs"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "LICENSE.txt"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Comment: "Create, open and extract archives"
Name: "{autoprograms}\{#MyAppName} User Manual"; Filename: "{app}\Docs\ZIPMASTER User Manual.html"
Name: "{autoprograms}\Uninstall {#MyAppName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon
Name: "{usersendto}\ZIPMASTER - Add to ZIP"; Filename: "{app}\{#MyAppExeName}"; Parameters: "--add-to-zip"; IconFilename: "{app}\{#MyAppExeName}"; Tasks: sendto

[Registry]
; ---- App Paths: lets "ZIPMASTER" be started from the Run dialog --------------------------------
Root: HKA; Subkey: "Software\Microsoft\Windows\CurrentVersion\App Paths\{#MyAppExeName}"; ValueType: string; ValueName: ""; ValueData: "{app}\{#MyAppExeName}"; Flags: uninsdeletekey

; ---- Right-click menu for files: ZIPMASTER > ... -----------------------------------------------
Root: HKA; Subkey: "Software\Classes\*\shell\ZIPMASTER"; ValueType: string; ValueName: "MUIVerb"; ValueData: "ZIPMASTER"; Flags: uninsdeletekey; Tasks: contextmenu
Root: HKA; Subkey: "Software\Classes\*\shell\ZIPMASTER"; ValueType: string; ValueName: "Icon"; ValueData: """{app}\{#MyAppExeName}"",0"; Tasks: contextmenu
Root: HKA; Subkey: "Software\Classes\*\shell\ZIPMASTER"; ValueType: string; ValueName: "SubCommands"; ValueData: ""; Tasks: contextmenu
Root: HKA; Subkey: "Software\Classes\*\shell\ZIPMASTER\shell\01AddToZip"; ValueType: string; ValueName: "MUIVerb"; ValueData: "Add to ZIP (same name)"; Tasks: contextmenu
Root: HKA; Subkey: "Software\Classes\*\shell\ZIPMASTER\shell\01AddToZip\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#MyAppExeName}"" --add-to-zip ""%1"""; Tasks: contextmenu
Root: HKA; Subkey: "Software\Classes\*\shell\ZIPMASTER\shell\02Compress"; ValueType: string; ValueName: "MUIVerb"; ValueData: "Compress with ZIPMASTER..."; Tasks: contextmenu
Root: HKA; Subkey: "Software\Classes\*\shell\ZIPMASTER\shell\02Compress\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#MyAppExeName}"" --compress ""%1"""; Tasks: contextmenu
Root: HKA; Subkey: "Software\Classes\*\shell\ZIPMASTER\shell\03CreateZip"; ValueType: string; ValueName: "MUIVerb"; ValueData: "Create ZIP Archive..."; Tasks: contextmenu
Root: HKA; Subkey: "Software\Classes\*\shell\ZIPMASTER\shell\03CreateZip\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#MyAppExeName}"" --create ""%1"""; Tasks: contextmenu
Root: HKA; Subkey: "Software\Classes\*\shell\ZIPMASTER\shell\04ExtractHere"; ValueType: string; ValueName: "MUIVerb"; ValueData: "Extract Here"; Tasks: contextmenu
Root: HKA; Subkey: "Software\Classes\*\shell\ZIPMASTER\shell\04ExtractHere"; ValueType: string; ValueName: "AppliesTo"; ValueData: "System.FileName:""*.zip"" OR System.FileName:""*.rar"" OR System.FileName:""*.7z"" OR System.FileName:""*.tar"" OR System.FileName:""*.gz"" OR System.FileName:""*.tgz"" OR System.FileName:""*.bz2"" OR System.FileName:""*.xz"""; Tasks: contextmenu
Root: HKA; Subkey: "Software\Classes\*\shell\ZIPMASTER\shell\04ExtractHere"; ValueType: dword; ValueName: "CommandFlags"; ValueData: "$20"; Tasks: contextmenu
Root: HKA; Subkey: "Software\Classes\*\shell\ZIPMASTER\shell\04ExtractHere\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#MyAppExeName}"" --extract-here ""%1"""; Tasks: contextmenu
Root: HKA; Subkey: "Software\Classes\*\shell\ZIPMASTER\shell\05ExtractFolder"; ValueType: string; ValueName: "MUIVerb"; ValueData: "Extract to New Folder"; Tasks: contextmenu
Root: HKA; Subkey: "Software\Classes\*\shell\ZIPMASTER\shell\05ExtractFolder"; ValueType: string; ValueName: "AppliesTo"; ValueData: "System.FileName:""*.zip"" OR System.FileName:""*.rar"" OR System.FileName:""*.7z"" OR System.FileName:""*.tar"" OR System.FileName:""*.gz"" OR System.FileName:""*.tgz"" OR System.FileName:""*.bz2"" OR System.FileName:""*.xz"""; Tasks: contextmenu
Root: HKA; Subkey: "Software\Classes\*\shell\ZIPMASTER\shell\05ExtractFolder\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#MyAppExeName}"" --extract-folder ""%1"""; Tasks: contextmenu
Root: HKA; Subkey: "Software\Classes\*\shell\ZIPMASTER\shell\06Open"; ValueType: string; ValueName: "MUIVerb"; ValueData: "Open with ZIPMASTER"; Tasks: contextmenu
Root: HKA; Subkey: "Software\Classes\*\shell\ZIPMASTER\shell\06Open"; ValueType: string; ValueName: "AppliesTo"; ValueData: "System.FileName:""*.zip"" OR System.FileName:""*.rar"" OR System.FileName:""*.7z"" OR System.FileName:""*.tar"" OR System.FileName:""*.gz"" OR System.FileName:""*.tgz"" OR System.FileName:""*.bz2"" OR System.FileName:""*.xz"""; Tasks: contextmenu
Root: HKA; Subkey: "Software\Classes\*\shell\ZIPMASTER\shell\06Open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#MyAppExeName}"" --open ""%1"""; Tasks: contextmenu
Root: HKA; Subkey: "Software\Classes\*\shell\ZIPMASTER\shell\07Test"; ValueType: string; ValueName: "MUIVerb"; ValueData: "Test Archive"; Tasks: contextmenu
Root: HKA; Subkey: "Software\Classes\*\shell\ZIPMASTER\shell\07Test"; ValueType: string; ValueName: "AppliesTo"; ValueData: "System.FileName:""*.zip"" OR System.FileName:""*.rar"" OR System.FileName:""*.7z"" OR System.FileName:""*.tar"" OR System.FileName:""*.gz"" OR System.FileName:""*.tgz"" OR System.FileName:""*.bz2"" OR System.FileName:""*.xz"""; Tasks: contextmenu
Root: HKA; Subkey: "Software\Classes\*\shell\ZIPMASTER\shell\07Test\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#MyAppExeName}"" --test ""%1"""; Tasks: contextmenu

; ---- Right-click menu for folders ---------------------------------------------------------------
Root: HKA; Subkey: "Software\Classes\Directory\shell\ZIPMASTER"; ValueType: string; ValueName: "MUIVerb"; ValueData: "ZIPMASTER"; Flags: uninsdeletekey; Tasks: contextmenu
Root: HKA; Subkey: "Software\Classes\Directory\shell\ZIPMASTER"; ValueType: string; ValueName: "Icon"; ValueData: """{app}\{#MyAppExeName}"",0"; Tasks: contextmenu
Root: HKA; Subkey: "Software\Classes\Directory\shell\ZIPMASTER"; ValueType: string; ValueName: "SubCommands"; ValueData: ""; Tasks: contextmenu
Root: HKA; Subkey: "Software\Classes\Directory\shell\ZIPMASTER\shell\01AddToZip"; ValueType: string; ValueName: "MUIVerb"; ValueData: "Add to ZIP (same name)"; Tasks: contextmenu
Root: HKA; Subkey: "Software\Classes\Directory\shell\ZIPMASTER\shell\01AddToZip\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#MyAppExeName}"" --add-to-zip ""%1"""; Tasks: contextmenu
Root: HKA; Subkey: "Software\Classes\Directory\shell\ZIPMASTER\shell\02Compress"; ValueType: string; ValueName: "MUIVerb"; ValueData: "Compress with ZIPMASTER..."; Tasks: contextmenu
Root: HKA; Subkey: "Software\Classes\Directory\shell\ZIPMASTER\shell\02Compress\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#MyAppExeName}"" --compress ""%1"""; Tasks: contextmenu
Root: HKA; Subkey: "Software\Classes\Directory\shell\ZIPMASTER\shell\03CreateZip"; ValueType: string; ValueName: "MUIVerb"; ValueData: "Create ZIP Archive..."; Tasks: contextmenu
Root: HKA; Subkey: "Software\Classes\Directory\shell\ZIPMASTER\shell\03CreateZip\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#MyAppExeName}"" --create ""%1"""; Tasks: contextmenu

; ---- ProgID and "Open with" registration (always; harmless, makes ZIPMASTER appear in Open with) -
Root: HKA; Subkey: "Software\Classes\ZIPMASTER.Archive"; ValueType: string; ValueName: ""; ValueData: "ZIPMASTER Archive"; Flags: uninsdeletekey
Root: HKA; Subkey: "Software\Classes\ZIPMASTER.Archive"; ValueType: string; ValueName: "FriendlyTypeName"; ValueData: "ZIPMASTER Archive"
Root: HKA; Subkey: "Software\Classes\ZIPMASTER.Archive\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: """{app}\ZIPMASTER-Archive.ico"""
Root: HKA; Subkey: "Software\Classes\ZIPMASTER.Archive\shell\open"; ValueType: string; ValueName: ""; ValueData: "Open with ZIPMASTER"
Root: HKA; Subkey: "Software\Classes\ZIPMASTER.Archive\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#MyAppExeName}"" ""%1"""
Root: HKA; Subkey: "Software\Classes\ZIPMASTER.Archive\shell\extract"; ValueType: string; ValueName: ""; ValueData: "Extract Here"
Root: HKA; Subkey: "Software\Classes\ZIPMASTER.Archive\shell\extract\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#MyAppExeName}"" --extract-here ""%1"""
Root: HKA; Subkey: "Software\Classes\.zip\OpenWithProgids"; ValueType: none; ValueName: "ZIPMASTER.Archive"; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\.rar\OpenWithProgids"; ValueType: none; ValueName: "ZIPMASTER.Archive"; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\.7z\OpenWithProgids"; ValueType: none; ValueName: "ZIPMASTER.Archive"; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\.tar\OpenWithProgids"; ValueType: none; ValueName: "ZIPMASTER.Archive"; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\.gz\OpenWithProgids"; ValueType: none; ValueName: "ZIPMASTER.Archive"; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\.tgz\OpenWithProgids"; ValueType: none; ValueName: "ZIPMASTER.Archive"; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\.bz2\OpenWithProgids"; ValueType: none; ValueName: "ZIPMASTER.Archive"; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\.xz\OpenWithProgids"; ValueType: none; ValueName: "ZIPMASTER.Archive"; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\Applications\{#MyAppExeName}"; ValueType: string; ValueName: "FriendlyAppName"; ValueData: "ZIPMASTER"; Flags: uninsdeletekey
Root: HKA; Subkey: "Software\Classes\Applications\{#MyAppExeName}\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#MyAppExeName}"" ""%1"""

; ---- Default Apps (Settings > Apps > Default apps) ------------------------------------------------
Root: HKA; Subkey: "Software\ZIPMASTER Software\ZIPMASTER\Capabilities"; ValueType: string; ValueName: "ApplicationName"; ValueData: "ZIPMASTER"; Flags: uninsdeletekey
Root: HKA; Subkey: "Software\ZIPMASTER Software\ZIPMASTER\Capabilities"; ValueType: string; ValueName: "ApplicationDescription"; ValueData: "Create, open and extract ZIP, RAR, 7Z and TAR archives."
Root: HKA; Subkey: "Software\ZIPMASTER Software\ZIPMASTER\Capabilities"; ValueType: string; ValueName: "ApplicationIcon"; ValueData: """{app}\{#MyAppExeName}"",0"
Root: HKA; Subkey: "Software\ZIPMASTER Software\ZIPMASTER\Capabilities\FileAssociations"; ValueType: string; ValueName: ".zip"; ValueData: "ZIPMASTER.Archive"
Root: HKA; Subkey: "Software\ZIPMASTER Software\ZIPMASTER\Capabilities\FileAssociations"; ValueType: string; ValueName: ".rar"; ValueData: "ZIPMASTER.Archive"
Root: HKA; Subkey: "Software\ZIPMASTER Software\ZIPMASTER\Capabilities\FileAssociations"; ValueType: string; ValueName: ".7z"; ValueData: "ZIPMASTER.Archive"
Root: HKA; Subkey: "Software\ZIPMASTER Software\ZIPMASTER\Capabilities\FileAssociations"; ValueType: string; ValueName: ".tar"; ValueData: "ZIPMASTER.Archive"
Root: HKA; Subkey: "Software\ZIPMASTER Software\ZIPMASTER\Capabilities\FileAssociations"; ValueType: string; ValueName: ".gz"; ValueData: "ZIPMASTER.Archive"
Root: HKA; Subkey: "Software\ZIPMASTER Software\ZIPMASTER\Capabilities\FileAssociations"; ValueType: string; ValueName: ".tgz"; ValueData: "ZIPMASTER.Archive"
Root: HKA; Subkey: "Software\ZIPMASTER Software\ZIPMASTER\Capabilities\FileAssociations"; ValueType: string; ValueName: ".bz2"; ValueData: "ZIPMASTER.Archive"
Root: HKA; Subkey: "Software\ZIPMASTER Software\ZIPMASTER\Capabilities\FileAssociations"; ValueType: string; ValueName: ".xz"; ValueData: "ZIPMASTER.Archive"
Root: HKA; Subkey: "Software\ZIPMASTER Software"; Flags: uninsdeletekeyifempty
Root: HKA; Subkey: "Software\RegisteredApplications"; ValueType: string; ValueName: "ZIPMASTER"; ValueData: "Software\ZIPMASTER Software\ZIPMASTER\Capabilities"; Flags: uninsdeletevalue

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "Launch {#MyAppName}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
; Removes the per-user Explorer integration that can be switched on in ZIPMASTER's Settings.
Filename: "{app}\{#MyAppExeName}"; Parameters: "--unregister-shell --quiet"; Flags: runhidden waituntilterminated; RunOnceId: "UnregisterShell"

[Code]
const
  ArchiveExtensions = '.zip,.rar,.7z,.tar,.gz,.tgz,.bz2,.xz';
  ProgId = 'ZIPMASTER.Archive';
  BackupValue = 'ZIPMASTER.Backup';

function NextExtension(var List: String): String;
var
  P: Integer;
begin
  P := Pos(',', List);
  if P = 0 then
  begin
    Result := List;
    List := '';
  end
  else
  begin
    Result := Copy(List, 1, P - 1);
    Delete(List, 1, P);
  end;
end;

{ Makes ZIPMASTER the default program for archive files (only when the user ticked the task).
  The previous default is remembered and restored on uninstall. }
procedure AssociateArchives();
var
  List, Ext, Key, Current: String;
begin
  List := ArchiveExtensions;
  while List <> '' do
  begin
    Ext := NextExtension(List);
    Key := 'Software\Classes\' + Ext;
    if RegQueryStringValue(HKA, Key, '', Current) and (Current <> '') and (Current <> ProgId) then
      RegWriteStringValue(HKA, Key, BackupValue, Current);
    RegWriteStringValue(HKA, Key, '', ProgId);
  end;
end;

procedure RestoreAssociations();
var
  List, Ext, Key, Current, Previous: String;
begin
  List := ArchiveExtensions;
  while List <> '' do
  begin
    Ext := NextExtension(List);
    Key := 'Software\Classes\' + Ext;
    if RegQueryStringValue(HKA, Key, '', Current) and (Current = ProgId) then
    begin
      if RegQueryStringValue(HKA, Key, BackupValue, Previous) and (Previous <> '') then
        RegWriteStringValue(HKA, Key, '', Previous)
      else
        RegDeleteValue(HKA, Key, '');
    end;
    RegDeleteValue(HKA, Key, BackupValue);
    RegDeleteKeyIfEmpty(HKA, Key + '\OpenWithProgids');
    RegDeleteKeyIfEmpty(HKA, Key);
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if (CurStep = ssPostInstall) and WizardIsTaskSelected('associate') then
    AssociateArchives();
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usPostUninstall then
    RestoreAssociations();
end;
