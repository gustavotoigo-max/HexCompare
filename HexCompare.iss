; Compile após publicar o aplicativo: veja README.md.
#define MyAppName "HexCompare"
#define MyAppVersion "1.0.1"
#define MyAppExeName "HexCompare.exe"

[Setup]
AppId={{C9F6E377-955B-44CE-A1AC-9D5E1AE9AA34}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
DefaultDirName={localappdata}\Programs\HexCompare
DefaultGroupName=HexCompare
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=installer\output
OutputBaseFilename=HexCompare-Setup-{#MyAppVersion}
SetupIconFile=icones\nexotool.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no
VersionInfoVersion={#MyAppVersion}
VersionInfoDescription=Instalador do comparador de arquivos HEX

[Languages]
Name: "brazilianportuguese"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"

[Tasks]
Name: "desktopicon"; Description: "Criar atalho na área de trabalho"; GroupDescription: "Atalhos:"; Flags: unchecked

[Files]
Source: "app\HexCompare.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "app\HexCompare.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "app\HexCompare.deps.json"; DestDir: "{app}"; Flags: ignoreversion
Source: "app\HexCompare.runtimeconfig.json"; DestDir: "{app}"; Flags: ignoreversion
Source: "icones\nexotool.ico"; DestDir: "{app}"; DestName: "HexCompare.ico"; Flags: ignoreversion
Source: "README.md"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\HexCompare"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; IconFilename: "{app}\HexCompare.ico"
Name: "{autodesktop}\HexCompare"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; IconFilename: "{app}\HexCompare.ico"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "Abrir HexCompare"; Flags: nowait postinstall skipifsilent

[Code]
// Verifica o runtime de desktop x64, não apenas o runtime de console.
function HasDesktopRuntime9: Boolean;
var
  DotnetRoot, RuntimePath: String;
  Runtime: TFindRec;
begin
  Result := False;
  if not RegQueryStringValue(HKLM64, 'SOFTWARE\dotnet\Setup\InstalledVersions\x64', 'InstallLocation', DotnetRoot) then
    DotnetRoot := ExpandConstant('{commonpf64}\dotnet');
  RuntimePath := AddBackslash(DotnetRoot) + 'shared\Microsoft.WindowsDesktop.App\';
  if FindFirst(RuntimePath + '9.0.*', Runtime) then
  begin
    try
      repeat
        if ((Runtime.Attributes and FILE_ATTRIBUTE_DIRECTORY) <> 0) and
          FileExists(RuntimePath + Runtime.Name + '\System.Windows.Forms.dll') then
        begin
          Result := True;
          Break;
        end;
      until not FindNext(Runtime);
    finally
      FindClose(Runtime);
    end;
  end;
end;

function InitializeSetup: Boolean;
var
  ErrorCode: Integer;
  DownloadUrl, RequirementMessage: String;
begin
  Result := HasDesktopRuntime9;
  if not Result then
  begin
    DownloadUrl := 'https://dotnet.microsoft.com/pt-br/download/dotnet/9.0';
    RequirementMessage := 'O HexCompare precisa do .NET Desktop Runtime 9 (versão 9.0.x), Windows x64.' + #13#10 +
      'Esse componente não foi encontrado no computador.' + #13#10 + #13#10 +
      'Na página oficial, escolha .NET Desktop Runtime, Windows, x64 e instale a atualização mais recente da versão 9.0.' + #13#10 +
      'Depois, execute novamente o instalador do HexCompare.';
    if WizardSilent then
    begin
      Log(RequirementMessage + ' Download: ' + DownloadUrl);
      Exit;
    end;
    if MsgBox(RequirementMessage + #13#10 + #13#10 +
      'Deseja abrir a página oficial de download agora?', mbConfirmation, MB_YESNO) = IDYES then
    begin
      if not ShellExec('open', DownloadUrl, '', '', SW_SHOWNORMAL, ewNoWait, ErrorCode) then
        MsgBox('Não foi possível abrir o navegador. Acesse este endereço para baixar o componente:' + #13#10 +
          DownloadUrl, mbError, MB_OK);
    end;
  end;
end;
