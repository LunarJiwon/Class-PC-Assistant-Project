#define MyAppName "Classroom Control Student Agent"
#define MyAppVersion "1.0.0"
#define MyAppPublisher "Classroom Control"
#define MyAppExeName "CCS.exe"
#define MyServiceName "ClassroomControlStudent"
#define ReleaseDir "..\bin\Release\net8.0-windows10.0.19041.0"

[Setup]
AppId={{C2D0F5F6-6F41-4B40-AC34-2BC423117A2C}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\ClassroomControlStudent
DisableProgramGroupPage=yes
OutputDir=..\dist
OutputBaseFilename=ClassroomControlStudentSetup
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=admin
UninstallDisplayIcon={app}\{#MyAppExeName}

[Files]
Source: "{#ReleaseDir}\*"; DestDir: "{app}"; Excludes: "*.pdb"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\scripts\install-student-service.ps1"; DestDir: "{app}\scripts"; Flags: ignoreversion
Source: "..\scripts\uninstall-student-service.ps1"; DestDir: "{app}\scripts"; Flags: ignoreversion
Source: "..\scripts\harden-student-pc.ps1"; DestDir: "{app}\scripts"; Flags: ignoreversion
Source: "..\scripts\verify-uninstall-password.ps1"; DestDir: "{app}\scripts"; Flags: ignoreversion

[Run]
Filename: "{sys}\WindowsPowerShell\v1.0\powershell.exe"; \
    Parameters: "-NoProfile -ExecutionPolicy Bypass -File ""{app}\scripts\install-student-service.ps1"" -ExecutablePath ""{app}\{#MyAppExeName}"" -InstallDirectory ""{app}"" -ForceReinstall"; \
    StatusMsg: "Installing and starting the student service..."; \
    Flags: runhidden waituntilterminated

Filename: "{app}\{#MyAppExeName}"; \
    Parameters: "--configure-password"; \
    Description: "Set the shutdown password"; \
    StatusMsg: "Configuring the shutdown password..."; \
    Flags: skipifsilent waituntilterminated

Filename: "{app}\{#MyAppExeName}"; \
    Parameters: "--tray-only"; \
    Description: "Run student tray program"; \
    Flags: postinstall skipifsilent nowait

[UninstallRun]
Filename: "{sys}\WindowsPowerShell\v1.0\powershell.exe"; \
    Parameters: "-NoProfile -ExecutionPolicy Bypass -File ""{app}\scripts\uninstall-student-service.ps1"" -ServiceName ""{#MyServiceName}"""; \
    Flags: runhidden waituntilterminated; \
    RunOnceId: "StopAndDeleteClassroomControlStudentService"

[Code]
function InitializeUninstall(): Boolean;
var
  ResultCode: Integer;
begin
  if Exec(
    ExpandConstant('{sys}\WindowsPowerShell\v1.0\powershell.exe'),
    '-NoProfile -ExecutionPolicy Bypass -File "' + ExpandConstant('{app}\scripts\verify-uninstall-password.ps1') + '" -ExecutablePath "' + ExpandConstant('{app}\{#MyAppExeName}') + '"',
    '',
    SW_SHOW,
    ewWaitUntilTerminated,
    ResultCode) and (ResultCode = 0) then
  begin
    Result := True;
  end
  else
  begin
    MsgBox('Password is incorrect. Uninstall has been cancelled.', mbError, MB_OK);
  end;
end;

