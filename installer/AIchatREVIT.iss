; Bộ cài một file của AIchatREVIT (giai đoạn 6). Biên dịch bằng Inno Setup 6 (ISCC.exe).
;
; Cách build: chạy ./build.ps1 ở gốc repo. build.ps1 build bốn đời Revit vào out\Revit<đời>\, kiểm không có file cấm,
; rồi gọi:
;   ISCC.exe /DAppVersion=<số trong Directory.Build.props> /DBuildDate=<dd/MM/yyyy> /DOutRoot=<repo>\out /O<repo>\out\installer installer\AIchatREVIT.iss
;
; Nguyên tắc (CLAUDE.md, docs/ke-hoach-trien-khai.md giai đoạn 6):
; - Cài cho từng người dùng, không cần quyền admin: PrivilegesRequired=lowest, không cho nâng quyền; không ghi HKLM hay
;   Program Files. Thông tin gỡ cài đặt nằm ở HKCU (Apps & features của chính người dùng đó).
; - Đóng gói mọi thứ build ra trong out\Revit<đời>\ (ký tự đại diện, đệ quy), không gắn cứng tên file. Skill mẫu hay
;   file mới của giai đoạn sau nằm dưới đường đó thì tự đi theo. Không gói out\_kiem-tra hay gì ngoài out\Revit<đời>\.
; - Không có file nào của Autodesk hay của Claude Code: build.ps1 (installer\check-package.ps1) kiểm trước khi gọi ISCC.
; - Gỡ cài đặt chỉ xoá file bộ cài đã chép. Không có [UninstallDelete], [InstallDelete] hay [Registry]: skill người
;   dùng tự thêm và dữ liệu trong %LocalAppData%\AIchatREVIT\ không bao giờ bị đụng.
; - Ký số tuỳ chọn (đợt nâng cấp N9, docs/nang-cap/ky-so.md): chỉ khi build.ps1 truyền /DSignToolName (lúc có chứng thư
;   trong biến môi trường) thì có SignTool, Inno Setup ký file cài và trình gỡ cài đặt qua installer\sign.ps1. Không có
;   chứng thư thì không có SignTool, bộ cài build như cũ và chưa ký. File này không bao giờ chứa đường dẫn hay mật khẩu
;   của chứng thư.
; - Quản lý thiết bị mức 1 (Đ7, Đ17; docs/quan-ly-thiet-bi/spec.md mục 12, 13.4): trang "Dữ liệu add-in gửi cho chủ plugin"
;   có ô "Tôi đồng ý" trước khi cài; lúc gỡ báo "đã gỡ" cho máy chủ quản lý một lần (chờ tối đa UninstallReportSeconds giây,
;   lỗi thì bỏ qua), chỉ khi add-in đã ghi %LocalAppData%\AIchatREVIT\thiet-bi\bao-go.txt (bản add-in đã nối máy chủ). File
;   trạng thái thiết bị không bị xoá khi gỡ: cài lại không phải xin kích hoạt lại.
; - Key lúc cài đặt (docs/key-cai-dat/ke-hoach.md): chỉ khi build.ps1 -Official định nghĩa /DNeedKey (kèm /DKeyHelperDir,
;   /DKeyContactFile). Khi đó lần cài đầu trên máy phải qua bước key: chương trình phụ AIchatREVIT.SetupKey (giải
;   nén vào {tmp}, không chép vào máy khách) hỏi máy chủ quản lý và kiểm chữ ký; bộ cài chỉ đọc file kết quả. Cài đè không hỏi.
;   Link máy chủ không nằm trong file này (nó nằm trong AIchatREVIT.Device.dll đi kèm chương trình phụ). Tên và số liên hệ đến từ
;   AddinInfo.cs (installer/read-contact.ps1), không viết ở đây.
; File này lưu UTF-8 có BOM để Inno Setup đọc đúng chữ có dấu.

#ifndef AppVersion
  #error "Thieu AppVersion. Chay ./build.ps1 (so phien ban lay tu Directory.Build.props), hoac ISCC /DAppVersion=..."
#endif
#ifndef BuildDate
  #error "Thieu BuildDate (ngay dong goi dd/MM/yyyy). Chay ./build.ps1 (truyen ngay hom nay), hoac ISCC /DBuildDate=dd/MM/yyyy"
#endif
#ifndef OutRoot
  #define OutRoot AddBackslash(SourcePath) + "..\out"
#endif

#ifdef NeedKey
  #ifdef NoDevice
    #error "NeedKey khong di cung NoDevice: ban thu khong co buoc key"
  #endif
  #ifndef KeyHelperDir
    #error "Thieu KeyHelperDir (thu muc chuong trinh phu AIchatREVIT.SetupKey). build.ps1 -Official truyen /DKeyHelperDir="
  #endif
  #ifndef KeyContactFile
    #error "Thieu KeyContactFile (build.ps1 goi installer\read-contact.ps1 doc tu AddinInfo.cs)"
  #endif
  ; File nay chi co hai dong #define ContactName / ContactPhone.
  #include KeyContactFile
#endif

; Mã của bộ cài: cố định mãi mãi. Đổi thì Windows coi là sản phẩm khác (hai dòng trong Apps & features, cài đè không
; nối được nhật ký gỡ cài đặt cũ). Không liên quan AddInId của add-in.
#define AppGuid "356CAB96-970A-4574-8AA0-AB0D4A8F979D"
; AddInId của add-in (src/AIchatREVIT.Addin/AIchatREVIT.addin): dùng để nhận file .addin của bản thử tên cũ.
#define AddInId "A0F15A4B-7FD3-47E8-B558-3B3B2B8569ED"

; BẢN THỬ KHÔNG CÓ QUẢN LÝ THIẾT BỊ (chỉ để chủ dự án thử, không phát hành): build.ps1 -TrialInstaller gọi ISCC thêm một lần
; với /DNoDevice=1. Bản đó không có trang "Dữ liệu add-in gửi cho chủ plugin" (ô "Tôi đồng ý") và không báo "đã gỡ" cho
; máy chủ quản lý; tên file thêm hậu tố "-thu". Mặc định TẮT: không có /DNoDevice thì bộ cài đầy đủ như cũ.
#ifdef NoDevice
  #define OutSuffix "-thu"
#else
  #define OutSuffix ""
#endif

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
OutputBaseFilename=AIchatREVIT-Setup-{#AppVersion}{#OutSuffix}
Compression=lzma2
SolidCompression=yes
; Chương trình đọc PDF (khoảng 6 MB) được chép giống hệt vào cả bốn đời. Từ điển 64 MB (đơn vị KB; mức "max" mặc định chỉ 8 MB)
; để nén liền (SolidCompression) thấy được bản trùng giữa các đời (chủ dự án chốt 22/12/2026). Giải nén cần khoảng 64 MB bộ
; nhớ; nén cần khoảng 750 MB nên chạy bộ nén ở tiến trình riêng, tránh hết bộ nhớ của ISCC 32 bit.
; Tài liệu Inno Setup (tra 22/12/2026): jrsoftware.org/ishelp/topic_setup_lzmadictionarysize.htm, topic_setup_compression.htm,
; topic_setup_lzmauseseparateprocess.htm, topic_setup_solidcompression.htm.
LZMADictionarySize=65536
LZMAUseSeparateProcess=yes
SetupLogging=yes
; Ký số: chỉ có khi build.ps1 định nghĩa SignToolName (kèm /S<tên>=<lệnh> trỏ tới installer\sign.ps1).
#ifdef SignToolName
SignTool={#SignToolName}
SignedUninstaller=yes
#endif

[Languages]
; Default.isl của Inno Setup đọc trước, file tiếng Việt tự viết trong repo đè lên mọi câu (build.ps1 kiểm đủ câu).
Name: "vi"; MessagesFile: "compiler:Default.isl,Vietnamese.isl"

[Files]
; Chương trình phụ của bước key đứng ĐẦU danh sách: nén liền (SolidCompression) phải giải nén mọi file đứng trước mới lấy được nó,
; và ExtractTemporaryFile lấy file trùng tên đầu tiên (AIchatREVIT.Device.dll cũng có trong out\Revit<đời>). dontcopy: không cài.
#ifdef NeedKey
Source: "{#KeyHelperDir}\*"; Flags: dontcopy
#endif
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
  { Chờ máy chủ quản lý trả lời khi báo "đã gỡ" (giây). Bằng DeviceLimits.UninstallReportTimeoutSeconds của add-in. }
  UninstallReportSeconds = 5;
  { Số phiên bản và ngày đóng gói của bộ cài này: build.ps1 truyền /DAppVersion (từ Directory.Build.props) và /DBuildDate. }
  InstallerVersion = '{#AppVersion}';
  InstallerBuildDate = '{#BuildDate}';
  { Link web app của chủ dự án luôn có dạng này (giao-thuc.md mục 2); link khác trong bao-go.txt thì không gọi. }
  WebAppPrefix = 'https://script.google.com/macros/s/';

var
  RevitVersions: array[0..3] of String;
  RevitDetected: array[0..3] of Boolean;
  RevitPreviouslyInstalled: array[0..3] of Boolean;
  RevitWanted: array[0..3] of Boolean;
  RevitParamError: String;
  RevitPage: TInputOptionWizardPage;
  ClaudePage: TOutputMsgWizardPage;
  ClaudeStatusLabel: TNewStaticText;
  DataPage: TOutputMsgMemoWizardPage;
  DataAgreeCheck: TNewCheckBox;
#ifdef NeedKey
  KeyPage: TWizardPage;
  KeyProgress: TOutputProgressWizardPage;
  KeyGuideLabel, KeyMachineCaption, KeyCaption, KeyStatusLabel: TNewStaticText;
  KeyMachineEdit: TNewEdit;
  KeyMemo: TNewMemo;
  KeyCopyButton, KeyResendButton, KeyRetryButton: TNewButton;
  { Máy này được cài (không phải hỏi key, hoặc đã nhập key đúng). }
  KeyPassed: Boolean;
  { Không cho bấm Tiếp ở trang key (máy bị khoá, không đọc được mã máy, chương trình phụ không chạy được...). }
  KeyBlocked: Boolean;
  KeyState, KeyMachine: String;
  KeyExtracted: Boolean;
#endif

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

{ ---------- Trang "Dữ liệu add-in gửi cho chủ plugin" (spec.md mục 12, Đ7, Đ17) ---------- }

{ Tên tài khoản Windows và tên máy hiện nguyên văn: đó đúng là chữ add-in gửi đi (Đ7). }
function DataPageText: String;
var
  Template: String;
begin
  { %n là xuống dòng; đổi trước khi chèn tên, để tên máy hay tên tài khoản có chữ "%n" vẫn hiện nguyên văn. }
#ifdef NeedKey
  Template := CustomMessage('DataPageTextKey');
#else
  Template := CustomMessage('DataPageText');
#endif
  StringChangeEx(Template, '%n', #13#10, True);
  Result := FmtMessage(Template, [GetComputerNameString, GetUserNameString]);
end;

{ Ô chữ của trang nhận chữ dạng AnsiString: chữ có dấu phải đi dưới dạng RTF với mã \uN, nếu không sẽ thành dấu "?". }
function ToRtf(const Text: String): AnsiString;
var
  I, Code: Integer;
  C: Char;
  Plain: String;
begin
  Plain := Text;
  StringChangeEx(Plain, #13#10, #10, True);
  Result := '{\rtf1\ansi\deff0\uc1{\fonttbl{\f0\fnil Segoe UI;}}\f0\fs18 ';
  for I := 1 to Length(Plain) do
  begin
    C := Plain[I];
    Code := Ord(C);
    if (C = #13) or (C = #10) then
      Result := Result + '\par '
    else if (C = '\') or (C = '{') or (C = '}') then
      Result := Result + '\' + C
    else if Code > 126 then
    begin
      if Code > 32767 then
        Code := Code - 65536;
      Result := Result + '\u' + IntToStr(Code) + '?';
    end
    else
      Result := Result + C;
  end;
  Result := Result + '}';
end;

procedure DataAgreeClick(Sender: TObject);
begin
  WizardForm.NextButton.Enabled := DataAgreeCheck.Checked;
end;

procedure CreateDataPage;
begin
  DataPage := CreateOutputMsgMemoPage(ClaudePage.ID, CustomMessage('DataPageCaption'), CustomMessage('DataPageDescription'),
    CustomMessage('DataPageSubCaption'), ToRtf(DataPageText));
  { Ô tích đặt SÁT ĐÁY vùng nội dung của trang, ô chữ chiếm phần còn lại (có thanh cuộn). Không tính từ
    "SurfaceHeight - số cứng": ô chữ bắt đầu dưới dòng giới thiệu (nhiều dòng khi tỷ lệ Windows lớn), nên chiều cao
    cũ làm ô chữ tràn quá đáy và đẩy ô tích ra ngoài cửa sổ (lỗi thử tay 10/12/2026). }
  DataAgreeCheck := TNewCheckBox.Create(DataPage);
  DataAgreeCheck.Parent := DataPage.Surface;
  DataAgreeCheck.Height := ScaleY(20);
  DataAgreeCheck.Top := DataPage.SurfaceHeight - DataAgreeCheck.Height;
  DataAgreeCheck.Left := 0;
  DataAgreeCheck.Width := DataPage.SurfaceWidth;
  DataAgreeCheck.Anchors := [akLeft, akRight, akBottom];
  DataPage.RichEditViewer.Height := DataAgreeCheck.Top - ScaleY(8) - DataPage.RichEditViewer.Top;
  DataAgreeCheck.Caption := CustomMessage('DataAgree');
  DataAgreeCheck.Checked := False;
  DataAgreeCheck.OnClick := @DataAgreeClick;
end;

{ ---------- Key lúc cài đặt (chỉ bản chính thức, /DNeedKey) ---------- }

#ifdef NeedKey
{ Cài đè lên bản đang có (mục gỡ cài đặt của chính người dùng, hoặc file .addin ở một đời): không hỏi key. }
function IsUpgradeInstall: Boolean;
var
  I: Integer;
begin
  Result := RegKeyExists(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{' + '{#AppGuid}' + '}_is1');
  for I := 0 to RevitCount - 1 do
    if RevitPreviouslyInstalled[I] then
      Result := True;
end;

{ Cùng cách ghép như ChatTexts.ContactPhrase của add-in. }
function ContactPhrase: String;
var
  Name, Phone: String;
begin
  Name := '{#ContactName}';
  Phone := '{#ContactPhone}';
  if Phone = '' then
    Result := Name
  else if Name = '' then
    Result := FmtMessage(CustomMessage('KeyContactPhone'), [Phone])
  else
    Result := FmtMessage(CustomMessage('KeyContactBoth'), [Name, Phone]);
end;

function SelectedRevits: String;
var
  I: Integer;
begin
  Result := '';
  for I := 0 to RevitCount - 1 do
    if RevitWanted[I] then
    begin
      if Result <> '' then
        Result := Result + ',';
      Result := Result + RevitVersions[I];
    end;
end;

{ Chạy chương trình phụ một lần. Trả tên mã kết quả (SetupKeyCommand.Code); 'HELPER' khi không chạy được hay không có kết quả:
  không bao giờ tự cho qua. Key đi qua file tạm, không qua dòng lệnh. }
function RunKeyHelper(const Action, KeyText: String): String;
var
  ResultFile, KeyFile, Params: String;
  Lines: TArrayOfString;
  ResultCode: Integer;
begin
  Result := 'HELPER';
  try
    if not KeyExtracted then
    begin
      ExtractTemporaryFile('AIchatREVIT.SetupKey.exe');
      ExtractTemporaryFile('AIchatREVIT.Device.dll');
      ExtractTemporaryFile('AIchatREVIT.Json.dll');
      KeyExtracted := True;
    end;
    ResultFile := ExpandConstant('{tmp}\key-result.txt');
    KeyFile := ExpandConstant('{tmp}\key-input.txt');
    DeleteFile(ResultFile);
    Params := Action + ' "' + ResultFile + '" "' + InstallerVersion + '" "' + SelectedRevits + '"';
    if Action = 'key' then
    begin
      SetArrayLength(Lines, 1);
      Lines[0] := KeyText;
      if not SaveStringsToUTF8File(KeyFile, Lines, False) then
        Exit;
      Params := Params + ' "' + KeyFile + '"';
    end;
    if Exec(ExpandConstant('{tmp}\AIchatREVIT.SetupKey.exe'), Params, ExpandConstant('{tmp}'), SW_HIDE, ewWaitUntilTerminated, ResultCode) then
    begin
      if (ResultCode = 0) and LoadStringsFromFile(ResultFile, Lines) and (GetArrayLength(Lines) > 0) then
      begin
        Result := Trim(Lines[0]);
        if (GetArrayLength(Lines) > 1) and (Trim(Lines[1]) <> '') then
          KeyMachine := Trim(Lines[1]);
      end;
    end;
    DeleteFile(KeyFile);
  except
    Log('Install key check failed: ' + GetExceptionMessage);
  end;
  Log('Install key check: ' + Action + ' = ' + Result);
end;

function IsKeyAccepted(const Code: String): Boolean;
begin
  Result := (Code = 'NOT_NEEDED') or (Code = 'KEY_OK');
end;

{ Câu hiện cho khách theo mã kết quả; '' khi không có gì để báo. Mã lạ: coi như chương trình phụ hỏng. }
function KeyMessage(const Code: String): String;
begin
  if (Code = 'NOT_NEEDED') or (Code = 'KEY_OK') or (Code = 'NEED_KEY') or (Code = 'NEED_KEY_SENT') then
    Result := ''
  else if Code = 'NEED_KEY_SENT_BEFORE' then
    Result := CustomMessage('KeySentBefore')
  else if Code = 'NEED_KEY_NOT_SENT' then
    Result := FmtMessage(CustomMessage('KeyNotSent'), [ContactPhrase])
  else if Code = 'KEY_FORMAT' then
    Result := CustomMessage('KeyBadFormat')
  else if Code = 'KEY_WRONG' then
    Result := CustomMessage('KeyWrong')
  else if Code = 'TOO_MANY' then
    Result := CustomMessage('KeyTooMany')
  else if Code = 'BUSY' then
    Result := CustomMessage('KeyServerBusy')
  else if Code = 'NO_NETWORK' then
    Result := FmtMessage(CustomMessage('KeyNoNetwork'), [ContactPhrase])
  else if (Code = 'NOT_READY') or (Code = 'BAD_DATA') then
    Result := FmtMessage(CustomMessage('KeyServerNotReady'), [ContactPhrase])
  else if Code = 'DISABLED' then
    Result := FmtMessage(CustomMessage('KeyMachineDisabled'), [ContactPhrase])
  else if Code = 'NO_MACHINE_CODE' then
    Result := CustomMessage('KeyNoMachineCode')
  else if Code = 'NOT_CONNECTED' then
    Result := CustomMessage('KeyNotConnected')
  else if Code = 'OFFLINE_INVALID' then
    Result := CustomMessage('KeyOfflineInvalid')
  else if Code = 'OFFLINE_EXPIRED' then
    Result := CustomMessage('KeyOfflineExpired')
  else if Code = 'OFFLINE_OLD' then
    Result := CustomMessage('KeyOfflineOld')
  else if Code = 'WRONG_MACHINE' then
    Result := CustomMessage('KeyWrongMachine')
  else
    Result := FmtMessage(CustomMessage('KeyHelperFailed'), [ContactPhrase]);
end;

{ Những lỗi có nút "Thử lại" (hỏi lại máy chủ). }
function CanRetry(const Code: String): Boolean;
begin
  Result := (Code = 'NO_NETWORK') or (Code = 'NOT_READY') or (Code = 'BAD_DATA') or (Code = 'BUSY') or (Code = 'DISABLED')
    or (Code = 'HELPER');
end;

{ Khách phải luôn thấy số liên hệ trên trang key. Mã nào có câu riêng không kèm số thì ghép thêm một câu đã duyệt có số
  (không viết câu mới): bận, chưa nối máy chủ, chưa rõ đã gửi email chưa: "Máy chủ quản lý chưa sẵn sàng. Liên hệ …";
  không đọc được mã máy: "Không kiểm tra được key trên máy này … Liên hệ …". }
function KeyContactFallback(const Code: String): String;
begin
  Result := '';
  if (Code = 'BUSY') or (Code = 'NOT_CONNECTED') or (Code = 'NEED_KEY') then
    Result := FmtMessage(CustomMessage('KeyServerNotReady'), [ContactPhrase])
  else if Code = 'NO_MACHINE_CODE' then
    Result := FmtMessage(CustomMessage('KeyHelperFailed'), [ContactPhrase]);
end;

function HasContact(const Text: String): Boolean;
begin
  Result := Pos(ContactPhrase, Text) > 0;
end;

{ Đưa kết quả lên trang key. Submitted: kết quả của việc kiểm key (giữ nguyên hướng dẫn và nút đang có). }
procedure ShowKeyResult(const Code: String; const Submitted: Boolean);
var
  Sent: Boolean;
  Previous, Status: String;
begin
  KeyState := Code;
  KeyBlocked := (Code = 'DISABLED') or (Code = 'NOT_CONNECTED') or (Code = 'NO_MACHINE_CODE') or (Code = 'HELPER');
  Previous := KeyStatusLabel.Caption;
  Status := KeyMessage(Code);
  KeyMachineEdit.Text := KeyMachine;
  KeyCopyButton.Enabled := KeyMachine <> '';
  KeyMemo.Enabled := not KeyBlocked;
  if not Submitted then
  begin
    Sent := (Code = 'NEED_KEY_SENT') or (Code = 'NEED_KEY_SENT_BEFORE');
    if Sent then
      KeyGuideLabel.Caption := FmtMessage(CustomMessage('KeyGuide'), [ContactPhrase])
    else if Code = 'NEED_KEY_NOT_SENT' then
    begin
      { Đặt ở chỗ hướng dẫn để còn nguyên khi dòng trạng thái đổi sau lần nhập key. }
      KeyGuideLabel.Caption := Status;
      Status := '';
    end
    else
      KeyGuideLabel.Caption := KeyContactFallback(Code);
    KeyResendButton.Visible := Sent or (Code = 'NEED_KEY') or (Code = 'NEED_KEY_NOT_SENT');
    KeyRetryButton.Visible := CanRetry(Code);
  end
  else
  begin
    { Câu cũ có số liên hệ mà câu mới không có (vd mất mạng rồi dán mã sai): chuyển câu cũ lên chỗ hướng dẫn, không để mất số. }
    if (KeyGuideLabel.Caption = '') and HasContact(Previous) and not HasContact(Status) then
      KeyGuideLabel.Caption := Previous;
    if CanRetry(Code) then
      KeyRetryButton.Visible := True;
  end;
  KeyStatusLabel.Caption := Status;
  { "Thử lại" đứng cạnh "Gửi lại yêu cầu"; không có nút đó thì đứng vào chỗ của nó. }
  if KeyResendButton.Visible then
    KeyRetryButton.Left := KeyResendButton.Left + KeyResendButton.Width + ScaleX(8)
  else
    KeyRetryButton.Left := KeyResendButton.Left;
end;

{ "Đang gửi yêu cầu…" trong lúc chờ chương trình phụ (tối đa thời gian chờ máy chủ). }
function RunKeyHelperWithProgress(const Action, KeyText: String): String;
begin
  KeyProgress.SetText(CustomMessage('KeySending'), '');
  KeyProgress.Show;
  try
    Result := RunKeyHelper(Action, KeyText);
  finally
    KeyProgress.Hide;
  end;
end;

procedure RequestKey(const Action: String);
var
  Code: String;
begin
  Code := RunKeyHelperWithProgress(Action, '');
  KeyPassed := IsKeyAccepted(Code);
  ShowKeyResult(Code, False);
end;

procedure KeyCopyClick(Sender: TObject);
begin
  KeyMachineEdit.SelectAll;
  SendMessage(KeyMachineEdit.Handle, $0301 { WM_COPY }, 0, 0);
end;

{ Gửi lại yêu cầu (gửi email) hoặc Thử lại: máy chủ bảo không cần key nữa thì đi tiếp luôn. }
procedure KeyAgain(const Action: String);
begin
  RequestKey(Action);
  WizardForm.NextButton.Enabled := not KeyBlocked;
  if KeyPassed then
    WizardForm.NextButton.OnClick(WizardForm.NextButton);
end;

procedure KeyResendClick(Sender: TObject);
begin
  KeyAgain('resend');
end;

procedure KeyRetryClick(Sender: TObject);
begin
  KeyAgain('check');
end;

function NewKeyLabel(const Caption: String; const Top, Width, Height: Integer): TNewStaticText;
begin
  Result := TNewStaticText.Create(KeyPage);
  Result.Parent := KeyPage.Surface;
  Result.AutoSize := False;
  Result.WordWrap := True;
  Result.Left := 0;
  Result.Top := Top;
  Result.Width := Width;
  Result.Height := Height;
  Result.Caption := Caption;
end;

function NewKeyButton(const Caption: String; const Left, Top, Width: Integer): TNewButton;
begin
  Result := TNewButton.Create(KeyPage);
  Result.Parent := KeyPage.Surface;
  Result.Left := Left;
  Result.Top := Top;
  Result.Width := Width;
  Result.Height := ScaleY(23);
  Result.Caption := Caption;
end;

procedure CreateKeyPage;
var
  Top, LabelWidth: Integer;
begin
  KeyPage := CreateCustomPage(DataPage.ID, CustomMessage('KeyPageCaption'), CustomMessage('KeyPageDescription'));
  KeyProgress := CreateOutputProgressPage(CustomMessage('KeyPageCaption'), CustomMessage('KeyPageDescription'));

  KeyGuideLabel := NewKeyLabel('', 0, KeyPage.SurfaceWidth, ScaleY(48));
  Top := KeyGuideLabel.Top + KeyGuideLabel.Height + ScaleY(6);
  LabelWidth := ScaleX(88);

  KeyMachineCaption := NewKeyLabel(CustomMessage('KeyMachineLabel'), Top + ScaleY(4), LabelWidth, ScaleY(17));
  KeyMachineEdit := TNewEdit.Create(KeyPage);
  KeyMachineEdit.Parent := KeyPage.Surface;
  KeyMachineEdit.Left := LabelWidth;
  KeyMachineEdit.Top := Top;
  KeyMachineEdit.Width := ScaleX(170);
  KeyMachineEdit.ReadOnly := True;
  KeyCopyButton := NewKeyButton(CustomMessage('KeyCopyButton'), KeyMachineEdit.Left + KeyMachineEdit.Width + ScaleX(8), Top, ScaleX(110));
  KeyCopyButton.OnClick := @KeyCopyClick;
  Top := Top + KeyMachineEdit.Height + ScaleY(10);

  KeyCaption := NewKeyLabel(CustomMessage('KeyLabel'), Top + ScaleY(4), LabelWidth, ScaleY(17));
  KeyMemo := TNewMemo.Create(KeyPage);
  KeyMemo.Parent := KeyPage.Surface;
  KeyMemo.Left := LabelWidth;
  KeyMemo.Top := Top;
  KeyMemo.Width := KeyPage.SurfaceWidth - LabelWidth;
  KeyMemo.Height := ScaleY(48);
  KeyMemo.ScrollBars := ssVertical;
  KeyMemo.WantReturns := False;
  Top := Top + KeyMemo.Height + ScaleY(8);

  KeyResendButton := NewKeyButton(CustomMessage('KeyResendButton'), LabelWidth, Top, ScaleX(130));
  KeyResendButton.OnClick := @KeyResendClick;
  KeyRetryButton := NewKeyButton(CustomMessage('KeyRetryButton'), KeyResendButton.Left + KeyResendButton.Width + ScaleX(8), Top, ScaleX(100));
  KeyRetryButton.OnClick := @KeyRetryClick;
  KeyResendButton.Visible := False;
  KeyRetryButton.Visible := False;
  Top := Top + KeyResendButton.Height + ScaleY(8);

  KeyStatusLabel := NewKeyLabel('', Top, KeyPage.SurfaceWidth, ScaleY(48));
end;

{ Cài im lặng lần đầu: giấy tờ còn trên máy thì qua; không thì phải có /KEYCAI (thiếu: không gửi gì), sai thì dừng. }
function SilentKeyGate: String;
var
  Code, Value: String;
begin
  Result := '';
  Code := RunKeyHelper('local', '');
  if IsKeyAccepted(Code) then
    Exit;
  if Code = 'NEED_KEY' then
  begin
    Value := Trim(ExpandConstant('{param:KEYCAI|}'));
    if Value = '' then
    begin
      { Dòng này để bài thử cài phân biệt "thiếu /KEYCAI" với "chương trình phụ hỏng" (cùng mã thoát 7). }
      Log('Silent first install without /KEYCAI: nothing is sent, nothing is installed.');
      Result := CustomMessage('KeySilentMissing');
      Exit;
    end;
    Code := RunKeyHelper('key', Value);
    if IsKeyAccepted(Code) then
      Exit;
  end;
  Result := KeyMessage(Code);
  if Result = '' then
    Result := FmtMessage(CustomMessage('KeyHelperFailed'), [ContactPhrase]);
end;
#endif

{ ---------- Báo số phiên bản (tiêu đề cửa sổ, trang chào) ---------- }

{ Bản đang cài trên máy (Apps & features của chính người dùng, HKCU); trống nếu chưa cài. Khoá do Inno Setup ghi
  theo AppId. }
function InstalledVersion: String;
begin
  Result := '';
  if not RegQueryStringValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{' + '{#AppGuid}' + '}_is1', 'DisplayVersion', Result) then
    Result := '';
  Result := Trim(Result);
end;

procedure ShowVersionInfo;
var
  Old, Text: String;
begin
  WizardForm.Caption := FmtMessage(CustomMessage('SetupTitleVersioned'), ['AIchatREVIT', InstallerVersion]);
  Text := WizardForm.WelcomeLabel2.Caption + #13#10#13#10
    + FmtMessage(CustomMessage('WelcomeVersionLine'), [InstallerVersion, InstallerBuildDate]);
  Old := InstalledVersion;
  { Bản đang có trùng bản này (cài lại) thì không có gì để "nâng lên". }
  if (Old <> '') and (Old <> InstallerVersion) then
    Text := Text + #13#10 + FmtMessage(CustomMessage('WelcomeUpgradeLine'), [Old, InstallerVersion]);
  WizardForm.WelcomeLabel2.Caption := Text;
  Log('Installer version ' + InstallerVersion + ', build date ' + InstallerBuildDate + ', installed before: ' + Old);
end;

{ ---------- Khởi động bộ cài ---------- }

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
  ShowVersionInfo;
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
#ifndef NoDevice
  CreateDataPage;
#endif
#ifdef NeedKey
  CreateKeyPage;
#endif
end;

function ShouldSkipPage(PageID: Integer): Boolean;
begin
  Result := False;
  if (ClaudePage <> nil) and (PageID = ClaudePage.ID) then
    Result := ClaudeCodeFound;
  { Cài im lặng không hiện trang nào: bỏ qua trang dữ liệu, nếu không nút Tiếp bị khoá làm bộ cài dừng (mã thoát 1). }
  if (DataPage <> nil) and (PageID = DataPage.ID) then
    Result := WizardSilent;
#ifdef NeedKey
  { Cài im lặng kiểm key ở PrepareToInstall. }
  if (KeyPage <> nil) and (PageID = KeyPage.ID) then
    Result := WizardSilent or IsUpgradeInstall or KeyPassed;
#endif
end;

procedure CurPageChanged(CurPageID: Integer);
begin
  if (ClaudePage <> nil) and (CurPageID = ClaudePage.ID) then
    UpdateClaudeStatus;
  { Chưa tích "Tôi đồng ý" thì chưa bấm Tiếp được. }
  if (DataPage <> nil) and (CurPageID = DataPage.ID) and not WizardSilent then
    WizardForm.NextButton.Enabled := DataAgreeCheck.Checked;
#ifdef NeedKey
  if (KeyPage <> nil) and (CurPageID = KeyPage.ID) then
    WizardForm.NextButton.Enabled := not KeyBlocked;
#endif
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
  { Cài im lặng (/SILENT, /VERYSILENT) không hiện trang nên không có ô để tích: người chạy lệnh cài im lặng (quản trị
    máy) chịu trách nhiệm báo cho người dùng; add-in vẫn hỏi lại trong màn hình lần chạy đầu. }
  if (DataPage <> nil) and (CurPageID = DataPage.ID) and not WizardSilent and not DataAgreeCheck.Checked then
  begin
    MsgBox(CustomMessage('DataAgreeRequired'), mbError, MB_OK);
    Result := False;
  end;
#ifdef NeedKey
  { Chỉ sau khi đã đồng ý mới được hỏi máy chủ (xin key). }
  if (DataPage <> nil) and (CurPageID = DataPage.ID) and not WizardSilent and Result and not IsUpgradeInstall and not KeyPassed then
    RequestKey('check');
  if (KeyPage <> nil) and (CurPageID = KeyPage.ID) and not WizardSilent and not KeyPassed then
  begin
    ShowKeyResult(RunKeyHelperWithProgress('key', Trim(KeyMemo.Text)), True);
    KeyPassed := IsKeyAccepted(KeyState);
    WizardForm.NextButton.Enabled := not KeyBlocked;
    Result := KeyPassed;
  end;
#endif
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
#ifdef NeedKey
  { Cổng cuối, đứng sau mọi trang: lần cài đầu mà chưa qua bước key thì không chép gì. }
  if not IsUpgradeInstall and not KeyPassed then
  begin
    if WizardSilent then
      Result := SilentKeyGate
    else
      Result := FmtMessage(CustomMessage('KeyHelperFailed'), [ContactPhrase]);
  end;
#endif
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

{ ---------- Báo "đã gỡ" cho máy chủ quản lý (giao-thuc.md mục 2.2) ---------- }

function IsHexUpper(const C: Char): Boolean;
begin
  Result := ((C >= '0') and (C <= '9')) or ((C >= 'A') and (C <= 'F'));
end;

{ RVT-XXXX-XXXX-XXXX, X là chữ số hex viết hoa. }
function IsMachineCode(const Value: String): Boolean;
var
  I: Integer;
begin
  Result := (Length(Value) = 18) and (Copy(Value, 1, 4) = 'RVT-') and (Value[9] = '-') and (Value[14] = '-');
  if Result then
    for I := 5 to 18 do
      if (I <> 9) and (I <> 14) and not IsHexUpper(Value[I]) then
        Result := False;
end;

{ Chỉ chữ, số và - _ . (mã web app, số phiên bản): không có ký tự nào đổi được ý nghĩa của link. }
function IsSafeToken(const Value: String; const MaxLength: Integer): Boolean;
var
  I: Integer;
  C: Char;
begin
  Result := (Length(Value) > 0) and (Length(Value) <= MaxLength);
  if Result then
    for I := 1 to Length(Value) do
    begin
      C := Value[I];
      if not (((C >= '0') and (C <= '9')) or ((C >= 'A') and (C <= 'Z')) or ((C >= 'a') and (C <= 'z')) or (C = '-') or (C = '_') or (C = '.')) then
        Result := False;
    end;
end;

function ReportValue(const Lines: TArrayOfString; const Key: String): String;
var
  I: Integer;
begin
  Result := '';
  for I := 0 to GetArrayLength(Lines) - 1 do
    if Pos(Key + '=', Lines[I]) = 1 then
      Result := Trim(Copy(Lines[I], Length(Key) + 2, Length(Lines[I])));
end;

{ Đọc bao-go.txt add-in ghi (chỉ có khi bản add-in đã nối máy chủ), kiểm dạng từng giá trị, gửi một GET, chờ tối đa
  UninstallReportSeconds giây. Mọi lỗi (không có file, không có mạng, máy chủ hỏng) đều bỏ qua: gỡ cài đặt vẫn xong. }
procedure ReportUninstall;
var
  FileName, MachineCode, Link, AppId, Version, Url: String;
  Lines: TArrayOfString;
  Http: Variant;
  Answered: Boolean;
begin
  FileName := ExpandConstant('{localappdata}\AIchatREVIT\thiet-bi\bao-go.txt');
  if not FileExists(FileName) or not LoadStringsFromFile(FileName, Lines) then
    Exit;
  MachineCode := ReportValue(Lines, 'maMay');
  Link := ReportValue(Lines, 'link');
  Version := ReportValue(Lines, 'phienBan');
  if not IsMachineCode(MachineCode) or (Pos(WebAppPrefix, Link) <> 1) or (Copy(Link, Length(Link) - 4, 5) <> '/exec') then
  begin
    Log('Uninstall report skipped: bao-go.txt is not valid');
    Exit;
  end;
  AppId := Copy(Link, Length(WebAppPrefix) + 1, Length(Link) - Length(WebAppPrefix) - 5);
  if not IsSafeToken(AppId, 200) then
  begin
    Log('Uninstall report skipped: web app link is not valid');
    Exit;
  end;
  Url := WebAppPrefix + AppId + '/exec?viec=daGo&maMay=' + MachineCode;
  if IsSafeToken(Version, 32) then
    Url := Url + '&phienBan=' + Version;
  try
    Http := CreateOleObject('WinHttp.WinHttpRequest.5.1');
    Http.SetTimeouts(UninstallReportSeconds * 1000, UninstallReportSeconds * 1000, UninstallReportSeconds * 1000, UninstallReportSeconds * 1000);
    Http.Open('GET', Url, True);
    Http.Send('');
    Answered := Http.WaitForResponse(UninstallReportSeconds);
    if Answered then
      Log('Uninstall report sent')
    else
      Log('Uninstall report: no answer in time');
  except
    Log('Uninstall report not sent: ' + GetExceptionMessage);
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
#ifndef NoDevice
  if CurUninstallStep = usUninstall then
    ReportUninstall;
#endif
end;
