; S50 Gaming Center - the Setup (Inno Setup 6). Built by source\release.ps1, which passes /DVersion=x.y.z
; The app updates itself by downloading the next Setup and running it with /SILENT (progress window, no questions).
#ifndef Version
  #error pass /DVersion=x.y.z
#endif
#define Exe "S50 Gaming Center.exe"

[Setup]
AppId={{7E0B8B52-5C1D-4F7B-9B0E-5A50C3D7F150}
AppName=S50 Gaming Center
AppVersion={#Version}
AppPublisher=S50x
AppPublisherURL=https://github.com/S50x/S50-Gaming-Center
VersionInfoVersion={#Version}
DefaultDirName={autopf}\S50 Gaming Center
DisableProgramGroupPage=yes
; always Program Files: S50 starts elevated without a prompt, so its folder must not be writable by normal programs
DisableDirPage=yes
UsePreviousAppDir=no
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.22000
OutputDir=..\release
OutputBaseFilename=S50.Gaming.Center.Setup.{#Version}
SetupIconFile=..\app\s50.ico
UninstallDisplayIcon={app}\{#Exe}
UninstallDisplayName=S50 Gaming Center
WizardStyle=modern
Compression=lzma2
SolidCompression=yes
CloseApplications=no
ShowLanguageDialog=auto

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "ar"; MessagesFile: "compiler:Languages\Arabic.isl"

[CustomMessages]
en.StillOpen=S50 Gaming Center is still open. Close it from its icon next to the clock, then try again.
ar.StillOpen=برنامج S50 لا يزال مفتوحًا. أغلقه من أيقونته بجانب الساعة ثم حاول مرة أخرى.

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[InstallDelete]
; files a newer version no longer has must not stay behind
Type: filesandordirs; Name: "{app}\app"

[Files]
Source: "..\{#Exe}"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\Microsoft.Web.WebView2.Core.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\Microsoft.Web.WebView2.WinForms.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\WebView2Loader.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\README.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\THIRD-PARTY.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\app\*"; DestDir: "{app}\app"; Flags: ignoreversion recursesubdirs

[Icons]
Name: "{autoprograms}\S50 Gaming Center"; Filename: "{app}\{#Exe}"
Name: "{autodesktop}\S50 Gaming Center"; Filename: "{app}\{#Exe}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#Exe}"; Description: "{cm:LaunchProgram,S50 Gaming Center}"; Flags: nowait postinstall

[UninstallDelete]
Type: filesandordirs; Name: "{app}\update"

[UninstallRun]
Filename: "{sys}\schtasks.exe"; Parameters: "/Delete /TN ""S50GamingCenter\Launch"" /F"; Flags: runhidden; RunOnceId: "DelLaunch"
Filename: "{sys}\schtasks.exe"; Parameters: "/Delete /TN ""S50GamingCenter\Startup"" /F"; Flags: runhidden; RunOnceId: "DelStartup"

[Code]
// S50 closes itself on this message (it gives the fans back to the BIOS first). Never killed.
function CloseS50(): Boolean;
var i: Integer;
begin
  if CheckForMutexes('S50GamingCenter.Single') then
  begin
    PostBroadcastMessage(RegisterWindowMessage('S50GamingCenter.Quit'), 0, 0);
    for i := 1 to 60 do
    begin
      if not CheckForMutexes('S50GamingCenter.Single') then Break;
      Sleep(500);
    end;
    Sleep(1000);
  end;
  Result := not CheckForMutexes('S50GamingCenter.Single');
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  if CloseS50() then Result := '' else Result := CustomMessage('StillOpen');
end;

function InitializeUninstall(): Boolean;
begin
  Result := CloseS50();
  if not Result then SuppressibleMsgBox(CustomMessage('StillOpen'), mbError, MB_OK, IDOK);
end;