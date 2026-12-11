# Bàn giao bước gộp đợt 1 (LV1-GOP): nâng cấp lệnh vẽ

Nhánh `rvt/lv1-gop`, tách từ `origin/rvt/lv1-rs-run-steps-test` (`4dbb4a7`), gộp lần lượt `origin/rvt/lv1-l2-thong-minh-test` (`07a6fb5`), `origin/rvt/lv1-ht-hoan-tac-test` (`473007f`) và
`origin/rvt/quy-tac-lam-viec` (`e8bb812`, đã nằm sẵn trong nền nên "Already up to date"). Soạn 11/12/2026 bằng agent mới (chưa viết hay test luồng nào của đợt 1).
**Chưa chạy trên Revit thật, chưa thử Claude Code thật.** CI đang bị chặn vì thanh toán GitHub: kết quả dưới đây là chạy local trên máy cloud (Linux, SDK 10.0.405) và ghi "chờ CI".

## 1. Đã gộp gì (kiểm không thiếu nhánh test nào)

`git merge-base --is-ancestor` cho từng nhánh test: nền `lv1-0-nen-test`, `lv1-at-cong-test`, `lv1-l1-z-loai-test`, `lv1-l3-nhin-3d-test` và `lv1-rs-run-steps-test` đã có sẵn trong nền; `lv1-tb-thong-bao-test`
nằm trong `lv1-ht-hoan-tac-test`; `lv1-l2-thong-minh-test` và `lv1-ht-hoan-tac-test` gộp ở bước này. Đủ 8 nhánh: 0, AT, L1, L3, TB, L2, RS, HT.

### Xung đột đã gỡ (và cách gỡ)

| Lần gộp | File | Cách gỡ |
| --- | --- | --- |
| L2-test | `ToolGroups.cs` | giữ cả hai dòng đăng ký: `RunStepsTools.Group` rồi `Lv1L2Tools.Group`, MỖI chỗ giữ `// lv1-…:` có một dòng trống phía trước (test `Nc0ChoCamTests` đòi dòng trống: lúc đầu thiếu một dòng, đã thêm) |
| L2-test | `OnDemandTools.cs` (lời dặn server) | giữ nhóm "Rooms and layout" của L2 (`create_room_layout`, `place_openings_by_room`, `create_ceiling`, …) và dòng `run_steps` của RS; lỗi do chính tớ lúc gỡ (chuỗi `\n` bị thành xuống dòng thật) sửa ngay khi build |
| L2-test | `ToolProgressTests.cs` (`ReportingTools`) | hợp hai danh sách: `RunStepsTools.RunSteps` và ba lệnh L2 (`create_room_layout`, `place_openings_by_room`, `create_ceiling`) |
| L2-test | `MGopBTests.cs` | giữ dòng của RS (`AIchatREVIT.Tests.Tools.Lv1.LvCounts.Writes`), bỏ bản L2 trùng nghĩa |
| L2-test | `CLAUDE.md`, `README.md`, `docs/tong-quan.md` | số lệnh theo tổng thật: **57 lệnh Revit (14 đọc, 43 ghi / xuất)** (RS 53 = 13 + 40; L2 thêm 1 đọc + 3 ghi); giữ cả hai đoạn mô tả (RS và L2); `tong-quan` giữ cả hai dòng bảng |
| L2-test | `docs/checklist-lv1.md` | giữ cả hai phần (RS rồi L2), bỏ dấu xung đột |
| HT-test | `CLAUDE.md`, `README.md`, `docs/checklist-lv1.md` | hai bên chỉ THÊM đoạn cuối: giữ cả hai (thông báo TB và hoàn tác HT sau L2) |
| `ci.yml` | không xung đột; đã có mẫu `rvt/**-test` và `rvt/lv1-gop*` (khớp nhánh này) |

Sau gộp còn hai lỗi biên dịch / test do gộp, đã sửa: dấu xung đột đã thay thành chuỗi hỏng ở `OnDemandTools.cs` (xem trên); `LvRsTestTests.EveryWriteCommand_IsClassified…` đỏ vì ba lệnh L2 chưa được xếp loại trong `run_steps` (xem việc 7).

## 2. Việc gộp đã làm (11 việc)

| # | Việc | Làm gì | Test |
| --- | --- | --- | --- |
| 1 | Hỏi ảnh nhiều góc nêu số ảnh; tài liệu chỉ đọc; hộp cắt đảo | `ImageConsentRequest(…, imageCount)`; thẻ ghi "Claude muốn xem N ảnh chụp view …" và "N ảnh (mỗi ảnh cạnh dài … điểm ảnh)"; một view vẫn câu cũ. `RunAngles` gọi `DocumentProblem(true)` TRƯỚC khi hỏi (lỗi "… Nothing was sent", không thẻ, không ảnh, không file tạm). `ReadSectionBox`: `min` lớn hơn `max` ở trục nào cũng bị từ chối ("min must be the lower corner…"), thay vì tự xếp lại | `LvGopTests` (7), `LvL3TestTests` (sửa test cũ đang khoá hành vi tự xếp lại) |
| 2 | Việc TB a / b / c đồng bộ cho mọi thẻ (kể cả Hoàn tác) | (a) `ChatViewModel` không có `IChatPrompts`: đăng xuất và xoá lịch sử TỪ CHỐI. (b) `ApprovalCardViewModel.Dismiss` = bấm nút "Không" / "Đóng" (nút `DeclineIndex`, không tính ô tích; thẻ Hoàn tác thì là "Hủy hoàn tác"); `ChatPane.OnPanePreviewKeyDown` bắt Esc ở bất kỳ đâu trong khung chat (trừ lúc Esc đang đóng gợi ý skill); Enter trên nút khác "Không" bị nuốt; thẻ không có `IsDefault`. (c) `ApprovalRequest.IsNotice`: thẻ hỏi xếp trước mọi thẻ thông báo trong hàng đợi và chen lên thẻ thông báo đang hiện (thẻ thông báo về lại đầu hàng thông báo, hiện lại sau); nút cũ của thẻ bị chen không trả lời thay thẻ mới; không thêm con số nào | `LvGopChatTests` (16) |
| 3 | Bỏ `AboutWindow` | Xoá `AboutWindow.xaml(.cs)`; `AboutCommand` gọi `ChatPaneHost.OpenDiagnostics` (hiện khung chat rồi `Settings.Open(SettingsSection.Diagnostics)`), không được thì `ChatNotice.Show` với cùng nội dung (thẻ, không thì hộp Revit). Khối "Thông tin phiên bản" trong Cài đặt › Kiểm tra hệ thống = nội dung cũ (`DiagnosticsInfo.BuildRemembered`: số phiên bản add-in, đời build / đang chạy, tên + build Revit, .NET, hệ điều hành, thư mục add-in, quản lý thiết bị, cảnh báo lệch đời) + nút **Chép thông tin**; đọc lại mỗi lần mở bảng và bấm Kiểm tra. `ISupportBundleHost.DescribeInstallation` (add-in: `SystemCheckHost`); `DiagnosticsInfo.RememberRevit` ở `OnStartup`. Còn modal: soạn skill + hộp mở / lưu file của Windows. Cập nhật `LvTbStaticTests`, `UiHygieneTests`, ảnh UiSnapshot (cảnh Kiểm tra có khối thông tin), README, CLAUDE.md, tong-quan, năm checklist cũ có ghi chú, checklist LV1 | `LvGopChatTests` (2) |
| 4 | `Elevation` → `ProjectElevation` | Tầng chân / đỉnh của tường và cột (`ResolveExtent`), tầng trên (`ToolContext.LevelAbove`), thứ tự tầng (`ToolContext.Levels`, cầu thang, hộp cắt 3D), kiểm "đỉnh phải cao hơn chân" của cầu thang (thẳng, theo nét, nhiều tầng) và lỗ mở, `height_to_next_mm` của `list_levels`, cao độ view cắt (`ViewTools`), `elevation_mm` của bản CAD nhập. `Level.Elevation` chỉ còn để hiện cho khách (`elevation_mm`) và `create_level`. Revit giả: tường / cột tính theo cao độ hình học | `LvGopTests` (6 + test quét mã) |
| 5 | Một dòng `run_steps` trong `RevitRules.Text` | thêm vào mục "mỗi lệnh ghi là một bước Ctrl+Z": nhiều bước tạo mới của một việc → một `run_steps`; ưu tiên `create_room_layout`, `place_openings_by_room` | `LvGopTests.ClaudeRules_…` |
| 6 | Câu báo "đã hoàn tác" chỉ lấy ra khi lượt thật sự được gửi | lượt lấy câu như cũ, nhưng nếu lượt kết thúc bằng lỗi / bị chặn (ví dụ `DeviceGuardedChatBackend` ném lỗi) hoặc bị Dừng trước khi gọi bên trả lời thì `UndoController.RestoreNoteForClaude` trả câu lại | `LvGopChatTests` (2; cấy lỗi: bỏ dòng trả lại thì test đỏ) |
| 7 | Bỏ `|| "run_steps"` thừa; xếp loại mọi lệnh ghi | `Lv10NenTests` không còn ngoại lệ. `RunStepsCatalog` thêm: `create_room_layout` (tạo mới, nhãn "tường, sàn, phòng"), `place_openings_by_room` ("cửa"), `create_ceiling` ("trần"). Cấm giữ nguyên: đọc, xuất, view / sheet / bảng, chú thích, `mirror_elements`, `renumber_elements`, `load_family`, `set_view_3d`, `run_steps` lồng. **Rủi ro ghi**: lượt chạy thử đo 0 phần tử cho một nhóm thì bước cuối không có đối chiếu "tạo thừa" theo id (chỉ còn cổng từng bước theo số lệnh khai; mọi lệnh tạo mới khai ≥ 1 nên chưa dựng được đường thật) | `LvRsTestTests` (đã xanh), `LvGopTests` (2) |
| 8 | GIỮ | quá hạn / huỷ `run_steps` → đúng lệnh bị huỷ và hoàn tác cả nhóm (`ToolService`, khối `OutcomeUnknownException`; test của RS); `UndoHost` đăng ký `DocumentChanged` ngay lúc khởi động bất kể công tắc; công tắc Hoàn tác và nạp theo nhu cầu mặc định TẮT (`ChatPreferences.Default`): không đụng, test cũ vẫn xanh | các test của RS, HT, 0 |
| 9 | Trần ký tự | xem mục 4 | `Lv10NenTests.ThreeBudgets_…` |
| 10 | Rà tài liệu | `README.md`, `CLAUDE.md`, `docs/tong-quan.md`: **57 lệnh (14 đọc, 43 ghi / xuất)** + 2 lệnh skill; mọi checklist đợt 1 nằm trong `docs/checklist-lv1.md`, `build.ps1` chép thành `out/HUONG-DAN-THU-LV1.md`; `TtbTests` và `KiemLaiGd7Tests` xanh | `TtbTests`, `KiemLaiGd7Tests` |
| 11 | Bàn giao + checklist gộp | file này; `docs/checklist-lv1.md` có bảng thứ tự thử, mục G.1 đến G.9 mới | |

Một sửa test không thuộc 11 việc: `ApprovalBrokerTests.TwoRequestsAtOnce_ShowOneCardAtATime` đỏ một lần vì đua (bộ đếm `PresentCalls` tăng trước khi thẻ vào danh sách của test); thêm một chờ cho danh sách, không bỏ kiểm gì.

## 3. Build và test (local, máy cloud)

| Việc | Kết quả |
| --- | --- |
| Build add-in `-p:RevitVersion=2024` (net48), `2025`, `2026` (net8.0-windows), `2027` (net10.0-windows) | 0 lỗi, 0 cảnh báo cả bốn |
| `dotnet test tests/AIchatREVIT.Tests -c Release` (net10.0, chạy thật) | **4 005 / 4 005 đạt** (nền RS 3 971 sau gộp L2 + HT, +34 test mới của bước này); lần đầu sau gộp 3 970 / 3 971, một test đua đã sửa |
| `-p:AllTestFrameworks=true` (biên dịch net48, net8.0, net10.0) | 0 lỗi (cảnh báo xUnit sẵn có) |
| `tests/AIchatREVIT.UiSnapshot` (build) | 0 lỗi, 0 cảnh báo (không chạy: cần WPF, chỉ CI Windows chụp) |
| CI | **chờ CI** (Billing). Đẩy `rvt/lv1-gop` (khớp mẫu `rvt/lv1-gop*`), kiểm đúng một lần bằng `gh api`; kết quả ở mục "Tiến độ" |

Chưa chạy: test net48 và net8.0 (cloud chỉ có runtime .NET 10); bộ cài thử (`AIchatREVIT-Setup-<commit>`, `AIchatREVIT-SetupThu-<commit>`): **chờ CI**, không dựng tay trên cloud.

## 4. Ba trần ký tự của `tools/list` (đo bằng `Lv10NenTests.ThreeBudgets_HoldInBothModes_AndEveryDescriptionFits`, 59 lệnh gồm 2 lệnh skill)

| Trần | Giới hạn | Đo được | Chế độ |
| --- | --- | --- | --- |
| Nạp hết (mọi mô tả, schema đầy đủ) | ≤ 110 000 (không nâng) | **106 878** | công tắc "nạp theo nhu cầu" TẮT (mặc định) |
| Nạp sẵn (lệnh lõi đánh dấu `alwaysLoad`) | ≤ 24 000 | **18 622** (10 lệnh lõi) | công tắc BẬT |
| Toàn danh mục (mọi lệnh, schema gọn) | ≤ 180 000 | **98 976** | công tắc BẬT (tổng) |
| Mỗi mô tả / lời dặn server | ≤ 4 096 | lời dặn server 1 677; mô tả dài nhất đạt | cả hai |

So với nền RS (96 363 nạp hết, 55 lệnh): L2 thêm 4 lệnh và nâng cấp ba lệnh cũ (+ khoảng 10 500), `run_steps` nhận thêm ba tên lệnh. Còn dư 3 122 ký tự ở chế độ nạp hết: đợt sau thêm lệnh phải rút gọn mô tả (giữ đủ đơn vị mm và ràng buộc tham số).

## 5. Gom "Con số chờ chủ dự án duyệt" của đợt 1 (chi tiết từng luồng ở `docs/ban-giao/lv1-<luồng>.md`)

**Đã duyệt 11/12/2026:** chủ dự án chọn giữ nguyên MỌI số đề xuất trong bảng dưới (8 câu hỏi bằng nút bấm, chọn cả 8 phương án đề xuất). Không còn số nào chờ duyệt ở đợt 1.

| Luồng | Số (đề xuất) | Khách thấy |
| --- | --- | --- |
| 0 (nền, nạp theo nhu cầu) | 10 lệnh lõi nạp sẵn; trần 110 000 / 24 000 / 180 000 / 4 096; lệch chân / đỉnh mặc định 0; Claude Code tối thiểu 2.1.285 cho công tắc | tốc độ, hạn mức khi bật công tắc; dòng báo khi bản Claude Code cũ |
| AT (cổng an toàn) | kế hoạch tạo mới tối đa 300 phần tử mỗi lệnh; thẻ hết giờ 210 giây; tối đa 20 dòng loại phần tử, 40 ký tự mỗi tên; tạo thừa so với kế hoạch: 0; thẻ kế hoạch khi quá 50 (như cũ) | lệnh gộp quá 300 bị từ chối; thẻ tự biến mất sau 3,5 phút; lệnh gộp bị hoàn tác nếu tạo nhiều hơn kế hoạch |
| L1 (Z và loại) | tường 220 = tô 15 + gạch 190 + tô 15, tường 110 = tô 10 + gạch 90 + tô 10; tiền tố "AIchatREVIT – "; màu vật liệu mẫu; tối đa 12 lớp (0,5 đến 2 000 mm); sàn tối đa 20 lỗ, dốc tối đa 30°; tường cong lệch dây cung dưới 5 mm bị từ chối; cầu thang nối tối đa 10 tầng; **lan can dựng bù mặc định BẬT** | lớp của loại tường mẫu; tên trong Revit; cầu thang luôn có lan can nếu dự án có loại lan can (đổi hành vi lệnh cũ; tắt bằng `railings:false`) |
| L3 (nhìn 3D) | tối đa 4 góc mỗi lần xin ảnh; mắt ở 1,5 lần đường chéo; mắt cách đích ≥ 100 mm; hộp cắt: tối đa 2 tầng, 200 phần tử, 14 nhóm ẩn; hộp bao phần tử nở 300 mm; 30 / 30 / 10 mục liệt kê của `inspect_element`; chín tên góc nhìn và quy ước hướng | số góc mỗi lần xin ảnh; quy ước hướng (cần xác nhận trên Revit thật) |
| TB (thông báo) | thẻ mới bỏ qua cú bấm 0,5 giây đầu; hết giờ thẻ xác nhận 210 giây | bấm vội không có tác dụng |
| L2 (thông minh) | tối đa 60 phòng mỗi `create_room_layout`; dung sai gộp tường chung 5 mm; cạnh phòng ≥ 500 mm; trần = cao tầng − 500 (không dưới 2 600), khách khai ≥ 2 000; tối đa 60 trần / 100 cửa mỗi lệnh; biên phòng ≤ 60 điểm; cửa cách đầu đoạn ≥ 100 mm | lỗi khi vượt; cao độ trần mặc định |
| RS (gộp bước) | 2 đến 40 bước; hạn riêng 8 phút; thời gian đọc thẻ không tính (tối đa 3 thẻ = 630 giây); Claude Code chờ một lệnh 20 phút (suy ra); nhãn bước ≤ 60 ký tự | dựng nhà lớn chờ lâu hơn; lệnh quá 8 phút bị huỷ và hoàn tác |
| HT (hoàn tác) | chờ Revit mỗi bước hoàn tác 20 giây; tối đa 60 bước mỗi lần | quá thì dừng, báo "Revit đang bận", hướng dẫn Ctrl+Z |
| Gộp (mới, không có số mới) | không thêm con số nào | |

## 6. Gom "Quyết định tự chọn" của đợt 1

Đủ chi tiết ở từng bàn giao; ở đây là các quyết định khách có thể thấy hoặc khó đảo.

- **0:** hai file cấu hình MCP, một server (công tắc chỉ chọn đường dẫn); công tắc mặc định TẮT tới khi thử trên Claude Code thật; `ToolSearch` thêm vào `--allowedTools` khi bật.
- **AT:** broker ở Tools.Core, thẻ ở Chat.Core; một thẻ mỗi lúc; Dừng = "Không"; khung chat đóng thì tự mở lại, không mở được thì từ chối (không bao giờ tự đồng ý); đối chiếu phần tử thật nghiêm (0 thừa).
- **L1:** `level` giữ nguyên, thêm `base_level` làm tên cùng nghĩa; khoét sàn là tuỳ chọn mặc định tắt; tường vẽ theo mép đảo chiều đường bao kín; sàn dốc chưa đọc lại góc từ Revit.
- **L3:** không làm nắng và bóng (chờ thử); không có `isolate_ids`; chụp góc đi qua Transaction tạm luôn huỷ, không qua cổng ghi; chỉ chụp view 3D tạm của cả mô hình.
- **TB:** giữ giao diện đồng bộ của `IChatPrompts` (thẻ chờ bằng bơm tin nhắn); hỏi xác nhận mới lúc còn thẻ khác là "Không"; thẻ thông báo không có hạn giờ; không có đường dự phòng bằng cửa sổ.
- **L2:** kích thước phòng mặc định `clear` (thông thuỷ); phòng Revit tạo luôn trong lệnh; tường vẽ theo tim; **quy ước chiều mở cửa gom ở một hằng số `DoorSwingsAgainstFacing`** (chưa xác minh trên Revit thật); lưới giao bằng đường kéo dài.
- **RS:** lượt chạy thử hoàn tác để ĐO số phần tử (chạy hai lần); bước xoá / sửa hỏi ngay lúc tới bước đó; khách bấm Không ở một bước = hoàn tác cả nhóm; quá hạn thì HUỶ đúng lệnh và hoàn tác cả nhóm (bản sửa của test RS); danh sách lệnh được phép do mã quy định.
- **HT:** công tắc Hoàn tác mặc định TẮT; ô tích "Lùi cả phần tôi tự sửa sau đó"; đóng thẻ không chọn = "Hủy hoàn tác"; thẻ không có hạn giờ; chỉ hoàn tác lượt cuối; xoá bù CHƯA làm.
- **Bước gộp này:**
  1. Hộp cắt hai góc đảo: **từ chối** (rẻ, an toàn, rõ nghĩa) thay vì tự xếp lại; đổi lại bằng một dòng ở `ReadSectionBox`.
  2. Esc trên thẻ là bấm nút "Không" / "Đóng" (không bao giờ nút đầu), bỏ qua khoảng chống bấm đúp; Enter trên nút khác "Không" bị nuốt (muốn đồng ý phải bấm chuột hoặc Space): khắt khe hơn nhu cầu "không có nút mặc định" nhưng khớp lời dặn "Enter KHÔNG BAO GIỜ là Đồng ý".
  3. Thẻ hỏi chen lên thẻ thông báo bằng cờ `IsNotice` thay vì đặt hạn giờ cho thẻ thông báo (không thêm con số mới); thẻ thông báo bị chen về đầu hàng thông báo.
  4. Câu báo hoàn tác trả lại khi lượt lỗi, kể cả lỗi SAU khi tin đã tới Claude (không phân biệt được): đã gửi hai lần cùng một câu cố định là vô hại, mất câu là hại.
  5. Ba lệnh L2 làm bước `run_steps` kiểu tạo mới (tự khai kế hoạch qua `WriteIntent.ForCreationPlan`, `RunStepsGate` đã xử lý `intent.Plan`).
  6. Thông tin phiên bản nằm trong Cài đặt (bỏ cửa sổ), nhớ chuỗi Revit lúc khởi động để khỏi cần đối tượng Revit khi mở bảng.
  7. Các nhóm lệnh đếm tầng theo `ProjectElevation`; thông báo lỗi nêu số từ `ProjectElevation` (cùng hệ với `base_z_mm` / `top_z_mm`); `list_levels` vẫn hiện `elevation_mm` (số Revit hiển thị).

## 7. Điểm chủ dự án cần xem cuối đợt

**Đã duyệt 11/12/2026** (ghi chi tiết ở `docs/ban-giao/lv1-sau.md`): điểm 1 giữ BẬT; điểm 2 giữ 8 phút; điểm 3 hai công tắc vẫn TẮT; điểm 4 hộp cắt ngược báo lỗi; điểm 6 thẻ thông báo giữ tới khi Đóng; điểm 8 đã đổi lời; điểm 10 giữ số đề xuất. Điểm 5, 7, 9, 11 vẫn mở (thử trên Revit thật, việc sau).

1. **Lan can dựng bù mặc định BẬT** (L1): lệnh `create_stairs` cũ nay tạo thêm lan can nếu dự án có loại lan can; đổi hành vi lệnh cũ, tắt bằng `railings:false`. Có giữ mặc định này không.
2. **`run_steps` quá 8 phút bị huỷ và hoàn tác cả nhóm** (RS): thay vì để chạy tiếp sau lưng Claude. Có chấp nhận con số 8 phút không (dựng nhà lớn, thử trên Revit thật).
3. **Công tắc Hoàn tác và công tắc nạp theo nhu cầu đều mặc định TẮT** (HT, 0): chỉ bật mặc định sau khi cậu thử đạt.
4. **Hộp cắt hai góc đảo nay bị từ chối** (trước: tự xếp lại): đổi hành vi lệnh `set_view_3d` / `create_views` / `get_view_image`.
5. **Esc / Enter trên thẻ** (mục 6.2): thử trên WPF thật (tiêu điểm bàn phím trong khung dockable của Revit có thể làm Esc không tới khung chat).
6. **Thẻ thông báo không có hạn giờ**, thẻ hỏi chen lên trước: có cần hạn giờ cho thẻ thông báo không.
7. **Quy ước hướng ba chiều và chiều mở cửa** (`DoorSwingsAgainstFacing`, góc nhìn `iso_ne`…): xác nhận trên Revit thật.
8. **Lời văn `FirstRunTexts`** nói "Revit hiện hộp hỏi lại": **đã duyệt và đổi 11/12/2026** thành "khung chat hiện thẻ hỏi lại", `PrivacyVersion` 2 → 3 (xem `docs/ban-giao/lv1-sau.md`).
9. **Skill vẽ mẫu** chưa cập nhật lời dặn cho các lệnh mới (`create_type`, `create_room_layout`, `run_steps`…). **Nắng và bóng** chưa làm; **xoá bù** của Hoàn tác chưa làm.
10. **Các con số mục 5**, đặc biệt: 300 phần tử mỗi kế hoạch, 210 giây hết hạn thẻ, 0,5 giây chống bấm đúp, 60 phòng, trần mặc định cao tầng − 500, 4 góc mỗi lần chụp.
11. Đổi tên repo trên GitHub (chưa đổi) và việc bật CI trở lại (Billing).

## 8. Phần chưa kiểm được

- Chưa chạy trên Revit thật / WPF thật / Claude Code thật: mọi lệnh Revit mới, `TransactionGroup` + `Assimilate`, `StairsEditScope` trong nhóm, `PostCommand(Undo / Redo)`, `Room.GetBoundarySegments`, `NewRooms2`, `Ceiling.Create`, `Document.ExportImage` trong Transaction tạm, giao diện thẻ (Esc, Enter, chen thẻ) và khối Thông tin phiên bản, nạp lệnh theo nhu cầu bằng `ToolSearch`.
- Giao diện: UiSnapshot chỉ build được trên cloud (WPF); ảnh do CI Windows chụp khi CI chạy lại.
- Test net48 và net8.0 chỉ kiểm biên dịch.
- `ProjectElevation` khi hai loại tầng lệch gốc đo: kiểm bằng Revit giả (mục G.8 của checklist), chưa có dự án thật.

## 9. Cách chạy test riêng bước này

`dotnet test tests/AIchatREVIT.Tests -c Release --filter "FullyQualifiedName~LvGop"` (34 test: `Tools/Lv1/LvGopTests.cs`, `Chat/LvGopChatTests.cs`); toàn bộ: bỏ `--filter`.

## 10. Bản cài thử

Chưa có: CI chưa chạy được nên chưa có artifact `AIchatREVIT-Setup-<commit>` và `AIchatREVIT-SetupThu-<commit>` (**chờ CI**). Không dựng bộ cài tay trên cloud (quy tắc dự án).

## Tiến độ

- Gộp xong, build bốn đời và test net10.0 xanh trên máy cloud; đẩy `rvt/lv1-gop`; kiểm CI đúng một lần (kết quả ở báo cáo gửi luồng điều phối).
- Việc tiếp: chủ dự án mở Billing, bấm chạy CI cho `rvt/lv1-gop`, rồi thử tay theo `docs/checklist-lv1.md` (bảng thứ tự đầu file).
