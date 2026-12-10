# AIchatREVIT

Add-in cho Autodesk Revit: đưa khung chat vào trong Revit và dùng Claude Code đã đăng nhập trên máy để vẽ, chỉnh mô hình
theo yêu cầu bằng lời. Hỗ trợ Revit 2024, 2025, 2026, 2027.

**Trạng thái:** giai đoạn 3 (MCP server nhúng và 13 lệnh vẽ). Tab AIchatREVIT có nút **Chat** bật / tắt một khung
chat neo bên phải Revit (dockable pane), theo giao diện sáng / tối của Revit. Mỗi tin nhắn, add-in chạy nền Claude Code
(`claude.exe`) đã cài trên máy; Claude gọi 13 lệnh Revit qua MCP server nhúng trong Revit (chỉ nghe `127.0.0.1`, mã
Bearer mỗi phiên): đọc mô hình (`get_model_info`, `list_levels`, `list_types`, `get_selection`) và vẽ / sửa
(`create_level`, `create_grids`, `create_walls`, `create_floor`, `place_columns`, `place_door_window`,
`place_family_instance`, `set_parameter`, `delete_elements`). Mỗi lệnh ghi là một bước Ctrl+Z tên
`AIchatREVIT: <lệnh>`; xoá luôn hỏi người dùng trước. Giai đoạn 4 (an toàn và hoàn tác) thêm: hỏi lại khi một lệnh đổi
hơn 50 phần tử, từ chối ghi có lý do, nhật ký lệnh, màn hình chào mừng lần đầu, MCP server tự dựng lại cổng nghe. Chưa
thử trên Revit thật, chưa chạy với Claude Code thật. Kế
hoạch: [`docs/ke-hoach-trien-khai.md`](docs/ke-hoach-trien-khai.md); tổng quan: [`docs/tong-quan.md`](docs/tong-quan.md);
bàn giao giai đoạn 3: [`docs/ban-giao/gd3.md`](docs/ban-giao/gd3.md) (bảng 13 lệnh, con số chờ duyệt, quyết định tự
chọn, phần chưa kiểm được); bước test giai đoạn 3: [`docs/ban-giao/gd3-test.md`](docs/ban-giao/gd3-test.md) (lỗi tìm
được và đã sửa, kết luận từng điểm kiểm, ghi chú cho giai đoạn 4 và 5); bước test giai đoạn 4:
[`docs/ban-giao/gd4-test.md`](docs/ban-giao/gd4-test.md) (thử lách từng giới hạn an toàn, lỗi tìm được và đã sửa, kết quả
cố ý làm hỏng mã, ghi chú cho bước gộp với giai đoạn 5).

**Giai đoạn 5 (Skill vẽ, nhánh `rvt/gd5-skill-ve`):** mục **Skill vẽ** trong khung chat: bài hướng dẫn có tên để Claude
vẽ theo, ba nhãn `Default` (skill mẫu đi kèm), `You` (của người dùng), `Admin` (bản sau); tạo, thêm từ `.md` / `.zip` /
`.docx`, "Lưu cách vẽ vừa rồi" (Claude viết nháp), sửa, xoá, xuất; gõ `/` để gọi đích danh; mở bằng Markdown, Word, PDF.
Claude đọc skill qua hai lệnh MCP chỉ đọc `list_skills`, `read_skill`. Bàn giao:
[`docs/ban-giao/gd5.md`](docs/ban-giao/gd5.md); hướng dẫn người dùng: [`docs/viet-skill-ve.md`](docs/viet-skill-ve.md);
thử tay: [`docs/checklist-gd5.md`](docs/checklist-gd5.md). Chưa thử trên Revit thật. Bước test giai đoạn 5 (nhánh
`rvt/gd5-test`): [`docs/ban-giao/gd5-test.md`](docs/ban-giao/gd5-test.md) (tìm 16 lỗi, sửa 15: Notepad gọi bằng đường dẫn
đầy đủ, không đi theo symlink / junction, xuất thư mục hỏi trước khi ghi đè, bảng mã, gói Admin dùng SHA-256…; thử làm hỏng
mã 12 điểm).

**Bước gộp giai đoạn 4, 5, 6 (nhánh `rvt/gop-gd4-gd5-gd6`):** gộp an toàn (giai đoạn 4), Skill vẽ (giai đoạn 5) và bộ
cài (giai đoạn 6) vào một nhánh; kiểm chỗ giao nhau bằng test tự động (`tests/AIchatREVIT.Tests/Gop/`): skill dặn "xoá
không cần hỏi" không nới được việc hỏi lại; chưa đồng ý màn hình lần chạy đầu thì gọi skill hay "Lưu cách vẽ vừa rồi"
đều không gửi gì; MCP dựng lại cổng nghe vẫn đủ 13 + 2 lệnh. Lệnh skill ghi vào nhật ký lệnh (chỉ tên skill). Tạo PDF
của skill không còn làm đứng khung chat: chạy nền, có nút Huỷ. Bộ cài kiểm skill mẫu có ở mọi đời và giữ nguyên dữ liệu
của khách khi cài đè / gỡ. Bàn giao: [`docs/ban-giao/gop-gd4-gd5-gd6.md`](docs/ban-giao/gop-gd4-gd5-gd6.md).

**Giai đoạn 7 (kiểm thử nghiệm thu, nhánh `rvt/gd7-kiem-thu`):** test tự động chạy cả đường thật
(`tests/AIchatREVIT.Tests/NghiemThu/`): Claude giả gọi lệnh qua MCP server HTTP thật trên 127.0.0.1 (có mã Bearer), qua
hàng đợi luồng chính, cổng an toàn thật và nhật ký lệnh, vào Revit giả. Đủ 8 kịch bản nghiệm thu trên một mô hình (tầng,
lưới trục 5 x 4, tường bao 12 x 8 m, sàn, 20 cột, cửa phía nam, xoá cột: Không thì không đổi, Có thì xoá, Ctrl+Z trả
lại), sáu tình huống lỗi ra câu tiếng Việt, Skill vẽ (tạo, thêm, dùng, tắt, xoá, sửa `Default` ra `You`, mở bằng
Markdown / Word / PDF), skill dặn "xoá không cần hỏi" vẫn bị hỏi. Sửa: hiểu các câu báo mất mạng và hết hạn mức kiểu mới
của Claude Code, thêm câu tiếng Việt khi chưa mở dự án / đang ở family / tài liệu chỉ đọc, một lượt không lặp cùng một
thông báo, đổi cao độ tầng đếm cả phần tử trên tầng vào ngưỡng hỏi lại. Bàn giao:
[`docs/ban-giao/gd7.md`](docs/ban-giao/gd7.md); thử tay cả bản: [`docs/checklist-gd7.md`](docs/checklist-gd7.md).

**Bước test tổng thể (nhánh `rvt/test-tong`):** rà lại cả bản, sửa một lượt và thêm ba việc chủ dự án dặn 09/12/2026:
lệnh đọc `list_elements` (liệt kê phần tử theo loại, tầng, tên hoặc phần tử đang chọn, kèm id và vị trí mm; Claude không
còn phải đoán id khi được bảo "xoá hết cột"), lệnh ghi `move_elements` / `copy_elements` (dời, sao chép theo véc tơ mm,
chép nhiều bản, chép lên tầng khác), và ngưỡng hỏi lại cộng dồn trong một lượt chat (nhiều lệnh nhỏ cộng lại quá 50 phần
tử thì hỏi; không lách được bằng cách chia nhỏ). Nay có 16 lệnh Revit (5 đọc, 11 ghi) cùng 2 lệnh đọc skill. Sửa thêm:
"Context limit reached" / "Prompt is too long" không còn bị báo nhầm là hết hạn mức, đổi cao độ tầng đếm cả tường, cột có
đỉnh gắn vào tầng đó, nút "Mở bằng" của Skill vẽ đổi theo lựa chọn, và gốc lỗi của bốn test chập chờn trên CI Windows. Đã
gộp nhánh ảnh giao diện (`rvt/anh-giao-dien`). Bàn giao: [`docs/ban-giao/test-tong.md`](docs/ban-giao/test-tong.md); thử
tay: bước 6b của [`docs/checklist-gd7.md`](docs/checklist-gd7.md).

**Đợt nâng cấp 1, lượt 1 (bước gộp G1, nhánh `rvt/nc-gop-1`):** gộp chỗ cắm N0 (`rvt/nc0-test`: các đợt thêm lệnh ở file
riêng, đăng ký một dòng trong `ToolGroups.cs`; `list_types` đọc thêm loại dầm, mái, cầu thang, khung tên, loại view, kích
thước, tag) với ba đợt chạy song song. Thêm 12 lệnh:
- N1: `rotate_elements` (xoay), `mirror_elements` (lật đối xứng, mặc định giữ bản gốc), `create_openings` (lỗ mở sàn,
  tường, shaft), `create_rooms` (phòng kèm diện tích; vùng hở thì từ chối cả lệnh), `list_rooms`;
- N2: `create_beams` (dầm), `create_roof` (mái theo đường bao, độ dốc, đua mái), `create_stairs` (cầu thang thẳng một vế,
  một bước Ctrl+Z kể cả lan can);
- N3: `list_views`, `create_views` (mặt bằng, mặt cắt, 3D), `create_sheets` (sheet có khung tên, đặt view),
  `create_schedule` (bảng thống kê).

Nay có 28 lệnh Revit (7 đọc, 21 ghi) cùng 2 lệnh đọc skill; danh sách lệnh gửi Claude mỗi lượt dài 51 916 ký tự (trần
80 000). Lệnh ghi mới vẫn qua cổng an toàn, ngưỡng hỏi lại và nhật ký lệnh như lệnh cũ. Chưa thử trên Revit thật. Bàn giao:
[`docs/ban-giao/nc0.md`](docs/ban-giao/nc0.md), [`nc0-test.md`](docs/ban-giao/nc0-test.md),
[`nc1.md`](docs/ban-giao/nc1.md), [`nc2.md`](docs/ban-giao/nc2.md), [`nc3.md`](docs/ban-giao/nc3.md),
[`nc-gop-1.md`](docs/ban-giao/nc-gop-1.md); kế hoạch đợt nâng cấp: [`docs/nang-cap/ke-hoach.md`](docs/nang-cap/ke-hoach.md);
thử tay: [`docs/checklist-nc1.md`](docs/checklist-nc1.md), [`-nc2.md`](docs/checklist-nc2.md),
[`-nc3.md`](docs/checklist-nc3.md), [`-nc0.md`](docs/checklist-nc0.md).

**Khép lượt 1 (bước K1, nhánh `rvt/nc-khep-1`):** gộp ba bước test N1, N2, N3; dời, sao chép, xoá riêng một cửa nay kiểm
cả tường chủ trong file làm việc nhóm (như xoay, lật); test chung chặn mọi chỗ xoá mới ở phần Revit. Số lệnh không đổi (28 +
2). Bàn giao: [`nc1-test.md`](docs/ban-giao/nc1-test.md), [`nc2-test.md`](docs/ban-giao/nc2-test.md),
[`nc3-test.md`](docs/ban-giao/nc3-test.md), [`nc-khep-1.md`](docs/ban-giao/nc-khep-1.md).

**Đợt nâng cấp 1, lượt 2 (bước gộp G2, nhánh `rvt/nc-gop-2`):** gộp ba đợt chạy song song từ cuối K1. Thêm 5 lệnh:
- N4: `create_dimensions` (ghi kích thước nối tiếp giữa các trục hoặc tường song song ở view mặt bằng; số Revit đo khác
  hình học thì rollback cả lệnh), `tag_elements` (gắn tag cửa đi, cửa sổ, phòng, tường, cột, dầm theo id hoặc theo nhóm
  trong view; mặc định bỏ phần tử đã có tag);
- N5: `check_model` (chỉ đọc: tường hở, phần tử trùng chỗ, cửa không nằm trên tường, phòng không kín / chưa đặt; chỉ báo
  kèm gợi ý sửa, không tự sửa);
- N6: `get_view_image` (Claude xem ảnh chụp một view; hỏi khách trước khi gửi ảnh, mặc định Không, tối đa 5 ảnh mỗi lượt,
  có công tắc tắt hẳn; file ảnh tạm bị xoá ngay), `read_cad_lines` (đọc đường nét file CAD đã link / nhập theo lớp, toạ độ
  dự án mm, để dựng tường theo nét CAD).

Nay có 33 lệnh Revit (10 đọc, 23 ghi) cùng 2 lệnh đọc skill; danh sách lệnh gửi Claude mỗi lượt dài 60 584 ký tự (trần
80 000). Hai lệnh ghi của N4 qua cổng an toàn và ngưỡng hỏi lại cộng dồn như lệnh cũ; ảnh view chỉ gửi khi khách cho xem,
nhật ký lệnh không ghi dữ liệu ảnh. Chưa thử trên Revit thật. Bàn giao: [`nc4.md`](docs/ban-giao/nc4.md),
[`nc5.md`](docs/ban-giao/nc5.md), [`nc6.md`](docs/ban-giao/nc6.md), [`nc-gop-2.md`](docs/ban-giao/nc-gop-2.md); thử tay:
[`docs/checklist-nc4.md`](docs/checklist-nc4.md), [`-nc5.md`](docs/checklist-nc5.md), [`-nc6.md`](docs/checklist-nc6.md).

**Khép lượt 2 (bước K2, nhánh `rvt/nc-khep-2`):** gộp ba bước test N4, N5, N6; kết quả lệnh ghi quá dài nay được thu gọn mà
vẫn là JSON hợp lệ (cắt danh sách, kèm tổng số và ghi chú; cảnh báo Revit có trần), thay vì bị cắt giữa chừng; tên do Claude
đặt không chèn được dòng giả vào hộp hỏi trong Revit; số nguyên viết `100.0` hay `1e2` được nhận như `100`; file công tắc
ảnh view không ghi đè file đã có (kể cả liên kết cứng). Số lệnh không đổi (33 + 2). Bàn giao:
[`nc4-test.md`](docs/ban-giao/nc4-test.md), [`nc5-test.md`](docs/ban-giao/nc5-test.md),
[`nc6-test.md`](docs/ban-giao/nc6-test.md), [`nc-khep-2.md`](docs/ban-giao/nc-khep-2.md).

Dự án đổi tên thành AIchatREVIT ngày 09/12/2026 (bàn giao: [`docs/ban-giao/doi-ten.md`](docs/ban-giao/doi-ten.md));
tên repo trên GitHub chưa đổi. Máy đã chép bản thử trước khi đổi tên: gỡ bản đó theo bước "Gỡ bản tên cũ" trong
[`docs/checklist-gd2.md`](docs/checklist-gd2.md) rồi mới chép bản mới.

## Cấu trúc

```
src/AIchatREVIT.Addin/            điểm vào add-in, ribbon, khung chat (dockable pane), đọc theme Revit, file .addin
src/AIchatREVIT.Chat/             giao diện WPF: khung chat, cửa sổ, kiểu nút / ô nhập (net48, net8.0-windows, net10.0-windows)
src/AIchatREVIT.Chat.Core/        view model, markdown, file theme RevitTheme.cs, chữ giao diện (netstandard2.0, không WPF)
src/AIchatREVIT.Agent/            chạy claude.exe -p, đọc luồng JSON, phiên, Dừng, tài khoản (netstandard2.0)
src/AIchatREVIT.Json/             đọc / ghi JSON tự viết, dùng chung cho Agent và Mcp (netstandard2.0)
src/AIchatREVIT.Mcp/              MCP server HTTP nhúng, file cấu hình MCP cho Claude Code (netstandard2.0)
src/AIchatREVIT.Tools.Core/       lõi 33 lệnh: schema, kiểm tham số, hình học, hàng đợi sang luồng chính, con số; nhóm lệnh của đợt nâng cấp ở Groups/ (netstandard2.0, không Revit)
src/AIchatREVIT.Tools/            phần gọi Revit API của 33 lệnh (build riêng cho từng đời Revit)
src/AIchatREVIT.Skills/           Skill vẽ: lưu trữ, ba nhãn, nhập / xuất, Markdown ↔ .docx, lệnh list_skills / read_skill (netstandard2.0)
tests/AIchatREVIT.Tests/          test phần không phụ thuộc Revit
tests/AIchatREVIT.FakeClaude/     chương trình giả claude.exe cho test (không đóng gói)
tests/AIchatREVIT.LoopbackProbe/  chương trình thăm dò cổng 127.0.0.1 (giai đoạn 0)
tests/AIchatREVIT.PdfProbe/       chương trình thăm dò tạo PDF của Skill vẽ trên Windows (giai đoạn 5, chỉ CI chạy)
tests/AIchatREVIT.UiSnapshot/     chương trình vẽ ảnh PNG giao diện khung chat để xem ngoài Revit (chỉ CI chạy)
build/Revit.props, Revit.targets  đời Revit → nền build → phiên bản gói Revit API (một chỗ duy nhất)
build.ps1                         build bốn đời + test + xếp bản add-in vào out/ (Windows)
installer/                        bộ cài Inno Setup (giai đoạn 6): AIchatREVIT.iss, Vietnamese.isl, HuongDan.txt, check-package.ps1
tests/AIchatREVIT.InstallerTest/  thử cài / cài đè / gỡ / cài lại bộ cài thật, chỉ chạy trên CI
.github/workflows/ci.yml          CI trên Windows
docs/                             tài liệu, bàn giao (docs/ban-giao/), checklist thử tay
```

## Build và test

Cần .NET SDK 10. Đặt `DOTNET_CLI_TELEMETRY_OPTOUT=1`.

| Đời Revit | Nền build | Lệnh |
| --- | --- | --- |
| 2024 | `net48` | `dotnet build src/AIchatREVIT.Addin -c Release -p:RevitVersion=2024` |
| 2025 | `net8.0-windows` | `dotnet build src/AIchatREVIT.Addin -c Release -p:RevitVersion=2025` |
| 2026 | `net8.0-windows` | `dotnet build src/AIchatREVIT.Addin -c Release -p:RevitVersion=2026` |
| 2027 | `net10.0-windows` | `dotnet build src/AIchatREVIT.Addin -c Release -p:RevitVersion=2027` |

- Mỗi lần build tự xếp bản add-in vào `out/Revit<đời>/` (file `AIchatREVIT.addin` + thư mục `AIchatREVIT/`), đúng
  như cách chép vào `%AppData%\Autodesk\Revit\Addins\<đời>\`.
- `bin` và `obj` tách theo đời, build lần lượt các đời không cần xoá gì.
- Test: `dotnet test tests/AIchatREVIT.Tests -c Release`. Trên Windows chạy net48, net8.0, net10.0; trên Mac/Linux chỉ
  net10.0 (thêm `-p:AllTestFrameworks=true` để kiểm biên dịch đủ ba nền).
- Trên Windows: `./build.ps1` làm hết (kiểm file cấm, build bốn đời, test, kiểm `out/`).
- Trên máy không phải Windows, cờ `EnableWindowsTargeting` tự bật; không cần thêm gì. Phần WPF chỉ kiểm biên dịch;
  view model, markdown và theme (`Chat.Core`) chạy test thật trên mọi máy.
- Đổi màu, phông, cỡ chữ, khoảng cách của khung chat: sửa một file `src/AIchatREVIT.Chat.Core/Theming/RevitTheme.cs`;
  chữ giao diện ở `src/AIchatREVIT.Chat.Core/ChatTexts.cs`. Test báo lỗi nếu XAML viết cứng các giá trị này.
- Phần chạy Claude Code: các con số (thời gian chờ, độ dài tin…) ở
  `src/AIchatREVIT.Agent/ClaudeCode/ClaudeCodeLimits.cs`; chữ báo lỗi tiếng Việt ở `AgentTexts.cs` cùng thư mục; dòng
  lệnh ở `ClaudeCommandLine.cs`. Test chạy `tests/AIchatREVIT.FakeClaude` thay cho `claude.exe` thật, không gọi
  Anthropic, không cần đăng nhập.
- 13 lệnh (giai đoạn 3): mọi con số khách gặp (thời gian chờ "Revit đang bận", chiều cao tường mặc định, số phần tử tối
  đa mỗi lần…) ở `src/AIchatREVIT.Tools.Core/ToolLimits.cs`; tên lệnh, tên Transaction, tên tiếng Việt ở `ToolNames.cs`
  cùng thư mục. Test chạy 13 lệnh trên một Revit giả trong bộ nhớ (`tests/AIchatREVIT.Tests/Tools/FakeRevit.cs`) và qua
  HTTP thật; `StaticRulesTests.cs` báo lỗi nếu có hệ số đơn vị viết tay, kiểu Transaction xuất hiện ngoài
  `RevitTransactions.cs` (kể cả tên đầy đủ, bí danh `using`), thiếu `IFailuresPreprocessor`, lệnh ghi không qua cổng an
  toàn, toạ độ hình học lấy `Level.Elevation` thay cho `ProjectElevation`. `AdversarialToolTests.cs` và
  `tests/AIchatREVIT.Tests/Mcp/McpServerHardeningTests.cs` thử phá lệnh và MCP server (tham số hiểm, mã Bearer gần
  đúng, khung HTTP nói dối, kết nối im lặng, tắt rồi bật lại).
- An toàn và hoàn tác (giai đoạn 4, bàn giao [`docs/ban-giao/gd4.md`](docs/ban-giao/gd4.md)): xoá luôn hỏi, lệnh đổi
  hơn 50 phần tử cũng hỏi (nút mặc định "Không"); phần tử workshared người khác giữ, tài liệu chỉ đọc, family editor,
  Revit đang ở chế độ sửa thì từ chối ghi kèm lý do; mỗi lệnh ghi một dòng vào nhật ký
  `%LocalAppData%\AIchatREVIT\logs\commands.log` (không ghi nội dung chat, không ghi thông tin đăng nhập); lần đầu mở
  khung chat có màn hình chào mừng, đồng ý rồi mới gửi được tin. Con số ở khối `SafetyLimits` cuối `ToolLimits.cs`; test
  ở `tests/AIchatREVIT.Tests/Tools/SafetyPolicyTests.cs`, `SafetyBypassTests.cs` (không nới được giới hạn bằng lời),
  `CommandLogTests.cs`, `tests/AIchatREVIT.Tests/Chat/FirstRunTests.cs`, `tests/AIchatREVIT.Tests/Mcp/McpServerRecoveryTests.cs`.
  Bước test giai đoạn 4 thêm `tests/AIchatREVIT.Tests/Tools/Gd4AttackTests.cs` và
  `tests/AIchatREVIT.Tests/Mcp/McpRecoveryAttackTests.cs` (thử lách: thứ tự kiểm → hỏi → ghi, lệnh khai sai cờ, ngưỡng
  50 / 51 của từng lệnh, nhật ký bị chèn dòng / lộ tên tài khoản / hai Revit ghi cùng lúc, MCP sau khi dựng lại cổng
  nghe). Nhật ký ẩn tên tài khoản Windows trong đường dẫn thành `[người dùng]`.
- Skill vẽ (giai đoạn 5): con số (số skill, độ dài, cỡ file, 2 giây chờ Word…) ở
  `src/AIchatREVIT.Skills/SkillLimits.cs`; chữ giao diện ở `src/AIchatREVIT.Chat.Core/SkillTexts.cs`; skill mẫu ở
  `src/AIchatREVIT.Addin/DefaultSkills/` (bản build: `out/Revit<đời>/AIchatREVIT/skills/`). Test ở
  `tests/AIchatREVIT.Tests/Skills/`; bước CI "Thử tạo PDF của Skill vẽ" chạy `tests/AIchatREVIT.PdfProbe` trên ba nền
  (không làm đỏ CI, kết quả trong log và artifact `AIchatREVIT-pdf-probe-<commit>`).
- Nghiệm thu (giai đoạn 7): `tests/AIchatREVIT.Tests/NghiemThu/` chạy 8 kịch bản, tình huống lỗi và Skill vẽ qua đường
  thật (khung chat → Claude giả → MCP HTTP → hàng đợi → cổng an toàn → nhật ký → Revit giả). Claude giả
  (`tests/AIchatREVIT.FakeClaude`) gọi lệnh MCP thật bằng các dòng `@mcp-call`, `@mcp-list`, `@say-last` trong kịch bản.
- Bước test tổng thể: `list_elements`, `move_elements`, `copy_elements` ở `src/AIchatREVIT.Tools.Core/ElementTools.cs`
  (phần Revit: `src/AIchatREVIT.Tools/RevitElementQuery.cs`, `RevitWriter.cs`, khác biệt giữa các đời ở `RevitCompat.cs`);
  ngưỡng cộng dồn `SafetyLimits.ConfirmAboveTurnElementCount` (50), khung chat báo đầu lượt qua `GuardedChatBackend` →
  `SafetyPolicyGate.BeginTurn`. Test ở `tests/AIchatREVIT.Tests/Tools/ElementToolsTests.cs`, `TurnTotalTests.cs`,
  kịch bản nghiệm thu ở `tests/AIchatREVIT.Tests/NghiemThu/BaViecThemTests.cs`.
- Đợt nâng cấp, lượt 1 (N1, N2, N3): cách thêm lệnh ở [`docs/nang-cap/cho-cam.md`](docs/nang-cap/cho-cam.md). Mỗi đợt
  một file nhóm `src/AIchatREVIT.Tools.Core/Groups/<Nhóm>Tools.cs` (đăng ký một dòng ở chỗ giữ trong `ToolGroups.cs`), con
  số khách gặp ở `ToolLimits.Nc1.cs`, `ToolLimits.Nc2.cs`, `ToolLimits.Nc3.cs`, phần Revit ở
  `src/AIchatREVIT.Tools/Revit*.Nc<N>.cs`, Revit giả ở `tests/AIchatREVIT.Tests/Tools/FakeRevit.Nc<N>.cs`, mẫu lệnh ghi ở
  `WriteToolSamples.Nc<N>.cs` (thiếu thì `SafetyBypassTests` đỏ), test ở `tests/AIchatREVIT.Tests/Tools/Nc<N>/`. Chỗ giao
  nhau của ba đợt (thứ tự nhóm, tên trùng, độ dài `tools/list` qua MCP thật) ở
  `tests/AIchatREVIT.Tests/Gop/NcGop1Tests.cs`.
- Đợt nâng cấp, lượt 2 (N4, N5, N6): cùng cách làm, con số ở `ToolLimits.Nc4.cs`, `ToolLimits.Nc5.cs`, `ToolLimits.Nc6.cs`.
  N6 thêm kết quả có ảnh (`McpToolResult.Image`, khối `image` trong MCP), luật ảnh view `ViewImagePolicy` và hộp hỏi
  `IImageConsent` (`src/AIchatREVIT.Tools.Core/IImageConsent.cs`, hộp Revit ở `src/AIchatREVIT.Addin/RevitImageConsent.cs`).
  Chỗ giao nhau của lượt 2 (ngưỡng cộng dồn khi lệnh ghi N4 xen lệnh đọc N6, `check_model` không coi tag / kích thước là
  lỗi, `tools/list` qua MCP thật, dọn ảnh tạm không xoá xuyên lối tắt) ở `tests/AIchatREVIT.Tests/Gop/NcGop2Tests.cs`.
- Trên máy thử, biến môi trường `AIchatREVIT_CLAUDE_PATH` trỏ tới một `claude.exe` cụ thể nếu add-in không tự tìm thấy.

File thư viện Revit lấy từ gói NuGet cộng đồng `Nice3point.Revit.Api.RevitAPI` / `RevitAPIUI`, chỉ dùng lúc build;
không có trong repo, không có trong thư mục build (build sẽ báo lỗi nếu lọt vào).

## Bộ cài (giai đoạn 6)

Một file `AIchatREVIT-Setup-<phiên bản>.exe` (Inno Setup 6), cài cho Revit 2024–2027 **theo từng người dùng, không cần
quyền admin**. Nhánh `rvt/gd6-bo-cai`, bàn giao [`docs/ban-giao/gd6.md`](docs/ban-giao/gd6.md), checklist thử tay
[`docs/checklist-gd6.md`](docs/checklist-gd6.md).

- Bộ cài dò các đời Revit trên máy, hiện danh sách đã tích sẵn các đời tìm thấy, chép đúng bản vào
  `%AppData%\Autodesk\Revit\Addins\<đời>\` (2024 bản net48, 2025 / 2026 bản net8, 2027 bản net10). Nó đóng gói
  nguyên các thư mục `out/Revit<đời>/`, không gắn cứng tên file. Đời đã có AIchatREVIT luôn được cập nhật cùng (dòng đó
  tích sẵn và khoá), để mọi đời chạy cùng một bản.
- Chưa có Claude Code thì hiện trang hướng dẫn cài bằng trình cài chính thức của Anthropic, cho bỏ qua; bộ cài không
  chứa và không tự tải Claude Code. Revit đang mở thì hỏi khách đóng Revit, không tự đóng.
- Gỡ cài đặt (Settings → Apps) chỉ xoá file bộ cài đã chép; không đụng Claude Code, skill người dùng tự thêm, dữ liệu
  trong `%LocalAppData%\AIchatREVIT\`. Cài đè cũng vậy.
- Skill mẫu (nhãn `Default`) đi theo bản build trong `out/Revit<đời>/AIchatREVIT/skills/` và được cài vào cạnh file
  add-in; cài đè chép lại bản gốc, gỡ thì xoá. Skill `You` (`%AppData%\AIchatREVIT\skills\`), `Admin`
  (`skills-admin\`), `skills-settings.json`, câu trả lời màn hình lần chạy đầu và nhật ký lệnh không bao giờ bị đụng
  (bước gộp giai đoạn 4, 5, 6 kiểm bằng `check-package.ps1` và kịch bản thử cài trên CI).
- Build: `./build.ps1` (bước 5) kiểm file cấm và kiểm dll mỗi đời đúng nền bằng `installer/check-package.ps1` rồi gọi `ISCC.exe` nếu máy có Inno
  Setup 6; file ra ở `out/installer/`. Số phiên bản lấy từ `<Version>` trong `Directory.Build.props`. Máy không có
  Inno Setup (Linux, Mac) thì bước này được bỏ qua.
- Cài im lặng: `AIchatREVIT-Setup-<phiên bản>.exe /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /REVIT=2024,2025`.
- Chưa ký số (chưa có chứng thư): Windows SmartScreen và Revit sẽ cảnh báo, bấm qua được.
- CI đóng gói bộ cài, thử cài thật trên máy Windows của GitHub (cả bằng tài khoản thường) và lưu file cài thành
  artifact `AIchatREVIT-Setup-<commit>`. Bước test giai đoạn 6 (`rvt/gd6-test`, bàn giao
  [`docs/ban-giao/gd6-test.md`](docs/ban-giao/gd6-test.md)) thêm kịch bản: `/REVIT` sai, gỡ khi Revit đang mở, nâng cấp
  từ bản cũ, không để rác sau khi gỡ, tài khoản thường có tên chứa dấu cách và chữ có dấu.

## CI

Tự chạy khi đẩy nhánh `rvt/*` (bỏ qua lần đẩy chỉ sửa tài liệu). Nút chạy tay (`workflow_dispatch`) chỉ hiện trên tab
Actions khi file `ci.yml` đã nằm trên nhánh mặc định của repo (hiện là `rvt/quy-tac-lam-viec`, chưa có file này);
trong lúc chờ, chạy lại một lần chạy cũ bằng nút **Re-run jobs**. Build bốn đời Revit, chạy test ba nền, thử mở cổng
`127.0.0.1` bằng tài khoản thường, lưu `out/` thành artifact `AIchatREVIT-addin-<commit>` (giữ 14 ngày). Không có chế
độ phát hành.

`tests/AIchatREVIT.LoopbackProbe/run-as-standard-user.ps1` tạo rồi xoá một tài khoản Windows tạm, nên chỉ chạy trên máy
CI của GitHub và khi có cờ `-CreateTemporaryUser`; chạy ở máy khác nó từ chối, không tạo gì.

Bước "Chụp ảnh giao diện khung chat" chạy `tests/AIchatREVIT.UiSnapshot`: vẽ các control WPF thật của khung chat (dữ
liệu mẫu, không Revit, không Claude) ra PNG, sáng / tối, 100% / 150%, kèm `index.html`; lưu thành artifact
`AIchatREVIT-ui-<commit>`. Không làm đỏ CI. Ảnh chưa phải Revit thật; chi tiết ở `docs/ban-giao/anh-giao-dien.md`.

## Thử trên Revit

Xem [`docs/checklist-gd7.md`](docs/checklist-gd7.md) (thử cả bản, từ cài đặt tới gỡ; bản build cũng có file này, tên
`HUONG-DAN-THU.md`). Checklist bộ cài [`docs/checklist-gd6.md`](docs/checklist-gd6.md) (bản build: `HUONG-DAN-THU-GD6.md`),
an toàn [`docs/checklist-gd4.md`](docs/checklist-gd4.md) (bản build: `HUONG-DAN-THU-GD4.md`). Skill vẽ:
[`docs/checklist-gd5.md`](docs/checklist-gd5.md) (bản build: `HUONG-DAN-THU-GD5.md`) và hướng dẫn viết skill
[`docs/viet-skill-ve.md`](docs/viet-skill-ve.md) (bản build: `VIET-SKILL-VE.md`). Checklist
các giai đoạn trước: [`docs/checklist-gd3.md`](docs/checklist-gd3.md), [`docs/checklist-gd2.md`](docs/checklist-gd2.md),
[`docs/checklist-gd1.md`](docs/checklist-gd1.md) (bản build: `HUONG-DAN-THU-GD3.md`, `-GD2.md`, `-GD1.md`, vì checklist
giai đoạn 7 chỉ sang chúng), [`docs/checklist-gd0.md`](docs/checklist-gd0.md). Đợt nâng cấp 1:
[`docs/checklist-nc0.md`](docs/checklist-nc0.md), [`docs/checklist-nc1.md`](docs/checklist-nc1.md),
[`docs/checklist-nc2.md`](docs/checklist-nc2.md), [`docs/checklist-nc3.md`](docs/checklist-nc3.md),
[`docs/checklist-nc4.md`](docs/checklist-nc4.md), [`docs/checklist-nc5.md`](docs/checklist-nc5.md),
[`docs/checklist-nc6.md`](docs/checklist-nc6.md) (bản build: `HUONG-DAN-THU-NC0.md` … `-NC6.md`).
