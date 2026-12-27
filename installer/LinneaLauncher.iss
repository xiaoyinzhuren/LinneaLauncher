; Linnea Launcher installer script (Inno Setup 6)
#define MyAppName "莉奈娅启动器"
#define MyAppVersion "1.5.0"
#define MyAppPublisher "xiaoyinzhuren"
#define MyAppURL "https://github.com/xiaoyinzhuren/LinneaLauncher"
#define MyAppExeName "LinneaLauncher.exe"

[Setup]
AppId={{8E2F6C41-5B7D-4D2A-9C0E-3A7F1D9B5C24}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}
AppUpdatesURL={#MyAppURL}/releases
DefaultDirName={autopf}\LinneaLauncher
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\artifacts\release
OutputBaseFilename=LinneaLauncher-Setup-{#MyAppVersion}-x64
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
CloseApplications=no
UninstallDisplayIcon={app}\{#MyAppExeName}
UninstallDisplayName={#MyAppName}
VersionInfoVersion={#MyAppVersion}
VersionInfoDescription={#MyAppName} Setup

[Languages]
Name: "chinesesimp"; MessagesFile: "ChineseSimplified.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "..\artifacts\release\stage\LinneaLauncher\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#MyAppName}}"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
Type: files; Name: "{app}\Plugins\FuFuPlugin\heartbeat.log"
Type: files; Name: "{app}\Plugins\FuFuPlugin\offsets.txt"
Type: files; Name: "{app}\data\*.log"
Type: filesandordirs; Name: "{app}\LinneaLauncher.exe.WebView2"
Type: dirifempty; Name: "{app}\Plugins\FuFuPlugin"
Type: dirifempty; Name: "{app}\Plugins\FPS"
Type: dirifempty; Name: "{app}"

[Code]
const
  DotNetDesktopKey = 'SOFTWARE\dotnet\Setup\InstalledVersions\x64\sharedfx\Microsoft.WindowsDesktop.App';

function NamesContain8(Names: TArrayOfString): Boolean;
var
  I: Integer;
begin
  Result := False;
  for I := 0 to GetArrayLength(Names) - 1 do
    if Pos('8.', Names[I]) = 1 then
      Result := True;
end;

function HasDotNet8Desktop(): Boolean;
var
  FindRec: TFindRec;
  Names: TArrayOfString;
begin
  Result := False;

  if FindFirst('C:\Program Files\dotnet\shared\Microsoft.WindowsDesktop.App\8.*', FindRec) then
  begin
    repeat
      if (FindRec.Attributes and $10) <> 0 then
        Result := True;
    until Result or (not FindNext(FindRec));
    FindClose(FindRec);
  end;

  if (not Result) and RegGetSubkeyNames(HKLM64, DotNetDesktopKey, Names) then
    Result := NamesContain8(Names);
  if (not Result) and RegGetSubkeyNames(HKLM32, DotNetDesktopKey, Names) then
    Result := NamesContain8(Names);
  if (not Result) and RegGetSubkeyNames(HKCU64, DotNetDesktopKey, Names) then
    Result := NamesContain8(Names);
  if (not Result) and RegGetSubkeyNames(HKCU32, DotNetDesktopKey, Names) then
    Result := NamesContain8(Names);
end;

function InitializeSetup(): Boolean;
begin
  Result := True;
  if HasDotNet8Desktop() then
    Log('LinneaLauncher setup: .NET 8 Desktop Runtime detected.')
  else
  begin
    Log('LinneaLauncher setup: .NET 8 Desktop Runtime NOT detected.');
    if not WizardSilent then
    begin
      if MsgBox('未检测到 .NET 8 Desktop Runtime（x64）。' + #13#10 + #13#10 +
                'Linnea Launcher 需要它才能运行（与原版 FufuLauncher 一致）。' + #13#10 +
                '可以继续安装，装完后到 https://dotnet.microsoft.com/download/dotnet/8.0 安装 .NET 8 Desktop Runtime。' + #13#10 + #13#10 +
                '仍要继续安装吗？', mbConfirmation, MB_YESNO) <> IDYES then
        Result := False;
    end;
  end;
end;
