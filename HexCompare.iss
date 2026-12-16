; Compile após publicar o aplicativo na pasta app (dotnet publish -p:Marca=<marca> -o app): veja README.md.
; Versão e marca podem vir da linha de comando: ISCC /DMyAppVersion=1.0.1 /DMyAppMarca=nexotool HexCompare.iss
#define MyAppName "HexCompare"
#ifndef MyAppVersion
  #define MyAppVersion "1.0.1"
#endif
#ifndef MyAppMarca
  #define MyAppMarca "nexotool"
#endif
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
SetupIconFile=icones\{#MyAppMarca}.ico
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
; Pasta inteira: o programa usa também a biblioteca do padrão (MarcaUi.WinForms.dll) e seus recursos.
Source: "app\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs; Excludes: "*.pdb"
Source: "icones\{#MyAppMarca}.ico"; DestDir: "{app}"; DestName: "HexCompare.ico"; Flags: ignoreversion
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
