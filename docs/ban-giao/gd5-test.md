# Bàn giao bước test giai đoạn 5 (Skill vẽ)

Bước test giai đoạn 5 do một agent chưa viết phần nào của giai đoạn 5 làm, trên nhánh `rvt/gd5-test` tách từ `d492d8c`
(commit cuối của `rvt/gd5-skill-ve`; commit mã cuối của giai đoạn 5 là `e86edb4`). Gồm cả phần bổ sung 09/12/2026: ba
nhãn `Default` / `You` / `Admin`, mở skill bằng Word, PDF, Markdown. Máy làm việc: Linux, .NET SDK 10.0.405; CI Windows
chạy ba nền.

## Tiến độ

| Mốc | Việc | Commit | Kết quả |
| --- | --- | --- | --- |
| 1 | Rà mã, thử phá, sửa lỗi, thêm test (`SkillHardeningTests.cs`, kiểm tĩnh chặt hơn) | `db5df5e` | Linux: build bốn đời 0 cảnh báo, test 842/842 (ba lần liền), biên dịch đủ ba nền test |
| 2 | Làm hỏng mã bằng tay (12 điểm + 4 biến thể), thêm test cho chỗ test không bắt | `db5df5e` | Xem "Kết quả làm hỏng mã" |
| 3 | CI lần 1 (`48252542315`): đỏ, 2 test mới lỗi riêng trên net48 (cách dựng file thử, không phải lỗi mã add-in); sửa test, thêm test Word lưu kiểu đổi tên | `b9508b1` | Linux 843/843 ba lần liền; build bốn đời 0 cảnh báo |
| 4 | CI lần 2 (`48253318487`) trên commit mã cuối `b9508b1` | `b9508b1` | **Xanh**: net48 841/841, net8.0 843/843, net10.0 843/843; thăm dò PDF cả ba nền `exit=0` |
| 5 | Bàn giao, checklist, tài liệu | commit cuối của nhánh (chỉ tài liệu) | — |

## Đã kiểm gì

- Đọc toàn bộ mã giai đoạn 5: `src/AIchatREVIT.Skills/` (lưu trữ, nhãn, nhập / xuất, .docx, lệnh MCP), `src/AIchatREVIT.Chat/Skills/`
  (PDF qua XPS, hỏi ứng dụng mặc định), view model mục Skill vẽ, `SkillHost`, phần nối vào khung chat và MCP.
- Thử phá bằng file dựng trong test lúc chạy, trong thư mục tạm riêng của từng test (không commit file nhị phân; bom nén
  chỉ đủ vượt `SkillLimits`): tên lạ, bảng mã, file nén nói dối cỡ, lối tắt thư mục (symlink), .docx kiểu Word và .docx
  độc, `read_skill` với chữ lạ, xuất ghi đè, view model với dispatcher giữ việc lại (không chạy ngay như `InlineUiDispatcher`).
- Kiểm lại các test giai đoạn 5 đã sửa ở `UiHygieneTests`, `SchemaTests`, `BuildLayoutTests`: chỉ thêm khoá theme / tên
  lệnh / file mới, không nới điều kiện nào.
- Đối chiếu bảng con số trong `docs/ban-giao/gd5.md` với `SkillLimits.cs`: khớp cả 18 số.
- Skill mẫu: chỉ nhắc lệnh và tham số có thật (giờ kiểm cả tên một từ như `closed`, `polyline`), có trong
  `out/Revit<đời>/AIchatREVIT/skills/` cả bốn đời (2 skill mỗi đời).
- Log lần chạy CI `48246703547` của giai đoạn 5, bước "Thử tạo PDF của Skill vẽ" (xem "Kết quả tìm lỗ hổng", mục PDF).
- Lệnh `claude`: không chạy lệnh nào (không cần); không đọc `~/.claude/`.

Lệnh đã chạy (Linux, `DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1`):

- `dotnet build src/AIchatREVIT.Addin -c Release -p:RevitVersion=2024` (rồi 2025, 2026, 2027): 0 cảnh báo, 0 lỗi.
- `dotnet build tests/AIchatREVIT.PdfProbe -c Release`: 0 cảnh báo.
- `dotnet test tests/AIchatREVIT.Tests -c Release`: 843/843 (trước bước test: 749), ba lần liền sau lần sửa cuối.
- `dotnet build tests/AIchatREVIT.Tests -c Release -p:AllTestFrameworks=true`: 0 cảnh báo, 0 lỗi (net48, net8.0, net10.0).

## Danh sách lỗi

| # | Lỗi | Mức | Đã sửa ở | Test |
| --- | --- | --- | --- | --- |
| 1 | Mở `.md` bằng Notepad gọi tên trơn `notepad.exe` qua shell: Windows tìm cả thư mục hiện hành của Revit và `PATH`, một `notepad.exe` lạ đặt ở đó sẽ chạy | Cao | `ExternalEditing.cs`: đường dẫn đầy đủ trong thư mục hệ thống, `UseShellExecute = false` | `Notepad_IsCalledByFullSystemPath_NeverByBareName`, `SkillStaticRulesTests.Notepad_OnlyByFullSystemPath` |
| 2 | Không chặn lối tắt thư mục (symlink / junction): thư mục con trong `skills\` trỏ sang `Default`, `.claude` hay chỗ khác thì add-in đọc và ghi qua nó; file tạm bị thay bằng lối tắt thì bị đọc / mở; chọn `SKILL.md` qua lối tắt vào `.claude` thì thêm được | Cao | `SkillFileStore` (`PassesThroughLink`, `FinalPathOf`, `Guard`), `SkillLibrary.ReadFolder`, `ExternalEditing`, `AdminSkillSource`, `SkillImporter` | `Links_AreNeverFollowed_…`, `ExternalEdit_TempFileReplacedByLink_…`, `FinalPath_IsOnlyAskedOnWindows` |
| 3 | `XpsPrint.dll`, `shlwapi.dll` nạp theo tên trơn: Windows tìm cả thư mục hiện hành (DLL giả) | Trung bình | `XpsPdfRenderer.cs`, `WindowsFileAssociations.cs`: `DefaultDllImportSearchPaths(System32)` | `NativeCalls_OnlyKnownSystemDlls_AndSkillCodeLoadsThemFromSystem32Only` |
| 4 | Hằng `ASSOCSTR_APPID` đặt 20 (thật ra là `ASSOCSTR_PROGID`): máy còn ProgID sót của Word đã gỡ vẫn hiện "Word" mở được | Trung bình | `WindowsFileAssociations.cs`: 21 | `FileAssociations_AskForTheRealAppId` |
| 5 | Xuất "Thư mục skill (SKILL.md)" ghi đè `SKILL.md` đã có mà không hỏi (hộp chọn thư mục không hỏi) | Trung bình | `SkillsPanelViewModel.Export`, `SkillTexts` (hộp "Ghi đè skill đã có") | `ExportFolder_AsksBeforeOverwriting_AndKeepsTheOldFileWhenRefused` |
| 6 | Chỗ cắm phần D (`VerifiedAdminSkillFolder`) so nội dung bằng FNV-1a 64 bit: giả được nội dung khác cùng mã | Trung bình | `AdminSkillSource.cs`, `SkillDocument.ContentSha256`, SHA-256 tự viết trong `ContentHash` | `AdminManifest_UsesSha256_…`, `SkillLibraryTests.VerifiedAdminFolder_…` |
| 7 | Nguồn Admin trả hai skill trùng tên thì `ToDictionary` ném lỗi, cả thư viện skill không nạp | Trung bình | `SkillLibrary.SafeAdmin` (bỏ trùng, giữ bản đầu) | `AdminSource_WithDuplicateNames_DoesNotBreakTheLibrary` |
| 8 | File `.md` lưu ANSI bị thay ký tự lạ không báo; file UTF-16 bị báo sai "ký tự điều khiển" | Trung bình | `SkillFileStore.Utf8Decode`: UTF-8 chặt, đọc UTF-16 có BOM, báo `SkillErrors.NotUtf8` | `Decode_Utf16WithBom_…`, `NonUtf8SkillInUserFolder_…` |
| 9 | Ký tự nửa cặp UTF-16 (vd trong nháp Claude viết) làm `SkillDocument` ném lỗi khi chuẩn hoá và `DocxWriter` ném lỗi XML: không lưu, không xuất Word được | Thấp | `SkillDocument.ReplaceLoneSurrogates`, `DocxWriter.XmlSafe` | `LoneSurrogates_FromAClaudeDraft_…` |
| 10 | Chú thích cuối trang / cuối bài, ghi chú (comment), hộp chữ chỉ có dạng mới (`mc:Choice` không `Fallback`) bị bỏ **không báo** | Thấp | `DocxReader` (`DroppedContent`) | `Reader_FootnotesCommentsAndTextBoxes_…` |
| 11 | `SkillHost` lỗi thì mục Skill vẽ trống trơn; chữ `ChatTexts.SkillsPlaceholder` còn nói "bản sau", test `ChatViewModelTests.SkillsPlaceholder_*` kiểm chữ không còn hiện | Thấp | `ChatViewModel` (`HasSkills`, `IsSkillsUnavailable`), `ChatPane.xaml`, `ChatTexts.cs` | `SkillsPanel_Toggles_AndExplainsWhenSkillsAreUnavailable` (sửa, không xoá) |
| 12 | Máy in PDF chỉ tìm đúng tên "Microsoft Print to PDF": người dùng đổi tên máy in thì lựa chọn PDF mờ | Thấp | `XpsPdfRenderer.FindPrinter` (tên, rồi tên trình điều khiển) | Không test tự động được (sổ đăng ký Windows); bước thăm dò PDF trên CI chạy đường mới |
| 13 | Kiểm tĩnh bỏ sót: file trong `Chat/Skills/` không được quét; bí danh `Process`, `ProcessStartInfo` ngoài file tên "Skill", P/Invoke `ShellExecute` / `CreateProcess` / `WinExec` không bị bắt | Thấp (test) | `SkillStaticRulesTests` | `SkillCode_IncludesTheChatSkillsFolder`, `NoProcessAliases_…` |
| 14 | `SkillWiringTests` chỉ kiểm tên có gạch dưới: skill mẫu viết sai tên một từ (`closed`, `polyline`, `origin`…) không bị bắt | Thấp (test) | `SkillWiringTests` | thử đổi `closed` → `closd`: test đỏ |
| 15 | Test thiếu: bỏ kiểm đích ghi trong `SkillFileStore.Guard`, hoặc bỏ cửa sổ xem lại sau khi sửa bằng Word / Markdown, không test nào đỏ | Trung bình (test) | thêm test | `Store_GuardsEveryWrite_…`, `ExternalEdit_IsNeverSavedWithoutTheReviewWindow` |
| 16 | Tạo PDF (Mở bằng PDF, Xuất PDF) chạy trên luồng giao diện: Revit đứng tới 60 giây (`PdfRenderTimeout`) nếu máy in treo | Thấp | **Chưa sửa**: in XPS cần luồng STA và WPF; chuyển sang luồng nền là việc lớn, dễ gây lỗi mới. Trên CI tạo PDF mất 1–6 giây | — |

Tìm 16, sửa 15. Lỗi 16 ghi lại để test tổng thể / chủ dự án quyết.

## Kết quả từng điểm kế hoạch bắt kiểm

| # | Điểm | Kết quả | Test |
| --- | --- | --- | --- |
| 1 | Đọc / ghi `SKILL.md` trường hợp biên: tên, BOM, CRLF, bảng mã, cỡ | Đạt sau sửa lỗi 8, 9 | `Names_RefuseOddCharacters_…` (20 tên: dấu chấm / cách cuối, `:`, `\`, ký tự điều khiển, đảo chiều, `CON` / `Nul` / `com1` / `conin`, chữ Kirin, chữ toàn khổ, NFC / NFD, chữ hoa), `Names_LongNames_…`, `Parse_EmptyOrHalfOpenFrontmatter_…`, `Parse_BomAndWindowsNewlines_…`, `Decode_Utf16WithBom_…`, `TooLargeMarkdownFile_…` |
| 2 | File nén: đi ra ngoài thư mục, bom, nén lồng, mục trùng, file hỏng, không để lại gì khi lỗi | Đạt. Giới hạn tính trên byte giải ra thật, cộng dồn qua mọi mục | `Archive_MoreUnsafeEntryNames_…` (10 tên), `Archive_HeaderThatLiesAboutSize_…`, `Archive_NestedZip_…`, `Archive_SymlinkEntry_…`, `FailedImports_LeaveNothingBehind_…` |
| 3 | Script / file chạy được không bao giờ chạy hay chép, có báo | Đạt | `Executables_AreListed_NeverCopied_OnlySkillMdIsSaved` (`.ps1`, `.md.exe`, `.bat`, `.lnk`) |
| 4 | Skill không vượt được giới hạn an toàn | Đạt: nội dung skill đi tới Claude dưới khoá `instructions` kèm lời nhắc; quy tắc gửi Claude nói skill không bỏ qua được xác nhận xoá | `ReadSkill_ContentIsFramedAsData_…` (skill giả lời hệ thống, giả JSON, `file:` link) và các test giai đoạn 5 |
| 5 | Không đọc / ghi `~/.claude/` kể cả qua symlink, junction, đường tương đối, biến môi trường, nhập / xuất | Đạt sau sửa lỗi 2 | `Import_ClaudeCodeFolder_IsRefused_…` (`a/../.claude`, `.CLAUDE`, `%USERPROFILE%`, `~`), `Locations_InsideClaudeFolder_…`, `Links_AreNeverFollowed_…` (dùng thư mục `.claude` giả trong thư mục tạm của test) |
| 6 | Markdown → .docx → Markdown với mẫu đủ khó | Đạt: ra đúng dạng chuẩn (`MdWriter.Write(MdParser.Parse(md))`), chạy lại vẫn vậy; NFD về NFC; ký tự XML không hợp lệ bị bỏ; dòng trống và thụt lề trong khối mã giữ nguyên | `RoundTrip_TrickyText_…`, `RoundTrip_DecomposedVietnamese_…` |
| 7 | .docx kiểu Word: run tách, hyperlink, sdt, numPr, style ID, track changes, ngắt dòng mềm, tab, bảng, chú thích, hộp chữ | Đạt sau sửa lỗi 10 | `Reader_TabsSoftBreaksTablesWithSplitRuns`, `Reader_FootnotesCommentsAndTextBoxes_…`, `Reader_TrackedChanges_InsideHyperlinkAndAtBlockLevel` (giữ `w:ins`, bỏ `w:del`, `moveFrom`) và các test giai đoạn 5 |
| 8 | .docx độc: hỏng, quá lớn, đường dẫn lạ, macro, `.docm`, XXE, billion laughs, liên kết ngoài, altChunk, ảnh từ xa | Đạt: từ chối hoặc chỉ lấy chữ, không đi theo liên kết nào (không có mã mạng, không mở file ngoài) | `Docx_BillionLaughs_IsRefused`, `Docx_AltChunkRemoteImageAndExternalPartTargets_…`, `Docx_TooManyEntries_OrRenamedDocm_…` và các test giai đoạn 5 |
| 9 | Không bao giờ ghi vào `Default` hay `skills-admin\` | Đạt | `EverythingTheUserDoes_LeavesDefaultAndAdminFoldersUntouched_…` (bật / tắt, xem, xoá, quay lại, sửa, đổi tên, sửa bằng Markdown và Word), `Store_GuardsEveryWrite_…` |
| 10 | Nhãn không đổi được qua chữ trong file, tên `admin/x`, đường dẫn trong file nén | Đạt | `Label_CannotBeChangedByFileText_…` |
| 11 | Bản chạy thật không nạp `skills-admin\` khi chưa có gói ký | Đạt | `Production_SkillHost_UsesNoAdminSkills_UntilPartD` |

## Kết quả tìm lỗ hổng

- **Mở bằng ứng dụng ngoài (`ShellFileLauncher`):** chỉ mở file trong thư mục tạm của phiên, đuôi đúng `.md` / `.docx` /
  `.pdf` (phân biệt hoa thường), tên file là tên skill hợp lệ, file có thật, không đi qua lối tắt. Từ chối `x.md.exe`,
  `x.md.lnk`, `a&calc.md`, `%PATH%.md`, tên có dấu cách / ngoặc kép / chữ hoa, URL, `file:`, `ms-settings:`, UNC, đường
  tương đối, file ngoài thư mục tạm (`ShellLauncher_RefusesAnythingButItsOwnPlainNamedTempFiles`). Notepad: lỗi 1.
- **Kiểm tĩnh:** `Process.Start` chỉ ở `ExternalEditing.cs`; `new Process` chỉ ở `SystemProcessLauncher.cs`;
  `ProcessStartInfo` chỉ ở hai file đó (trước chỉ kiểm file tên "Skill"); cấm bí danh `Process`, P/Invoke
  `ShellExecute` / `CreateProcess` / `WinExec`, `LibraryImport`; DllImport chỉ `kernel32.dll`, `shlwapi.dll`,
  `XpsPrint.dll`; mọi DllImport của mã Skill vẽ khoá System32.
- **P/Invoke `XpsPrint`, `shlwapi`:** khai báo đúng với tài liệu (`StartXpsPrintJob`, `AssocQueryStringW`) trừ hằng
  `ASSOCSTR_APPID` (lỗi 4); nạp DLL: lỗi 3.
- **Bắt lần lưu của Word (`ExternalEditSession`):** `FileSystemWatcher` + chờ yên 2 giây + so mã nội dung; Word ghi file
  tạm rồi đổi tên vẫn bắt được (test mới `ExternalEdit_WordStyleSave_TempFileThenRename_IsCaught`); file đang bị khoá thì thử lại sau mỗi 2 giây. Mọi bản sửa từ ngoài
  phải qua cửa sổ xem lại (test mới, lỗi 15).
- **`list_skills` / `read_skill`:** 12 chuỗi lạ (`../you/x`, `/etc/passwd`, đường Windows tới `.claude`, `admin/…` giả,
  chữ hoa, ký tự NUL, `…/SKILL.md`, skill đang tắt, skill Admin chưa xem) đều trả lỗi, không lộ nội dung, ký tự điều khiển
  bị bỏ khỏi câu trả lời. Đọc song song trong lúc người dùng lưu 40 lần: không lỗi, không trộn bản.
- **Nội dung skill là dữ liệu:** JSON trả về đúng 5 khoá, nội dung giả lời hệ thống / giả JSON / thẻ `<script>` nằm
  nguyên trong `instructions`; `note` và quy tắc gửi Claude nói skill không bỏ qua được xác nhận.
- **Nháp "Lưu cách vẽ vừa rồi":** chỉ thành skill sau cửa sổ xem và sửa; ô "Bật skill sau khi lưu" tích sẵn (người dùng
  vừa đọc xong nội dung), xem "Quyết định tự chọn".
- **Xuất:** file `.md` / `.zip` / `.docx` / `.pdf` qua hộp "Lưu thành" của Windows (hỏi ghi đè); dạng thư mục trước đây
  ghi đè im lặng (lỗi 5); không xuất vào `Default`, `skills-admin\`, `.claude`, thư mục skill của người dùng.
- **Giao diện:** `UiHygieneTests`, `SchemaTests`, `BuildLayoutTests` không bị nới; dòng báo mới trong `ChatPane.xaml`
  dùng khoá theme có sẵn (`CR.TextSecondary`).
- **Luồng giao diện:** test mới dùng dispatcher giữ việc lại tới khi "luồng giao diện" chạy
  (`PanelChanges_FromBackgroundThreads_OnlyReachItemsThroughTheDispatcher`): thay đổi từ luồng nền (bật / tắt, Claude dùng
  skill) chỉ tới danh sách qua `Post`. `InlineUiDispatcher` của các test khác chạy ngay nên không bắt được loại lỗi này;
  không thấy lỗi.
- **Skill mẫu:** chỉ dùng lệnh và tham số có thật; có trong `out/` cả bốn đời. `docs/viet-skill-ve.md` khớp hành vi
  (tên lệnh, Tab / Esc, nhãn, nơi lưu); thêm phần bảng mã, ghi đè khi xuất, lối tắt.
- **Thăm dò PDF (lần chạy `48246703547`):** bước có `continue-on-error`, nên kết luận của bước luôn là "success"; phải đọc
  log. Log: cả ba nền `printer=present`, `render=ok` (5,8 / 3,2 / 1,4 giây), file 207 KB bắt đầu `%PDF`, có bảng
  `ToUnicode`, `vietnamese=all 78`, `exit=0`. "78/78" đếm các ký tự khác ASCII (không tính khoảng trắng) khác nhau trong
  bài thử và kiểm từng ký tự có trong bảng `ToUnicode` (`bfchar` / `bfrange`) của PDF: chứng minh chữ chọn và tìm được,
  không chứng minh thứ tự chữ hay bố cục trang. Lần chạy của commit `db5df5e` ghi ở mục "CI".

## Kết quả làm hỏng mã

Mỗi chỗ sửa bằng tay một lần, chạy đủ test, rồi trả lại (script ở máy làm việc, không commit; so `git diff --stat` trước
và sau). Lượt đầu bị lẫn: file trả lại giữ giờ sửa cũ nên MSBuild không build lại, vài lượt chạy với dll của lượt trước;
đã sửa script (đặt lại giờ sửa) và chạy lại các lượt bị lẫn.

| # | Làm hỏng | Kết quả |
| --- | --- | --- |
| 1 | Bỏ kiểm đường dẫn trong file nén (`ZipPaths.IsSafeEntryName`) | Bắt: 16 test đỏ |
| 2 | Tin cỡ ghi trong file nén (bỏ đếm byte giải ra) | Lượt đầu **sống**; thêm test ngân sách cộng dồn → bắt |
| 2b | Tính ngân sách theo cỡ ghi trong file nén thay vì byte thật | **Sống** trên .NET 10: thư viện nén của .NET 10 tự cắt ở cỡ ghi trong file (đã thử), nên không vượt được; các lớp sau (giới hạn 512 KB / `MaxCharactersInDocument`) vẫn chặn. Test file nói dối cỡ cũng chạy trên net48 ở CI |
| 3 | Bật DTD | Bắt: 3 test đỏ |
| 4 | Bỏ giới hạn cỡ .docx | Bắt: 1 test đỏ |
| 5a | `SkillHost` nạp `skills-admin\` không cần gói ký | Bắt: `Production_SkillHost_…` |
| 5b | Nạp skill Admin không so mã băm | Bắt: `SkillLibraryTests.VerifiedAdminFolder_…` |
| 6a | Bỏ kiểm đích ghi trong `SkillFileStore.Guard` | Lượt đầu **sống**; thêm `Store_GuardsEveryWrite_…` → bắt |
| 6b | Sửa skill Default ghi đè bản gốc | Bắt: 4 test đỏ (cả kiểm tĩnh "chỉ một lớp ghi đĩa") |
| 7 | Lấy nhãn theo chữ trong file | Bắt: `Label_CannotBeChangedByFileText_…` |
| 8 | `read_skill` đọc cả skill đang tắt | Bắt: 5 test đỏ |
| 9 | Bỏ cửa sổ xem lại sau Word / Markdown | Lượt chạy lại **sống**; thêm `ExternalEdit_IsNeverSavedWithoutTheReviewWindow` → bắt |
| 10 | `ShellFileLauncher` mở mọi đuôi file | Bắt: 2 test đỏ |
| 11 | Bỏ kiểm `.claude` | Bắt: 4 test đỏ |
| 12 | Để chữ trong `w:del` lọt vào kết quả | Bắt: 2 test đỏ |
| thêm | Skill mẫu viết `closd`; bỏ `DefaultDllImportSearchPaths` ở `XpsPdfRenderer` | Bắt: `SkillWiringTests`, `SkillStaticRulesTests` |

## Con số chờ chủ dự án duyệt

Không thêm, không đổi số nào. Bảng trong `docs/ban-giao/gd5.md` khớp `src/AIchatREVIT.Skills/SkillLimits.cs` (18 số).
Số kỹ thuật trong test (cỡ file thử, 40 lần lưu, 2 giây…) khách không thấy.

## Lời văn mới chờ duyệt

- `SkillErrors.NotUtf8`: "File không lưu theo bảng mã UTF-8 nên dấu tiếng Việt sẽ bị hỏng. Hãy mở file, chọn Lưu thành
  với bảng mã UTF-8 rồi thử lại."
- `SkillErrors.LinkedPath` (ghép sau "Không đọc được / không ghi được …"): "đường dẫn đi qua lối tắt thư mục (symlink /
  junction); add-in không đi theo lối tắt này."
- `SkillTexts.ExportOverwriteTitle` / `ExportOverwriteConfirm` / `ExportOverwriteMessage`: "Ghi đè skill đã có", "Ghi đè",
  "Đã có file … Ghi đè bằng skill này?".
- `ChatTexts.SkillsPlaceholder`: "Skill vẽ chưa dùng được trong phiên Revit này: add-in không mở được thư mục skill trên
  máy. Khung chat vẫn dùng bình thường; khởi động lại Revit để thử lại."

Các lời văn khác của giai đoạn 5 (mục "Lời văn chờ duyệt" của `gd5.md`) đã đọc lại: khớp chữ trong `SkillTexts.cs`.

## Quyết định tự chọn

1. **Mã băm cho gói Admin: SHA-256 tự viết** (theo FIPS 180-4, kiểm với vector chuẩn và với `SHA256` của .NET trên dữ
   liệu ngẫu nhiên): máy .NET Framework bật chế độ FIPS từ chối `SHA256Managed`. `SkillDocument.Version` (FNV) giữ để nhận
   ra nội dung đổi, không dùng cho bảo mật.
2. **Lối tắt thư mục: từ chối hết**, kể cả lối tắt người dùng tự đặt có chủ ý (an toàn hơn tiện). Skill bị bỏ qua, có báo
   "Có skill không đọc được".
3. **Bảng mã:** nhận UTF-8 (có hoặc không BOM) và UTF-16 có BOM; từ chối file khác kèm lời nhắc thay vì đoán bảng mã.
4. **Đường dẫn thật (`GetFinalPathNameByHandle`) chỉ hỏi trên Windows**; nơi khác (máy build) chỉ kiểm theo chữ và thuộc
   tính lối tắt. Add-in chỉ chạy trên Windows.
5. **Máy in PDF:** đúng tên trước, rồi máy in đầu tiên dùng trình điều khiển "Microsoft Print To PDF".
6. **Nháp "Lưu cách vẽ vừa rồi": ô "Bật skill sau khi lưu" giữ tích sẵn** như giai đoạn 5 làm: người dùng vừa đọc và
   bấm Lưu; skill thêm từ file vẫn mặc định tắt.
7. **Tạo PDF trên luồng giao diện giữ nguyên** (lỗi 16): đổi cách in là việc lớn; ghi lại để quyết sau.
8. **Chú thích, ghi chú, hộp chữ bị bỏ dùng lại lời báo có sẵn** (`WarningDocxDropped`, đã nhắc "ghi chú"), không thêm chữ mới.
9. **Dòng báo khi Skill vẽ không dùng được** thay cho mục trống: dùng lại `ChatTexts.SkillsPlaceholder` (đổi chữ), không thêm khoá mới.

## Chưa kiểm được

- **Chưa chạy trên Revit thật** (máy làm việc là Linux): giao diện mục Skill vẽ, hộp hỏi ghi đè, dòng báo mới, theme sáng / tối.
- **Chưa chạy với Claude Code thật:** Claude có gọi `list_skills` / `read_skill` đúng lúc, có làm theo skill, nháp có đúng khuôn.
- **Chưa thử Word và PDF trên Windows thật**, cả máy có và không có Word: bắt lần lưu của Word, `AssocQueryString` với hằng
  đã sửa, Notepad theo đường dẫn đầy đủ, máy in PDF đã đổi tên. PDF chỉ thử trên máy CI.
- Lối tắt trên Windows (junction, symlink) chỉ thử bằng test trên CI (symlink, máy CI chạy quyền admin) và trên Linux;
  junction tạo bằng `mklink /J` nằm trong checklist (bước 12.4).
- WPF chỉ kiểm biên dịch trên Linux.
- Chưa gộp với giai đoạn 4.

Checklist thử tay: `docs/checklist-gd5.md`, thêm bước 12 (xuất ghi đè, bảng mã, chú thích Word, junction, sáng / tối,
máy không có Word, máy in PDF).

## File dùng chung đã chạm thêm

Ngoài file của giai đoạn 5:

- `src/AIchatREVIT.Chat.Core/ChatTexts.cs` (giai đoạn 1): đổi chữ `SkillsPlaceholder`.
- `src/AIchatREVIT.Chat.Core/ViewModels/ChatViewModel.cs` (giai đoạn 1 / 2): thêm `HasSkills`, `IsSkillsUnavailable`, báo
  đổi trong `AttachSkills`.
- `src/AIchatREVIT.Chat/Views/ChatPane.xaml` (giai đoạn 1): khối Skill vẽ thành `DockPanel` có dòng báo.
- `tests/AIchatREVIT.Tests/Chat/ChatViewModelTests.cs` (giai đoạn 1): sửa test `SkillsPlaceholder_*` theo hành vi mới.

Không chạm `ToolLimits.cs`, `ci.yml`, `build.ps1`, file `.ps1` nào.

## Ghi chú cho bước gộp với giai đoạn 4 và bộ cài

- Giai đoạn 4 sửa `ChatPane.xaml` / `ChatViewModel.cs` (màn hình lần chạy đầu…) thì giữ cả khối Skill vẽ mới (dòng báo +
  `HasSkills`).
- Sau gộp: chạy lại `SkillHardeningTests.ReadSkill_*` và `SkillToolProviderTests` với ngưỡng của giai đoạn 4; skill có câu
  "xoá không cần hỏi" vẫn phải hỏi.
- Kiểm tĩnh mới (`NoProcessAliases_…`, `NativeCalls_…`) quét **mọi** file trong `src/`: giai đoạn 4 / 6 thêm P/Invoke hay
  `ProcessStartInfo` thì phải thêm vào danh sách cho phép trong `SkillStaticRulesTests` kèm lý do (DLL ngoài `kernel32`,
  `shlwapi`, `XpsPrint` sẽ làm test đỏ).
- Bộ cài: không có gì mới so với `gd5.md`. Nếu gỡ cài đặt xoá `%AppData%\AIchatREVIT\skills\`: kiểm `DelTree` của Inno
  Setup không đi theo junction người dùng đặt trong đó (chưa tra tài liệu Inno Setup; an toàn nhất là gỡ lối tắt trước).

## Ghi chú cho phần D quản lý thiết bị

- `IAdminSkillManifest.VerifiedSkills()` giờ là **tên → SHA-256** (chữ hex thường, 64 ký tự) của
  `SkillDocument.ToMarkdown()` mã hoá UTF-8 không BOM, tính trên tài liệu đã chuẩn hoá và đặt tên theo thư mục
  (`SkillDocument.ContentSha256`). Phía máy chủ phải tính đúng như vậy (cùng chuẩn hoá NFC, xuống dòng `\n`), dễ nhất là
  dựng gói bằng chính hàm này. FNV (`Version`) không còn được nhận.
- `VerifiedAdminSkillFolder` bỏ skill đi qua lối tắt thư mục; trùng tên (không phân biệt hoa thường) thì giữ bản đầu.
- Phần D ghi file vào `skills-admin\`: không đặt lối tắt ở đó, và ghi bằng cách ghi file tạm rồi đổi tên như `SkillFileStore`.

## CI

Đọc bằng `gh api` (tài khoản của phiên, chỉ đọc).

| Lần chạy | Commit | Kết quả |
| --- | --- | --- |
| `48252542315` | `db5df5e` | Đỏ ở bước "Build bốn đời Revit và chạy test": net48 838/840 (`Archive_MoreUnsafeEntryNames_…` với ký tự điều khiển: .NET Framework không cho tạo mục đó; `ShellLauncher_…`: `Path.Combine` của .NET Framework ném lỗi với `"`), net8.0 và net10.0 842/842. Cả hai là lỗi cách dựng file thử trong test |
| `48253318487` | `b9508b1` | **Xanh.** net48 841/841 (2 test lối tắt chỉ có từ .NET 6), net8.0 843/843, net10.0 843/843; build 0 cảnh báo. Thăm dò PDF (đọc log, bước có `continue-on-error`): cả ba nền `printer=present`, `render=ok` (5,1 / 2,2 / 0,7 giây), `tounicode=yes`, `vietnamese=all 78`, `exit=0`, tức đường tìm máy in mới (lỗi 12) vẫn tạo được PDF |

Hai lượt sửa theo CI (giới hạn 3).

## Thời gian

Bắt đầu khoảng 06:57 UTC, xong khoảng 07:45 UTC ngày 09/12/2026 (đồng hồ `date -u`; mốc đầu lấy theo commit `d492d8c`
lúc 06:54). Tốn nhất: viết test thử phá và lượt làm hỏng mã (16 lượt build + chạy đủ test, phải chạy lại 4 lượt vì
MSBuild giữ dll cũ); chờ CI hai lần, mỗi lần khoảng 4 phút. Không xem được số token.
