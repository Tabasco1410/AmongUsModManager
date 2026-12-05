#pragma codepage 65001

#define MyAppName "AmongUsModManager"
#define MyAppExeName "AmongUsModManager.exe"
#define MyAppVersion GetStringFileInfo("payload\win-x64\AmongUsModManager.exe", "ProductVersion")
#define MyAppFileVersion GetVersionNumbersString("payload\win-x64\AmongUsModManager.exe")

[Setup]
AppId={#MyAppName}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher=Tabasco1410
AppPublisherURL=https://github.com/Tabasco1410/AmongUsModManager
AppSupportURL=https://github.com/Tabasco1410/AmongUsModManager/issues
AppUpdatesURL=https://github.com/Tabasco1410/AmongUsModManager/releases
LicenseFile=payload\LICENSE.txt
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
UninstallDisplayIcon={app}\{#MyAppExeName}
ArchitecturesAllowed=x86 x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=admin
CloseApplications=yes
RestartApplications=no
SetupIconFile=payload\icon.ico
OutputDir=output
OutputBaseFilename=AmongUsModManager_Setup-{#MyAppVersion}
VersionInfoVersion={#MyAppFileVersion}
VersionInfoProductVersion={#MyAppVersion}
VersionInfoCompany=Tabasco1410
VersionInfoDescription=AmongUsModManager Setup
VersionInfoProductName={#MyAppName}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "japanese"; MessagesFile: "compiler:Languages\Japanese.isl"

[CustomMessages]
english.CreateDesktopIcon=Create a desktop shortcut
english.AdditionalOptions=Additional options:
japanese.CreateDesktopIcon=デスクトップにショートカットを作成
japanese.AdditionalOptions=追加オプション:

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalOptions}"; Flags: unchecked

[Files]
Source: "payload\win-arm64\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs; Check: IsArm64
Source: "payload\win-x64\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs; Check: Is64BitInstallMode and not IsArm64
Source: "payload\win-x86\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs; Check: not Is64BitInstallMode
Source: "payload\LICENSE.txt"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#MyAppName}}"; Flags: postinstall nowait runasoriginaluser
