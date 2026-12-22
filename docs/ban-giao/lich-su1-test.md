# Lịch sử trò chuyện, đợt 1: test độc lập

Nhánh `rvt/lich-su1-test`, tách từ `3f4a0c6` (mã cần test `130f03b..3f4a0c6`). **Chưa chạy trên Windows, Revit thật hay
Claude Code thật.** Không chạy `claude purge` (kể cả `--dry-run`); chỉ `--version` (2.1.355) và `purge --help`.

## Lỗi tìm được và đã sửa (test đỏ trước)

| Lỗi | Mức | Hậu quả |
|---|---|---|
| Bản add-in cũ ghi lại file (mất khoá "file"), một cửa sổ bản mới mở sau cấp mã mới, cửa sổ bản mới đang mở từ trước coi là "khách đã xoá" | Vừa | Màn hình bị dọn, mất phiên trợ lý và tên tự đặt; phần chỉ còn trong bộ nhớ bị bỏ. Đĩa không mất trong ca đã tái hiện |
| Xoá ở cửa sổ này ("toàn bộ" hay "của file này"), cửa sổ kia Save As (không ghi vào file cũ trước đó) | Vừa đến cao | Nội dung đã báo xoá **sống lại** dưới tên mới |
| `claude --version` thoát lỗi, hay có hậu tố (`2.1.353-beta`), vẫn chạy lệnh dọn | Vừa | Chạy lệnh xoá khi chưa chắc phiên bản |
| Lệnh dọn nói "không có gì" dù trong phiên đã chat (đường dẫn không khớp) vẫn báo đã xoá toàn bộ | Vừa (chưa biết có xảy ra trên Windows không) | Báo xoá trong khi còn |

Cách sửa: file đổi mã chỉ là "đã xoá" khi không còn tin nào cuộc này từng thấy (bản cũ bỏ giờ tin thì nhận theo nguyên văn
câu trả lời); đổi tên file thì xem file cũ còn không trước khi mang nội dung sang; chính cửa sổ vừa xoá tên cũ thì phần
chưa kịp ghi của tên mới được giữ; lệnh dọn chỉ chạy khi `--version` thoát 0 và không hậu tố; "không có gì" sau khi đã chạy
lượt chat kể từ lần dọn được gần nhất là "chưa xoá hết" (câu đã duyệt). Câu chữ không đổi.

Một dòng trong danh sách chỗ ghi / xoá của `HistoryLossTests` đổi theo lời gọi `DeletedElsewhere` (lời gọi chỉ đọc). Không
test nào bị tắt hay nới. Đối chiếu test cũ bị đổi ở `130f03b..3f4a0c6`: đúng bốn chỗ bàn giao nêu (và một đổi `private` →
`internal`). Sáu câu chữ khớp phần "Chủ dự án chốt".

## Ngưỡng 2.1.353

Xác nhận. Đọc 22/12/2026, https://raw.githubusercontent.com/anthropics/claude-code/main/CHANGELOG.md:

- 2.1.353: "Fixed `claude purge` deleting memory and other files shared with a similarly named project (…), and skipping some
  subfolders' sessions"
- 2.1.352: "Fixed `claude purge` deleting the sessions of another project with a similar path, such as `my_app` when purging
  `my-app`; any memory that the two share is still deleted"
- 2.1.346: "Fixed `claude purge` reporting success when it can't read a transcript folder; (…) exits with status 1"
- 2.1.293, 2.1.345: báo xong khi còn sót. 2.1.288: đổi tên từ `claude project purge`. 2.1.354, 2.1.355: không nói về lệnh.

Mã thoát: https://code.claude.com/docs/en/claude-directory.md, "Clear local data": "If no state matches the path, the command
prints an error and exits with status 1." Câu in ra lúc đó tài liệu không ghi (chưa xác nhận được).

## Đi và về với bản cũ

Chạy mã thật của 26.12.3 (`69168e8`) và 26.12.4 (`90d2c6c`) trong bản sao ở thư mục tạm: bản mới ghi hai cuộc (có khoá
"file"), bản cũ mở, thêm tin, ghi, bản mới mở lại hoặc cửa sổ bản mới đang mở chat tiếp. Không mất cuộc hay tin nào. Bản cũ
bỏ khoá "file"; 26.12.3 còn bỏ giờ của từng tin (nó có từ trước khi tin có giờ, không do khoá mới). Kết luận nhầm "đã xoá"
chỉ xảy ra ở ca ba cửa sổ (đã sửa, bảng trên). Cửa sổ bản mới đang mở chat tiếp sau khi bản cũ ghi thì cuộc của nó và cuộc
bản cũ viết thêm được giữ thành hai cuộc. Mẫu file do 26.12.3 ghi nằm trong `LichSu1TestTests`. Lỗi ghi đè lịch sử đã biết
của 26.12.3 (sửa ở UX 3) là chuyện khác, không thử lại ở đây.

## Test

- `dotnet test -c Release` ba lần: 4544/4544, **4543/4544**, 4544/4544. Lần hai đỏ
  `ApprovalPauseTests.ALongerPerCallTimeout_ReplacesTheQueueTimeout_ForThatCallOnly` (test hạn giờ, không thuộc phần lịch
  sử, không sửa).
- `-p:AllTestFrameworks=true`: 0 lỗi, 120 cảnh báo. Bốn đời add-in: 0 cảnh báo. Máy chủ: 164/164.
- Ngẫu nhiên: `HistoryRandomTests` thêm hai bài có ba nút xoá, tắt lưu ở cả hai cửa sổ, lối tắt, bất biến "đã báo xoá thì
  không quay lại". Chạy tay `AICHAT_HISTORY_SEEDS=30000`: 120.000 chuỗi 60 bước, **3 chuỗi vi phạm** (dưới).
- Cấy 50 lỗi: 46 bị bắt, 4 còn sống và tương đương hoặc gần tương đương (dấu vân tay `Before`/`After` chỉ làm thêm một lần
  đọc lại; xoá tin không phải của khách sau `Forget`; `saved.Clear()` thừa; bỏ `TimedOut` vì mã thoát đã khác 0).

## Còn lại (không sửa trong đợt 1)

| Việc | Đã có trước đợt 1? | Đợt |
|---|---|---|
| Hạt 27580 (hai cửa sổ): mất 5 tin | Có, tái hiện trên `130f03b` | 2 / 3 |
| Hạt 29825, 8996: cuộc trống mở trên lịch sử "của file khác" (bị chép / lưu đè) thì đóng file là xoá file lịch sử đó; cùng lớp H4 | Mã đường này không đổi từ `130f03b` (hạt giống chỉ có ở bộ thử mới) | 2 |
| Đổi tên file đúng lúc file cũ đang bị giữ, mà file cũ đã bị xoá ở cửa sổ kia: nội dung quay lại dưới tên mới | Mới thấy | 3 |
| "Không có gì" sau lượt chat ở **phiên Revit trước** vẫn được coi là đã sạch | Đợt 1 | cần thử tay trên Windows |
| Lệnh dọn chỉ kiểm lối tắt ở `AIchatREVIT` và `claude-work`, không kiểm các tầng trên | Đợt 1 | giữ (luồng chính, 22/12/2026), thử tay mục D.9 |
| Cuộc cũ không có giờ tin, đã bị cắt còn đoạn cuối và không có mã: xoá lẻ còn sót | Hiếm | 3 |

## Chưa kiểm được

Lệnh dọn thật trên Windows (đường dẫn, mã thoát, câu in ra); khoá file và junction thật của Windows cùng các bài ngẫu
nhiên mới trên Windows (chờ CI); hai cửa sổ Revit thật; net48 / net8 chỉ biên dịch.

## CI Windows 51060812111 (`846a051`)

4544 bài mỗi nền, đỏ 2/2/3. Hai bài đỏ trên cả ba nền là test cũ (dưới). Bài thứ ba,
`DispatcherTests.StillRunningAfterFinishTimeout_ReportsUnknownOutcome`, là test chập chờn; đã gộp bản sửa
`rvt/on-dinh-3-test` (`19f53ba`, chỉ sửa test).

## Test cũ đã đổi

Hệ quả trực tiếp của các chốt đợt 1 (chỉ báo đã xoá khi đã xoá; chưa xoá được thì giữ nguyên), luồng chính đồng ý
22/12/2026. Mã add-in không đổi. Cả hai bài chỉ kiểm phần đó trên Windows nên máy build không thấy đỏ.

| Test | Cũ | Mới |
|---|---|---|
| `HistoryLossTests.DeleteThatCannotFinish_SaysSo` | câu `HistoryClearFailed` | câu `HistoryDeleteBusy`; màn hình còn tin cũ; file nguyên từng byte |
| `HistoryLossGuardTests.ClearingTheProjectWhileItIsBusy_LiftsTheBlock` | bấm xoá lúc file bị giữ là gỡ chặn | Windows: lúc còn giữ thì câu `HistoryDeleteBusy`, còn chặn, file nguyên; hệ khác như cũ. Thả file rồi bấm lại: mọi hệ đã xoá và gỡ chặn |

Thêm năm bài chạy trên mọi hệ (xoá bị từ chối giả lập qua `ChatHistoryStore.DeleteFile`):
`DeleteThatIsRefused_KeepsScreenMemoryAndFile_AndSaysSo` (hai ca), `ClearingTheProjectWhileTheDeleteIsRefused_KeepsTheBlock_UntilItSucceeds`
(hai ca), `AfterARefusedDelete_TheStillBlockedHistory_IsMergedBack_NotOverwritten`. Bài cuối cần riêng vì `StateText` trống
cũng xảy ra khi ghi hụt, không chỉ khi còn chặn.

Cấy lại `ClearProject` cũ (xoá hụt vẫn làm trống và gỡ chặn) trong bản clone tạm, chạy chín bài liên quan trên Linux: với
câu cũ đỏ 5, với câu "bận" mới đỏ 3; không cấy thì xanh cả chín.

Trên Linux sau thay đổi: `dotnet test -c Release` hai lần 4549/4549; `-p:AllTestFrameworks=true` 0 lỗi, 120 cảnh báo.
Chưa chạy lại trên Windows.

`HistoryLossTests.BothDeleteButtons_AlsoRemoveTheKeptCopyAndTemporaryFiles` chỉ có lệnh kiểm trên hệ khác Windows: trên
Windows bài này không kiểm gì (chưa sửa).

## CI Windows 51063857256 (`f0c2f07`)

Xanh: 4549/4549 mỗi nền, máy chủ 164/164. Thử cài, PDF và ảnh giao diện không chạy ở lần này (phạm vi chỉ sửa test).
