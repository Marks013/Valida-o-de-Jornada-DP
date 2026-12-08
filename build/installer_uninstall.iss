var
  UserDataPath, SavedUserData: String;
  ScheduleBookPath, SavedScheduleBook: String;
  RemoveUserData, RemoveScheduleBook, UninstallCompleted: Boolean;

function UninstallPath(const Path: String): String;
begin
  Result := RemoveBackslashUnlessRoot(ExpandFileName(Path));
end;

function AppDataForUninstall(): String;
var
  Root: String;
begin
  Result := '';
  Root := ExpandConstant('{userappdata}');
  if Root = '' then
    Exit;
  Root := UninstallPath(Root);
  if Root <> AddBackslash(ExtractFileDrive(Root)) then
    Result := AddBackslash(Root) + 'ValidadorJornada';
end;

function PreservationPath(const Start, Extension: String): String;
var
  Suffix: Integer;
begin
  Result := Start + Extension;
  Suffix := 1;
  while FileExists(Result) or DirExists(Result) do
  begin
    Result := Start + '-' + IntToStr(Suffix) + Extension;
    Suffix := Suffix + 1;
  end;
end;

procedure ReportUninstallIssue(const Message: String);
begin
  Log(Message);
  if not UninstallSilent then
    MsgBox(Message, mbError, MB_OK);
end;

procedure ProtectUninstallPath(const Source, TempPath: String; var Saved: String);
begin
  if not RenameFile(Source, TempPath) then
  begin
    ReportUninstallIssue('Feche o Validador de Jornada e o Excel antes de desinstalar. ' +
      'Não foi possível preservar: ' + Source);
    Abort;
  end;
  Saved := TempPath;
end;

procedure RestoreUninstallPath(const Saved, Destination: String);
begin
  if Saved = '' then
    Exit;
  if ForceDirectories(ExtractFileDir(Destination)) and RenameFile(Saved, Destination) then
    Exit;
  ReportUninstallIssue('O conteúdo foi preservado em: ' + Saved);
end;

procedure CurUninstallStepChanged(Step: TUninstallStep);
var
  InstallDir, UserDataPrefix, InstallPrefix: String;
begin
  if Step = usPostUninstall then
  begin
    UninstallCompleted := True;
    Exit;
  end;
  if Step <> usUninstall then
    Exit;

  InstallDir := UninstallPath(ExpandConstant('{app}'));
  UserDataPath := AppDataForUninstall();
  if UserDataPath = '' then
  begin
    ReportUninstallIssue('Não foi possível localizar a pasta de dados do usuário.');
    Abort;
  end;
  if DirExists(UserDataPath) then
  begin
    UserDataPrefix := Lowercase(AddBackslash(UserDataPath));
    InstallPrefix := Lowercase(AddBackslash(InstallDir));
    if Pos(UserDataPrefix, InstallPrefix) = 1 then
    begin
      ReportUninstallIssue('A instalação está dentro da pasta de dados do usuário.');
      Abort;
    end;
    if not UninstallSilent then
      RemoveUserData := MsgBox('Excluir também o histórico, os códigos e as configurações do usuário?',
        mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES;

    // Versões anteriores podem ter registrado a pasta inteira para exclusão.
    ProtectUninstallPath(UserDataPath, PreservationPath(UserDataPath + '.preservado', ''), SavedUserData);
  end;

  ScheduleBookPath := AddBackslash(InstallDir) + 'Banco Horario.xlsx';
  if FileExists(ScheduleBookPath) then
  begin
    RemoveScheduleBook := UninstallSilent;
    if not UninstallSilent then
      RemoveScheduleBook := MsgBox('Excluir também a planilha Banco Horario.xlsx da pasta de instalação?',
        mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES;
    ProtectUninstallPath(ScheduleBookPath, PreservationPath(InstallDir + '.Banco Horario-preservado', '.xlsx'), SavedScheduleBook);
  end;
end;

procedure DeinitializeUninstall();
begin
  if UninstallCompleted and RemoveScheduleBook then
  begin
    if not DeleteFile(SavedScheduleBook) then
      ReportUninstallIssue('Não foi possível remover o banco de horários. Arquivo: ' + SavedScheduleBook);
  end
  else
    RestoreUninstallPath(SavedScheduleBook, ScheduleBookPath);
  if SavedUserData = '' then
    Exit;
  if UninstallCompleted and RemoveUserData then
  begin
    if not DelTree(SavedUserData, True, True, True) then
      ReportUninstallIssue('Alguns dados não puderam ser removidos. Pasta: ' + SavedUserData);
  end
  else
    RestoreUninstallPath(SavedUserData, UserDataPath);
end;
