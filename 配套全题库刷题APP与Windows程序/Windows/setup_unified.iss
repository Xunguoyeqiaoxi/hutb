#define AppName "HUTB期末复习"
#define AppVersion "1.0.0"
#define AppExe "HutbStudyPublic.exe"
[Setup]
AppId={{B0381F87-65A6-401B-A1D0-5099B1D1E4AC}
AppName={#AppName} Windows
AppVersion={#AppVersion}
AppPublisher=个人学习交流工具（非学校官方）
DefaultDirName={localappdata}\Programs\HutbStudyPublic
DefaultGroupName=HUTB期末复习
DisableProgramGroupPage=yes
OutputDir=..\release-simplified-final\installer
OutputBaseFilename=HutbStudy-Setup-1.0.0
SetupIconFile=assets\app.ico
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName={#AppName} Windows
Compression=lzma2/normal
SolidCompression=yes
WizardStyle=modern
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
UsePreviousAppDir=yes
CloseApplications=no
RestartApplications=no
CreateUninstallRegKey=yes
[Languages]
Name: "chinesesimp"; MessagesFile: "ChineseSimplified.isl"
[Tasks]
Name: "desktopicon"; Description: "创建桌面快捷方式"; GroupDescription: "附加选项："; Flags: unchecked
[Files]
Source: "..\release-simplified-final\publish\{#AppExe}"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\release-simplified-final\notices\*"; DestDir: "{app}\notices"; Flags: ignoreversion recursesubdirs
[Icons]
Name: "{group}\HUTB期末复习"; Filename: "{app}\{#AppExe}"; WorkingDir: "{app}"
Name: "{autodesktop}\HUTB期末复习-Windows"; Filename: "{app}\{#AppExe}"; WorkingDir: "{app}"; Tasks: desktopicon