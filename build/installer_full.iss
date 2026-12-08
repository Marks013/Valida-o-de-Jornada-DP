#define MyAppName "Validador de Jornada DP"
#ifndef MyAppVersion
    #define MyAppVersion "5.2.0"
#endif
#define MyAppPublisher "Samuel Fernandes - DP"
#define MyAppExeName "ValidadorJornada.exe"
#define MyAppPassword GetEnv("VALIDADOR_JORNADA_INSTALL_PASSWORD")
#if MyAppPassword == ""
    #error Defina VALIDADOR_JORNADA_INSTALL_PASSWORD para gerar o instalador protegido.
#endif

#if VER < EncodeVer(6,3,0)
    #error Este projeto requer Inno Setup 6.3 ou superior.
#endif

[Setup]
AppId={{8F7A9B2C-3D4E-5F6A-7B8C-9D0E1F2A3B4C}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\ValidadorJornada
DefaultGroupName=Validador de Jornada DP
AllowNoIcons=yes
OutputDir={#SourcePath}..\releases\Output
OutputBaseFilename=ValidadorJornada_Setup_{#MyAppVersion}
SetupIconFile={#SourcePath}..\src\ValidadorJornada\Resources\icon.ico

Encryption=yes
Password={#MyAppPassword}

; Compressão máxima
Compression=lzma2/ultra64
SolidCompression=yes
InternalCompressLevel=ultra64

WizardStyle=modern
PrivilegesRequired=lowest
UseSetupLdr=yes
; O Inno Setup 6 gera o instalador x86, executável em Windows de 32 e 64 bits.
MinVersion=10.0.17763
ArchitecturesAllowed=x86compatible
ArchitecturesInstallIn64BitMode=x64compatible
UninstallDisplayIcon={app}\{#MyAppExeName}
UsePreviousAppDir=yes
DisableProgramGroupPage=yes
DisableWelcomePage=no

[Languages]
Name: "brazilianportuguese"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"

[Tasks]
Name: "desktopicon"; Description: "Criar atalho na área de trabalho"; GroupDescription: "Atalhos:"

[Files]
Source: "{#SourcePath}..\tools\RollbackHelper.ps1"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#SourcePath}..\tools\RollbackHelper.bat"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#SourcePath}..\Banco Horario.xlsx"; DestDir: "{app}"; Flags: onlyifdoesntexist

Source: "{#SourcePath}..\releases\{#MyAppVersion}\x64\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs solidbreak; Excludes: "checksums.sha256"; Check: Is64BitInstallMode
Source: "{#SourcePath}..\releases\{#MyAppVersion}\x86\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs solidbreak; Excludes: "checksums.sha256"; Check: not Is64BitInstallMode

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "Executar {#MyAppName}"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
Type: files; Name: "{app}\checksums.sha256"
Type: files; Name: "{app}\mscordaccore*.dll"

[Code]
function InitializeSetup(): Boolean;
var
  UninstallKey: String;
  Arch: String;
begin
  Result := True;

  if Is64BitInstallMode then
    Arch := 'x64'
  else
    Arch := 'x86';

  UninstallKey := 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{#SetupSetting("AppId")}_is1';

  if RegKeyExists(HKEY_LOCAL_MACHINE, UninstallKey) or RegKeyExists(HKEY_CURRENT_USER, UninstallKey) then
  begin
    if SuppressibleMsgBox('Instalação anterior detectada. Atualizar para ' + Arch + '?', mbConfirmation, MB_YESNO, IDYES) = IDNO then
      Result := False;
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  AppDataPath: String;
begin
  if CurStep = ssPostInstall then
  begin
    AppDataPath := ExpandConstant('{userappdata}\ValidadorJornada');
    if not DirExists(AppDataPath) then
      CreateDir(AppDataPath);
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  AppDataPath: String;
begin
  if CurUninstallStep = usPostUninstall then
  begin
    AppDataPath := ExpandConstant('{userappdata}\ValidadorJornada');
    if DirExists(AppDataPath) then
    begin
      if MsgBox('Remover histórico, códigos e configurações do usuário?', mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES then
        DelTree(AppDataPath, True, True, True);
    end;
  end;
end;
