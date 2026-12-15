; Per-user installer for Tin. No administrator rights are needed or requested.
; Build:  iscc /DAppVersion=1.0.0 /DArch=x64 /DSourceDir=..\artifacts\publish\x64 installer\Tin.iss

#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif
#ifndef Arch
  #define Arch "x64"
#endif
#ifndef SourceDir
  #define SourceDir "..\artifacts\publish\" + Arch
#endif

[Setup]
AppId={{6D0B3A52-7C0E-4E0B-9A55-2F1B7C3E91A4}
AppName=Tin
AppVersion={#AppVersion}
AppVerName=Tin {#AppVersion}
AppPublisher=Tin
DefaultDirName={localappdata}\Programs\Tin
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableReadyPage=yes
PrivilegesRequired=lowest
OutputDir=..\artifacts\installer
OutputBaseFilename=Tin-{#AppVersion}-{#Arch}-setup
SetupIconFile=..\src\Tin.App\Assets\Tin.ico
UninstallDisplayIcon={app}\Tin.exe
UninstallDisplayName=Tin
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=no
#if Arch == "arm64"
ArchitecturesAllowed=arm64
ArchitecturesInstallIn64BitMode=arm64
#else
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
#endif

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion

[Icons]
Name: "{userprograms}\Tin"; Filename: "{app}\Tin.exe"

[Registry]
; "Start Tin when I sign in" is written by the app itself; the uninstaller only removes it.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "Tin"; Flags: dontcreatekey uninsdeletevalue

[Run]
Filename: "{app}\Tin.exe"; Flags: nowait

[Code]
// Notes and settings live in %AppData%\Tin. Nothing here ever touches that folder,
// so uninstalling or upgrading leaves the user's notes in place.

procedure QuitRunningTin();
var
  ResultCode: Integer;
  Exe: String;
begin
  Exe := ExpandConstant('{app}\Tin.exe');
  if FileExists(Exe) then
  begin
    Exec(Exe, '--quit', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Sleep(1500);
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  QuitRunningTin();
  Result := '';
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usUninstall then QuitRunningTin();
end;
