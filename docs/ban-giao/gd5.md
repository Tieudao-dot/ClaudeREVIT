# Bàn giao giai đoạn 5: Skill vẽ

Nhánh `rvt/gd5-skill-ve`, tách từ `4d3d160` (commit cuối của test giai đoạn 3). Gồm phần gốc (08/12/2026) và phần "Bổ
sung 09/12/2026" (ba nhãn `Default` / `You` / `Admin`, mở bằng Word / PDF / Markdown). Làm song song với giai đoạn 4
(`rvt/gd4-an-toan`) và giai đoạn 6 (`rvt/gd6-bo-cai`): chỗ chạm file dùng chung ghi ở mục "File dùng chung đã chạm".

## Tiến độ

| Mốc | Nội dung | Trạng thái |
| --- | --- | --- |
| 1 | Project `src/AIchatREVIT.Skills` (lưu trữ, ba nhãn, nhập / xuất, chuyển Markdown ↔ .docx, lệnh MCP `list_skills` / `read_skill`, mở bằng ứng dụng ngoài), `CompositeToolProvider` trong Mcp, test `tests/AIchatREVIT.Tests/Skills/` | xong (`c8cb835`); CI Windows xanh, 712/712 mỗi nền |
| 2 | Khung chat: view model mục "Skill vẽ" (Chat.Core), giao diện WPF, nối vào add-in và MCP server, luật cho Claude; hai skill mẫu; bộ in PDF `XpsPdfRenderer` | xong (`c016362`) |
| 3 | Chương trình thăm dò PDF `tests/AIchatREVIT.PdfProbe`, bước CI chạy nó (không chặn CI), build.ps1 kiểm skill mẫu trong out/ và chép checklist / hướng dẫn | xong (`d3d89e2`); CI Windows xanh, 748/748 mỗi nền; PDF tạo được trên cả ba nền |
| 4 | Lọc theo nhãn, sửa bước kiểm dấu tiếng Việt của chương trình thăm dò, tài liệu (bàn giao, checklist, hướng dẫn viết skill, README, tổng quan, CLAUDE.md) | xong (`e86edb4`, commit mã cuối); CI Windows xanh, 749/749 mỗi nền; thăm dò PDF đạt cả ba nền |

## Đã làm

### Phần gốc

1. **Lưu trữ skill** (`src/AIchatREVIT.Skills/`, netstandard2.0, không WPF / Revit, không thư viện ngoài):
   - `SkillDocument`: đọc / ghi `SKILL.md` (frontmatter `name`, `description`, nội dung Markdown), kiểm định dạng; trường
     lạ trong frontmatter bị bỏ kèm lưu ý; chuẩn hoá xuống dòng và dấu tiếng Việt (NFC).
   - `SkillNames`: tên chữ thường không dấu, số, gạch nối; chặn tên dành riêng của Windows (`con`, `nul`, `com1`…), `.`,
     `..`, độ dài.
   - `SkillLocations` / `SkillFileStore`: mọi đường dẫn ghép từ tên đã kiểm; chỉ ghi vào thư mục `You`, `skills-backup\`,
     file cài đặt và thư mục tạm của phiên. Không đọc / ghi `~/.claude/` (test tĩnh chặn).
   - `SkillLibrary`: ba nhãn, bật / tắt, tạo, lưu (giữ 1 bản trước), quay lại bản trước, xoá, sửa bản `Default` / `Admin`
     thành bản `You` ghi nguồn gốc, báo "bản gốc đã có bản mới", giới hạn số skill.
2. **Mục "Skill vẽ" trong khung chat** (nút "Skill vẽ" có từ giai đoạn 1 giờ mở mục thật): danh sách (tên, nhãn, mô tả,
   ô bật / tắt), lọc theo nhãn (Tất cả / Default / You / Admin), nút Tạo mới, Thêm…, Lưu cách vẽ vừa rồi, Xem, Sửa, Mở,
   Lấy lại từ Word, Xoá, Bản trước, Xuất (5 định dạng), dòng "Mở bằng:", thẻ "Admin vừa thêm skill", dòng báo skill
   không đọc được. Màu, cỡ, khoảng cách lấy từ file theme; chữ từ `SkillTexts.cs`. View model ở
   `src/AIchatREVIT.Chat.Core/ViewModels/Skill*.cs` (test chạy không cần WPF), giao diện ở
   `src/AIchatREVIT.Chat/Views/SkillsPanelView.xaml`, `SkillEditorWindow.xaml`, hộp thoại ở `WpfSkillDialogs.cs`.
3. **Thêm:** `SkillImporter` nhận thư mục có `SKILL.md`, file `.md`, `.zip`, `.docx`; hiện bản xem trước (cửa sổ sửa ở
   chế độ xem lại); skill thêm từ ngoài mặc định tắt. File nén: chặn `..`, đường dẫn tuyệt đối, tên thiết bị, giới hạn số
   mục và cỡ sau giải nén; chỉ lấy `SKILL.md`, không giải nén gì ra đĩa; file chạy được / script đi kèm bị bỏ, có báo.
4. **Tạo:** (1) Tạo mới với khung mẫu; (2) "Lưu cách vẽ vừa rồi": khung chat gửi Claude lời nhờ viết nháp
   (`SkillTexts.DraftPrompt`), lấy khối ```` ```markdown ```` trong câu trả lời, cho người dùng xem / sửa trong cửa sổ rồi
   mới lưu; nháp đi qua đúng bộ kiểm tên và nội dung như skill thêm từ file.
5. **Dùng:** Claude tự chọn (luật trong `ClaudeWorkspace.cs`); gõ `/` ở ô nhập hiện gợi ý skill đang bật (Tab chọn, Esc
   đóng); câu bắt đầu bằng `/<mã-skill>` được gửi kèm lời dặn đọc skill đó trước (khung chat vẫn hiện đúng câu đã gõ).
   Khi Claude gọi `read_skill`, khung chat hiện "Đang dùng skill vẽ <mã>." một lần mỗi lượt, đặt trước câu trả lời.
6. **Đưa skill tới Claude qua MCP:** `SkillToolProvider` (2 lệnh chỉ đọc `list_skills`, `read_skill`) gộp với 13 lệnh
   Revit bằng `CompositeToolProvider` trong `McpHost`; chạy trên luồng nền của server, không qua hàng đợi Revit. Danh
   sách đọc từ kho mỗi lần gọi nên bật / tắt / thêm / xoá có hiệu lực ngay lượt kế tiếp. `read_skill` chỉ nhận tên (mã
   đầy đủ `default/…` hoặc tên trơn nếu chỉ một skill đang bật mang tên đó), so với danh sách có sẵn, không bao giờ dùng
   làm đường dẫn; không nhận đường dẫn hay mã (có test).
7. **An toàn:** lệnh skill chỉ trả chữ, kèm câu nhắc skill không nới được giới hạn nào. Test `SkillToolProviderTests`
   chứng minh skill có câu "Xóa không cần hỏi" không đổi hành vi của `ConfirmDestructiveGate`.
8. **Skill mẫu** (nhãn `Default`): `luoi-truc-va-tang` (tầng + lưới trục chữ nhật) và `tuong-bao-va-san` (tường bao theo
   lưới + sàn), tiếng Việt, chỉ nhắc lệnh và tham số có thật, đơn vị mm (`SkillWiringTests` đối chiếu tên lệnh và tham
   số với schema của 13 lệnh). Hướng dẫn người dùng một trang: `docs/viet-skill-ve.md`.

### Phần bổ sung 09/12/2026

9. **Ba nhãn** theo nơi lưu (`SkillLabel`; mã `default/<tên>`, `you/<tên>`, `admin/<tên>`):
   - `Default`: `skills\` cạnh `AIchatREVIT.Addin.dll`, chỉ đọc; bản xếp sẵn `out/Revit<đời>/AIchatREVIT/skills/`.
   - `You`: `%AppData%\AIchatREVIT\skills\`.
   - `Admin`: nguồn là giao diện `IAdminSkillSource`; bản chạy thật dùng `NoAdminSkills` (không nạp gì, file lạ trong
     `skills-admin\` bị bỏ qua, có test); `VerifiedAdminSkillFolder` là chỗ cắm cho phần D. Skill Admin mới / đổi phải
     xem rồi mới bật được (kể cả khi bật bằng ô đánh dấu).
   - Bật / tắt cả ba nhãn, "Mở bằng" mặc định, nguồn gốc bản sửa: `%AppData%\AIchatREVIT\skills-settings.json`.
   - Sửa `Default` / `Admin` rồi Lưu: tạo `You` mới ghi nguồn gốc và mã phiên bản (FNV-1a của nội dung); bản gốc tự tắt.
     Trùng tên giữa các nhãn được phép.
10. **Mở bằng** (`ExternalEditSession`, `ShellFileLauncher` trong `ExternalEditing.cs`):
    - Markdown: bản sao `.md` trong thư mục tạm của phiên, mở bằng ứng dụng mặc định; máy không có ứng dụng cho `.md`
      thì mở bằng Notepad. Sửa trong khung chat: nút Sửa (cửa sổ sửa).
    - Word: `.docx` trong thư mục tạm, mở bằng ứng dụng mặc định; theo dõi thư mục (Created, Changed, Renamed), chờ yên 2
      giây, mở chỉ đọc, so mã băm, khác mới chuyển về Markdown và hiện bản xem lại; Lưu thì ghi (You: ghi đè, giữ 1 bản
      trước; Default / Admin: thành You mới; lần lưu sau từ cùng file cập nhật đúng bản You đó). Nút "Lấy lại từ Word".
      Không có ứng dụng mở `.docx` (hỏi Windows bằng `AssocQueryString`) thì lựa chọn Word mờ kèm lời giải thích.
    - PDF: `XpsPdfRenderer` (FlowDocument → gói XPS trong bộ nhớ → `StartXpsPrintJob` tới "Microsoft Print to PDF" với tên
      file ra cho sẵn, không hộp Save As). Không có máy in đó / thiếu `XpsPrint.dll` thì lựa chọn PDF mờ kèm lý do.
    - Xuất: `.md`, thư mục có `SKILL.md`, `.zip`, `.docx`, `.pdf`. Thêm từ `.docx`: chuyển sang Markdown, xem trước, lưu
      thành `You` mặc định tắt. Chưa làm thêm từ PDF.
11. **Markdown ↔ .docx tự viết** (`src/AIchatREVIT.Skills/Docx/`, `Markdown/`): `System.IO.Compression` + XML. Bộ đọc
    chịu chữ tách nhiều `w:r`, `w:hyperlink`, `w:sdt`, `mc:AlternateContent`, danh sách qua `w:numPr` (đánh số / gạch đầu
    dòng theo `numbering.xml`), tiêu đề theo mã kiểu (kể cả kiểu tự đặt dựa trên Heading), bảng, track changes (lấy phần
    thêm, bỏ phần xoá), chuẩn hoá NFC.
12. **An toàn .docx:** chỉ lấy chữ; macro không chạy (có báo); liên kết không mở; ảnh / nội dung nhúng bỏ; DTD bị cấm
    (`DtdProcessing.Prohibit`, chặn XXE và bom thực thể); giới hạn cỡ file 5 MB, cỡ sau giải nén 20 MB, 1.000 mục; chỉ ghi
    vào thư mục tạm của add-in; thư mục tạm của phiên xoá khi Revit đóng, thư mục sót quá 24 giờ dọn lúc Revit mở.
13. **Mở file bằng ứng dụng mặc định:** chỉ `ShellFileLauncher` gọi `Process.Start` (`UseShellExecute = true`), chỉ cho
    file `.md` / `.docx` / `.pdf` nằm trong thư mục tạm của phiên; test tĩnh chặn `Process.Start` ở mọi file khác.

## Đã kiểm thế nào

- Build `dotnet build src/AIchatREVIT.Addin -c Release -p:RevitVersion=2024 / 2025 / 2026 / 2027` trên Linux: 0 cảnh
  báo, 0 lỗi; mỗi `out/Revit<đời>/AIchatREVIT/` có 9 dll `AIchatREVIT.*` và `skills/luoi-truc-va-tang/SKILL.md`,
  `skills/tuong-bao-va-san/SKILL.md`; không có file cấm.
- `dotnet test tests/AIchatREVIT.Tests -c Release` (net10.0): 749/749, không bỏ qua test nào (trước giai đoạn 5: 620).
  `-p:AllTestFrameworks=true`: biên dịch đủ ba nền, 0 cảnh báo. `StaticRulesTests`, `UiHygieneTests`, `ProjectNameTests`
  xanh. `tests/AIchatREVIT.PdfProbe` biên dịch ba nền, 0 cảnh báo.
- Test mới (`tests/AIchatREVIT.Tests/Skills/`, 129 test): đọc / ghi `SKILL.md` (file hỏng, thiếu tên, tên trùng, ký tự
  lạ, tên dành riêng), file nén thoát thư mục / tuyệt đối / bom nén / file chạy được, Markdown → .docx → Markdown giữ
  nguyên với bộ mẫu đủ thành phần có tiếng Việt, .docx kiểu Word lưu lại (chữ tách, hyperlink, sdt, numbering, track
  changes, kiểu tự đặt), .docx hỏng / quá lớn / có macro / có DTD, không ghi vào `Default` và `skills-admin\`, không đổi
  nhãn bằng cách sửa chữ trong file, bản chạy thật không nạp `skills-admin\`, lệnh MCP không nhận đường dẫn, skill "xóa
  không cần hỏi" không đổi cổng xác nhận, phiên mở ngoài (lưu → xem lại → ghi, lưu lần hai, mã băm không đổi thì không
  báo), view model mục Skill vẽ (danh sách, lọc nhãn, tạo, thêm, sửa Default, xoá có hỏi, Admin phải xem, gợi ý `/`, lời
  dặn đọc skill, nháp của Claude, "Đang dùng skill vẽ", đóng khung chat), skill mẫu và chỗ nối.
- Kịch bản "Điều kiện xong" chứng minh bằng test (không có Revit / Claude thật): tạo skill bằng mẫu và gọi đích danh →
  Claude nhận lời dặn đọc skill, khung chat hiện "Đang dùng skill vẽ" (`SkillsPanelViewModelTests`); thêm skill từ file do
  máy khác xuất (`SkillLibraryTests`, `ImportSafetyTests`); tắt skill thì `list_skills` / `read_skill` không trả nữa
  (`SkillToolProviderTests`); skill "xóa không cần hỏi" vẫn hỏi; Default không sửa đè, sửa thì ra You và bản gốc tắt;
  Admin phải xem rồi mới bật; Word lưu → xem lại → ghi đúng (`SkillDocumentTests`, opener giả); PDF đủ dấu: thăm dò
  trên CI. Thử tay: `docs/checklist-gd5.md`.
- `build.ps1` qua bộ phân tích cú pháp của PowerShell (pwsh 7, 0 lỗi); `ci.yml` đọc được bằng trình đọc YAML.

### CI

| Commit | Lần chạy | Kết quả |
| --- | --- | --- |
| `c8cb835` (mốc 1) | `48242657759` | xanh, 712/712 × 3 nền (net48, net8.0, net10.0) |
| `c016362` (mốc 2) | `48245045755` | huỷ (lần đẩy sau thay) |
| `d3d89e2` (mốc 3) | `48245381232` | xanh, 748/748 × 3 nền; bước thăm dò PDF tạo được PDF trên cả ba nền, báo "thiếu" 5 chữ do lỗi của chính chương trình thăm dò (xem dưới), đã sửa ở mốc 4 |
| `e86edb4` (mốc 4, commit mã cuối) | `48246703547` | xanh, 749/749 × 3 nền (net48, net8.0, net10.0); thăm dò PDF đạt cả ba nền (`vietnamese=all 78`) |

### Kết quả thăm dò PDF

Lần chạy `48245381232` (máy CI `windows-latest` của GitHub), cả net48, net8.0-windows, net10.0-windows:
`printer=present`, `render=ok` (5,4 / 2,4 / 0,9 giây), file khoảng 203 KB, bắt đầu bằng `%PDF`, có bảng `ToUnicode`
(chữ thật, chọn / tìm được), có CMap. Khai báo COM (`StartXpsPrintJob`, GUID của `IXpsPrintJob` / `IXpsPrintJobStream`,
`XPS_JOB_STATUS`) chạy đúng trên cả ba nền. Dòng `vietnamese=missing U+1EA5 U+1EAB U+1EAD U+0103 U+01A1` là lỗi của
chương trình thăm dò: nó đòi một danh sách chữ cố định mà bài thử không có (ấ, ẫ, ậ, ă, ơ). Mốc 4 sửa: bài thử có đủ
bảng nguyên âm có dấu, chương trình đọc cả `bfchar` và `bfrange` của CMap và đòi đúng các chữ có trong bài. Kết quả lần
chạy sau ghi ở bảng CI.

Lần chạy `48246703547` (commit `e86edb4`), cả ba nền: `printer=present`, `render=ok` (5,8 / 3,2 / 1,4 giây), file
khoảng 207 KB, `%PDF`, `tounicode=yes`, bảng ToUnicode ánh xạ 127 chữ, **đủ 78/78 chữ không phải ASCII của bài thử** (mọi
nguyên âm tiếng Việt với đủ năm dấu, `đ`, `Đ`, chữ hoa có dấu), mã thoát 0. Kết luận: cách in qua "Microsoft Print to PDF"
dùng được trên máy Windows có máy in đó; không cần PDFsharp-MigraDoc.

## Con số chờ chủ dự án duyệt

Mọi số ở `src/AIchatREVIT.Skills/SkillLimits.cs` (trừ cỡ giao diện ở `RevitTheme.cs` và khổ PDF). Đều là số đề xuất.

| Số | Giá trị | Ở đâu | Khách thấy gì | Vì sao |
| --- | --- | --- | --- | --- |
| Số skill `You` tối đa | 50 | `MaxUserSkills` | Thêm / tạo skill thứ 51 bị từ chối kèm lời giải thích | Danh sách gửi Claude ngắn, Claude chọn đúng hơn |
| Số skill `Default` tối đa được nạp | 50 | `MaxDefaultSkills` | Không thấy (bản đi kèm có 2) | Chặn thư mục bị chép nhầm quá nhiều |
| Số skill `Admin` tối đa | 20 | `MaxAdminSkills` | Chưa thấy ở bản này | Theo phần D của kế hoạch quản lý thiết bị |
| Độ dài nội dung một skill | 40.000 ký tự | `MaxBodyChars` | Skill dài hơn không lưu được, có báo | Bằng giới hạn skill Admin của phần D; đủ cho vài trang hướng dẫn |
| Độ dài mô tả | 1.024 ký tự | `MaxDescriptionChars` | Mô tả dài hơn bị báo lỗi | Claude Code cắt mô tả trong danh sách ở 1.536 ký tự |
| Độ dài tên | 64 ký tự | `MaxNameLength` | Tên dài hơn bị báo lỗi | Theo kiểu tên skill của Claude |
| Cỡ file `.md` / `SKILL.md` đưa vào | 512 KB | `MaxMarkdownFileBytes` | File lớn hơn bị từ chối | Rộng hơn nhiều so với 40.000 ký tự |
| Cỡ file `.zip` đưa vào | 5 MB | `MaxArchiveBytes` | File lớn hơn bị từ chối | Skill chỉ là chữ |
| Số mục trong `.zip` | 200 | `MaxArchiveEntries` | File nhiều mục hơn bị từ chối | Chặn file nén bất thường |
| Cỡ sau giải nén (`.zip`) | 20 MB | `MaxArchiveUncompressedBytes` | File vượt bị từ chối | Chặn bom nén |
| Cỡ file `.docx` | 5 MB | `MaxDocxBytes` | File lớn hơn bị từ chối | Theo kế hoạch |
| Cỡ sau giải nén (`.docx`) | 20 MB | `MaxDocxUncompressedBytes` | File vượt bị từ chối | Chặn bom nén |
| Số mục trong `.docx` | 1.000 | `MaxDocxEntries` | File nhiều mục hơn bị từ chối | Chặn file bất thường |
| Chờ yên sau lần lưu của Word | 2 giây | `WordSaveQuietTime` | Bản xem lại hiện khoảng 2 giây sau Ctrl+S | Theo kế hoạch; Word ghi file nhiều lần mỗi lần lưu |
| Số bản trước giữ lại | 1 | `KeptPreviousVersions` | Nút "Bản trước" quay lại được một lần | Theo kế hoạch |
| Dọn thư mục tạm sót lại | sau 24 giờ | `StaleTempAge` | Không thấy | Không xoá file của một Revit khác đang mở |
| Chờ tạo PDF tối đa | 60 giây | `PdfRenderTimeout` | Quá thì báo lỗi "tạo PDF quá lâu" | Trên CI máy in PDF xong trong 1–6 giây |
| Số gợi ý khi gõ `/` | 8 | `MaxSlashSuggestions` | Danh sách gợi ý dài nhất 8 dòng | Vừa ô gợi ý; gõ thêm chữ để lọc |
| Cỡ giao diện | danh sách skill cao tối đa 260; gợi ý 200; cửa sổ sửa 640 × 600, ô nội dung tối thiểu 200 (đơn vị WPF) | `RevitTheme.cs` (`SkillListMaxHeight`…) | Kích thước khung | Vừa khung chat hẹp neo bên phải |
| Khổ PDF | A4, lề 2 cm | `XpsPdfRenderer.cs` | Bản PDF | Khổ giấy thông dụng ở Việt Nam |

## Quyết định tự chọn

1. **Cách đưa skill tới Claude: qua MCP server nhúng** (đề xuất của kế hoạch). Theo tài liệu Claude Code (mục "Nguồn tra
   cứu"): add-in chạy Claude Code với `--tools ""` (tắt công cụ có sẵn, trong đó có công cụ Skill) và
   `--disable-slash-commands` ("Disable all skills and commands for this session"); quy tắc dự án cấm dùng thư mục skill
   riêng của Claude Code. Qua MCP thì add-in giữ toàn quyền: chỉ skill đang bật, có nhãn, đổi có hiệu lực ngay lượt sau,
   tên do Claude gửi chỉ so với danh sách; khung chat biết Claude dùng skill nào nhờ lệnh `read_skill`.
2. **Gọi đích danh bằng `/`:** khung chat thêm một câu tiếng Anh dặn Claude gọi `read_skill` với mã skill trước; người
   dùng chỉ thấy câu mình gõ. Không dùng lệnh gạch chéo của Claude Code (đã tắt).
3. **Cách xuất PDF:** theo kế hoạch, WPF → XPS → "Microsoft Print to PDF" qua `StartXpsPrintJob`, không thư viện ngoài.
   Thăm dò trên CI: tạo được PDF chữ thật trên cả ba nền (mục "Kết quả thăm dò PDF"), nên không dùng dự phòng
   PDFsharp-MigraDoc 6.2.4.
4. **Skill mẫu nằm trong thư mục add-in:** `out/Revit<đời>/AIchatREVIT/skills/` (cạnh `AIchatREVIT.Addin.dll`), không
   phải `out/Revit<đời>/skills/` như tin giao việc ghi: `out/Revit<đời>/` tương ứng thư mục `Addins\<đời>\` dùng chung với
   add-in khác, thư mục tên `skills` ở đó dễ đụng hàng. Bộ cài vẫn theo đường "mọi thứ trong `out/`".
5. **Sửa Default / Admin tự tắt bản gốc** ngay khi lưu bản `You` (theo kế hoạch), để Claude không thấy hai skill gần như
   trùng; bật lại được.
6. **Mã phiên bản nội dung dùng FNV-1a 64 bit**, không SHA-256: máy .NET Framework bật chế độ FIPS từ chối
   `SHA256Managed`; mã này chỉ để nhận ra nội dung đổi, không dùng cho bảo mật.
7. **Mở `.md` khi máy không có ứng dụng cho `.md`:** dùng Notepad (đường dẫn file tạm trong ngoặc kép) thay vì làm mờ
   lựa chọn Markdown: Windows nào cũng có Notepad; vẫn chỉ mở file trong thư mục tạm của phiên.
8. **Lọc theo nhãn** bằng nút chọn (Tất cả / Default / You / Admin) thay cho hộp thả xuống: nút chọn đã có kiểu theo
   theme (như dòng "Mở bằng"), hộp thả xuống của WPF chưa có kiểu tối.
9. **Thư mục tạm:** `%LocalAppData%\AIchatREVIT\skill-temp\<mã tiến trình>-<chuỗi ngẫu nhiên>\`, mỗi lần mở một thư mục
   con; xoá khi Revit đóng (file đang mở trong Word thì để lần sau dọn).
10. **`Default` bật sẵn**; skill `You` lạ (ai đó tự chép vào thư mục) và `Admin` mặc định tắt.
11. **Nháp do Claude viết:** lời nhờ viết bằng tiếng Anh như các lời dặn khác, đòi skill viết bằng tiếng Việt, không gọi
    lệnh nào, không có đường dẫn / mã / câu bỏ qua xác nhận; tên không hợp lệ thì gợi ý `cach-ve-moi`.
12. **Thông báo "Đang dùng skill vẽ …"** hiện một lần mỗi lượt cho mỗi skill, đặt trước câu trả lời nếu câu trả lời chưa
    có chữ.
13. **Chương trình thăm dò PDF không nằm trong solution**, chỉ CI build riêng: tránh làm chậm build chính; bước CI có
    `continue-on-error` nên kết quả xấu không làm đỏ CI, phải đọc log hoặc artifact `AIchatREVIT-pdf-probe-<commit>`.

## Lời văn chờ duyệt

Mọi chữ ở `src/AIchatREVIT.Chat.Core/SkillTexts.cs`; chữ lỗi về nội dung skill ở `src/AIchatREVIT.Skills/SkillErrors.cs`.

- Tiêu đề mục "Skill vẽ"; câu giới thiệu "Skill vẽ là bài hướng dẫn bằng lời để Claude vẽ theo. Claude tự chọn skill
  đang bật hợp với yêu cầu; gõ / ở ô nhập để gọi đích danh."
- Nút: Tạo mới, Thêm…, Lưu cách vẽ vừa rồi, Xem, Sửa, Mở, Lấy lại từ Word, Xoá, Bản trước, Xuất (File Markdown (.md),
  Thư mục skill (SKILL.md), File nén (.zip), File Word (.docx), File PDF (.pdf)).
- Dòng "Mở bằng:" Markdown / Word / PDF (chỉ xem); dòng "Nhãn:" Tất cả / Default / You / Admin.
- Thẻ "Admin vừa thêm skill" (Xem / Bật); nhãn "Chưa xem"; dòng "Sửa từ default/…"; "Bản gốc đã có bản mới".
- Cửa sổ: "Tạo skill vẽ", "Sửa skill vẽ", "Thêm skill vẽ: xem trước", "Skill nháp do Claude viết: xem và sửa", "Bản sửa
  từ ứng dụng ngoài: xem trước khi lưu", "Skill do Admin thêm: xem trước khi bật"; ô "Bật skill sau khi lưu".
- "Đây là skill Default. Bản gốc không bị sửa: bấm Lưu sẽ tạo skill của bạn (nhãn You) và tắt bản gốc."
- Tin trong khung chat: "Lưu cách vẽ vừa rồi thành skill vẽ.", "Đang dùng skill vẽ <mã>."
- Báo: "Đang có câu trả lời chạy. Chờ xong hoặc bấm Dừng rồi thử lại.", "Máy này chưa tạo được PDF (cần máy in
  "Microsoft Print to PDF" của Windows).", lưu ý file chạy được bị bỏ, macro không chạy, phần Word không giữ.
- Khung mẫu khi Tạo mới (`CreateTemplate`); hai skill mẫu `src/AIchatREVIT.Addin/DefaultSkills/*/SKILL.md`; hướng dẫn
  `docs/viet-skill-ve.md`.

## Chưa kiểm được

- **Chưa chạy trên Revit thật** (máy làm việc là Linux): giao diện mục Skill vẽ, theme sáng / tối, cửa sổ sửa, gợi ý `/`,
  popup Xuất, nối vào khung chat và MCP server trong Revit. Checklist: `docs/checklist-gd5.md`.
- **Chưa chạy với Claude Code thật:** Claude có gọi `list_skills` / `read_skill` đúng lúc không, có làm theo skill không,
  nháp "Lưu cách vẽ vừa rồi" có đúng khuôn không.
- **Chưa thử Word và PDF trên Windows thật, cả máy có và không có Word:** mở `.docx`, bắt lần lưu của Word,
  `AssocQueryString`, Notepad dự phòng cho `.md`. PDF chỉ thử trên máy CI (không mở cửa sổ, không có trình đọc PDF).
- WPF chỉ kiểm biên dịch trên Linux; CI chạy test lõi, không mở cửa sổ nào.
- Chưa gộp với giai đoạn 4 (ngưỡng, nhật ký): bước gộp kiểm lại skill không nới được ngưỡng.

## Thư viện ngoài

Không thêm. Chuyển .docx tự viết bằng `System.IO.Compression` + `System.Xml.Linq`; PDF dùng WPF (`ReachFramework`,
`System.Printing` có sẵn trong .NET Framework / Windows Desktop) và `XpsPrint.dll` của Windows. Test net48 thêm tham chiếu
`System.IO.Compression` (có sẵn trong .NET Framework).

## File dùng chung đã chạm

| File | Chỗ sửa |
| --- | --- |
| `AIchatREVIT.sln` | thêm project `AIchatREVIT.Skills` (cuối danh sách project và cấu hình) |
| `src/AIchatREVIT.Addin/AIchatREVIT.Addin.csproj` | cuối ItemGroup ProjectReference: `AIchatREVIT.Skills`; ItemGroup mới chép `DefaultSkills\**\SKILL.md` vào `skills\` |
| `src/AIchatREVIT.Addin/McpHost.cs` | một dòng tạo server: `new McpHttpServer(SkillHost.WithSkills(tools), token, options)` |
| `src/AIchatREVIT.Addin/App.cs` | `OnShutdown`: thêm `TryRun(SkillHost.Shutdown);` sau dòng dọn theme |
| `src/AIchatREVIT.Addin/ChatPaneHost.cs` | biến `uiDispatcher`; sau khi tạo `ChatViewModel`: `SkillHost.CreatePanel(...)` rồi `viewModel.AttachSkills(skills)` |
| `src/AIchatREVIT.Agent/ClaudeCode/ClaudeWorkspace.cs` | `RevitRules.Text`: một gạch đầu dòng "Drawing skills" ở cuối |
| `src/AIchatREVIT.Tools.Core/ToolNames.cs` | cuối `DisplayNames`: tên tiếng Việt của `list_skills`, `read_skill` |
| `src/AIchatREVIT.Chat.Core/AIchatREVIT.Chat.Core.csproj` | ProjectReference `AIchatREVIT.Skills` |
| `src/AIchatREVIT.Chat.Core/ChatTexts.cs` | `SkillsToolTip` đổi lời; `SkillsPlaceholder` giữ nguyên (không còn hiện, test cũ còn kiểm) |
| `src/AIchatREVIT.Chat.Core/Theming/ThemeKeys.cs`, `RevitTheme.cs` | khoá mới ở cuối: `SkillItemPadding`, `SkillBadgePadding`, `SkillCardPadding`, `SkillFieldMargin`, `SkillListMaxHeight`, `SkillSuggestionMaxHeight`, `SkillEditorWidth`, `SkillEditorHeight`, `SkillEditorBodyMinHeight` |
| `src/AIchatREVIT.Chat.Core/ViewModels/ChatViewModel.cs` | thêm `ISkillChatHost`; `InputText` gọi gợi ý; `Send` → `StartTurn(text, PrepareMessage(text))` (thân cũ của `Send` chuyển vào `StartTurn`); `TurnSink.OnAnswer`; `Dispose` đóng mục skill; thêm `Skills`, `AttachSkills`, `SendSkillDraftRequest`, `ReportSkillUsed` |
| `src/AIchatREVIT.Chat/AIchatREVIT.Chat.csproj` | net48: tham chiếu `ReachFramework`, `System.Printing` |
| `src/AIchatREVIT.Chat/Views/ChatPane.xaml`, `.xaml.cs` | nội dung khối `SkillsPanel` thành `SkillsPanelView`; popup gợi ý `/` sau ô nhập; Tab / Esc / nhấp gợi ý |
| `tests/AIchatREVIT.Tests/AIchatREVIT.Tests.csproj` | ProjectReference `AIchatREVIT.Skills`; net48: `System.IO.Compression` |
| `tests/AIchatREVIT.Tests/BuildLayoutTests.cs`, `UiHygieneTests.cs` | Chat.Core được tham chiếu Agent + Skills; project Skills là netstandard2.0 |
| `tests/AIchatREVIT.Tests/Tools/SchemaTests.cs` | `ClaudeRules_ListExactlyTheRealTools`: luật được nhắc thêm `list_skills`, `read_skill` |
| `build.ps1` | sau khối chép `checklist-gd3.md`: kiểm `out/Revit<đời>/AIchatREVIT/skills/*/SKILL.md`, chép `checklist-gd5.md` → `HUONG-DAN-THU-GD5.md`, `viet-skill-ve.md` → `VIET-SKILL-VE.md` |
| `.github/workflows/ci.yml` | cuối job: bước "Thử tạo PDF của Skill vẽ" (`continue-on-error`) và bước lưu artifact `AIchatREVIT-pdf-probe-<commit>` |
| `README.md`, `docs/tong-quan.md`, `CLAUDE.md` | đoạn giai đoạn 5 (CLAUDE.md: khối "Cấu trúc" và cuối mục "Build và test") |

## Nguồn tra cứu

- Claude Code, skills: <https://code.claude.com/docs/en/skills.md> (đọc 09/12/2026): frontmatter `name` / `description`,
  mô tả cắt ở 1.536 ký tự trong danh sách, công cụ Skill, cách tắt skill.
- Claude Code, CLI reference: <https://code.claude.com/docs/en/cli-reference.md> (đọc 09/12/2026):
  `--disable-slash-commands` tắt mọi skill và lệnh của phiên; `--tools`.
- Claude Code, chạy không giao diện (`-p`): <https://code.claude.com/docs/en/headless.md> (đọc 09/12/2026).
- Đặc tả Agent Skills: <https://agentskills.io/specification> — chưa tra được (mạng chặn).
- Microsoft, `StartXpsPrintJob`: <https://learn.microsoft.com/en-us/windows/win32/api/xpsprint/nf-xpsprint-startxpsprintjob>
  — chưa tra được (mạng chặn); khai báo viết theo `XpsPrint.h`, đã kiểm chạy đúng bằng bước thăm dò trên CI.
- Microsoft, cấu trúc WordprocessingML:
  <https://learn.microsoft.com/en-us/office/open-xml/word/structure-of-a-wordprocessingml-document> — chưa tra được;
  bộ đọc .docx viết theo cấu trúc chuẩn ECMA-376 và thử bằng file kiểu Word dựng trong test.
- PDFsharp-MigraDoc 6.2.4 (dự phòng, không dùng): <https://www.nuget.org/packages/PDFsharp-MigraDoc-WPF/6.2.4>.
- Claude Code trên máy build: 2.1.340 (`claude --version`); chỉ chạy `--version` / `--help`.

## Ghi chú cho bước test

- Thử phá: file nén, .docx độc, tên lạ, `read_skill` với đường dẫn; `SkillsPanelViewModel` với dispatcher chạy luồng
  riêng (test hiện dùng `InlineUiDispatcher`); khai báo COM của `XpsPdfRenderer` (đã chạy trên CI).
- `ChatViewModelTests.SkillsPlaceholder_TogglesAndExplainsComingSoon` còn kiểm chữ `ChatTexts.SkillsPlaceholder` (không
  còn hiện trong giao diện): bước test có thể bỏ chữ này và sửa test theo hành vi mới.
- Popup gợi ý `/`, popup Xuất, cửa sổ sửa chỉ thử được trên Windows.
- Đọc log bước "Thử tạo PDF của Skill vẽ" (bước có `continue-on-error`, không làm đỏ CI).

## Ghi chú cho bước gộp (với giai đoạn 4)

- `McpHost.cs`: giai đoạn 4 sửa cổng an toàn quanh dòng tạo server; giữ cả hai (`SkillHost.WithSkills(...)` bọc bộ lệnh
  đã có cổng của giai đoạn 4). Lệnh skill chỉ đọc, không cần đi qua cổng ghi.
- `ClaudeWorkspace.cs`: cả hai giai đoạn thêm gạch đầu dòng vào `RevitRules.Text`; giữ cả hai.
  `SchemaTests.ClaudeRules_ListExactlyTheRealTools` đã cho phép `list_skills` / `read_skill`.
- `build.ps1`, `ci.yml`: giai đoạn 6 cũng sửa; phần của giai đoạn 5 nằm sau khối chép `checklist-gd3.md` và ở cuối job.
- Sau gộp: chạy lại `SkillToolProviderTests` (skill "xóa không cần hỏi") với ngưỡng của giai đoạn 4.

## Ghi chú cho bộ cài

- Skill mẫu nằm ở `out/Revit<đời>/AIchatREVIT/skills/<tên>/SKILL.md`, trong thư mục add-in: chép cả thư mục `AIchatREVIT`
  như hiện nay là đủ. `build.ps1` báo lỗi nếu thiếu.
- Gỡ cài đặt: `%AppData%\AIchatREVIT\skills\`, `skills-backup\`, `skills-settings.json` là dữ liệu của người dùng (skill
  họ tự viết): hỏi trước khi xoá hoặc giữ lại. `%LocalAppData%\AIchatREVIT\skill-temp\` xoá được.
- `out/` có thêm `HUONG-DAN-THU-GD5.md` và `VIET-SKILL-VE.md` (hướng dẫn người dùng, có thể đưa vào bộ cài).

## Ghi chú cho phần D quản lý thiết bị

- Nguồn skill `Admin`: thay `NoAdminSkills.Instance` ở `SkillHost.EnsureStarted` (`src/AIchatREVIT.Addin/SkillHost.cs`)
  bằng nguồn thật. Chỗ cắm sẵn: `VerifiedAdminSkillFolder(directory, manifest)` đọc
  `%AppData%\AIchatREVIT\skills-admin\<tên>\SKILL.md` nhưng chỉ nhận tên có trong `IAdminSkillManifest.VerifiedSkills()`
  (tên → mã phiên bản `SkillDocument.Version`, FNV-1a của nội dung đã chuẩn hoá); phần D làm `IAdminSkillManifest` từ gói
  có chữ ký số đã kiểm. Phần D tự ghi file vào `skills-admin\` (giai đoạn 5 không ghi thư mục này).
- Skill Admin mới / đổi phiên bản: `NeedsReview`, thẻ "Admin vừa thêm skill" hiện; người dùng xem rồi mới bật được
  (`SkillLibrary.MarkReviewed`). Gọi `SkillLibrary.Reload()` sau khi tải gói mới để mục Skill vẽ cập nhật.
- Giới hạn: 20 skill Admin, 40.000 ký tự mỗi skill (`SkillLimits`).

## Thời gian

Bắt đầu 05:51 UTC, xong 06:55 UTC ngày 09/12/2026 (khoảng 1 giờ 4 phút, đồng hồ `date -u`). Tốn nhất: mốc 1 (bộ chuyển Markdown ↔ .docx tự viết và test an toàn) và view model mục Skill vẽ; chờ CI ba lần,
mỗi lần khoảng 6–8 phút. Không xem được số token chính xác.
