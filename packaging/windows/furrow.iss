; Per-user Furrow installer (Inno Setup 6). Built by scripts\windows\package-windows.cmd / package-windows.py:
;   ISCC /DVersion=0.5.0 /DAppDir=<repo>\dist\Furrow /O<repo>\dist packaging\windows\furrow.iss
; Relative paths below are relative to this file's folder.
;
; Command line used by the in-app updater:
;   Furrow-<v>-Setup.exe /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /RELAUNCH
; /RELAUNCH (Furrow's own switch) starts Furrow after a silent install; without it a
; silent install leaves Furrow closed. An interactive install always starts it.

#ifndef Version
  #error Pass the version: ISCC /DVersion=x.y.z
#endif
#ifndef AppDir
  #define AppDir "..\..\dist\Furrow"
#endif

[Setup]
; Furrow's own AppId (new for the fork, so it never upgrades or uninstalls a Silage install).
; Never change AppId: Windows and Setup recognise upgrades and the uninstall entry by it.
AppId={{419D3DAB-61B5-43E3-A4CC-D61DA767A5B6}
AppName=Furrow
AppVersion={#Version}
AppVerName=Furrow {#Version}
AppPublisher=Furrow
AppPublisherURL=https://github.com/minimalhandle/Furrow
AppSupportURL=https://github.com/minimalhandle/Furrow/issues
AppUpdatesURL=https://github.com/minimalhandle/Furrow/releases
PrivilegesRequired=lowest
DefaultDirName={localappdata}\Programs\Furrow
DisableWelcomePage=yes
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableReadyPage=yes
DisableFinishedPage=yes
CloseApplications=force
RestartApplications=no
UninstallDisplayName=Furrow
UninstallDisplayIcon={app}\furrow.exe
SetupIconFile=furrow.ico
OutputDir=..\..\dist
OutputBaseFilename=Furrow-{#Version}-Setup
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
Compression=lzma2
SolidCompression=yes

[InstallDelete]
; An upgrade replaces the app image whole, so files a newer build no longer ships don't linger.
Type: filesandordirs; Name: "{app}\app"
Type: filesandordirs; Name: "{app}\runtime"

Type: files; Name: "{app}\libmpv-2.dll"
Type: files; Name: "{app}\vulkan-1.dll"
Type: files; Name: "{app}\VulkanRT-License.txt"
Type: files; Name: "{app}\LICENSE-mpv-GPL.txt"
Type: files; Name: "{app}\Copyright-mpv.txt"

[Files]
Source: "{#AppDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
; Same AppUserModelID as the running app (WindowsChrome.APP_USER_MODEL_ID), so the taskbar groups them.
Name: "{userprograms}\Furrow"; Filename: "{app}\furrow.exe"; AppUserModelID: "dev.furrow.Furrow"
Name: "{userdesktop}\Furrow"; Filename: "{app}\furrow.exe"; AppUserModelID: "dev.furrow.Furrow"

[Registry]
; silo:// links (Watch Party invitations) open Furrow. Per-user, removed on uninstall.
Root: HKCU; Subkey: "Software\Classes\silo"; ValueType: string; ValueName: ""; ValueData: "URL:Silo link"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\silo"; ValueType: string; ValueName: "URL Protocol"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\silo\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: "{app}\furrow.exe,0"
Root: HKCU; Subkey: "Software\Classes\silo\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\furrow.exe"" ""%1"""

[Run]
Filename: "{app}\furrow.exe"; Description: "Start Furrow"; Flags: nowait postinstall; Check: ShouldStartFurrow

[Code]
var
  DeleteUserData: Boolean;

function RelaunchRequested: Boolean;
var
  I: Integer;
begin
  Result := False;
  for I := 1 to ParamCount do
    if CompareText(ParamStr(I), '/RELAUNCH') = 0 then
    begin
      Result := True;
      Exit;
    end;
end;

function ShouldStartFurrow: Boolean;
begin
  Result := (not WizardSilent) or RelaunchRequested;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  // Asked only in an interactive uninstall; the default button is No.
  if (CurUninstallStep = usUninstall) and not UninstallSilent then
    DeleteUserData := MsgBox('Also delete your Furrow settings and sign-in?',
      mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES;
  if (CurUninstallStep = usPostUninstall) and DeleteUserData then
  begin
    DelTree(ExpandConstant('{userappdata}\Furrow'), True, True, True);
    DelTree(ExpandConstant('{localappdata}\Furrow'), True, True, True);
  end;
end;
