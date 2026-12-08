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
AppName={#MyAppName} (Patch)
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={code:GetInstallDir}
OutputDir={#SourcePath}..\releases\Output
OutputBaseFilename=ValidadorJornada_Patch_{#MyAppVersion}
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
DisableWelcomePage=yes
DisableDirPage=yes
UsePreviousAppDir=no
DisableProgramGroupPage=yes
; O Inno Setup 6 gera o instalador x86, executável em Windows de 32 e 64 bits.
MinVersion=10.0.17763
ArchitecturesAllowed=x86compatible
ArchitecturesInstallIn64BitMode=x64compatible
UninstallDisplayIcon={app}\{#MyAppExeName}

[Languages]
Name: "brazilianportuguese"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"

[Files]
Source: "{#SourcePath}..\releases\patch_{#MyAppVersion}\manifest.json"; DestDir: "{app}"; Flags: ignoreversion noencryption
Source: "{#SourcePath}..\tools\RollbackHelper.ps1"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#SourcePath}..\tools\RollbackHelper.bat"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#SourcePath}..\Banco Horario.xlsx"; DestDir: "{app}"; Flags: onlyifdoesntexist uninsneveruninstall

Source: "{#SourcePath}..\releases\patch_{#MyAppVersion}\x64\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs solidbreak skipifsourcedoesntexist; Excludes: "checksums.sha256"; Check: Is64BitInstallMode
Source: "{#SourcePath}..\releases\patch_{#MyAppVersion}\x86\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs solidbreak skipifsourcedoesntexist; Excludes: "checksums.sha256"; Check: not Is64BitInstallMode

[UninstallDelete]
Type: files; Name: "{app}\checksums.sha256"
Type: files; Name: "{app}\mscordaccore*.dll"

[Code]
const
  Win32Executable = 0;
  Win64Executable = 6;

var
  BackupPath: String;
  InstallPath: String;
  PatchCompleted: Boolean;

#include "installer_uninstall.iss"

function GetBinaryType(FileName: String; var BinaryType: DWORD): Integer;
  external 'GetBinaryTypeW@kernel32.dll stdcall';

function StrPos(const SubStr, Str: String; Offset: Integer): Integer;
var
  I, MaxLen, SubStrLen: Integer;
begin
  Result := 0;
  SubStrLen := Length(SubStr);
  MaxLen := Length(Str) - SubStrLen + 1;

  for I := Offset to MaxLen do
  begin
    if Copy(Str, I, SubStrLen) = SubStr then
    begin
      Result := I;
      Exit;
    end;
  end;
end;

function LoadJsonValue(FilePath, Key: String): String;
var
  Lines: TArrayOfString;
  I, P, P2: Integer;
  Content, SearchKey: String;
begin
  Result := '';
  if LoadStringsFromFile(FilePath, Lines) then
  begin
    Content := '';
    for I := 0 to GetArrayLength(Lines) - 1 do
      Content := Content + Lines[I];

    SearchKey := '"' + Key + '"';
    P := Pos(SearchKey, Content);
    if P > 0 then
    begin
      P := P + Length(SearchKey);
      P := StrPos('"', Content, P);
      if P = 0 then
        Exit;
      P2 := StrPos('"', Content, P + 1);
      if P2 > P then
        Result := Copy(Content, P + 1, P2 - P - 1);
    end;
  end;
end;

function GetInstalledVersion(const Path: String; var Version: String): Boolean;
var
  Major, Minor, Revision, Build: Word;
begin
  Result := GetVersionComponents(AddBackslash(Path) + '{#MyAppExeName}', Major, Minor, Revision, Build);
  if Result then
    Version := IntToStr(Major) + '.' + IntToStr(Minor) + '.' + IntToStr(Revision);
end;

function ReadInstallation(const RootKey: HKEY; const UninstallKey: String; var Version, Path: String): Boolean;
begin
  Result := False;
  if RegQueryStringValue(RootKey, UninstallKey, 'InstallLocation', Path) and (Path <> '') then
    Result := GetInstalledVersion(Path, Version);
end;

function GetInstallationInfo(var Version, Path: String): Boolean;
var
  UninstallKey: String;
begin
  UninstallKey := 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{#SetupSetting("AppId")}_is1';
  if ReadInstallation(HKCU, UninstallKey, Version, Path) then
  begin
    Result := True;
    Exit;
  end;
  if ReadInstallation(HKLM, UninstallKey, Version, Path) then
  begin
    Result := True;
    Exit;
  end;
  if Is64BitInstallMode and ReadInstallation(HKLM32, UninstallKey, Version, Path) then
  begin
    Result := True;
    Exit;
  end;
  if IsWin64 and not Is64BitInstallMode then
  begin
    if ReadInstallation(HKLM64, UninstallKey, Version, Path) then
    begin
      Result := True;
      Exit;
    end;
  end;

  Path := ExpandConstant('{autopf}\ValidadorJornada');
  Result := GetInstalledVersion(Path, Version);
end;

function IsInstalledArchitectureCompatible(): Boolean;
var
  BinaryType: DWORD;
begin
  Result := False;
  if GetBinaryType(AddBackslash(InstallPath) + '{#MyAppExeName}', BinaryType) = 0 then
    Exit;

  if Is64BitInstallMode then
    Result := BinaryType = Win64Executable
  else
    Result := BinaryType = Win32Executable;
end;

function GetInstallDir(Param: String): String;
begin
  if InstallPath <> '' then
    Result := InstallPath
  else
    Result := ExpandConstant('{autopf}\ValidadorJornada');
end;

function InitializeSetup(): Boolean;
var
  InstalledVersion, BaseVersion, ManifestPath, Framework, InstalledFramework: String;
begin
  Result := False;
  if not GetInstallationInfo(InstalledVersion, InstallPath) then
  begin
    MsgBox('Instalação do aplicativo não localizada. Instale a versão completa primeiro.', mbError, MB_OK);
    Exit;
  end;
  InstallPath := RemoveBackslashUnlessRoot(ExpandFileName(InstallPath));
  if InstallPath = AddBackslash(ExtractFileDrive(InstallPath)) then
  begin
    MsgBox('Não é possível criar backup de uma instalação na raiz da unidade. Use o instalador completo.', mbError, MB_OK);
    Exit;
  end;
  if not IsInstalledArchitectureCompatible() then
  begin
    MsgBox('A arquitetura instalada difere da arquitetura esperada pelo patch. Use o instalador completo.', mbError, MB_OK);
    Exit;
  end;

  ExtractTemporaryFile('manifest.json');
  ManifestPath := ExpandConstant('{tmp}\manifest.json');
  BaseVersion := LoadJsonValue(ManifestPath, 'baseVersion');
  Framework := LoadJsonValue(ManifestPath, 'targetFramework');
  if (BaseVersion = '') or (Framework = '') then
  begin
    MsgBox('Manifesto do patch inválido.', mbError, MB_OK);
    Exit;
  end;

  if InstalledVersion <> BaseVersion then
  begin
    MsgBox('Versão instalada incompatível.' + #13#10 +
           'Instalada: ' + InstalledVersion + #13#10 +
           'Requerida: ' + BaseVersion, mbError, MB_OK);
    Exit;
  end;

  InstalledFramework := LoadJsonValue(AddBackslash(InstallPath) + 'ValidadorJornada.runtimeconfig.json', 'tfm');
  if InstalledFramework <> Framework then
  begin
    MsgBox('A versão do .NET mudou. Use o instalador completo para atualizar o aplicativo.', mbError, MB_OK);
    Exit;
  end;

  Result := True;
end;

function CopyInstallation(const Source, Destination: String): Boolean;
var
  ResultCode: Integer;
begin
  Result := False;
  if Exec(ExpandConstant('{sys}\xcopy.exe'),
    '"' + Source + '" "' + Destination + '" /E /I /Y /Q /H /R /K',
    '', SW_HIDE, ewWaitUntilTerminated, ResultCode) then
    Result := ResultCode = 0;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Suffix: Integer;
begin
  Result := '';
  if CompareText(InstallPath, RemoveBackslashUnlessRoot(ExpandFileName(ExpandConstant('{app}')))) <> 0 then
  begin
    Result := 'O destino do patch deve ser a pasta da instalação existente.';
    Exit;
  end;

  BackupPath := InstallPath + '.backup';
  Suffix := 1;
  while DirExists(BackupPath) do
  begin
    BackupPath := InstallPath + '.backup-' + IntToStr(Suffix);
    Suffix := Suffix + 1;
  end;

  if not CopyInstallation(InstallPath, BackupPath) then
    Result := 'Falha ao criar backup da instalação atual.';
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  InstalledVersion: String;
begin
  if CurStep <> ssPostInstall then
    Exit;

  PatchCompleted := IsInstalledArchitectureCompatible() and
    GetInstalledVersion(InstallPath, InstalledVersion) and (InstalledVersion = '{#MyAppVersion}');

  if PatchCompleted then
  begin
    SuppressibleMsgBox('Patch instalado com sucesso.' + #13#10 + 'Versão: {#MyAppVersion}',
      mbInformation, MB_OK, IDOK);
    Exit;
  end;

  if CopyInstallation(BackupPath, InstallPath) then
    MsgBox('Instalação do patch inválida. A versão anterior foi restaurada.' + #13#10 +
           'Backup: ' + BackupPath, mbError, MB_OK)
  else
    MsgBox('Não foi possível restaurar a versão anterior.' + #13#10 +
           'Backup disponível em: ' + BackupPath, mbError, MB_OK);
end;

procedure DeinitializeSetup();
begin
  if PatchCompleted and DirExists(BackupPath) then
    DelTree(BackupPath, True, True, True);
end;
