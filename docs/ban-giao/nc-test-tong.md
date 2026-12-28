# Bàn giao bước NT: test tổng thể đợt nâng cấp 1

*10/12/2026. Nhánh `rvt/nc-test-tong`, tách từ `origin/rvt/nc10-test` (`9a88dfb`), đã gộp `origin/rvt/quy-tac-lam-viec`.
Agent làm bước này là agent mới, chưa viết hay test đợt nào. Máy làm việc: Linux trên cloud, .NET SDK theo `global.json`,
có `pwsh` và Node. Không có Windows, không có Revit, không chạy Claude Code thật. Báo cáo cho chủ dự án:
[`docs/nang-cap/bao-cao.md`](../nang-cap/bao-cao.md).*

## Tiến độ

| Mốc | Commit | Kết quả |
| --- | --- | --- |
| Đo lại trên tip `9a88dfb` trước khi sửa | — | bốn đời 0 cảnh báo, 0 lỗi; 2134/2134 (net10.0) |
| 12 test chỗ giao nhau, sửa 3 lỗi, checklist N10 mục 8 | `b2c76f2` (**commit mã cuối**) | 2146/2146 (net10.0; CI ba nền 2146/2146, run `48472413306` xanh); bốn đời 0 cảnh báo, 0 lỗi; `-p:AllTestFrameworks=true` 0 cảnh báo, 0 lỗi; Node 139/139; `check-package.ps1` OK |
| Báo cáo đợt, bàn giao, dòng tiến độ (chỉ tài liệu) | commit cuối của nhánh | Không đổi mã |

Bị ngắt giữa chừng thì: `git log` trên nhánh, đọc bảng này, chạy lại các lệnh ở mục "Build và test" rồi làm tiếp từ mốc dở.

## Đã làm

- Test mới `tests/AIchatREVIT.Tests/NghiemThu/NcTongTests.cs` (12 test, chạy qua `NghiemThuRig`): ngưỡng cộng dồn với ba lệnh
  ghi mới của N1, N1, N2; skill dặn "xoay / sửa / xoá không cần hỏi"; xem trước chuỗi nhiều bước phụ thuộc rồi "Làm thật";
  xem trước + skill "xoá không cần hỏi"; xem trước + đổi file; xem trước + đóng mở lại Revit (nối lại phiên); "Lưu cách vẽ
  vừa rồi" khi bật Xem trước; quá 1 000 lệnh ghi; lịch sử khi quy tắc gửi Claude đổi, khi `PrivacyVersion` đổi, khi cùng
  đường dẫn nhưng file khác; `tools/list` cuối đợt 1.
- `NghiemThuRig` thêm tham số `rulesText` (quy tắc gửi Claude khác, để thử nối lại phiên khi quy tắc đổi). Không đổi hành vi
  khi không truyền.
- Kiểm bộ cài: `pwsh installer/check-package.ps1 -OutRoot out` trên `out/` bốn đời.

## Lỗi tìm được

| # | Mức | Lỗi | Sửa | Test bắt |
| --- | --- | --- | --- | --- |
| 1 | Trung bình | Thẻ "Sẽ làm" của file A còn khi chuyển sang file B; "Làm thật" gửi kế hoạch của A vào phiên Claude của B trong khi mô hình đang mở là B | `HistorySurface.ShowConversation` gọi `ClosePreviewCard()` (`ChatViewModel.LichSu.cs`) | `XemTruoc_DoiSangFileKhac_TheSeLamDong_KhongLamThatNhamFile` |
| 2 | Thấp | Quá `MaxRecordedIntents` (1 000) lệnh ghi trong lượt xem trước: "… và N bước nữa" đếm thiếu | `PreviewGate` đếm `_unrecorded`, `TakePlanLines` trả thêm dòng `PreviewTexts.UnrecordedLine` (`SafetyPreview.cs`) | `XemTruoc_QuaMotNghinLenhGhi_TheDemDuSoBuoc` |
| 3 | Thấp | "Lưu cách vẽ vừa rồi" khi bật Xem trước hiện thẻ "Claude không định thay đổi gì…" | `OnPreviewTurnFinished(preview, success, skillDraft)`: lượt viết nháp skill không có bước nào thì không hiện thẻ (`ChatViewModel.XemTruoc.cs`, `ChatViewModel.cs`) | `LuuCachVeVuaRoi_KhiDangXemTruoc_KhongHienTheRong_VanXemLaiNhap` |

`SafetyBypassTests.PreviewGate_OnlyMakesTheGateStricter_NoSwitchToTurnTheSafetyGateOff` liệt kê field được đổi của
`PreviewGate`: thêm `_unrecorded` (chỉ đếm dòng thẻ, không dính tới cho qua / từ chối). Không nới luật an toàn nào.

Không sửa (lý do ở `docs/nang-cap/bao-cao.md` mục 4): "Làm lại câu trước" sau "Lưu cách vẽ vừa rồi" (K3 quyết định 1);
câu nhắc Ctrl+Z cầu thang, `DesiredRisersNumber`, `set_parameter` trên cửa có tường chủ người khác giữ (chờ Revit thật);
Claude Code thật có làm đúng lời từ chối xem trước không.

## Build và test

```
dotnet build src/AIchatREVIT.Addin -c Release -p:RevitVersion=2024 -p:EnableWindowsTargeting=true   # rồi 2025, 2026, 2027
dotnet test tests/AIchatREVIT.Tests -c Release
dotnet build tests/AIchatREVIT.Tests -c Release -p:AllTestFrameworks=true -p:EnableWindowsTargeting=true
node --test "server/apps-script/test/*.test.js"
pwsh installer/check-package.ps1 -OutRoot out
```

- Bốn đời Revit: `Build succeeded`, 0 Warning(s), 0 Error(s).
- Test .NET (net10.0): **2146/2146** (trước bước NT: 2134; thêm 12).
- `-p:AllTestFrameworks=true`: 0 cảnh báo, 0 lỗi.
- Node: tests 139, pass 139, fail 0.
- `check-package: OK, 95 files in 4 Revit version folders, none forbidden, 2 sample skills in each.`
- `NT tools/list: 35 lệnh (33 lệnh Revit: 10 đọc, 23 ghi; + 2 lệnh skill), 60604 / 80000 ký tự.`
- Repo vẫn riêng tư (`gh api repos/Tieudao-dot/ClaudeREVIT --jq .private` → `true`).

## Kết quả CI của NT

Run `48472413306` trên `b2c76f2` (**commit mã cuối**), job "Build và test (Windows)" (`148899669378`) 04:30–04:41 UTC ngày
10/12/2026: **xanh** ngay lượt đầu, không dùng lượt sửa theo CI (0/3), không gặp chỗ treo net48 hay test đo thời gian đỏ.
Đọc log bằng `gh api`:

- Build bốn đời Revit: 0 Warning(s), 0 Error(s).
- `Total tests: 2146`, `Passed: 2146` ở cả ba nền (net48, net8.0, net10.0).
- Máy chủ Node: `# pass 139`, `# fail 0`.
- Kịch bản thử cài: `RESULT: all checks passed.`
- `UI snapshot exit=0 images=48`.
- `SIGNTEST no secret … 41 files`; `SIGNTEST signed with the self-signed test certificate: 41 files`; trường hợp biên đạt;
  chứng thư thử đã xoá. Bộ cài thật: `NOT SIGNED (chua ky)` (không có secret, như các bước trước).
- `tools/list`: 60 604 ký tự ở net8.0 / net10.0, 60 620 ở net48 (cách .NET Framework viết số trong mô tả khác chút); cả
  hai dưới trần 80 000.

## Con số, lời văn, quyết định tự chọn

- Con số chờ chủ dự án duyệt: bước NT **không thêm số**. Gom cả đợt: 59 số, `docs/nang-cap/bao-cao.md` mục 5.
- Lời văn chờ duyệt: bước NT **không thêm chữ khách thấy**. Gom cả đợt: 8 nhóm, mục 6.
- Quyết định tự chọn: gom cả đợt 197 (mục 7). Của bước NT:
  1. Đổi file thì đóng thẻ "Sẽ làm" (không giữ thẻ theo từng file). Đổi lại: giữ thẻ theo mã file trong `ChatHistoryController`.
  2. Lượt "Lưu cách vẽ vừa rồi" khi bật Xem trước vẫn ở chế độ xem trước, chỉ không hiện thẻ rỗng (chặt hơn).
  3. Quá 1 000 bước: chỉ đếm, không giữ chi tiết (`MaxRecordedIntents` là số kỹ thuật, khách không thấy).

## Việc cho MG (bước gộp đợt 2)

Gom `OneLineText.Flatten` (đợt 1, K2) với `WriteIntent.ForExport` của M0 về một hàm. Bước NT không làm (cấm gộp nhánh đợt 2).

## Đề xuất sửa `CLAUDE.md` (cho luồng chính, bước NT không tự sửa)

Thêm một gạch ở mục "Build và test", sau gạch N10:

> Bước test tổng thể đợt nâng cấp 1 (10/12/2026, chi tiết `docs/ban-giao/nc-test-tong.md`, báo cáo `docs/nang-cap/bao-cao.md`):
> test chỗ giao nhau ở `tests/AIchatREVIT.Tests/NghiemThu/NcTongTests.cs` (`NghiemThuRig(rulesText:)` thử quy tắc gửi Claude
> khác). Đổi file thì thẻ "Sẽ làm" đóng (`HistorySurface.ShowConversation`); `PreviewGate` đếm cả bước quá
> `MaxRecordedIntents` (field `_unrecorded`, có trong danh sách của `SafetyBypassTests`); lượt viết nháp skill không hiện thẻ
> rỗng. 35 lệnh MCP, `tools/list` 60 604 / 80 000 ký tự.

Và thêm dòng bước NT vào bảng tiến độ / danh bạ nếu luồng chính giữ.

## Chưa kiểm được

Revit thật, Claude Code thật, Excel thật, chứng thư thật, Windows có / không có Word: xem `docs/nang-cap/bao-cao.md` mục 11.
