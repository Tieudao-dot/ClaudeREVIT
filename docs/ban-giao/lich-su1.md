# Lịch sử trò chuyện, đợt 1: riêng tư

Nhánh `rvt/lich-su1`, tách từ `130f03b`. Kế hoạch: [`../cai-thien/ke-hoach-lich-su.md`](../cai-thien/ke-hoach-lich-su.md).
**Chưa chạy trên Windows, Revit thật hay Claude Code thật.** Test độc lập: [`lich-su1-test.md`](lich-su1-test.md). Máy build không chạy `claude purge`
(kể cả `--dry-run`); chỉ chạy `--version`, `--help`, `purge --help`.

## Đã làm

1. **Xoá một cuộc là xoá thật trên đĩa**, cả khi đang tắt "Lưu lịch sử": `ChatHistoryStore.RemoveConversation` (giữ khoá file,
   chỉ bỏ cuộc đó, không ghi thêm tin, không kéo dài hạn giữ), xoá luôn `.hong`, `.tmp` của dự án. Ghi được rồi mới bỏ khỏi
   danh sách; bận hay lối tắt thì giữ dòng và báo, không xếp hàng xoá ngầm.
2. **Hai nút xoá lớn:** giữ khoá file khi xoá; file `.json` chỉ bị xoá sau khi `.hong`, `.tmp` đã hết; lối tắt thì báo.
   Chưa xoá được thì màn hình và bộ nhớ giữ nguyên. "Xoá toàn bộ" chỉ dọn màn hình của các dự án đã xoá xong.
3. **Cửa sổ Revit thứ hai:** file mình từng đọc / ghi nay chắc chắn không còn, hoặc đã là file mới, thì bỏ mọi tin từng nằm
   trên đĩa, chỉ giữ tin gõ sau đó; lượt đó và các lượt sau không nối phiên trợ lý cũ.
4. Đang hoàn tác thì ba nút xoá tắt (và kiểm lại sau thẻ hỏi). Đang tắt lưu vẫn dọn `.hong`, `.tmp` quá hạn.
5. Câu chữ đã duyệt, đúng nguyên văn (`ChatTexts.LichSu.cs`).
6. **"Xoá toàn bộ" dọn thêm bản Claude Code giữ:** `claude purge -y <thư mục claude-work>` (`ClaudeLocalDataCleaner`, chỗ duy
   nhất dựng tham số). Chạy trên luồng nền; chỉ báo "Đã xoá toàn bộ" khi cả hai phần đã xong. Mọi phiên trợ lý bắt đầu lại.

Định dạng file: thêm khoá tuỳ chọn `"file"` (mã ngẫu nhiên của file), `format` vẫn là 1; bản cũ bỏ qua.

## Quyết định tự chọn (chủ dự án xem lại)

| Quyết định | Vì sao |
|---|---|
| **Bản Claude Code tối thiểu để dọn: 2.1.353** (cũ hơn thì câu "cập nhật Claude Code", không chạy gì) | Trước 2.1.353 / 2.1.352 lệnh có thể xoá lây dữ liệu dự án khác có đường dẫn giống; trước 2.1.346 báo xong khi còn sót. Lưu ý: bản đã đối chiếu của add-in là 2.1.340, nên máy đang ở đó sẽ thấy câu "cập nhật" |
| Mã thoát 1 kèm "No Claude Code project data found for" và không có dấu hiệu còn sót thì coi là đã sạch | Chưa từng chat, hay bấm lần hai, lệnh thoát 1; không xử lý thì khách luôn bị báo còn sót. Câu này tài liệu không ghi (lấy từ chuỗi trong bản 2.1.355); đổi thì rơi về "chưa xoá hết" (phía an toàn) |
| Lệnh dọn chỉ kiểm lối tắt ở hai thư mục `AIchatREVIT` và `claude-work`, không kiểm các tầng trên (luồng chính đồng ý 22/12/2026) | Hồ sơ người dùng chuyển hướng là chuyện thường ở máy công ty, chặn thì khách luôn thấy "chưa xoá hết"; lệnh chỉ nhận đúng đường dẫn thư mục riêng của add-in |
| Hạn chờ lệnh dọn 60 giây (`ClaudeCodeLimits.PurgeTimeout`) | Số kỹ thuật |
| Không coi là "khách xoá" khi: còn `.hong` / `.tmp`, thư mục lịch sử mất hay là lối tắt, quá 30 ngày từ lần ghi cuối đã thấy, hoặc đang có từ 100 file dự án | Phân biệt với dọn tự động và file hỏng; không chắc thì giữ như cũ (có thể ghi lại) |
| Thêm khoá `"file"` vào file lịch sử | Không có nó thì "xoá rồi chat tiếp ở cửa sổ này" vẫn bị cửa sổ kia đưa lịch sử cũ về |
| Cả file hỏng không đọc ra được mà khách xoá lẻ một cuộc: không đụng, báo "đang bận" | Không huỷ các cuộc khác. Câu báo hơi lệch nghĩa; lần đọc sau file thành `.hong`, xoá lại thì được |
| "Xoá toàn bộ" xoá được một phần: dùng câu cũ "Mình chưa xoá hết được lịch sử vì có file đang bận…" | Đúng nghĩa hơn "chưa xoá được" |
| Lịch sử khung chat chưa xoá hết thì vẫn chạy lệnh dọn, nhưng không hiện câu "đã xoá…, một bản ghi vẫn còn" | Câu đó sai khi lịch sử chưa xoá hết |
| Cuộc trên đĩa không còn mã khớp thì nhận theo vai + giờ + chữ | Hai cuộc mở đầu giống nhau không bị xoá nhầm. Đợt 3 thay bằng mã |

## Câu chữ

Không có câu nào chờ duyệt. Hai câu "chưa xoá hết" của lệnh dọn chủ dự án duyệt 22/12/2026.

## Test

`Chat/History/XoaThatTests.cs`, `Agent/ClaudeLocalDataCleanerTests.cs`; FakeClaude thêm lệnh `purge` giả. 4511/4511 (net10);
ba nền biên dịch 0 lỗi, 120 cảnh báo (bằng trước); bốn đời add-in 0 cảnh báo. net48 / net8 và khoá file Windows chỉ chạy ở CI.

### Test cũ đã đổi

| Test | Cũ mong | Mới mong | Vì |
|---|---|---|---|
| `HistoryCardTests`, `HistoryCardGuardTests` (hằng `Moved`) | "Bạn đã chuyển sang file khác nên mình chưa xoá gì." | Câu mới đã duyệt | Câu chữ |
| `ChatHistoryStoreTests.HistoryFolderBehindALink_…` | `DeleteAll()` trả 0 | Ném `HistoryDeleteException` (`Linked`); đích vẫn nguyên | Chốt: gặp lối tắt thì báo |
| `HistoryAttackTests.HistoryFileThatIsALink…` | `DeleteAll()` trả 0 | Như trên | Như trên |
| `HistoryLossTests.EveryPlaceThatWrites…` | Danh sách chỗ ghi / xoá cũ | Danh sách mới, thêm mẫu `Remove*` | Kế hoạch yêu cầu cập nhật |

`RealProcessTests.FakeClaude` đổi từ `private` sang `internal` để dùng lại (không đổi điều được kiểm).

## Nguồn về lệnh dọn (đọc 22/12/2026)

- https://code.claude.com/docs/en/cli-reference (dòng `claude purge [path]`)
- https://code.claude.com/docs/en/claude-directory, mục "Clear local data": xoá bản ghi trong `projects/`, `tasks/`, `debug/`,
  `file-history/`, dòng trong `history.jsonl`, mục trong `~/.claude.json`; không có gì khớp thì in lỗi và thoát 1; trước
  2.1.288 tên là `claude project purge`; không đụng `shell-snapshots/`, `backups/`, thư mục tạm.
- https://raw.githubusercontent.com/anthropics/claude-code/main/CHANGELOG.md (2.1.293 … 2.1.353)
- `claude purge --help` của bản 2.1.355 trên máy build: `[path]`, `--all`, `--dry-run`, `-i`, `-y`.

## Chưa kiểm được

- Lệnh dọn thật trên Windows: đường dẫn có khớp không (chữ hoa / thường, tên ngắn 8.3, hồ sơ đổi hướng), mã thoát, câu in ra.
- Khoá file thật của Windows (test chạy ở CI), junction, hai cửa sổ Revit thật.

## Giới hạn còn lại

- Xoá **một cuộc** giữa hai cửa sổ Revit vẫn sống lại (đợt 3).
- "Lưu thành" tên khác: lịch sử dưới tên cũ còn (thẻ đã nói). Xoá một cuộc cũng vậy.
- "Xoá một cuộc" và "Xoá của file này" không đụng bản Claude Code giữ (hết sau khoảng 30 ngày).
- Lệnh dọn không xoá `backups/`, `shell-snapshots/`, thư mục tạm của Claude Code; nhật ký `commands.log` không bị xoá.
- Cửa sổ kia đang chạy lượt trong lúc dọn: lệnh có thể báo chưa sạch, hoặc xoá luôn phiên đang chạy.
- Lần "Xoá toàn bộ" mà lịch sử còn sót: file chưa nạp trong phiên vẫn giữ mã phiên cũ; mở lại thì lượt đầu báo lỗi nối phiên
  một lần rồi chạy bình thường.
- Đang có đúng 100 dự án trở lên thì không kết luận "khách đã xoá".
- Lệnh dọn chỉ chạy khi `claude --version` thoát 0 và không có hậu tố; "không có gì" sau khi đã chat trong phiên là "chưa
  xoá hết". Các giới hạn tìm thêm ở lượt test: [`lich-su1-test.md`](lich-su1-test.md).
