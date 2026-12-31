; NEW V1.0 RC1. Build-Setup.ps1 produces the allowlist from the verified Windows tree.
#include "package-info.isi"

[Setup]
AppId={#Identity}
AppName=VR Racing
AppVersion=1.0 RC1
AppVerName=VR Racing 1.0 RC1
AppPublisher=VR Racing
VersionInfoDescription=VR Racing 1.0 RC1
VersionInfoVersion=1.0.0.1
VersionInfoProductVersion=1.0.0.1
VersionInfoTextVersion=1.0 RC1
PrivilegesRequired=lowest
SetupArchitecture=x64
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
DefaultDirName={localappdata}\Programs\VR Racing
DisableDirPage=no
DisableProgramGroupPage=yes
DisableWelcomePage=no
DirExistsWarning=no
CreateUninstallRegKey=yes
UninstallDisplayName=VR Racing 1.0 RC1
UninstallDisplayIcon={app}\VRRacing.exe
UninstallFilesDir={app}\Maintenance
UninstallLogMode=append
OutputDir={#OutputFolder}
OutputBaseFilename={#PackageName}
WizardStyle=modern
Compression=lzma2/fast
SolidCompression=no
CloseApplications=no
RestartApplications=no
ChangesEnvironment=no
UsePreviousAppDir=yes
UsePreviousTasks=yes
SetupMutex={#Identity}_setup


[Languages]
Name: "zh"; MessagesFile: "compiler:Languages\ChineseSimplified.isl"

[Messages]
WelcomeLabel1=欢迎安装 VR Racing 1.0 RC1
WelcomeLabel2=从港湾出发，穿越山路、石林和海底，在云端决出胜负。%n%n本程序只为当前 Windows 用户安装。请选择空目录或本安装程序已登记的目录。安装、更新和卸载均保留游戏存档与用户设置。%n%n继续前请退出正在运行的游戏。
FinishedHeadingLabel=VR Racing 已准备就绪
FinishedLabelNoIcons=安装完成。可从安装文件夹运行 VRRacing.exe，随包附有快速上手指南。
ConfirmUninstall=确定卸载 %1？%n%n会保留车手档案、游戏设置、回放和其他个人文件。请先退出游戏。

[Tasks]
Name: desktopicon; Description: "在桌面创建快捷方式"; GroupDescription: "快捷方式"
Name: startmenuicon; Description: "在开始菜单创建快捷方式"; GroupDescription: "快捷方式"

[Files]
#include "payload.isi"
Source: "VRRacing.files"; DestDir: "{app}\Maintenance"; Flags: ignoreversion

[Registry]
Root: HKCU; Subkey: "{#StateKey}"; ValueType: string; ValueName: "Directory"; ValueData: "{app}"; Flags: uninsdeletevalue uninsdeletekeyifempty
Root: HKCU; Subkey: "{#StateKey}"; ValueType: string; ValueName: "Digest"; ValueData: "{#ListHash}"; Flags: uninsdeletevalue uninsdeletekeyifempty

[Icons]
Name: "{#DeskLink}"; Filename: "{app}\VRRacing.exe"; WorkingDir: "{app}"; Tasks: desktopicon; Flags: uninsneveruninstall; Check: CanCreateLink('{#DeskLink}'); AfterInstall: RememberLink('{#DeskLink}', 'DesktopHash')
Name: "{#StartLink}"; Filename: "{app}\VRRacing.exe"; WorkingDir: "{app}"; Tasks: startmenuicon; Flags: uninsneveruninstall; Check: CanCreateLink('{#StartLink}'); AfterInstall: RememberLink('{#StartLink}', 'StartHash')

[Run]
Filename: "{app}\VRRacing.exe"; WorkingDir: "{app}"; Description: "启动 VR Racing"; Flags: postinstall nowait skipifsilent unchecked
Filename: "{app}\快速上手.txt"; Description: "阅读快速上手指南"; Flags: postinstall shellexec nowait skipifsilent unchecked

[Code]
const
  AttrReparse = $400;
  ManifestRelative = 'Maintenance\VRRacing.files';
  StateKey = '{#StateKey}';
  ShellKey = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{#Identity}_is1';

var
  Target, Alert: String;
  Existing, Removing: Boolean;

function Attributes(const Filename: String): Integer;
  external 'GetFileAttributesW@kernel32.dll stdcall';

function PlainPath(P: String): Boolean;
var
  A: Integer;
  D: String;
begin
  Result := False;
  if (Length(P) < 4) or (Copy(P,2,2) <> ':\') or (Length(P) > 246) then exit;
  while Length(P) > 3 do begin
    A := Attributes(P);
    if (A <> -1) and ((A and AttrReparse) <> 0) then exit;
    D := ExtractFileDir(P);
    if Length(D) >= Length(P) then exit;
    P := D;
  end;
  Result := True;
end;

function EmptyFolder(const Root: String): Boolean;
var
  Rec: TFindRec;
begin
  Result := True;
  if FindFirst(AddBackslash(Root) + '*',Rec) then begin
    try
      repeat
        if (Rec.Name <> '.') and (Rec.Name <> '..') then begin
          Result := False;
          exit;
        end;
      until not FindNext(Rec);
    finally
      FindClose(Rec);
    end;
  end;
end;

function CanCreateLink(Name: String): Boolean;
begin
  #ifndef Fixture
  if WizardSilent then begin Result := False; exit; end;
  #endif
  Result := not FileOrDirExists(ExpandConstant(Name)+'.lnk');
end;

procedure RememberLink(Name, Key: String);
var
  P: String;
begin
  P := ExpandConstant(Name)+'.lnk';
  try
    if PlainPath(P) and FileExists(P) then
      RegWriteStringValue(HKCU,StateKey,Key,GetSHA256OfFile(P));
  except
    Log('Unable to fingerprint shortcut. It will be retained.');
  end;
end;

procedure RemoveOwnLink(Name, Key: String);
var
  P, Expected: String;
begin
  if not RegQueryStringValue(HKCU,StateKey,Key,Expected) then exit;
  P := ExpandConstant(Name)+'.lnk';
  try
    if PlainPath(P) and FileExists(P) then
      if CompareText(Expected,GetSHA256OfFile(P))=0 then DeleteFile(P);
  except
    Log('Retained inaccessible shortcut.');
  end;
  RegDeleteValue(HKCU,StateKey,Key);
end;

function RegisteredHere(const Root: String): Boolean;
var
  Folder, Expected, ListFile: String;
begin
  Result := False;
  ListFile := AddBackslash(Root) + ManifestRelative;
  if not (PlainPath(ListFile) and FileExists(ListFile)) then exit;
  if not RegQueryStringValue(HKCU, StateKey, 'Directory', Folder) then exit;
  if CompareText(RemoveBackslashUnlessRoot(Folder), Root) <> 0 then exit;
  if not RegQueryStringValue(HKCU, StateKey, 'Digest', Expected) then exit;
  Result := (Length(Expected)=64) and (CompareText(Expected, GetSHA256OfFile(ListFile))=0);
end;

procedure InspectFile(const Relative, Expected: String);
var
  Filename, Old, Actual: String;
begin
  if Alert <> '' then exit;
  Filename := AddBackslash(Target) + Relative;
  if not PlainPath(Filename) or DirExists(Filename) then begin
    if not Removing then Alert := '请改用较短的本地目录，避免链接、联接或同名目录。' + #13#10 + Relative;
    exit;
  end;
  if not FileExists(Filename) then exit;
  try
    Actual := GetSHA256OfFile(Filename);
    if Removing then begin
      if CompareText(Expected,Actual) = 0 then begin
        if not DeleteFile(Filename) then
          Log('Retained busy game file: ' + Relative);
      end else
        Log('Retained modified game file: ' + Relative);
    end else begin
      Old := '';
      if Existing then Old := GetIniString('Payload',Relative,'',AddBackslash(Target) + ManifestRelative);
      if (Length(Old) <> 64) or (CompareText(Old,Actual) <> 0) then
        Alert := '该文件已修改或不属于原安装。请先另存文件再重试。' + #13#10 + Relative;
    end;
  except
    if Removing then Log('Retained inaccessible file: ' + Relative)
    else Alert := '文件无法读取，请先退出游戏并检查权限。' + #13#10 + Relative;
  end;
end;

procedure InspectPayload;
begin
  #include "inventory.isi"
end;

procedure EmptyChild(const Relative: String);
var
  Folder: String;
begin
  Folder := AddBackslash(Target) + Relative;
  if PlainPath(Folder) and DirExists(Folder) then RemoveDir(Folder);
end;

procedure DiscardEmpty;
begin
  #include "folders.isi"
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := '无法验证安装目录。';
  Target := RemoveBackslashUnlessRoot(ExpandFileName(WizardDirValue));
  if not PlainPath(Target) or not PlainPath(AddBackslash(Target)+ManifestRelative) or FileExists(Target) then begin
    Result := '请选择本地磁盘上的独立文件夹，不支持磁盘根目录、符号链接或目录联接。';
    exit;
  end;
  Existing := RegisteredHere(Target);
  if not Existing then begin
    if RegKeyExists(HKCU,StateKey) or RegKeyExists(HKCU,ShellKey) then begin
      Result := '另一处安装仍在登记中。请选择原安装目录或先通过 Windows 卸载，再更换安装位置。';
      exit;
    end;
    if DirExists(Target) and not EmptyFolder(Target) then begin
      Result := '请选择一个空文件夹，避免现有文件被覆盖。';
      exit;
    end;
  end;
  Alert := '';
  Removing := False;
  InspectPayload;
  Result := Alert;
end;

function InitializeUninstall: Boolean;
begin
  Target := RemoveBackslashUnlessRoot(ExpandFileName(ExpandConstant('{app}')));
  Result := RegisteredHere(Target);
  if not Result then SuppressibleMsgBox('安装清单和注册路径不匹配，已停止卸载。',mbError,MB_OK,IDOK);
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usUninstall then begin
    Removing := True;
    Alert := '';
    InspectPayload;
    DiscardEmpty;
    RemoveOwnLink('{#DeskLink}', 'DesktopHash');
    RemoveOwnLink('{#StartLink}', 'StartHash');
  end;
end;
