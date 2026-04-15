#define MyAppName "Classroom Control Teacher"
#define MyAppVersion "1.0.0"
#define MyAppPublisher "Classroom Control"
#define MyAppExeName "Classroom-Control-Wpf-Net8.exe"
#define ReleaseDir "..\bin\Release\net8.0-windows10.0.19041.0"

[Setup]
AppId={{53F5D886-E8C9-49CE-B585-394D7A6BEBC0}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\ClassroomControlTeacher
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=no
OutputDir=..\dist
OutputBaseFilename=ClassroomControlTeacherSetup
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=admin
UninstallDisplayIcon={app}\{#MyAppExeName}

[Files]
Source: "{#ReleaseDir}\Classroom-Control-Wpf-Net8.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#ReleaseDir}\Classroom-Control-Wpf-Net8.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#ReleaseDir}\Classroom-Control-Wpf-Net8.deps.json"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#ReleaseDir}\Classroom-Control-Wpf-Net8.runtimeconfig.json"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#ReleaseDir}\Microsoft.Windows.SDK.NET.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#ReleaseDir}\WinRT.Runtime.dll"; DestDir: "{app}"; Flags: ignoreversion

[Dirs]
Name: "{app}\제출 파일"

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{commondesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Additional icons:"

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "Run Classroom Control Teacher"; Flags: postinstall skipifsilent nowait
