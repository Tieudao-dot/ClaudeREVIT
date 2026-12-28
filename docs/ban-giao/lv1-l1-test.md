# Bàn giao: bước test LV1-L1 ("loại, vật liệu, tham số Z")

Nhánh `rvt/lv1-l1-z-loai-test`, tách từ `194285c` (đầu nhánh `rvt/lv1-l1-z-loai`: mã `47feba8` + `bc084f7`, hai commit sau chỉ tài liệu; gốc `96c2406`). Soạn 11/12/2026 bởi agent chưa viết phần nào
của luồng L1. **Chưa chạy trên Revit thật, chưa thử Claude Code thật** (cloud không có Revit, cấm `claude -p`).

## Kết luận

**ĐẠT.** CI xanh ba nền, 3 471 / 3 471 test, build bốn đời 0 cảnh báo, "lệnh cũ chạy y như cũ" đúng (trừ lan can bù mặc định, đã ghi), 25 / 25 lỗi cấy bị bắt. Tìm 2 lỗi mức vừa (tên có ký tự vô hình lọt qua bộ kiểm tên; cầu thang nhiều tầng lỗi giữa chừng để lại mô hình dở dang), đã sửa. Còn hai
rủi ro mức vừa chỉ Revit thật mới biết (tường theo mép; cầu thang trong nhóm giao dịch), có trong checklist. Không còn lỗi nặng hay vừa đã biết mà chưa sửa.

## Đã kiểm gì

1. Đọc bàn giao `lv1-l1.md`, checklist L1, kế hoạch và phụ lục, toàn bộ mã đổi của `git diff 96c2406..194285c` (lệnh mới `create_material` / `create_type`, bộ tham số Z của tường, sàn, cột, dầm, cầu thang, `get_model_info`, ghi
   file cấu hình MCP, `RevitTransactions` nhóm giao dịch cầu thang).
2. **"Lệnh cũ chạy y như cũ"** (đo, không đọc): một chương trình dò tạm (không commit) chạy cùng một bộ lời gọi cũ (mọi mẫu `WriteToolSamples` có từ trước đợt LV1 và 34 lời gọi tay: tường theo đường gấp, đóng kín,
   cao tự do, lệch chân, kết cấu, lên tầng kế trên, sai tầng, thiếu `level`; sàn lệch cao độ, thiếu `level`, đường bao tự cắt; cột, dầm, cầu thang, `list_*`, `get_model_info`, lỗ mở) trên **hai bản**: `96c2406` và `194285c`, rồi so
   chữ trả về và `FakeRevit.Fingerprint()`. Kết quả: **không lệnh nào đổi hành vi**, chỉ khác ở:
   - trường mới thêm vào kết quả (`base_z_mm`, `top_z_mm`, `start_z_mm`, `z_min_mm`, `z_max_mm`, `base_level`, `top_offset_mm`, `default_types`… của `get_model_info`);
   - **`create_stairs` không khai `railings`**: nay mặc định dựng lan can bù (`railings` 0 → 1, thêm `railings_added`): đây là con số "Lan can dựng bù mặc định bật" đã nằm trong bảng chờ duyệt, nhưng là đổi hành vi của lời gọi cũ,
     cần chủ dự án biết (tắt bằng `railings:false`; Revit thật thường tự dựng lan can nên có lẽ ít khi thấy);
   - câu lỗi của hai chỗ đổi chữ ("level: is required" → "give \"level\" (or base_level)…", câu "top_level … not above the base" có thêm gợi ý `top_offset_mm`): vẫn là lỗi, mô hình không đổi;
   - số định danh loại giả và vài khoá phụ của Revit giả (`lv1l1.baseOffset`), do đợt L1 thêm loại / vật liệu giả: không thuộc hành vi lệnh.
3. **Soát từng test cũ bị sửa** (`git diff 96c2406..194285c` từng file): `Dot2`, `MGopA`, `MGopB`, `Mt`, `NcGop4`, `NcTong`, `M0TypeKind`, `Nc0ChoCam`, `Nc0KiemLai`, `TypeKind`, `Nc2Stairs`, `Nc2Static`, `StaticRules`,
   `WriteToolSamples.Nc2`, `ToolListSnapshot`. Xem bảng dưới.
4. Rà mã từng điểm trong đề: giao dịch cầu thang (`RevitTransactions`), `create_type` / `create_material` (tiền tố, không ghi đè, tên lạ, trùng tên), biên Z, con số, trần chữ, sửa lỗi MCP, ngưỡng 50.
5. Viết 114 test thử phá mới (`tests/AIchatREVIT.Tests/Tools/Lv1/LvL1TestTests.cs`), cấy 25 lỗi (bảng dưới), sửa 2 lỗi.

## Lỗi tìm được và đã sửa

| # | Mức | Lỗi (lời thường) | Sửa |
| --- | --- | --- | --- |
| 1 | vừa | **Tên vật liệu / loại có ký tự NUL (mã 0) hoặc dấu ngắt dòng / đoạn (U+2028, U+2029), ký tự đảo chiều chữ (U+202E), khoảng trắng rộng 0 (U+200B) lọt qua bộ kiểm tên.** Nguyên nhân: `GridLabels.CheckName` tìm ký tự cấm bằng `FirstOrDefault` rồi so với `default(char)`, mà NUL chính là `default(char)`; U+2028 không được `char.IsControl` bắt. Tên đi vào mô hình Revit, hộp hỏi, nhật ký (dùng chung với tên tầng và tên trục). Revit thật có thể từ chối NUL, nhưng U+2028 / U+202E thì chưa chắc. | `CheckName` duyệt từng ký tự, từ chối ký tự điều khiển, ký tự định dạng (Cf), dấu ngắt dòng / đoạn (Zl, Zp). Test: `BadNames_AreRejectedOrCleaned_…` (20 tên xấu, cả vật liệu lẫn loại) |
| 2 | vừa | **Cầu thang nhiều tầng / khoét sàn lỗi giữa chừng để lại mô hình dở dang.** Cầu thang tạo xong rồi mà bước nối thêm tầng hoặc khoét sàn lỗi thì chỉ thành "cảnh báo" và cầu thang một tầng vẫn nằm trong mô hình, trái quy tắc "lỗi giữa chừng thì rollback, không để dở dang" của `CLAUDE.md` (khách xin rõ hai việc này nên mong kết quả đủ hoặc không gì cả). | `RevitTransactions.AfterStairsScope(…, essential: true)` cho hai việc khách đã xin (nối tầng, khoét sàn): lỗi mà đã có `TransactionGroup` thì ném lỗi, `RunStairsScope` huỷ scope và `RollBack` cả nhóm, Claude nhận câu "…The whole command was rolled back; nothing was changed." Việc phụ (lan can bù) vẫn chỉ là cảnh báo. **Không có nhóm** (Revit không cho scope chạy trong nhóm) thì không huỷ được, vẫn là cảnh báo như cũ. Chỉ kiểm tĩnh được (`StairsFollowUp_AnEssentialStepThatFailsInsideTheGroup_…`); hành vi thật cần chủ dự án thử (checklist L1.8, L1.9 đã thêm bước) |

Hai chỗ sửa đều nhỏ, không đổi con số, không thêm tính năng.

## Lỗi còn lại / rủi ro chỉ Revit thật mới biết

| Mức | Nội dung |
| --- | --- |
| vừa (rủi ro) | **Tường theo mép (`location_line`) đặt bằng cách đổi `WALL_KEY_REF_PARAM` sau khi tạo.** Chú thích trong mã nói "giữ nguyên đường vẽ, dời thân tường sang một bên". Theo hiểu biết của tớ, trong giao diện Revit đổi Location Line trên tường có sẵn thường giữ nguyên thân tường và dời đường định vị (có thể ngược với chú thích). Nếu API cũng làm vậy thì thân tường không dịch như mong đợi và nằm sai chỗ tới nửa bề dày. Không kiểm được ở cloud. Checklist L1.3 đã có phép đo "mặt ngoài đúng trên đường 10 x 8 m"; nếu lệch thì cách chữa là đặt `WALL_KEY_REF_PARAM` ngay lúc tạo (không có tham số trong `Wall.Create`) hoặc dời đường vẽ nửa bề dày |
| vừa (rủi ro) | `StairsEditScope` có chạy được bên trong `TransactionGroup` hay không: chưa ai biết (cả luồng L1 lẫn bước test). Nếu không, `BeginStairsGroup` bỏ nhóm, nối tầng / khoét sàn thành bước hoàn tác riêng và lỗi của chúng chỉ là cảnh báo (cầu thang vẫn còn). Checklist L1.8, L1.9 hỏi "Ctrl+Z mấy lần" |
| thấp | Cao độ tầng của `list_levels` / `base_z_mm` lấy từ `Level.Elevation`, còn hình học tạo ở `Level.ProjectElevation` và `z_min_mm` lấy từ hộp bao (toạ độ trong). Hai số này khác nhau khi điểm gốc dự án (Project Base Point) có cao độ ≠ 0. `GetLevels` dùng `Elevation` từ trước LV1 (không phải lỗi mới của L1; lệnh `create_level` ghi `Level.Elevation`). Thêm mục thử vào checklist L1.3 |
| thấp | `cut_floor_above` sửa sàn có sẵn nhưng số sàn bị khoét không tính vào ngưỡng hỏi lại 50 và không qua kiểm "phần tử do người khác giữ" trước (biết sàn nào chỉ sau khi cầu thang xong). Mặc định tắt, Claude phải bật rõ; lỗi (sàn bị người khác giữ) thì nay huỷ cả lệnh (lỗi 2) |
| thấp | `create_stairs` không khai `railings`: lan can bù là một Transaction riêng khi không có nhóm, nên Ctrl+Z có thể phải bấm hai lần (kết quả đã có câu báo) |
| thấp | Khi Revit giả: `get_model_info` với tên dự án 2 triệu ký tự trả lời được và không vượt trần kết quả (đã thử), nên không có lỗi từ chối dịch vụ qua tên dự án |

## Soát từng test cũ bị sửa

| Test | Thay đổi của đợt L1 | Đánh giá |
| --- | --- | --- |
| `Dot2Tests`, `MtTests`, `NcTongTests`, `NcGop4Tests` | số lệnh cố định → cộng `LvCounts` | giữ nguyên độ chặt (vẫn đòi 36 / 12 / 50 / 35 cho phần cũ; chỉ cộng đúng số lệnh nhóm `lv…`) |
| `MGopATests`, `MGopBTests` | bỏ nhóm `lv…` khỏi so thứ tự "lượt B nằm cuối", `groups.Skip(Count-2)` → `groups.Where(m4|m5)` | hơi yếu: không còn khẳng định hai nhóm M4 / M5 nằm **cuối** danh sách, chỉ khẳng định thứ tự trong số nhóm `m4`, `m5` và nhóm `lv…` nằm sau nhóm đợt 2 (`MGopA` vẫn đòi `groups.FindLastIndex(không phải đợt 2 và không phải lv) < groups.FindIndex(đợt 2)`). Chấp nhận được vì `MGopA` giữ chặt thứ tự |
| `M0TypeKindTests`, `TypeKindTests` | `Ceiling` thành giá trị hợp lệ; ba `TypeKind` mới ở cuối | bình thường (vẫn đòi số cũ không đổi) |
| `Nc0ChoCamTests`, `Nc0KiemLaiTests` | regex chỗ giữ nhận thêm `// lv<đợt>-<luồng>:` | `slots.Take(15)` vẫn so đủ 15 chỗ giữ cũ theo thứ tự; chỗ giữ lạ ngoài `lv…` vẫn bị bắt |
| `StaticRulesTests` | ngoài một `Transaction` còn đúng một `TransactionGroup` có tên bước Ctrl+Z | **mạnh hơn** (khẳng định thứ tự kiểu và tên nhóm) |
| `Nc2StaticTests` (3 test) | `RunStairsScope` có việc sau scope và nhóm | **mạnh hơn** (đếm hai chỗ huỷ nhóm, thứ tự sau commit trước `Assimilate`, đúng một `new TransactionGroup(` trong `BeginStairsGroup`) |
| `Nc2StairsTests` | mặc định `railings` true → 1 lan can bù | đúng với quyết định đã ghi; cách cũ vẫn có test (`railings:false` ở `Lv1L1Tests`) |
| `WriteToolSamples.Nc2` | mẫu cầu thang thêm `railings:false` | chấp nhận: lan can bù không phải phần tử "tạo ra" để so số phần tử khai cho cổng; `Lv1L1Tests` có mẫu mặc định |
| `ToolListSnapshotTests` | 5 lệnh nâng cấp chỉ cần "tương thích ngược" | **yếu ban đầu**: chỉ kiểm tham số cũ còn đó, cùng kiểu, không thêm bắt buộc. Bước test này siết: tham số cũ không được hẹp hơn (minimum / maximum / minLength / maxLength / minItems / maxItems, tập `enum`), mất kiểu phần tử mảng, `additionalProperties` không đổi (lỗi cấy số 17 `height_mm` hẹp lại bị bắt) |

## Kết quả build và test

- Build add-in bốn đời `-p:RevitVersion=2024|2025|2026|2027` trên commit cuối mã: **0 lỗi, 0 cảnh báo** cả bốn. `-p:AllTestFrameworks=true` (biên dịch net48, net8.0, net10.0): 0 lỗi, cảnh báo xUnit có từ trước (3 loại × 3 nền), file test mới không thêm.
- Cloud (net10.0): **3 471 / 3 471** (nền 3 357; thêm 114 test mới). Chạy cả khi chưa sửa lỗi: bản `194285c` 3 357 / 3 357.
- CI: run `48725947013` trên commit mã `ae2a2b9`, **thành công ngay lần chạy đầu** (không phải chạy lại): `Total tests: 3471 / Passed: 3471` ở cả ba nền (net48, net8.0, net10.0); Node `# pass 146`, `# fail 0`; `RESULT: all checks passed.` (kiểm gói và thử cài); `UI snapshot exit=0 images=68`. Không có lượt sửa theo CI.

## Bảng cấy lỗi (25 lỗi cấy trong bản sao thư mục, phục hồi sau mỗi lỗi; chạy nhóm test `Tools`, `Gop`, `NghiemThu`)

| # | Lỗi cấy | Kết quả |
| --- | --- | --- |
| 1 | bỏ `RollBackStairsGroup` ở nhánh `catch (Exception)` | bắt (2 test) |
| 2 | `create_type` ghi đè loại có sẵn (không `Duplicate`) | bắt (1) |
| 3 | bỏ tiền tố `AIchatREVIT – ` | bắt (5) |
| 4 | dùng `Level.Elevation` thay `ProjectElevation` | bắt (1) |
| 5 | đỉnh thấp hơn chân không báo lỗi | bắt (12) |
| 6 | nới 20 lỗ → 21 | bắt (1, **chỉ test mới**) |
| 7 | dốc tối đa 30° → 31° | bắt (3) |
| 8 | 12 lớp → 13 | bắt (1, **chỉ test mới**) |
| 9 | `z_min_mm` / `z_max_mm` đổi chỗ | bắt (5) |
| 10 | bỏ rơi về nạp hết khi ghi file thứ hai hỏng (ném lỗi) | bắt (3) |
| 11 | `railings` mặc định false | bắt (4) |
| 12 | lệnh cũ: dầm bỏ qua `z_offset_mm` khi thiếu đầu riêng | bắt (1) |
| 13 | cầu thang nhiều tầng khai 1 phần tử cho cổng | bắt (5) |
| 14 | `CheckName` bỏ sót NUL (lỗi 1 cấy lại) | bắt (1, **chỉ test mới**) |
| 15 | bỏ `essential` của nối tầng (lỗi 2 cấy lại) | bắt (1, **chỉ test mới**) |
| 16 | tường luôn lệch đỉnh 0 | bắt (1) |
| 17 | `height_mm` hẹp hơn ở schema lệnh cũ (tối đa 1000) | bắt (56) |
| 18 | sàn: `top_z_mm` bỏ lệch cao độ | bắt (4) |
| 19 | bỏ kiểm `height_mm` cùng `top_offset_mm` | bắt (3) |
| 20 | bỏ kiểm lỗ sàn chạm đường bao | bắt (2) |
| 21 | bỏ kiểm vật liệu trùng tên | bắt (2) |
| 22 | bỏ kiểm loại trùng tên | bắt (2) |
| 23 | lớp mỏng tối thiểu 0,5 → 0,4 mm | bắt (2) |
| 24 | cung gần thẳng 5 → 4 mm | bắt (1) |
| 25 | nối thêm tối đa 10 → 11 tầng | bắt (1, **chỉ test mới**) |

**Tổng cấy 25, bắt 25** (lần chạy đầu của lỗi 9 báo "không rõ" vì tiến trình test dừng bất thường; chạy lại riêng: bắt). Năm lỗi (6, 8, 14, 15, 25) chỉ bắt được nhờ test thêm ở bước này; phần Revit thật (lỗi 1, 2, 4, 12, 15, 16) bắt bằng test tĩnh đọc chữ mã nguồn, không phải hành vi Revit.

## Trần chữ thật (net10.0, đo bằng `Lv10NenTests.ThreeBudgets_HoldInBothModes_…`)

| Số đo (52 lệnh) | Giá trị | Trần |
| --- | --- | --- |
| Nạp hết (công tắc TẮT), tổng `tools/list` | **87 572** (bàn giao L1 ghi 87 449: chênh vì commit `bc084f7` đã thêm chữ về chiều vẽ tường theo mép) | 110 000 |
| Công tắc BẬT, tổng | 80 274 | 180 000 |
| Công tắc BẬT, phần nạp sẵn (9 lệnh lõi) | 14 999 | 24 000 |
| Lời dặn server (bật) | 1 398 | 4 096 |
| Mô tả một lệnh dài nhất | ≤ 4 096 (test đòi từng lệnh) | 4 096 |

Hai lệnh mới có trong `OnDemandTools.Instructions` (`Instructions_NameEveryTool_AndNoGhostTool` xanh). `#if` chỉ nằm ở `RevitCompat*.cs` (kiểm tĩnh sẵn có).

## Sửa lỗi nhẹ của LV1-0 (ghi file cấu hình MCP thứ hai)

Đã có test chứng minh: ghi file `-ondemand.json` hỏng (ba loại lỗi: IO, quyền, bất kỳ) thì `OnDemandPath = null`, file thứ nhất vẫn dùng, không còn mảnh `.tmp`; file thứ nhất hỏng thì vẫn ném lỗi; công tắc bật mà thiếu file thì backend rơi về nạp hết kèm một dòng báo
(`Backend_SwitchOn_WithoutOnDemandFile_FallsBackToEager_AndNoticesOnce`). Cấy lỗi 10 (bỏ fallback) bị bắt. Chưa có test ghép McpHost thật (nằm ở project add-in cần Revit): hai nửa được test riêng.

## Phần chưa kiểm được ("chưa chạy trên Revit thật, chưa thử Claude Code thật")

- Nhóm giao dịch cầu thang nhiều tầng: `StairsEditScope` trong `TransactionGroup`, `Assimilate`, `RollBack` khi nối tầng hoặc khoét sàn lỗi (lỗi 2 mới sửa chỉ kiểm tĩnh).
- Lan can bù (`Railing.Create`), `MultistoryStairs.Create` / `ConnectLevels`, khoét sàn `NewOpening`.
- Nhân bản loại có lớp (`Duplicate`, `SetNumberOfShellLayers`, ranh giới lõi), vật liệu và mẫu tô.
- Sàn dốc (`Floor.Create` có mũi tên dốc, hướng dốc), sàn có lỗ.
- Tường cung (`Arc.Create`), tường theo mép (`WALL_KEY_REF_PARAM` đổi sau khi tạo: xem rủi ro "vừa" ở trên), cao độ khi điểm gốc dự án ≠ 0.
- Claude có tự chọn đúng `create_type` / tham số mới hay không.
- Mọi mục thử tay: `docs/checklist-lv1.md` phần L1 (đã thêm các bước "Bước test LV1-L1 thêm").

## Việc thread triển khai L1 cần làm

- Đọc lỗi 2: nếu thấy nên giữ "cầu thang còn lại + cảnh báo" cho nối tầng / khoét sàn thì đảo `essential: true` ở `RevitWriter.Lv1L1.cs` (hai chỗ) và test `StairsFollowUp_AnEssentialStepThatFailsInsideTheGroup_…`.
- Báo chủ dự án: lời gọi `create_stairs` cũ nay có lan can bù mặc định (đã nằm trong bảng con số chờ duyệt, nhưng đây là đổi hành vi của lệnh cũ).
- Rủi ro tường theo mép và nhóm giao dịch cầu thang: chờ kết quả thử tay L1.3, L1.8, L1.9.
- Cập nhật `docs/ban-giao/lv1-l1.md` mục 4 ("việc sau scope … lỗi thì thành cảnh báo") cho khớp lỗi 2 (bước này chỉ thêm một dòng ghi chú ở đó).
