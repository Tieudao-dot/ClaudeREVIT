# Bàn giao: bước khép K1 của đợt nâng cấp 1 (lượt 1: N1, N2, N3)

Nhánh `rvt/nc-khep-1`, tách từ `cb2fdcd` (cuối bước gộp G1, `rvt/nc-gop-1`). Agent làm bước này là agent mới, chưa viết hay
test N1, N2, N3. Máy làm việc: Linux trên cloud, .NET SDK 10.0.405 theo `global.json` (mục "Môi trường máy cloud" của
`docs/ban-giao/chuoi-cloud.md`); không có Windows, không có Revit, không chạy Claude Code thật.

Việc: mục 3.3 bước 4 của `docs/nang-cap/ke-hoach.md` (gộp các nhánh test, chạy lại toàn bộ test, build bốn đời, đọc CI) và
hai lỗi ngoài phạm vi các bước test chuyển cho K1 (file chung, chỉ K1 được sửa). **Commit cuối của nhánh này là điểm xuất
phát của lượt 2 và của đợt nâng cấp 2.**

## Tiến độ

| Mốc | Commit | Kết quả |
| --- | --- | --- |
| Gộp `origin/rvt/quy-tac-lam-viec` (`290e327`) | — | Đã có sẵn trên `cb2fdcd`, không đổi gì |
| Gộp test N1 `origin/rvt/nc1-test` (`5848005`) | `733a39d` | Không chồng |
| Gộp test N2 `origin/rvt/nc2-test` (`d420a68`) | `a2ad259` | Không chồng |
| Gộp test N3 `origin/rvt/nc3-test` (`3505a21`) | `2f909b8` | Không chồng; ngay sau gộp: bốn đời build 0 cảnh báo, test 1408/1408 (net10.0) |
| Hai lỗi chuyển từ bước test, tài liệu dùng chung, bàn giao | `094185d` (**commit mã cuối**) | 1422/1422 (net10.0); bốn đời 0 cảnh báo, 0 lỗi; `-p:AllTestFrameworks=true` 0 cảnh báo, 0 lỗi |
| Ghi kết quả CI (chỉ tài liệu) | commit cuối của nhánh | Không đổi mã |

Bị ngắt giữa chừng thì: `git log` trên nhánh, đọc bảng này, chạy lại các lệnh ở mục "Build và test" rồi làm tiếp từ mốc dở.

### CI

- Lần 1, run `48349380054` trên `094185d` (**commit mã cuối**), job "Build và test (Windows)" 16:28–16:35 UTC: **xanh** ngay
  lần đầu, 0/3 lượt sửa theo CI. Đọc log: build 0 cảnh báo, 0 lỗi; test net48, net8.0, net10.0 đều **1422/1422**; thử cài, cài
  đè, gỡ, cài lại `RESULT: all checks passed.`; chụp ảnh giao diện `exit=0`, 32 ảnh. Không gặp treo ở net48.
- Commit cuối của nhánh là commit ghi kết quả CI, chỉ sửa tài liệu (CI bỏ qua `docs/**`).

## Đã gộp

Ba nhánh test chỉ sửa file của đợt mình (và tài liệu của đợt), nên git tự gộp, không có chỗ chồng phải gỡ tay:

| Nhánh | Tip | Nội dung chính |
| --- | --- | --- |
| `rvt/nc1-test` | `5848005` | Sửa 3 lỗi N1 (cửa chọn riêng không kiểm tường chủ khi xoay / lật; lật tại chỗ mà Revit tạo bản sao thì rollback; phòng diện tích 0 rollback ở lớp lệnh); `Nc1KiemLaiTests.cs` (13 test); checklist N1 bước 7 |
| `rvt/nc2-test` | `d420a68` | Không có lỗi mã; bịt 7 lỗ hổng test (cấy 31 kiểu lỗi); `Nc2AttackTests.cs`, một test tĩnh mới; checklist N2 thêm mục 2b (chiều cao bậc sau khi đổi loại thang) |
| `rvt/nc3-test` | `3505a21` | Sửa 2 lỗi nhỏ N3 (chú giải lên hai sheet trong một lần gọi; `list_views` offset quá cuối không có lời nhắc) và thêm test tĩnh cho chỗ mặt cắt tự xoá view vừa tạo; `Nc3AttackTests.cs` |

## Lỗi sửa ở bước này (file chung)

| # | Lỗi (lời thường) | Sửa | File |
| --- | --- | --- | --- |
| 1 | (từ `nc1-test.md`) Chọn **riêng một cửa** rồi dời, sao chép hay xoá: lệnh chỉ kiểm quyền sửa (file làm việc nhóm) cái cửa, không kiểm tường chủ, dù Revit sửa lỗ cắt trên tường đó (dời, xoá) hay đặt bản sao lên tường đó (sao chép). Tường người khác đang giữ thì Revit từ chối lúc ghi, có khi sau khi đã hỏi khách, thay vì báo trước rõ ràng | Hàm của N1 `Nc1HostsOf` thành hàm chung `IRevitBackend.HostObjectsOf` (khai ở `Backend.cs`, bản thật ở `RevitBackend.cs`, bản giả ở `FakeRevit.cs`; xoá bản cũ khỏi file N1, xoay / lật của N1 gọi hàm chung). `move_elements` và `delete_elements` kiểm phần tử chọn + phần tử đi theo + tường / sàn / mái / trần chủ; `copy_elements` kiểm tường chủ (phần tử gốc không bị sửa). Tường chủ **không** cộng vào số phần tử trong hộp hỏi lại (giống quyết định của bước test N1) | `src/AIchatREVIT.Tools.Core/Backend.cs`, `Backend.Nc1.cs`, `ElementTools.cs`, `EditTools.cs`, `Groups/TransformTools.cs`; `src/AIchatREVIT.Tools/RevitBackend.cs`, `RevitBackend.Nc1.cs`; `tests/…/Tools/FakeRevit.cs`, `FakeRevit.Nc1.cs` |
| 2 | (từ `nc3-test.md`) `SafetyBypassTests.OnlyDeleteElements…` chỉ quét lời gọi `Document.Delete`; lời gọi `Delete(…)` của chính `RevitWriter` từ file phụ `RevitWriter.Nc<N>.cs` (như mặt cắt N3) lọt qua test chung | Test mới `SafetyBypassTests.EveryDeleteInTheRevitLayer_IsAKnownOne_IncludingWriterPartialFiles`: quét **mọi chữ `Delete`** (lời gọi, tham chiếu hàm, chữ trong chuỗi) ở `src/AIchatREVIT.Tools` và `src/AIchatREVIT.Addin`, và mọi lời gọi `Delete(` (kể cả `writer.Delete` không ngoặc) ở `src/AIchatREVIT.Tools.Core`, so với đúng danh sách đã biết: định nghĩa `RevitWriter.Delete` và lời gọi `Document.Delete` duy nhất; chỗ mặt cắt N3 tự xoá view vừa tạo; khai báo `IRevitWriter.Delete`; `delete_elements`; xoá file nhật ký cũ (`FileInfo.Delete`). Test cũ giữ nguyên; test chi tiết của N3 vẫn ở `Nc3AttackTests` | `tests/AIchatREVIT.Tests/Tools/SafetyBypassTests.cs` |

Test mới cho lỗi 1: `tests/AIchatREVIT.Tests/Tools/HostObjectsWorksharedTests.cs` (13 test, Revit giả, cổng an toàn thật):

- `DoorAlone_WhoseHostWallIsOwnedByAnotherUser_IsRefusedBeforeAskingOrWriting` (dời, chép, xoá): từ chối, câu lỗi nêu người
  giữ và id tường, mô hình không đổi, không mở Transaction, không hỏi khách;
- `DoorAlone_WhoseHostWallChangedInCentral_IsRefusedToo` (tường đã đổi trên file trung tâm, chưa Reload Latest);
- `DoorAlone_HostWallIsCheckedButNotCounted`: tường bình thường thì chạy, nhật ký ghi 1 phần tử; hộp hỏi của lệnh xoá ghi 1 phần
  tử và danh sách kiểm có tường;
- `WallWithItsDoor_TheWallItselfIsNotCheckedTwice_AndAColumnDoesNotCheckItsLevel`: tường đã có trong danh sách thì không là
  "phần tử chủ thêm"; cột không kéo tầng vào kiểm (tầng do người khác giữ không chặn dời / chép / xoá cột);
- `MoveWall_WhoseDoorIsOwnedByAnotherUser_IsStillRefused` (đường cũ vẫn giữ).

Cấy lỗi: thay lời gọi `HostObjectsOf` trong ba lệnh bằng danh sách rỗng thì **7 test đỏ** (cả ba lệnh). Thêm một dòng
`this.Delete(...)` vào `RevitWriter.Nc2.cs` thì test chung mới đỏ (cùng test N3), test cũ `OnlyDeleteElements…` vẫn xanh: đúng
lỗ hổng đã nêu. Mã đã trả lại sau mỗi lần cấy.

Phần Revit thật: `HostObjectsOf` là mã của bước test N1 chuyển nguyên sang `RevitBackend.cs` (đổi tên). Đối chiếu `RevitAPI.xml`
của gói Nice3point 2024.0.0, 2025.0.2, 2026.0.4, 2027.0.0 trong kho NuGet máy cloud: `FamilyInstance.Host`, `Opening.Host`,
`HostObject`, `Document.Delete(ICollection<ElementId>)` **có ở cả bốn đời**. Không cần `RevitCompat`, không `#if`.

## Việc khác đã xét

- **Rủi ro N2 `DesiredRisersNumber` sau `ChangeTypeId`** (`nc2-test.md`): chỉ ghi lại, **không sửa** khi chưa thử trên Revit
  thật. Checklist N2 bước 5 mục 2b kiểm điều này; nếu sai, cách sửa dự kiến là đặt lại `DesiredRisersNumber` theo chiều cao
  bậc tối đa của loại ngay sau `ChangeTypeId` trong `RevitWriter.Nc2.cs`.
- **`set_parameter` trên một cửa** (vd đổi cao độ bậu) cũng có thể làm Revit sửa lỗ cắt trên tường chủ, nhưng lệnh này đổi được
  cả thông số không chạm hình (Comments, Mark). Kiểm tường chủ cho mọi lần đổi thông số sẽ chặn oan khách sửa ghi chú một cửa
  trên tường người khác giữ. **Không sửa**; chờ thử trên Revit thật (Revit có đòi quyền tường chủ khi đổi bậu cửa không) rồi
  mới quyết.
- Ghi chú nhỏ của `nc2-test.md` (đường bao mái lấy tim hay mặt ngoài tường; ký tự "→" trong lỗi của `PlanGeometry`): không phải
  lỗi, để nguyên.
- Dòng "Trạng thái" đầu `README.md` còn ghi giai đoạn 3 (có từ trước, bước gộp G1 đã nêu): không viết lại đoạn của bước khác,
  chỉ thêm đoạn của K1.

## File chung đã sửa

- Mã: `src/AIchatREVIT.Tools.Core/Backend.cs`, `ElementTools.cs`, `EditTools.cs`; `src/AIchatREVIT.Tools/RevitBackend.cs`;
  `tests/AIchatREVIT.Tests/Tools/FakeRevit.cs`, `SafetyBypassTests.cs`; test mới `HostObjectsWorksharedTests.cs`.
- File của N1 (chỉ để dùng hàm chung, bỏ bản cũ): `Backend.Nc1.cs`, `Groups/TransformTools.cs`, `RevitBackend.Nc1.cs`,
  `tests/…/Tools/FakeRevit.Nc1.cs`.
- Tài liệu: `README.md` (đoạn "Khép lượt 1"), `docs/tong-quan.md` (dòng cập nhật, dòng bảng tiến độ của lượt 1), mục "Build và
  test" của `CLAUDE.md` (một gạch cho K1), file này.

Không đụng `src/AIchatREVIT.Device/`, `server/`, khung chat, bộ cài, `.github/workflows/ci.yml`, `docs/ban-giao/chuoi-cloud.md`,
`build.ps1`. Các bàn giao cũ (kể cả chỗ nhắc `Nc1HostsOf` trong `nc1-test.md`) giữ nguyên.

## Tổng hợp lượt 1

**Lệnh mới (12, gộp ở G1):** N1 `rotate_elements`, `mirror_elements`, `create_openings`, `create_rooms`, `list_rooms`; N2
`create_beams`, `create_roof`, `create_stairs`; N3 `list_views`, `create_views`, `create_sheets`, `create_schedule`. Tổng: **28
lệnh Revit (7 đọc, 21 ghi) + 2 lệnh skill = 30 lệnh MCP**; `tools/list` qua MCP thật 51 916 / 80 000 ký tự (K1 không đổi mô
tả lệnh nào).

**Số test (net10.0, máy cloud):**

| Bước | Test | Ghi chú |
| --- | --- | --- |
| Cuối test N0 | 1148 | `nc0-test.md` |
| Gộp G1 (`1f6052e`) | 1274 | test của ba đợt N1, N2, N3 + 3 test gộp |
| Test N1 (`8c450a9`) | 1287 | +13 |
| Test N2 (`475467d`) | 1316 | +42 (41 trong `Nc2AttackTests` + 1 tĩnh) |
| Test N3 (`e13f565`) | 1353 | +79 |
| Sau khi gộp ba nhánh test ở K1 | 1408 | 1274 + 13 + 42 + 79 |
| K1 (commit mã cuối) | **1422** | +13 `HostObjectsWorksharedTests` + 1 `SafetyBypassTests` |

**Con số chờ chủ dự án duyệt:** K1 không thêm số nào khách gặp. Gom tham chiếu (không lặp lại số):

| Đợt | Bảng | Số dòng | Ở đâu trong mã |
| --- | --- | --- | --- |
| N1 | `docs/ban-giao/nc1.md`, mục "Con số chờ chủ dự án duyệt" | 6 (số kế hoạch 1–5, 44) | `src/AIchatREVIT.Tools.Core/ToolLimits.Nc1.cs` |
| N2 | `docs/ban-giao/nc2.md`, cùng mục | 6 (số 6–11) | `ToolLimits.Nc2.cs` |
| N3 | `docs/ban-giao/nc3.md`, cùng mục | 13 (6 theo kế hoạch 12–17, 6 số mới, khổ giấy không khung tên) | `ToolLimits.Nc3.cs` |

Ba bước test không thêm số (`nc1-test.md`, `nc2-test.md`, `nc3-test.md`); test `CustomerFacingNumbers_MatchTheApprovalTable`
(N1) và `EveryNumberInToolLimitsNc3_IsInTheApprovalTableOfTheHandover` (N3) giữ số khớp bảng.

**Quyết định tự chọn:** của các đợt và bước test ở `nc1.md` (10), `nc2.md` (8), `nc3.md` (11), `nc-gop-1.md` (4),
`nc1-test.md` (4), `nc2-test.md` (3), `nc3-test.md` (4). Của K1:

1. **Tường chủ chỉ kiểm workshared, không cộng vào số phần tử trong hộp hỏi** (dời, chép, xoá), cùng cách bước test N1 chọn cho
   xoay / lật: tường bị sửa ở mức lỗ cắt, không phải "thêm một phần tử bị dời / xoá". Đổi lại được bằng cách cộng
   `HostObjectsOf` vào số đếm.
2. **`copy_elements` kiểm tường chủ cả khi chép lên tầng khác** (`to_level`): chép riêng một cửa lên tầng khác hiếm gặp và chưa
   biết Revit đặt bản sao lên tường nào; kiểm thừa chỉ làm lệnh báo trước "tường do người khác giữ", không làm hỏng mô hình. Đổi
   lại được: bỏ kiểm khi có `to_level`.
3. **Đổi tên `Nc1HostsOf` → `HostObjectsOf`** và xoá bản cũ (không giữ hai tên): chỉ N1 và ba lệnh chung dùng; giữ một tên để
   đợt sau (N4 tag, N5 kiểm lỗi) dùng đúng hàm chung.
4. **Test chung về chỗ xoá so danh sách theo nguyên dòng mã**: đổi cách viết một dòng đã biết cũng làm test đỏ; chấp nhận vì
   chỗ xoá là chỗ nhạy, đổi phải có người xét.

## Build và test

- `dotnet build src/AIchatREVIT.Addin -c Release -p:RevitVersion=2024` / `2025` / `2026` / `2027`
  (`-p:EnableWindowsTargeting=true`): 0 cảnh báo, 0 lỗi cả bốn đời.
- `dotnet build tests/AIchatREVIT.Tests -c Release -p:AllTestFrameworks=true -p:EnableWindowsTargeting=true`: net48, net8.0, net10.0, 0 cảnh báo, 0 lỗi.
- `dotnet test tests/AIchatREVIT.Tests -c Release`: **1422/1422** (net10.0; 1408 sau gộp + 14 mới, không bỏ, không tắt test nào). net48 và net8.0 chỉ chạy thật trên CI Windows.

## Chưa kiểm được

- **Chưa chạy trên Revit thật** (máy cloud Linux, không có Revit). Cần chủ dự án thử, trên một file làm việc nhóm (file trung
  tâm, hai người dùng; tuỳ chọn): người A mượn một tường có cửa; người B chọn **riêng cái cửa** rồi nhờ Claude dời / sao chép /
  xoá: phải thấy câu báo "phần tử do A giữ" **trước** khi Revit hỏi xác nhận, mô hình không đổi. Thử thêm: đổi bậu cửa bằng
  `set_parameter` trong cùng tình huống, ghi lại Revit có đòi quyền tường không (quyết định ở mục "Việc khác đã xét").
- Các mục "Chưa kiểm được" của `nc1.md`, `nc2.md`, `nc3.md` và ba bàn giao test vẫn còn (checklist `docs/checklist-nc1.md`,
  `-nc2.md`, `-nc3.md`; rủi ro `DesiredRisersNumber` ở checklist N2 mục 2b).

## Thời gian

Khoảng 1 giờ (không thấy số token chính xác). Tốn nhất: build bốn đời và chạy toàn bộ test hai lượt, chờ CI.
