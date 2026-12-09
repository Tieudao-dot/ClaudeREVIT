; Bộ cài một file của AIchatREVIT (giai đoạn 6). Biên dịch bằng Inno Setup 6 (ISCC.exe).
;
; Cách build: chạy ./build.ps1 ở gốc repo. build.ps1 build bốn đời Revit vào out\Revit<đời>\, kiểm không có file cấm,
; rồi gọi:
;   ISCC.exe /DAppVersion=<số trong Directory.Build.props> /DOutRoot=<repo>\out /O<repo>\out\installer installer\AIchatREVIT.iss
;
; Nguyên tắc (CLAUDE.md, docs/ke-hoach-trien-khai.md giai đoạn 6):
; - Cài cho từng người dùng, không cần quyền admin: PrivilegesRequired=lowest, không cho nâng quyền; không ghi HKLM hay
;   Program Files. Thông tin gỡ cài đặt nằm ở HKCU (Apps & features của chính người dùng đó).
; - Đóng gói mọi thứ build ra trong out\Revit<đời>\ (ký tự đại diện, đệ quy), không gắn cứng tên file. Skill mẫu hay
;   file mới của giai đoạn sau nằm dưới đường đó thì tự đi theo. Không gói out\_kiem-tra hay gì ngoài out\Revit<đời>\.
; - Không có file nào của Autodesk hay của Claude Code: build.ps1 (installer\check-package.ps1) kiểm trước khi gọi ISCC.
; - Gỡ cài đặt chỉ xoá file bộ cài đã chép. Không có [UninstallDelete], [InstallDelete] hay [Registry]: skill người
;   dùng tự thêm và dữ liệu trong %LocalAppData%\AIchatREVIT\ không bao giờ bị đụng.
; - Không ký số (chưa có chứng thư). Khi có: thêm SignTool ở [Setup] (xem docs/ban-giao/gd6.md).
; File này lưu UTF-8 có BOM để Inno Setup đọc đúng chữ có dấu.

#ifndef AppVersion
  #error "Thieu AppVersion. Chay ./build.ps1 (so phien ban lay tu Directory.Build.props), hoac ISCC /DAppVersion=..."
#endif
#ifndef OutRoot
  #define OutRoot AddBackslash(SourcePath) + "..\out"
#endif

; Mã của bộ cài: cố định mãi mãi. Đổi thì Windows coi là sản phẩm khác (hai dòng trong Apps & features, cài đè không
; nối được nhật ký gỡ cài đặt cũ). Không liên quan AddInId của add-in.
#define AppGuid "356CAB96-970A-4574-8AA0-AB0D4A8F979D"
; AddInId của add-in (src/AIchatREVIT.Addin/AIchatREVIT.addin): dùng để nhận file .addin của bản thử tên cũ.
#define AddInId "A0F15A4B-7FD3-47E8-B558-3B3B2B8569ED"

[Setup]
AppId={{{#AppGuid}}
AppName=AIchatREVIT
AppVersion={#AppVersion}
AppVerName=AIchatREVIT {#AppVersion}
AppPublisher=AIchatREVIT
UninstallDisplayName=AIchatREVIT
VersionInfoVersion={#AppVersion}
VersionInfoProductName=AIchatREVIT
VersionInfoDescription=Bộ cài AIchatREVIT
; Theo từng người dùng, không bao giờ xin quyền admin (không có PrivilegesRequiredOverridesAllowed).
PrivilegesRequired=lowest
; Thư mục riêng của bộ cài (chỉ chứa trình gỡ cài đặt và trang hướng dẫn): %LocalAppData%\Programs\AIchatREVIT.
; Add-in chép vào %AppData%\Autodesk\Revit\Addins\<đời>\ (xem [Files]).
DefaultDirName={userpf}\AIchatREVIT
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableWelcomePage=no
UninstallFilesDir={app}
; Revit chỉ có bản 64-bit.
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
; Không để Windows tự đóng Revit (có thể mất việc đang làm chưa lưu): bộ cài tự hỏi khách đóng Revit (PrepareToInstall).
CloseApplications=no
RestartApplications=no
WizardStyle=modern
ShowLanguageDialog=no
InfoAfterFile=HuongDan.txt
OutputBaseFilename=AIchatREVIT-Setup-{#AppVersion}
Compression=lzma2
SolidCompression=yes
SetupLogging=yes

[Languages]
; Default.isl của Inno Setup đọc trước, file tiếng Việt tự viết trong repo đè lên mọi câu (build.ps1 kiểm đủ câu).
Name: "vi"; MessagesFile: "compiler:Default.isl,Vietnamese.isl"

[Files]
; Mỗi đời Revit một dòng: chép NGUYÊN thư mục out\Revit<đời>\ (file .addin + thư mục AIchatREVIT\ và mọi thứ bên trong)
; vào thư mục add-in của người dùng cho đời đó. Bản build đúng nền đã nằm sẵn trong out\Revit<đời>\
; (2024 = net48, 2025 và 2026 = net8.0-windows, 2027 = net10.0-windows; bảng ở build/Revit.props).
Source: "{#OutRoot}\Revit2024\*"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2024"; Flags: ignoreversion recursesubdirs createallsubdirs; Check: ShouldInstallFor('2024')
Source: "{#OutRoot}\Revit2025\*"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2025"; Flags: ignoreversion recursesubdirs createallsubdirs; Check: ShouldInstallFor('2025')
Source: "{#OutRoot}\Revit2026\*"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2026"; Flags: ignoreversion recursesubdirs createallsubdirs; Check: ShouldInstallFor('2026')
Source: "{#OutRoot}\Revit2027\*"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2027"; Flags: ignoreversion recursesubdirs createallsubdirs; Check: ShouldInstallFor('2027')
Source: "HuongDan.txt"; DestDir: "{app}"; Flags: ignoreversion

[Code]
const
  RevitCount = 4;

var
  RevitVersions: array[0..3] of String;
  RevitDetected: array[0..3] of Boolean;
  RevitPreviouslyInstalled: array[0..3] of Boolean;
  RevitWanted: array[0..3] of Boolean;
  RevitParamError: String;
  RevitPage: TInputOptionWizardPage;
  ClaudePage: TOutputMsgWizardPage;
  ClaudeStatusLabel: TNewStaticText;

{ ---------- Tìm Revit ---------- }

function AddinsDir(const Version: String): String;
begin
  Result := ExpandConstant('{userappdata}\Autodesk\Revit\Addins\') + Version;
end;

{ Tên trong "Apps & features" của máy: "Revit 2025" hoặc "Autodesk Revit 2025" (không nhận Revit LT: LT không chạy add-in). }
function UninstallEntryMatches(const Version: String): Boolean;
var
  Names: TArrayOfString;
  I: Integer;
  DisplayName: String;
  Root: String;
begin
  Result := False;
  Root := 'SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall';
  if not RegGetSubkeyNames(HKLM64, Root, Names) then
    Exit;
  for I := 0 to GetArrayLength(Names) - 1 do
  begin
    if RegQueryStringValue(HKLM64, Root + '\' + Names[I], 'DisplayName', DisplayName) then
    begin
      DisplayName := Trim(DisplayName);
      if SameText(DisplayName, 'Revit ' + Version) or SameText(DisplayName, 'Autodesk Revit ' + Version) then
      begin
        Result := True;
        Exit;
      end;
    end;
  end;
end;

{ Chỉ đọc (không cần quyền admin): thư mục cài mặc định, khoá registry của Revit, danh sách Apps & features của máy. }
function DetectRevit(const Version: String): Boolean;
begin
  Result :=
    FileExists(ExpandConstant('{commonpf64}\Autodesk\Revit ') + Version + '\Revit.exe')
    or RegKeyExists(HKLM64, 'SOFTWARE\Autodesk\Revit\' + Version)
    or RegKeyExists(HKLM64, 'SOFTWARE\Autodesk\Revit\Autodesk Revit ' + Version)
    or UninstallEntryMatches(Version);
end;

function VersionIndex(const Version: String): Integer;
var
  I: Integer;
begin
  Result := -1;
  for I := 0 to RevitCount - 1 do
    if RevitVersions[I] = Version then
      Result := I;
end;

{ Tham số dòng lệnh /REVIT=2024,2025: chọn đúng các đời này thay cho kết quả dò (cài im lặng hàng loạt, và CI thử cài
  trên máy không có Revit). Không có tham số thì bộ cài chỉ dựa vào kết quả dò. }
procedure ReadRevitParam;
var
  Value: String;
  Parts: TArrayOfString;
  I, Index: Integer;
begin
  RevitParamError := '';
  Value := Trim(ExpandConstant('{param:REVIT|}'));
  if Value = '' then
    Exit;
  for I := 0 to RevitCount - 1 do
    RevitWanted[I] := False;
  Parts := StringSplit(Value, [',', ';', ' '], stExcludeEmpty);
  for I := 0 to GetArrayLength(Parts) - 1 do
  begin
    Index := VersionIndex(Trim(Parts[I]));
    if Index < 0 then
      RevitParamError := FmtMessage(CustomMessage('RevitParamInvalid'), [Trim(Parts[I])])
    else
      RevitWanted[Index] := True;
  end;
end;

function AnyRevitWanted: Boolean;
var
  I: Integer;
begin
  Result := False;
  for I := 0 to RevitCount - 1 do
    if RevitWanted[I] then
      Result := True;
end;

{ Dùng ở [Files]: có chép bản cho đời này không. }
function ShouldInstallFor(const Version: String): Boolean;
var
  Index: Integer;
begin
  Index := VersionIndex(Version);
  Result := (Index >= 0) and RevitWanted[Index];
end;

{ ---------- Revit đang mở ---------- }

function IsRevitRunning: Boolean;
var
  Locator, Service, Items: Variant;
  ResultCode: Integer;
  Output: TExecOutput;
  I: Integer;
begin
  Result := False;
  try
    Locator := CreateOleObject('WbemScripting.SWbemLocator');
    Service := Locator.ConnectServer('.', 'root\CIMV2');
    Items := Service.ExecQuery('SELECT ProcessId FROM Win32_Process WHERE Name = ''Revit.exe''');
    Result := Items.Count > 0;
  except
    { WMI hỏng: thử tasklist. Hỏng nốt thì coi như không mở; Inno Setup vẫn báo nếu file đang bị khoá. }
    try
      if ExecAndCaptureOutput(ExpandConstant('{sys}\tasklist.exe'), '/FI "IMAGENAME eq Revit.exe" /NH /FO CSV', '',
        SW_SHOWNORMAL, ewWaitUntilTerminated, ResultCode, Output) then
        for I := 0 to GetArrayLength(Output.StdOut) - 1 do
          if Pos('"revit.exe"', LowerCase(Output.StdOut[I])) = 1 then
            Result := True;
    except
      Result := False;
    end;
  end;
end;

{ ---------- Tìm Claude Code (cùng các chỗ như src/AIchatREVIT.Agent/ClaudeCode/ClaudeLocator.cs) ---------- }

function ExpandUserVariables(Dir: String): String;
begin
  StringChangeEx(Dir, '%USERPROFILE%', GetEnv('USERPROFILE'), True);
  StringChangeEx(Dir, '%LOCALAPPDATA%', GetEnv('LOCALAPPDATA'), True);
  StringChangeEx(Dir, '%APPDATA%', GetEnv('APPDATA'), True);
  StringChangeEx(Dir, '%ProgramFiles%', GetEnv('ProgramFiles'), True);
  StringChangeEx(Dir, '%SystemRoot%', GetEnv('SystemRoot'), True);
  Result := Dir;
end;

function NpmClaude(const NpmDir: String): String;
begin
  Result := AddBackslash(NpmDir) + 'node_modules\@anthropic-ai\claude-code\bin\claude.exe';
end;

function ClaudeInPath(const PathValue: String): Boolean;
var
  Dirs: TArrayOfString;
  I: Integer;
  Dir: String;
begin
  Result := False;
  Dirs := StringSplit(PathValue, [';'], stExcludeEmpty);
  for I := 0 to GetArrayLength(Dirs) - 1 do
  begin
    Dir := RemoveBackslash(ExpandUserVariables(RemoveQuotes(Trim(Dirs[I]))));
    { Bỏ qua WindowsApps: ứng dụng Claude Desktop cũ đăng ký Claude.exe ở đó, không phải Claude Code. }
    if (Dir = '') or SameText(ExtractFileName(Dir), 'WindowsApps') then
      Continue;
    if FileExists(Dir + '\claude.exe') then
    begin
      Result := True;
      Exit;
    end;
    if FileExists(Dir + '\claude.cmd') and FileExists(NpmClaude(Dir)) then
    begin
      Result := True;
      Exit;
    end;
  end;
end;

function ClaudeCodeFound: Boolean;
var
  Value: String;
begin
  Value := Trim(RemoveQuotes(GetEnv('AIchatREVIT_CLAUDE_PATH')));
  Result := (Value <> '') and FileExists(Value);
  if Result then Exit;

  Result := FileExists(AddBackslash(GetEnv('USERPROFILE')) + '.local\bin\claude.exe');
  if Result then Exit;

  { PATH của tiến trình, của người dùng và của máy (cài Claude Code xong mà chưa mở lại bộ cài thì PATH tiến trình còn cũ). }
  Result := ClaudeInPath(GetEnv('PATH'));
  if Result then Exit;
  if RegQueryStringValue(HKCU, 'Environment', 'Path', Value) then
    Result := ClaudeInPath(Value);
  if Result then Exit;
  if RegQueryStringValue(HKLM64, 'SYSTEM\CurrentControlSet\Control\Session Manager\Environment', 'Path', Value) then
    Result := ClaudeInPath(Value);
  if Result then Exit;

  Result := FileExists(NpmClaude(AddBackslash(GetEnv('APPDATA')) + 'npm'));
  if Result then Exit;

  Result := FileExists(AddBackslash(GetEnv('LOCALAPPDATA')) + 'Microsoft\WinGet\Links\claude.exe');
end;

{ ---------- Trang của bộ cài ---------- }

procedure UpdateClaudeStatus;
begin
  if ClaudeCodeFound then
    ClaudeStatusLabel.Caption := CustomMessage('ClaudeStatusFound')
  else
    ClaudeStatusLabel.Caption := CustomMessage('ClaudeStatusMissing');
end;

procedure OpenClaudeGuideClick(Sender: TObject);
var
  ErrorCode: Integer;
begin
  { Chỉ mở trang khi khách bấm; bộ cài không tự tải hay chạy gì. }
  ShellExecAsOriginalUser('open', CustomMessage('ClaudeGuideUrl'), '', '', SW_SHOWNORMAL, ewNoWait, ErrorCode);
end;

procedure RecheckClaudeClick(Sender: TObject);
begin
  UpdateClaudeStatus;
end;

procedure CreateClaudePage;
var
  CommandEdit: TNewEdit;
  OpenButton, RecheckButton: TNewButton;
  Top: Integer;
begin
  ClaudePage := CreateOutputMsgPage(RevitPage.ID, CustomMessage('ClaudePageCaption'),
    CustomMessage('ClaudePageDescription'), CustomMessage('ClaudePageText'));
  ClaudePage.MsgLabel.AdjustHeight;
  Top := ClaudePage.MsgLabel.Top + ClaudePage.MsgLabel.Height + ScaleY(8);

  CommandEdit := TNewEdit.Create(ClaudePage);
  CommandEdit.Parent := ClaudePage.Surface;
  CommandEdit.Top := Top;
  CommandEdit.Width := ClaudePage.SurfaceWidth;
  CommandEdit.ReadOnly := True;
  CommandEdit.Text := CustomMessage('ClaudeInstallCommand');
  Top := Top + CommandEdit.Height + ScaleY(8);

  OpenButton := TNewButton.Create(ClaudePage);
  OpenButton.Parent := ClaudePage.Surface;
  OpenButton.Top := Top;
  OpenButton.Width := ScaleX(220);
  OpenButton.Height := ScaleY(23);
  OpenButton.Caption := CustomMessage('ClaudeOpenGuideButton');
  OpenButton.OnClick := @OpenClaudeGuideClick;

  RecheckButton := TNewButton.Create(ClaudePage);
  RecheckButton.Parent := ClaudePage.Surface;
  RecheckButton.Top := Top;
  RecheckButton.Left := OpenButton.Left + OpenButton.Width + ScaleX(8);
  RecheckButton.Width := ScaleX(100);
  RecheckButton.Height := ScaleY(23);
  RecheckButton.Caption := CustomMessage('ClaudeRecheckButton');
  RecheckButton.OnClick := @RecheckClaudeClick;
  Top := Top + OpenButton.Height + ScaleY(8);

  ClaudeStatusLabel := TNewStaticText.Create(ClaudePage);
  ClaudeStatusLabel.Parent := ClaudePage.Surface;
  ClaudeStatusLabel.Top := Top;
  ClaudeStatusLabel.Width := ClaudePage.SurfaceWidth;
  ClaudeStatusLabel.WordWrap := True;
  ClaudeStatusLabel.Caption := CustomMessage('ClaudeStatusMissing');
end;

function InitializeSetup: Boolean;
var
  I: Integer;
begin
  RevitVersions[0] := '2024';
  RevitVersions[1] := '2025';
  RevitVersions[2] := '2026';
  RevitVersions[3] := '2027';
  for I := 0 to RevitCount - 1 do
  begin
    RevitDetected[I] := DetectRevit(RevitVersions[I]);
    RevitPreviouslyInstalled[I] := FileExists(AddinsDir(RevitVersions[I]) + '\AIchatREVIT.addin');
    RevitWanted[I] := RevitDetected[I] or RevitPreviouslyInstalled[I];
    Log('Revit ' + RevitVersions[I] + ': detected=' + IntToStr(Ord(RevitDetected[I]))
      + ', AIchatREVIT already installed=' + IntToStr(Ord(RevitPreviouslyInstalled[I])));
  end;
  ReadRevitParam;
  { Đời đã có AIchatREVIT luôn được cập nhật cùng (kể cả khi /REVIT không ghi đời đó): mọi đời trên máy chạy cùng một
    bản, khớp số phiên bản trong Apps & features. Không để bản cũ nằm lại lặng lẽ ở một đời. }
  for I := 0 to RevitCount - 1 do
    RevitWanted[I] := RevitWanted[I] or RevitPreviouslyInstalled[I];
  Result := True;
end;

procedure InitializeWizard;
var
  I, Index: Integer;
  Note: String;
begin
  RevitPage := CreateInputOptionPage(wpWelcome, CustomMessage('RevitPageCaption'), CustomMessage('RevitPageDescription'),
    CustomMessage('RevitPageSubCaption'), False, True);
  for I := 0 to RevitCount - 1 do
  begin
    Index := RevitPage.Add('Revit ' + RevitVersions[I]);
    if RevitPreviouslyInstalled[I] then
      Note := CustomMessage('RevitPreviouslyInstalled')
    else if RevitDetected[I] then
      Note := CustomMessage('RevitFound')
    else
      Note := CustomMessage('RevitNotFound');
    RevitPage.CheckListBox.ItemSubItem[Index] := Note;
    RevitPage.Values[Index] := RevitWanted[I];
    { Đời đã có AIchatREVIT: tích sẵn và khoá (luôn cập nhật cùng; muốn bỏ hẳn thì dùng Gỡ cài đặt). }
    if RevitPreviouslyInstalled[I] then
      RevitPage.CheckListBox.ItemEnabled[Index] := False;
  end;
  if not AnyRevitWanted then
  begin
    { Câu này dài hơn câu lúc tạo trang: đo lại chiều cao rồi đẩy danh sách xuống để chữ không đè lên danh sách. }
    RevitPage.SubCaptionLabel.Caption := CustomMessage('RevitPageNoneFound');
    RevitPage.SubCaptionLabel.AdjustHeight;
    RevitPage.CheckListBox.Top := RevitPage.SubCaptionLabel.Top + RevitPage.SubCaptionLabel.Height + ScaleY(8);
    RevitPage.CheckListBox.Height := RevitPage.SurfaceHeight - RevitPage.CheckListBox.Top;
  end;

  CreateClaudePage;
end;

function ShouldSkipPage(PageID: Integer): Boolean;
begin
  Result := False;
  if (ClaudePage <> nil) and (PageID = ClaudePage.ID) then
    Result := ClaudeCodeFound;
end;

procedure CurPageChanged(CurPageID: Integer);
begin
  if (ClaudePage <> nil) and (CurPageID = ClaudePage.ID) then
    UpdateClaudeStatus;
end;

function NextButtonClick(CurPageID: Integer): Boolean;
var
  I: Integer;
begin
  Result := True;
  { Cài im lặng: giữ kết quả dò hoặc tham số /REVIT; không đọc trang (trang không hiện). }
  if (RevitPage <> nil) and (CurPageID = RevitPage.ID) and not WizardSilent then
  begin
    for I := 0 to RevitCount - 1 do
      RevitWanted[I] := RevitPage.Values[I] or RevitPreviouslyInstalled[I];
    if not AnyRevitWanted then
    begin
      MsgBox(CustomMessage('RevitNoneSelected'), mbError, MB_OK);
      Result := False;
    end;
  end;
end;

function UpdateReadyMemo(Space, NewLine, MemoUserInfoInfo, MemoDirInfo, MemoTypeInfo, MemoComponentsInfo, MemoGroupInfo,
  MemoTasksInfo: String): String;
var
  I: Integer;
begin
  Result := CustomMessage('ReadyMemoRevit');
  for I := 0 to RevitCount - 1 do
    if RevitWanted[I] then
      Result := Result + NewLine + Space + 'Revit ' + RevitVersions[I] + ': ' + AddinsDir(RevitVersions[I]);
  Result := Result + NewLine + NewLine + CustomMessage('ReadyMemoKeep');
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := '';
  if RevitParamError <> '' then
  begin
    Result := RevitParamError;
    Exit;
  end;
  if not AnyRevitWanted then
  begin
    Result := CustomMessage('RevitNoneFoundSilent');
    Exit;
  end;
  { Revit đang mở thì file dll của add-in bị khoá: hỏi khách đóng Revit (tự lưu việc đang làm), không tự đóng hộ. }
  while IsRevitRunning do
  begin
    if WizardSilent or (MsgBox(CustomMessage('RevitRunning'), mbError, MB_RETRYCANCEL) <> IDRETRY) then
    begin
      Result := CustomMessage('RevitRunningStop');
      Exit;
    end;
  end;
end;

{ File .addin của bản thử mang tên cũ (cùng AddInId): để cạnh bản mới thì Revit báo trùng add-in. Chỉ xoá khi file
  đúng là của add-in này (có AddInId của nó); thư mục dll cũ để nguyên (không còn file .addin trỏ tới thì vô hại). }
procedure RemoveOldNameManifest(const Version: String);
var
  FileName: String;
  Content: AnsiString;
  Text: String;
begin
  FileName := AddinsDir(Version) + '\ClaudeREVIT.addin';
  if FileExists(FileName) and LoadStringFromFile(FileName, Content) then
  begin
    Text := Content;
    if Pos('{#AddInId}', Uppercase(Text)) > 0 then
    begin
      if DeleteFile(FileName) then
        Log('Removed old-name manifest: ' + FileName)
      else
        Log('Could not remove old-name manifest: ' + FileName);
    end;
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  I: Integer;
begin
  if CurStep = ssInstall then
    for I := 0 to RevitCount - 1 do
      if RevitWanted[I] then
        RemoveOldNameManifest(RevitVersions[I]);
end;

{ ---------- Gỡ cài đặt ---------- }

function InitializeUninstall: Boolean;
begin
  Result := True;
  while IsRevitRunning do
  begin
    if SuppressibleMsgBox(CustomMessage('RevitRunningUninstall'), mbError, MB_RETRYCANCEL, IDCANCEL) <> IDRETRY then
    begin
      Result := False;
      Exit;
    end;
  end;
end;
