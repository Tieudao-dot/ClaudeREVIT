# Bàn giao: bước khép K2 của đợt nâng cấp 1 (lượt 2: N4, N5, N6)

Nhánh `rvt/nc-khep-2`, tách từ `a8fcecf` (cuối bước gộp G2, `rvt/nc-gop-2`). Agent làm bước này là agent mới, chưa viết hay
test N4, N5, N6. Máy làm việc: Linux trên cloud, .NET SDK 10.0.405 theo `global.json` (mục "Môi trường máy cloud" của
`docs/ban-giao/chuoi-cloud.md`); không có Windows, không có Revit, không chạy Claude Code thật.

Việc: gộp ba nhánh test của lượt 2, sửa các lỗi ở file chung mà bước gộp G2 và ba bước test để lại cho K2, chạy lại toàn bộ
test, build bốn đời, đọc CI (làm theo cách K1, `docs/ban-giao/nc-khep-1.md`). Không thêm tính năng, không thêm lệnh. **Commit
cuối của nhánh này là điểm xuất phát của làn lệnh cho N10.**

## Tiến độ

| Mốc | Commit | Kết quả |
| --- | --- | --- |
| Gộp `origin/rvt/quy-tac-lam-viec` (`a1f86d1`) | — | Đã có sẵn trên `a8fcecf`, không đổi gì |
| Gộp test N4 `origin/rvt/nc4-test` (`20a28fe`) | `e1a6da6` | Không chồng |
| Gộp test N5 `origin/rvt/nc5-test` (`f054843`) | `f26280c` | Không chồng |
| Gộp test N6 `origin/rvt/nc6-test` (`ba3d668`) | `126d8d1` | Không chồng; ngay sau gộp: test 1676/1676 (net10.0) |
| Sửa lỗi để lại cho K2, test mới, tài liệu dùng chung, bàn giao | `5180af6` (**commit mã cuối**) | 1739/1739 (net10.0); bốn đời 0 cảnh báo, 0 lỗi; `-p:AllTestFrameworks=true` 0 cảnh báo, 0 lỗi |
| Ghi kết quả CI (chỉ tài liệu) | commit cuối của nhánh | Không đổi mã |

Bị ngắt giữa chừng thì: `git log` trên nhánh, đọc bảng này, chạy lại các lệnh ở mục "Build và test" rồi làm tiếp từ mốc dở.

## Đã gộp

Ba nhánh test chỉ sửa file của đợt mình (và tài liệu của đợt), nên git tự gộp, không có chỗ chồng phải gỡ tay:

| Nhánh | Tip | Nội dung chính |
| --- | --- | --- |
| `rvt/nc4-test` | `20a28fe` | Sửa 3 lỗi N4 (danh sách "đã có tag" và danh sách kích thước có trần để kết quả không bị cắt thành JSON hỏng; lỗi view template nói rõ); `Nc4TestStepTests.cs` (12 test); checklist N4 bước 6 |
| `rvt/nc5-test` | `f054843` | Sửa lỗi N5 (tường song song không phải khe, `close_at`, tường cong, cao độ đáy, phần tử chỉ thuộc một view, phòng dư thừa…); `Nc5KiemLaiTests.cs` (51 test); checklist N5 bước 8 |
| `rvt/nc6-test` | `ba3d668` | Sửa 9 lỗi N6 (lối tắt ở thư mục chụp / `tmp\` / file công tắc, hai Revit dùng chung `tmp\`, trang CAD tính cả tên lớp, polyline nhiều đỉnh, toạ độ hỏng…); `Nc6KiemLaiTests.cs` (49 test); checklist N6 bước 6 |

Số test sau gộp: 1564 (G2) + 12 + 51 + 49 = **1676**, xanh ngay.

## Lỗi sửa ở bước này (file chung)

| # | Lỗi (lời thường) | Sửa | File |
| --- | --- | --- | --- |
| 1 | (từ `nc4-test.md`) Lệnh ghi gặp rất nhiều cảnh báo Revit, hoặc có kết quả rất dài: kết quả bị **cắt giữa chừng thành JSON hỏng** (Claude không đọc được dù lệnh đã chạy xong). `DrawTools.Result` đưa mọi cảnh báo vào kết quả không có trần; `ToolService.Limit` cắt chuỗi JSON ở 40 000 ký tự | (a) `DrawTools.Result`: mỗi cảnh báo tối đa 1/40 trần (1 000 ký tự), cả danh sách tối đa 1/4 trần (10 000 ký tự); bị cắt thì thêm `warnings_count` (tổng) và `warnings_note`. (b) Lớp mới `ResultFit`: lệnh ghi quá trần thì cắt dần danh sách dài nhất (giữ các mục đầu, theo đúng thứ tự), vẫn dài thì rút chuỗi dài nhất; thêm khoá `result_cut` (câu ghi chú "lệnh đã chạy xong", từng danh sách bị cắt: `list`, `shown`, `total`); không thu gọn được thì trả object chỉ có `result_cut`. Lệnh đọc quá trần giữ như cũ: báo lỗi để Claude gọi lại với bộ lọc / trang nhỏ hơn | `src/AIchatREVIT.Tools.Core/DrawTools.cs`, `ToolService.cs`, mới `ResultFit.cs` |
| 2 | (từ `nc4-test.md` / giao việc) Tên do Claude đặt (tường, view, sheet…) có ký tự xuống dòng thì **chèn được dòng giả** (vd "• Không có gì bị xoá") vào hộp hỏi trong Revit, vì `SafetyTexts.DetailLines` và câu tóm tắt đưa nguyên chữ vào | Hàm mới `OneLineText.Flatten`: ký tự điều khiển (kể cả xuống dòng, tab), U+2028, U+2029 và ký tự định dạng vô hình (đảo chiều chữ U+202E…) thành dấu cách; dùng cho câu tóm tắt và từng dòng chi tiết của hộp xác nhận ghi, và cho tên view trong hộp hỏi xem ảnh (`ImageConsentTexts.Instruction`). Cùng luật với dòng nhật ký (`CommandLog`). Nhánh này chưa có hàm chung của M0 nên viết trong file của K2 — **bước gộp hai làn (MG) gom với `WriteIntent.ForExport` của M0 về một hàm** | mới `src/AIchatREVIT.Tools.Core/OneLineText.cs`; `SafetyTexts.cs`, `IImageConsent.cs` |
| 3 | (từ `nc5-test.md`) Schema số nguyên từ chối `100.0` và `1e2` dù là số nguyên | `JsonValue.AsInt64` nhận số nguyên viết dạng thập phân / mũ (`100.0`, `1e2`, `1.5e1`, `10000e-2`), tính từng chữ số (không qua double) nên `100.0000000000000000001`, `100.5`, `1e-2`, số tràn long vẫn bị từ chối. Schema dùng `AsInt64` nên tự nhận; mã lệnh đọc tham số bằng `AsInt64` thấy đúng giá trị (không rơi về giá trị mặc định) | `src/AIchatREVIT.Json/JsonValue.cs` |
| 4 | (từ `nc6-test.md`) File công tắc `view-images.json` là **liên kết cứng** tới một file khác của người dùng: tích "Tắt hẳn" ghi đè nội dung file đó (.NET không nhận ra liên kết cứng) | Chỉ tạo file mới (`FileMode.CreateNew`); file đã có thì không ghi, chỉ tắt trong phiên (lần sau vẫn hỏi, mặc định Không). Không thêm lời gọi xoá nào | `src/AIchatREVIT.Tools.Core/IImageConsent.cs` |
| 5 | (từ `nc6-test.md`) `NcGop2Tests.ViewImageTempCleanup_NeverDeletesThroughALink` phần (1) đạt vì lối tắt "sót lại" còn mới nên không bị dọn, không phải vì đường dọn đúng | Lùi giờ lối tắt cho cũ hơn `ViewImageLeftoverMinutes`; thêm (1b) một thư mục sót thật, đã cũ, bên trong có lối tắt ra ngoài: đường dọn chắc chắn chạy trên mọi hệ điều hành, file ngoài còn nguyên, thư mục sót không còn ảnh, không còn lối tắt. Giờ của junction trên Windows không lùi được bằng .NET (đặt giờ đi xuyên tới đích), nên phần "lối tắt sót bị gỡ" chỉ kiểm khi lùi giờ được | `tests/AIchatREVIT.Tests/Gop/NcGop2Tests.cs` |

### Hàm Revit trùng giữa các đợt (G2 nêu)

| Cặp | Kết quả |
| --- | --- |
| Chọn view: `AnnotationTools.ResolvePlanView` (N4) / `ViewImageTools.FindView` (N6) | **Gom phần tra** vào `Groups/ViewLookup.cs` (`WithId`, `Active`, `Named`); câu lỗi và luật chọn khi trùng tên vẫn của từng lệnh, kết quả gửi Claude không đổi (mọi test N4, N6 cũ giữ nguyên, xanh) |
| Đọc phòng: `Nc1ListRooms` / `Nc5ListRooms` | **Không gom** (Quyết định tự chọn 3) |
| Đọc tường: `Nc4DescribeWalls` / `Nc5ListWalls` | **Không gom** (Quyết định tự chọn 3) |
| Đọc trục: `GetGridNames` / `Nc4ListGrids` | **Không gom** (Quyết định tự chọn 3) |
| `Nc5ListPlaced` / truy vấn của `list_elements` | **Không gom** (Quyết định tự chọn 3) |

### Đã xét, giữ nguyên

- `SafetyPolicyGate` cộng số phần tử vào tổng của lượt ngay khi cho qua, kể cả khi lệnh sau đó lỗi và rollback (`nc4-test.md`):
  chặt hơn, không lỏng; giữ nguyên (Quyết định tự chọn 4).
- Thư mục chụp rỗng còn sót trên Windows sau khi `Directory.Delete` gỡ junction rồi ném lỗi (`nc6-test.md`): lần chụp sau dọn
  nó khi đã cũ; không thêm chỗ xoá vào `SafetyBypassTests` (Quyết định tự chọn 5).
- Tường dừng ở mặt cột bị `check_model` báo "hở" (`nc5-test.md`): cần thêm kích thước cột vào dữ liệu kiểm, là tính năng mới; để
  bản sau quyết, checklist N5 bước 8.10 cho chủ dự án xem có gặp không.

## Test mới

`tests/AIchatREVIT.Tests/Tools/NcKhep2Tests.cs` (63 test, Revit giả, cổng an toàn thật):

- **Quét mọi lệnh ghi** (mẫu `WriteToolSamples`, 23 lệnh) với 5 000 cảnh báo Revit dài (có ngoặc kép, `\`, xuống dòng, U+2028):
  mọi kết quả là JSON hợp lệ dưới 40 000 ký tự, có `warnings_count` = 5 000, giữ câu hoàn tác; cả 23 lệnh đều báo cảnh báo qua
  `DrawTools.Result`. Ít cảnh báo thì kết quả như cũ (không thêm khoá). Một cảnh báo 200 000 ký tự bị rút ngắn.
- **Quét mọi lệnh** (mẫu `SchemaSamples`, 33 lệnh, đọc và ghi) trên mô hình mẫu có cảnh báo lớn: mỗi kết quả là lỗi hoặc JSON hợp
  lệ dưới trần.
- `ResultFit` với 5 dạng kết quả cực dài (mảng 20 000 phần tử, mảng lồng, chuỗi 200 000 ký tự, object 20 000 khoá, mảng chuỗi
  có ký tự điều khiển), cả trực tiếp lẫn qua `ToolService` và khung MCP: JSON hợp lệ dưới trần, giữ các mục đầu đúng thứ tự,
  ghi `shown` / `total`, nhật ký ghi Thành công, đúng một Transaction. Lệnh đọc quá trần vẫn báo "too large".
- Hộp hỏi: 11 loại ký tự (`\n`, `\r\n`, `\r`, U+2028, U+2029, U+0085, tab, VT, FF, U+202E, NUL) trong tên ở câu tóm tắt và dòng
  chi tiết, ba dạng hộp (vượt ngưỡng, cộng dồn, xoá): không còn ký tự ẩn, chữ chèn luôn cùng dòng với tên, đúng hai dòng "•".
  Tên view trong hộp hỏi xem ảnh cũng vậy. Chữ tiếng Việt, emoji giữ nguyên.
- `AsInt64`: 15 dạng số nguyên được nhận, 9 dạng phân số / tràn bị từ chối; `check_model` với `limit` `100.0`, `1e2`, `1.00E+2`
  cho kết quả giống hệt `100`; `move_elements` với id viết `123.0` dời đúng phần tử; `100.5`, `1e-2`,
  `100.0000000000000000001` vẫn lỗi "expected an integer".
- File công tắc là liên kết cứng (Linux `ln`, Windows `mklink /H`, tài khoản thường tạo được): "Tắt hẳn" không sửa file đích,
  vẫn tắt trong phiên; không có file thì vẫn ghi như cũ.
- Test đọc mã: `AnnotationTools.cs`, `ViewImageTools.cs` tra view qua `ViewLookup`.

Sửa test cũ: `NcGop2Tests.ViewImageTempCleanup_NeverDeletesThroughALink` (lỗi 5); `Nc6KiemLaiAnhTests.ThePictureReachesOnlyTheMcpAnswer…`
đếm "một chỗ ghi file" theo `new FileStream(SettingsFile, FileMode.CreateNew, …)` thay cho `File.Write…` (vẫn đúng một chỗ ghi).

Cấy lỗi (mỗi lần trả mã gốc): Limit cắt chuỗi → 5 test đỏ; bỏ trần cảnh báo → 1; chi tiết / tóm tắt không làm phẳng → 11 mỗi
lỗi; `AsInt64` như cũ → 16; ghi đè file công tắc (bỏ cả hai lớp chặn) → 1 (bỏ một lớp thì lớp kia vẫn chặn); không dọn đồ sót
→ 1 (`NcGop2Tests`, phần 1b mới); tên view nhiều dòng → 1.

## `tools/list`

Đo bằng `NcGop2Tests.McpToolsList_…` qua MCP HTTP thật: **35 lệnh, 60 604 / 80 000 ký tự** (phần lượt 2: 8 669; danh mục lệnh Revit
theo cách đo của `ToolListSnapshotTests`: 58 972). Sau G2 là 60 584: thêm 20 ký tự do bước test N5 sửa mô tả `check_model` (phòng
dư thừa); K2 không đổi mô tả lệnh nào. Còn khoảng 19 400 ký tự.

## File chung đã sửa

- Mã: `src/AIchatREVIT.Json/JsonValue.cs`; `src/AIchatREVIT.Tools.Core/DrawTools.cs`, `ToolService.cs`, `SafetyTexts.cs`,
  `IImageConsent.cs`, `Groups/AnnotationTools.cs`, `Groups/ViewImageTools.cs`; mới `OneLineText.cs`, `ResultFit.cs`,
  `Groups/ViewLookup.cs`.
- Test: mới `tests/AIchatREVIT.Tests/Tools/NcKhep2Tests.cs`; sửa `Gop/NcGop2Tests.cs`, `Tools/Nc6/Nc6KiemLaiTests.cs`.
- Tài liệu: `README.md` (đoạn "Khép lượt 2"), `docs/tong-quan.md` (dòng cập nhật, dòng bảng tiến độ lượt 2), mục "Build và test"
  của `CLAUDE.md` (một gạch cho K2), file này.

Không đụng khung chat (`src/AIchatREVIT.Chat*`), `src/AIchatREVIT.Device/` (nhánh này chưa có), `server/` (chưa có), `installer/`,
`.github/workflows/`, `build.ps1`, `docs/ban-giao/chuoi-cloud.md`, phần Revit (`src/AIchatREVIT.Tools`). Không thêm gói NuGet.

## Con số chờ chủ dự án duyệt

K2 không thêm số nào khách gặp. Số kỹ thuật mới (khách không thấy, không cần duyệt): cảnh báo Revit mỗi câu tối đa 1/40
`MaxResultChars` (1 000 ký tự), cả danh sách 1/4 (10 000); `ResultFit` để dành 2 000 ký tự cho ghi chú, liệt kê tối đa 10 danh
sách bị cắt, chuỗi rút không ngắn hơn 200 ký tự, tối đa 2 000 vòng (hằng riêng trong `ResultFit.cs`). Gom tham chiếu của lượt 2
(không lặp lại số):

| Bước | Bảng | Số dòng | Ở đâu trong mã |
| --- | --- | --- | --- |
| N4 | `docs/ban-giao/nc4.md`, mục "Con số chờ chủ dự án duyệt" | 6 (số kế hoạch 18–21; mới `MaxDimensionReferences` 50, `DimensionParallelToleranceDeg` 0,1°) | `src/AIchatREVIT.Tools.Core/ToolLimits.Nc4.cs` |
| N5 | `docs/ban-giao/nc5.md`, cùng mục | 3 (số kế hoạch 22–24: khe tường 100 mm, trùng 1 mm, 100 dòng mỗi loại) | `ToolLimits.Nc5.cs` |
| N6 | `docs/ban-giao/nc6.md`, cùng mục | 11 (7 theo kế hoạch 25–31 + `ViewImageMinPx` 256, `ViewImageMaxBytes` 3 750 000, `MaxCadCurvesRead` 100 000, "30 ngày" trong lời hộp hỏi) | `ToolLimits.Nc6.cs`; "30 ngày" ở `ImageConsentTexts` |
| G2, test N4, test N5 | `nc-gop-2.md`, `nc4-test.md`, `nc5-test.md` | 0 số mới | — |
| Test N6 | `nc6-test.md` | 0 số khách gặp; 3 số kỹ thuật (`ViewImageLeftoverMinutes` 10 phút, `SettingsMaxBytes` 4 096, `LayerOverheadChars` 50) | `ToolLimits.Nc6.cs`, `IImageConsent.cs`, `CadTools.cs` |

Tổng lượt 2: **20 số chờ duyệt** (6 + 3 + 11). Số 45 (`MaxToolListChars` 80 000) giữ nguyên.

## Lời văn chờ duyệt

K2 không thêm lời văn khách thấy (chỉ làm phẳng tên trong hộp hỏi, câu không đổi). Gom: chỉ N6 có — hộp hỏi xem ảnh view (dòng
chính, nội dung, ba nút, ô "Tắt hẳn"), `docs/ban-giao/nc6.md` mục "Lời văn chờ duyệt", một chỗ để đổi `ImageConsentTexts` trong
`src/AIchatREVIT.Tools.Core/IImageConsent.cs`. Câu ở lần chạy đầu về ảnh gửi tới Anthropic để N7 (làn khung chat).

## Quyết định tự chọn

Của các đợt và bước trước (tham chiếu, không lặp lại): `nc4.md` (10), `nc5.md` (12), `nc6.md` (10), `nc-gop-2.md` (5),
`nc4-test.md` (4), `nc5-test.md` (7), `nc6-test.md` (4) — tổng 52. Của K2:

1. **Lệnh ghi quá trần: thu gọn bằng `ResultFit` ở `ToolService`, lệnh đọc quá trần vẫn báo lỗi.** Lệnh ghi đã chạy xong, gọi
   lại sẽ làm hai lần, nên phải trả được kết quả; lệnh đọc chưa đổi gì, báo lỗi để Claude gọi trang nhỏ hơn là rõ nhất. Lệnh vẫn
   nên tự cắt danh sách của mình như N4 (ghi chú cụ thể hơn); `ResultFit` là lưới chung. Đổi lại được: một hàm `Limit`.
2. **`AsInt64` sửa ở thư viện JSON chung** (không chỉ ở schema): nếu chỉ nới schema, mã lệnh đọc `AsInt64` sẽ nhận null và rơi
   về giá trị mặc định (vd `limit` 100.0 thành mặc định) — sai lặng lẽ. Ảnh hưởng ngoài lệnh Revit: đọc luồng JSON của Claude Code
   (`retry_delay_ms`, `duration_ms`) và file lần chạy đầu (`version`) nay cũng nhận `2.0` như `2`: đúng nghĩa, không chặt hơn
   chỗ nào. Tính từng chữ số nên không lẫn số gần nguyên.
3. **Không gom bốn cặp hàm đọc ở phần Revit** (phòng N1 / N5, tường N4 / N5, trục cũ / N4, `Nc5ListPlaced` / `list_elements`):
   mỗi cặp trả dữ liệu khác nhau (N1 đọc thêm chu vi, tên tầng, giai đoạn của phòng trên cả mô hình, N5 lọc theo tầng ngay trong
   Revit; N4 đọc mặt bên tường theo id, N5 đọc đường định vị và nối đầu tường theo tầng; `GetGridNames` lấy tên mọi trục, kể cả
   trục không có `Curve`, còn `Nc4ListGrids` bỏ các trục đó và lấy toạ độ; `Nc5ListPlaced` giữ `Z`, `DesignOptionId` và bỏ phần
   tử ViewSpecific còn `list_elements` lọc / phân trang theo nhóm). Gom phải đổi `IRevitBackend` và Revit giả
   của ba đợt, mà phần Revit chỉ kiểm được bằng biên dịch (không có Revit thật): rủi ro đổi kết quả cao hơn lợi ích. Chỉ gom phần
   tra view ở lõi (kiểm được bằng test). Bước sau có Revit thật có thể xét lại.
4. **`SafetyPolicyGate` giữ cách cộng số phần tử ngay khi cho qua** (kể cả lệnh sau đó rollback): chặt hơn chứ không lỏng hơn;
   sửa phải báo kết quả lệnh ngược về cổng, đụng hợp đồng `ISafetyGate` mà N10 (xem trước) sẽ bọc.
5. **Thư mục chụp rỗng còn sót trên Windows: giữ nguyên**, không thêm chỗ xoá vào `SafetyBypassTests` (danh sách giữ đúng 3 dòng
   của N6). Thư mục rỗng, không ảnh, không lối tắt; lần chụp sau dọn khi đã cũ hơn 10 phút.
6. **File công tắc đã có thì không ghi đè, chỉ tắt trong phiên** (thay vì ghi file tạm rồi thay thế): không thêm lời gọi xoá hay
   file tạm; giá phải trả là khách đã tự sửa tay file thành "cho phép" rồi bấm "Tắt hẳn" thì lần sau vẫn được hỏi (mặc định Không).
   Liên kết cứng tới file **khác** tạo trước khi add-in ghi vẫn không bị sửa; muốn tạo liên kết cứng ở `%LocalAppData%\AIchatREVIT\`
   thì đã ghi được mọi thứ của người dùng (như `nc6-test.md` nhận xét).
7. **`OneLineText` thay cả ký tự định dạng vô hình** (U+202E đảo chiều chữ, U+200D…), không chỉ ký tự điều khiển và U+2028 /
   U+2029 như giao việc nêu: cùng luật với nhật ký lệnh; emoji ghép (ZWJ) trong tên sẽ hiện tách rời trong hộp hỏi, chấp nhận được.
8. **Làm phẳng cả tên view trong hộp hỏi xem ảnh** (`ImageConsentTexts.Instruction`, file N6), cùng lỗi với dòng chi tiết; lời văn
   không đổi.

## Việc để N10

- N10 (gộp hai làn, xem trước) tách từ K3 và gộp nhánh này. Bước gộp hai làn gom `OneLineText.Flatten` với hàm làm phẳng của M0
  (`WriteIntent.ForExport`) về một hàm.
- Thẻ "Sẽ làm" của N10 hiện `WriteIntent.Summary` / `Details` trong khung chat: dùng `OneLineText.Flatten` cho từng dòng (cùng lỗi
  chèn dòng như hộp hỏi). Lời từ chối "Preview mode: not executed…" là kết quả lệnh: giữ dưới `MaxResultChars` (`ResultFit` chỉ áp
  cho kết quả thành công của lệnh ghi).
- `PreviewGate` bọc `ISafetyGate`: ý định bị chặn không tính vào cộng dồn (kế hoạch); lưu ý cổng hiện cộng ngay khi cho qua
  (Quyết định tự chọn 4).
- `tools/list` còn khoảng 19 400 ký tự cho lượt 3 và N10.

## Build và test

```
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
dotnet build src/AIchatREVIT.Addin -c Release -p:RevitVersion=2024 -p:EnableWindowsTargeting=true   # rồi 2025, 2026, 2027
dotnet test tests/AIchatREVIT.Tests -c Release                                                      # net10.0
dotnet build tests/AIchatREVIT.Tests -c Release -p:AllTestFrameworks=true -p:EnableWindowsTargeting=true --no-incremental
```

- Bốn đời Revit: 0 cảnh báo, 0 lỗi.
- Test net10.0: **1739/1739** (1676 sau gộp + 63 `NcKhep2Tests`; không bỏ, không tắt test nào).
- `-p:AllTestFrameworks=true` (net48, net8.0, net10.0): 0 cảnh báo, 0 lỗi. net48 và net8.0 chỉ chạy thật trên CI Windows.
- Nhánh này chưa có `server/`: không có test Node.
- Lưu ý khi làm: sửa test trong lúc một lần build khác đang chạy có thể làm bản build incremental cũ hơn mã (đã gặp một lần);
  dùng `--no-incremental` hoặc `touch` file khi nghi.

## Chưa kiểm được

- **Chưa chạy trên Revit thật** (máy cloud Linux, không có Revit): mọi sửa ở lõi chỉ thử trên Revit giả. Cần chủ dự án để ý khi
  thử các checklist N4–N6: hộp xác nhận với tên view / sheet dài có ký tự lạ hiện trên một dòng; lệnh vẽ trên mô hình có nhiều
  cảnh báo (vd tường chồng nhau) vẫn trả lời bình thường.
- Chưa chạy với Claude Code thật: Claude có đọc đúng khoá `result_cut` / `warnings_count` không.
- Test liên kết cứng và junction chỉ chạy thật trên Windows ở CI.
- Các mục "Chưa kiểm được" của `nc4.md`, `nc5.md`, `nc6.md` và ba bàn giao test vẫn còn (checklist `docs/checklist-nc4.md`,
  `-nc5.md`, `-nc6.md`).

## Thời gian

Khoảng 2 giờ (chưa tính chờ CI; không thấy số token chính xác). Tốn nhất: đọc bàn giao G2 và ba bước test, viết test quét mọi
lệnh, cấy lỗi, build bốn đời và chạy toàn bộ test hai lượt.

## Kết quả CI

Run `48459313926` trên `5180af6` (**commit mã cuối**), job "Build và test (Windows)" 02:47–02:53 UTC ngày 10/12/2026: **xanh** ngay
lần đầu, 0/3 lượt sửa theo CI. Đọc log bằng `gh api`:

- 7 lần build (bốn đời Revit và các bước khác) đều 0 cảnh báo, 0 lỗi;
- test net48, net8.0, net10.0: mỗi nền `Total tests: 1739`, `Passed: 1739`; 63 test `NcKhep2Tests` đạt ở cả ba nền, kể cả liên
  kết cứng tạo bằng `mklink /H` và `NcGop2Tests.ViewImageTempCleanup_NeverDeletesThroughALink` với junction thật;
- thử mở cổng 127.0.0.1 bằng tài khoản thường: net48, net8.0, net10.0 exit code 0;
- thử cài, cài đè, gỡ, cài lại, nâng cấp từ bản cũ, tài khoản thường: `RESULT: all checks passed.` (các dòng `exit code 7` /
  `exit code 1` là bước cố ý bị từ chối, đều ghi "ok");
- chụp ảnh giao diện: `UI snapshot exit=0 images=32`.
- Không gặp treo net48 ở `SkillHardeningTests` / `Gd4AttackTests`, không đỏ ở `McpServerHardeningTests.StopWithIdleConnectionsOpen_IsQuick`.
- Commit cuối của nhánh chỉ sửa bàn giao này (`docs/**`, CI bỏ qua).
