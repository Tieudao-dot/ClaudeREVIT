# Vẽ shop: chặn lệnh ghi khi khách đổi file

Nhánh `rvt/ve-shop-doi-file`, tách từ `rvt/ve-shop` @ `0202a40`. Chủ dự án dặn 24/12/2026: "sửa trong nhánh vẽ shop". Chưa chạy trên Revit thật.

## Lỗi và cách sửa

Lỗi có sẵn: lệnh ghi của lõi chạy vào tài liệu đang mở LÚC REVIT CHẠY lệnh, nên khách đổi sang file khác trong lúc lệnh chờ thì file kia bị ghi.
Chỉ lệnh của gói shop được chặn (`ToolService.PackFileStamp`).

- `IRevitBackend` thêm `DocumentKey` (tài liệu sẽ bị ghi) và `ActiveDocumentKey` (tài liệu khách đang xem, hỏi Revit ngay lúc gọi). Mã là
  `Document.GetHashCode()`, không phải đường dẫn hay tên, nên lưu lần đầu / "Lưu thành" không đổi, hai file chưa lưu hay cùng tên vẫn khác.
- `Tools.Core/DocumentGuard.cs` là chỗ so duy nhất. Kiểm ở ba lúc: khi Revit bắt đầu chạy lệnh ghi (`ToolService`), trước khi hỏi khách và ngay
  trước khi ghi (`ToolContext.Write`). Nhờ vậy gồm cả lệnh xuất, đổi file lúc thẻ xác nhận đang mở, giữa lượt chạy thử và lượt thật của
  `run_steps`, và từng bước của `run_steps` (lỗi ở giữa thì hoàn tác cả nhóm).
- Lúc lệnh tới, add-in đưa mã file khách đang xem (`ToolService.ActiveDocumentKey`, `McpHost.ActiveDocumentTracker` theo `ViewActivated`, khớp lại
  mỗi lượt ExternalEvent). Không biết mã (null) thì vẫn đòi tài liệu sẽ ghi là tài liệu đang xem.
- Bị chặn: lỗi trả cho trợ lý, mô hình không đổi, nhật ký ghi "từ chối". Lệnh chỉ đọc giữ nguyên. Lệnh mới đi qua `ToolContext.Write` được chặn sẵn.
- Phần kiểm của gói (`PackFileStamp`) giữ nguyên.

## Cách test

`tests/AIchatREVIT.Tests/Tools/DoiFile/SwitchedFileTests.cs` (11 bài, hai Revit giả là hai file): mọi mẫu `WriteToolSamples`, thẻ xác nhận, `run_steps`
(giữa chạy thử và thật, và thẻ xoá giữa chừng), lượt ExternalEvent dùng tài liệu cũ, lưu lần đầu, đọc. Trước khi có chốt, các bài chặn đỏ (lệnh ghi
vào file kia). Build bốn đời 0 lỗi 0 cảnh báo; toàn bộ test GREEN (`test-shards.sh`).

## Quyết định tự chọn

| # | Chọn | Vì sao |
| --- | --- | --- |
| 1 | So mã tài liệu của Revit, không dùng `ProjectSession.FileStamp` | dấu đó đổi khi lưu lần đầu / Lưu thành (chặn oan) và đứng yên ở `\|` khi lớp dự án hay lịch sử không dựng được (không chặn) |
| 2 | Đổi sang file khác rồi đổi về trước khi Revit chạy lệnh: cho chạy | file đang xem đúng là file lúc lệnh tới |
| 3 | Đổi file lúc thẻ đang mở rồi bấm đồng ý: từ chối, dù lệnh đã gắn tài liệu cũ | yêu cầu "kiểm lại ngay trước khi ghi"; khách không thấy file bị ghi |
| 4 | Dùng lại câu lỗi của gói | một câu cho cả hai chỗ |

## Câu chữ chờ chủ dự án duyệt

| Câu | Ở đâu | Ai thấy |
| --- | --- | --- |
| "The user switched to another Revit file while this command was waiting. Nothing was changed. Ask the user which file to work on, then retry." | `DocumentGuard.SwitchedFile` | trợ lý (nói lại cho bạn bằng tiếng Việt); nhật ký lệnh |

## Khảo sát: đổi file sau khi gửi tin, trước khi trợ lý gọi lệnh (đã làm, xem `ve-shop-hoi-file.md`)

Chủ dự án chốt phương án 1 ("Thêm thẻ hỏi", 24/12/2026). Phần dưới là bản khảo sát lúc chưa làm.

Mã lấy lúc lệnh tới nên trường hợp này không bị chặn. Lấy mã lúc bắt đầu lượt chat (cùng chỗ cổng an toàn bắt đầu lượt) thì chặn được, nhưng chặn
cứng sẽ oan khi khách cố ý đổi file giữa lượt (trợ lý bảo "bạn mở file B rồi trả lời mình"; khách gõ "vẽ sang file B" rồi mới đổi). Phương án:

1. Thẻ hỏi một lần trong khung chat: "Bạn đã đổi sang file «B» sau khi gửi tin. Ghi vào file này?" Đồng ý thì mã của lượt đổi theo. Rõ nhất, thêm
   một thẻ và câu chữ phải duyệt. Đề xuất.
2. Từ chối lệnh ghi đầu tiên sau khi đổi, dặn trợ lý hỏi lại bằng `ask_user`, lần sau cho qua. Rẻ hơn, nhưng dựa vào việc trợ lý có hỏi.
3. Giữ như hiện nay.

## Giới hạn đã biết, chưa kiểm được

- Chưa thử trên Revit thật: `Document.GetHashCode()` giữ nguyên sau Lưu / Lưu thành (lịch sử và Hoàn tác đang dựa vào cùng điều này); `ViewActivated`
  và `ActiveUIDocument` khi đổi thẻ file lúc thẻ xác nhận đang mở.
- Đóng file rồi mở file khác mà Revit cấp lại đúng mã đó thì không phân biệt được (chưa thấy, hiếm).
- Lệnh của gói vẫn theo `PackFileStamp`: lưu / Lưu thành đúng lúc lệnh gói đang chờ thì bị từ chối (hành vi B2, việc vào dự án của file có thể đổi).
- Bị từ chối sau khi qua cổng an toàn thì số đếm của lượt (ngưỡng cộng dồn, số lần xuất) vẫn tính lần đó: chỉ làm cổng chặt hơn.

## Tiến độ

Xong. Agent kế: thêm `DocumentKey`, `ActiveDocumentKey` cho mọi `IRevitBackend` mới.
