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
english.CreateStartMenuIcon=Create a Start Menu shortcut
english.AdditionalOptions=Additional options:
english.ArchitectureGroup=System architecture (see Settings > System > About):
english.ArchitecturePrompt=Choose the architecture to install:
english.ArchitectureArm64=ARM64
english.ArchitectureX64=x64
english.ArchitectureX86=x86 (32-bit)
english.UnsupportedArm64=ARM64 builds can only be installed on Windows ARM64.
english.UnsupportedX64=x64 builds require 64-bit Windows.
japanese.CreateDesktopIcon=デスクトップにショートカットを作成
japanese.CreateStartMenuIcon=スタートメニューにショートカットを作成
japanese.AdditionalOptions=追加オプション:
japanese.ArchitectureGroup=システム構成（設定 > システム > 詳細情報で確認できます）:
japanese.ArchitecturePrompt=インストールする形式を選択してください:
japanese.ArchitectureArm64=ARM64
japanese.ArchitectureX64=x64
japanese.ArchitectureX86=x86（32bit）
japanese.UnsupportedArm64=ARM64版はWindows ARM64でのみインストールできます。
japanese.UnsupportedX64=x64版のインストールには64bit版Windowsが必要です。

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalOptions}"; Flags: checkedonce
Name: "startmenuicon"; Description: "{cm:CreateStartMenuIcon}"; GroupDescription: "{cm:AdditionalOptions}"; Flags: checkedonce
Name: "arch_arm64"; Description: "{cm:ArchitectureArm64}"; GroupDescription: "{cm:ArchitectureGroup}"; Flags: exclusive unchecked
Name: "arch_x64"; Description: "{cm:ArchitectureX64}"; GroupDescription: "{cm:ArchitectureGroup}"; Flags: exclusive unchecked
Name: "arch_x86"; Description: "{cm:ArchitectureX86}"; GroupDescription: "{cm:ArchitectureGroup}"; Flags: exclusive unchecked

[Files]
Source: "payload\win-arm64\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs; Check: WizardIsTaskSelected('arch_arm64')
Source: "payload\win-x64\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs; Check: WizardIsTaskSelected('arch_x64')
Source: "payload\win-x86\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs; Check: WizardIsTaskSelected('arch_x86')
Source: "payload\LICENSE.txt"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; Tasks: startmenuicon
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#MyAppName}}"; Flags: postinstall nowait runasoriginaluser

[Code]
var
  ArchitectureTaskInitialized: Boolean;

procedure SelectArchitectureTask(const SelectedTask: String);
var
  I: Integer;
begin
  for I := 0 to WizardForm.TasksList.Items.Count - 1 do
    if (WizardForm.TasksList.Items[I] = ExpandConstant('{cm:ArchitectureArm64}')) or
       (WizardForm.TasksList.Items[I] = ExpandConstant('{cm:ArchitectureX64}')) or
       (WizardForm.TasksList.Items[I] = ExpandConstant('{cm:ArchitectureX86}')) then
      WizardForm.TasksList.Checked[I] :=
        WizardForm.TasksList.Items[I] = ExpandConstant(SelectedTask);
end;

procedure CurPageChanged(CurPageID: Integer);
begin
  if (CurPageID = wpSelectTasks) and not ArchitectureTaskInitialized then begin
    ArchitectureTaskInitialized := True;
    if IsArm64 then
      SelectArchitectureTask('{cm:ArchitectureArm64}')
    else if Is64BitInstallMode then
      SelectArchitectureTask('{cm:ArchitectureX64}')
    else
      SelectArchitectureTask('{cm:ArchitectureX86}');
  end;
end;

function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;
  if CurPageID = wpSelectTasks then begin
    if WizardIsTaskSelected('arch_arm64') and not IsArm64 then begin
      MsgBox(ExpandConstant('{cm:UnsupportedArm64}'), mbError, MB_OK);
      Result := False;
    end
    else if WizardIsTaskSelected('arch_x64') and not Is64BitInstallMode then begin
      MsgBox(ExpandConstant('{cm:UnsupportedX64}'), mbError, MB_OK);
      Result := False;
    end;
  end;
end;
