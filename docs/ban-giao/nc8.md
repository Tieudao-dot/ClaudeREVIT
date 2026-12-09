# Bàn giao đợt N8: gợi ý câu lệnh mẫu, "Làm lại câu trước", đính kèm bảng Excel / CSV

- **Nhánh:** `rvt/nc8-goi-y-lam-lai-bang`, tách từ `origin/rvt/qltb-skill-admin-test` (`767e21f`; đã chứa
  `origin/rvt/quy-tac-lam-viec` `290e327`). Commit `92c20f3` lấy riêng `docs/nang-cap/ke-hoach.md` từ
  `origin/rvt/nang-cap-ke-hoach` (`7354b41`).
- **Theo:** mục "N8" của `docs/nang-cap/ke-hoach.md` (lượt 3, chạy song song với N7, N9), chủ dự án duyệt kế hoạch đợt
  nâng cấp 1.
- **Chưa chạy trên Revit thật.** Checklist thử tay: `docs/checklist-nc8.md`.

## Đã làm

### 1. Gợi ý câu lệnh mẫu

- Khung chat trống (chưa có tin nào của người dùng, ô nhập trống, không chạy, không khoá, không có bảng chờ chèn) thì hiện
  tối đa `MaxPromptSuggestions` câu mẫu ngay trên ô nhập. Bấm câu nào thì câu đó điền vào ô nhập, **không gửi**; con trỏ về
  ô nhập.
- Câu chọn theo tình trạng mô hình, **không gọi Claude**: add-in đọc (chỉ đọc) số trục, số tường và hai tầng thấp nhất của
  tài liệu đang mở (`src/AIchatREVIT.Addin/PromptHost.cs`), lúc đổi view, đóng tài liệu và sau mỗi thay đổi mô hình. Năm
  nhóm: chưa biết (lúc vừa mở), mô hình trống, có trục chưa có tường, có tường, không có tài liệu / family editor (không
  gợi ý). Tên tầng trong câu là tên tầng thật (`{0}`, `{1}`); chưa đọc được thì dùng `Level 1`, `Level 2`.
- Câu mẫu nằm ở `src/AIchatREVIT.Chat.Core/ChatTexts.GoiY.cs` (`PromptSuggestionsFor`).

### 2. Làm lại câu trước

- Nút "Làm lại câu trước" (hàng nút ngay trên ô nhập; sáng khi đã có câu của người dùng và không đang chạy) điền lại câu
  cuối của người dùng vào ô nhập. **Không tự gửi, không tự Ctrl+Z** (Đ10).
- Nếu lượt đó đã đổi mô hình thì hiện dòng nhắc "Lượt trước đã đổi mô hình N bước. Muốn bỏ thì bấm Ctrl+Z N lần trong
  Revit trước khi gửi lại." N đếm từ sự kiện `DocumentChanged` của Revit: chỉ tính Transaction có tên bắt đầu
  `AIchatREVIT: ` (mỗi lệnh ghi một bước), Committed / Redone cộng, Undone trừ; N là số ròng từ đầu lượt cuối. Người dùng
  đã Ctrl+Z hết thì không nhắc. Lịch sử nạp lại (không có lượt trong phiên này) thì không nhắc.
- Không dùng `PostableCommand.Undo` (lý do trong kế hoạch).

### 3. Đính kèm bảng (Đ6 phương án a)

- **Dán từ Excel:** dán vào ô nhập một khối chữ có tab, ít nhất 2 dòng, mọi dòng cùng số cột (≥ 2) thì đổi thành bảng
  Markdown ngay tại chỗ con trỏ, báo số dòng × cột. Chữ thường dán nguyên văn.
- **Nút "Đính kèm bảng":** hộp chọn file `.csv`, `.txt`, `.tsv`, `.xlsx` (`src/AIchatREVIT.Chat/WpfTablePicker.cs`); đọc ở
  luồng nền; hiện khung **xem trước** (bảng chữ đúng như sẽ gửi, kèm lưu ý) với hai nút "Chèn vào tin nhắn" / "Bỏ". Chèn
  thì bảng nối vào cuối ô nhập; người dùng vẫn sửa được trước khi bấm Gửi. Bảng đi **trong tin nhắn** (Claude Code chạy
  với `--tools ""`, không đọc được file).
- **CSV** (`Tables/DelimitedTableReader.cs`): theo RFC 4180 (ngoặc kép, xuống dòng trong ô); đoán dấu phân cách tab › `;` ›
  `,` từ 50 bản ghi đầu; UTF-8 có / không BOM, UTF-16 có BOM; byte không phải UTF-8 thì báo lưu lại bằng "CSV UTF-8";
  dấu thập phân phẩy kiểu Việt Nam (`6000,5`) đổi sang chấm khi dấu phân cách không phải dấu phẩy; chữ chuẩn hoá NFC, ký tự
  điều khiển thành dấu cách.
- **`.xlsx` tự viết** (`Tables/XlsxTableReader.cs`), không thêm thư viện, theo cách đọc an toàn của bộ chuyển `.docx` giai
  đoạn 5: giới hạn cỡ file trước khi mở, đếm byte giải nén thật (không tin cỡ khai trong zip), giới hạn số mục trong zip,
  bỏ tên mục lạ (`..`, đường tuyệt đối, `\`), `DtdProcessing.Prohibit`, `XmlResolver = null`; không mở liên kết ngoài,
  không chạy macro; chỉ trang **hiện** đầu tiên; chỉ giá trị (chuỗi chung, chuỗi trong ô, số, đúng / sai, lỗi, giá trị công
  thức đã tính sẵn; bỏ phần phiên âm). Lưu ý kèm bảng: chỉ trang đầu, ngày tháng hiện dạng số, ô gộp, có macro, có liên kết
  ngoài, công thức chưa có giá trị.
- **Giới hạn:** `MaxTableRows`, `MaxTableColumns`, `MaxTableCellChars`, `MaxTableFileBytes`, `MaxXlsxUncompressedBytes` và
  số mới `MaxTableMarkdownChars` (bảng chữ không quá 60 % độ dài tối đa một tin nhắn, bỏ dòng cuối và ghi lưu ý). Quá giới
  hạn thì cắt kèm lưu ý (dòng, cột, ô) hoặc báo lỗi (file, giải nén).
- Dòng đầu phần bảng giới thiệu nguồn ("Bảng đính kèm từ file “…” (N dòng × M cột):"); dòng đầu file là số thì add-in
  tự đặt tiêu đề "Cột 1…".
- Lỗi đọc bảng chỉ hiện ở dòng thông báo trên ô nhập (màu lỗi của theme), không gửi Claude, không lộ chữ của exception.

### File

| File | Nội dung |
| --- | --- |
| `src/AIchatREVIT.Chat.Core/Tables/PromptLimits.cs` | Mọi con số của đợt (khách gặp và kỹ thuật) |
| `src/AIchatREVIT.Chat.Core/Tables/TableData.cs` | Bảng đã đọc, gom và cắt theo giới hạn, ghi lưu ý |
| `src/AIchatREVIT.Chat.Core/Tables/DelimitedTableReader.cs` | Đọc CSV / TSV / chữ dán |
| `src/AIchatREVIT.Chat.Core/Tables/XlsxTableReader.cs` | Đọc `.xlsx` an toàn |
| `src/AIchatREVIT.Chat.Core/Tables/TableFileReader.cs` | Chọn bộ đọc theo đuôi file, giới hạn cỡ |
| `src/AIchatREVIT.Chat.Core/Tables/TableMarkdown.cs` | Bảng → chữ Markdown gửi Claude |
| `src/AIchatREVIT.Chat.Core/Mvvm/ITablePicker.cs` | Hộp chọn file (giao diện thay được trong test) |
| `src/AIchatREVIT.Chat.Core/Mvvm/IPromptModelInfo.cs` | Tình trạng mô hình cho gợi ý, bộ đếm bước Ctrl+Z (`PromptModelTracker`) |
| `src/AIchatREVIT.Chat.Core/ChatTexts.GoiY.cs` | Mọi chữ của đợt |
| `src/AIchatREVIT.Chat.Core/ViewModels/ChatViewModel.GoiY.cs` | Phần view model của đợt |
| `src/AIchatREVIT.Chat/Views/PromptBar.xaml(.cs)` | Control: gợi ý, xem trước bảng, dòng thông báo, hai nút; bắt dán bảng |
| `src/AIchatREVIT.Chat/WpfTablePicker.cs` | Hộp chọn file của Windows |
| `src/AIchatREVIT.Addin/PromptHost.cs` | Đọc tình trạng mô hình và đếm bước Ctrl+Z từ sự kiện Revit (chỉ đọc) |
| `tests/AIchatREVIT.Tests/Chat/Tables/*` | Test đọc bảng, view model, test tĩnh; `XlsxSample.cs` dựng `.xlsx` lúc chạy |
| `tests/AIchatREVIT.Tests/NghiemThu/Nc8Tests.cs` | Nghiệm thu qua đường thật |
| `docs/checklist-nc8.md` | Checklist thử tay |

`PromptHost.cs` và `IPromptModelInfo.cs` không có trong danh sách file của kế hoạch: cần để đọc tình trạng mô hình (gợi ý)
và đếm bước Ctrl+Z mà không sửa `SafetyServices.cs` hay nhật ký lệnh (file của giai đoạn 4 và quản lý thiết bị).

## File dùng chung đã sửa (tối thiểu)

| File | Thay đổi | Ghi chú gộp G3 |
| --- | --- | --- |
| `src/AIchatREVIT.Chat.Core/ChatTexts.cs` | `public static class ChatTexts` → `public static partial class ChatTexts` | N7 đổi y hệt: lấy một bản |
| `src/AIchatREVIT.Chat.Core/ViewModels/ChatViewModel.cs` | Khai báo thành `public sealed partial class ChatViewModel`; một dòng cuối hàm dựng, ngay sau `_accountText = …;`: `InitGoiY(); // đợt N8 …` | Khai báo: lấy một bản. Dòng `InitGoiY()` có thể chồng với dòng khởi tạo của N7 ở cùng chỗ: giữ cả hai |
| `src/AIchatREVIT.Chat/Views/ChatPane.xaml` | Một dòng trong `DockPanel` của hàng ô nhập, trước `InputLockLabel`: `<views:PromptBar DockPanel.Dock="Top" x:Name="PromptTools" />` | N7 thêm dòng ở thanh trên cùng: không cùng chỗ |
| `src/AIchatREVIT.Addin/ChatPaneHost.cs` | **Hai dòng** (kế hoạch ghi một): `PromptHost.Register(application);` trong `Register`, và `PromptHost.Attach(viewModel);` ngay sau dòng `AttachDevice` | Đăng ký sự kiện Revit cần `UIControlledApplication`, chỉ có trong `Register`. Dòng `Attach` có thể chồng với dòng nối của N7 cạnh `AttachDevice`: giữ cả hai |

Không sửa: theme (`RevitTheme.cs`; chỉ dùng khoá có sẵn), `README.md`, `docs/tong-quan.md`, `CLAUDE.md`,
`docs/ban-giao/chuoi-cloud.md`, `build.ps1`, CI, `src/AIchatREVIT.Device/`, `server/`. Không thêm gói NuGet, không thêm
P/Invoke, không thêm chỗ gọi `Process.Start`.

## Con số chờ chủ dự án duyệt

Mọi số ở `src/AIchatREVIT.Chat.Core/Tables/PromptLimits.cs`.

| Số kế hoạch | Giá trị | Tên | Khách thấy gì | Lý do |
| --- | --- | --- | --- | --- |
| 37 | 6 | `MaxPromptSuggestions` | Tối đa 6 câu gợi ý | Kế hoạch đề xuất |
| 38 | 500 | `MaxTableRows` | Bảng tối đa 500 dòng dữ liệu, dòng sau bị bỏ kèm lưu ý | Kế hoạch đề xuất |
| 39 | 20 | `MaxTableColumns` | Tối đa 20 cột | Kế hoạch đề xuất |
| 40 | 200 ký tự | `MaxTableCellChars` | Ô dài hơn bị cắt, có dấu … | Kế hoạch đề xuất |
| 41 | 5 MB / 20 MB | `MaxTableFileBytes` / `MaxXlsxUncompressedBytes` | File bảng tối đa 5 MB; `.xlsx` giải nén tối đa 20 MB | Kế hoạch đề xuất |
| mới | 60 000 ký tự (60 % của `ClaudeCodeLimits.MaxPromptLength`) | `MaxTableMarkdownChars` | Bảng chữ dài hơn bị bỏ dòng cuối, kèm lưu ý | 500 dòng × 20 cột × 200 ký tự vượt xa độ dài tối đa một tin; chừa 40 % cho lời dặn của khách. Tính từ số có sẵn, không viết số riêng |
| trong câu mẫu | 5 × 4 trục, bước 6 m; tường 12 × 8 m, cao 3 m; tầng mới cao hơn 3 200 mm; tường cao 3,3 m | `ChatTexts.GoiY.cs` | Số ví dụ trong câu gợi ý (khách sửa được trước khi gửi) | Kích thước nhà phố thường gặp; câu chỉ điền vào ô, không gửi |

Số kỹ thuật (khách không thấy, không cần duyệt): `MaxXlsxEntries` = 1 000 mục zip; `ReadBufferBytes` = 81 920;
`DelimiterSampleRecords` = 50 bản ghi để đoán dấu phân cách; cột `.xlsx` xa hơn `MaxTableColumns × 4` bị bỏ khi đọc; tham
chiếu cột quá 3 chữ cái coi là hỏng; `MaxCharactersFromEntities` = 1 024.

## Lời văn chờ duyệt

Mọi câu ở `src/AIchatREVIT.Chat.Core/ChatTexts.GoiY.cs`.

### Câu gợi ý (`{0}` = tầng thấp nhất, `{1}` = tầng thứ hai)

| Câu | Hiện khi |
| --- | --- |
| Đọc thông tin mô hình và liệt kê các tầng kèm cao độ. | Chưa biết, Mô hình trống |
| Tạo lưới trục 5 × 4, bước 6 m; trục dọc đặt tên 1, 2, 3…, trục ngang A, B, C… | Chưa biết, Mô hình trống |
| Vẽ tường bao hình chữ nhật 12 × 8 m ở {0}, cao 3 m. | Chưa biết, Mô hình trống |
| Đặt cột tại mọi giao điểm lưới trục, từ {0} lên {1}. | Chưa biết, Có trục chưa có tường |
| Đặt cột ở {0} theo bảng toạ độ (mm) đính kèm bên dưới: | Mọi nhóm có gợi ý |
| Liệt kê các phần tử đang chọn kèm loại của chúng. | Chưa biết |
| Tạo thêm một tầng cao hơn {1} 3 200 mm. | Mô hình trống |
| Vẽ tường theo các trục biên ở {0}, cao 3 m. | Có trục chưa có tường |
| Liệt kê các trục kèm toạ độ đầu và cuối. | Có trục chưa có tường |
| Vẽ sàn theo đường bao các trục biên ở {0}. | Có trục chưa có tường |
| Vẽ sàn theo đường bao tường ở {0}. | Có tường |
| Thêm một cửa đi vào giữa bức tường dài nhất ở {0}. | Có tường |
| Liệt kê các tường ở {0} kèm chiều dài và loại tường. | Có tường |
| Sao chép các phần tử đang chọn lên {1}. | Có tường |
| Đổi chiều cao các tường đang chọn thành 3,3 m. | Có tường |

### Chữ giao diện, thông báo, lỗi

| Khoá | Chữ |
| --- | --- |
| `PromptSuggestionsHeader` | Gợi ý câu lệnh |
| `PromptSuggestionsHint` | Bấm một câu để điền vào ô nhập, sửa nếu cần rồi bấm Gửi. |
| `PromptSuggestionToolTip` | Điền câu này vào ô nhập (chưa gửi). |
| `RedoLast` | Làm lại câu trước |
| `RedoLastToolTip` | Điền lại câu cuối của bạn vào ô nhập để sửa rồi gửi lại. Không tự gửi, không tự hoàn tác. |
| `RedoUndoHint` | Lượt trước đã đổi mô hình N bước. Muốn bỏ thì bấm Ctrl+Z N lần trong Revit trước khi gửi lại. (lời của kế hoạch) |
| `AttachTable` | Đính kèm bảng |
| `AttachTableToolTip` | Chọn file .csv, .txt hoặc .xlsx (Excel). Bảng được đổi thành chữ để bạn xem trước, rồi mới chèn vào tin nhắn. Excel chỉ đọc trang đầu, chỉ lấy giá trị. |
| `TablePickerTitle` / `TableFileFilter` | Chọn bảng đính kèm / Bảng (*.csv;*.txt;*.tsv;*.xlsx) |
| `TableReading` | Đang đọc bảng… |
| `TableInsert` / `TableInsertToolTip` | Chèn vào tin nhắn / Chèn bảng này vào ô nhập. Chưa gửi: bạn vẫn sửa được trước khi bấm Gửi. |
| `TableDiscard` / `TableDiscardToolTip` | Bỏ / Không chèn bảng này. |
| `TableInserted` | Đã chèn bảng vào ô nhập. Xem lại rồi bấm Gửi. |
| `TablePreviewName` | Xem trước bảng (tên cho trình đọc màn hình) |
| `TablePreviewTitle` | Xem trước bảng “tên file”: N dòng × M cột |
| `TablePasted` | Đã đổi bảng dán từ Excel thành bảng chữ: N dòng × M cột. Xem lại trong ô nhập trước khi gửi. |
| `TableIntro` (Claude cũng đọc) | Bảng đính kèm từ file “tên file” (N dòng × M cột): / Bảng dán từ Excel (N dòng × M cột): |
| `TableNotePrefix` | Lưu ý: |
| `TableColumnName` | Cột N |
| `TableEmpty` | Bảng không có dữ liệu. |
| `TableNotText` | File không phải bảng dạng chữ (CSV). Nếu là file Excel thì chọn đúng file .xlsx. |
| `TableNotUtf8` | File CSV không lưu bằng UTF-8 nên dấu tiếng Việt sẽ sai. Trong Excel chọn File › Save As › “CSV UTF-8 (Comma delimited)” rồi đính kèm lại. |
| `TableXlsxDamaged` | Không đọc được file Excel: file hỏng, có mật khẩu, hoặc không phải .xlsx. |
| `TableXlsxTooBigUnpacked` | File Excel giải nén ra quá lớn (tối đa 20 MB): hãy chép phần bảng cần dùng sang một file mới rồi đính kèm. |
| `TableCannotOpen` | Không mở được file: file đang bị chương trình khác khoá, đã bị xoá, hoặc bạn không có quyền đọc. |
| `TableUnexpected` | Không đọc được bảng (lỗi không mong muốn): + tên loại lỗi |
| `TableFileTooLarge` | File quá lớn: tối đa 5 MB. |
| `TableUnsupportedFormat` | Định dạng Excel cũ (.xls) chưa đọc được: mở bằng Excel rồi lưu thành .xlsx hoặc CSV UTF-8. / Chưa đọc được file .x: chỉ nhận .csv, .txt, .tsv, .xlsx. |
| `TableNoteDecimalComma` | Số có dấu phẩy thập phân (6000,5) đã đổi sang dấu chấm (6000.5). |
| `TableNoteMacro` | File có macro: add-in không chạy macro, chỉ đọc giá trị. |
| `TableNoteExternalLinks` | File có liên kết tới file khác: add-in không mở, chỉ lấy giá trị đã lưu sẵn. |
| `TableNoteDatesAsNumbers` | Ô ngày tháng hiện dạng số như Excel lưu (số ngày tính từ năm 1900). |
| `TableNoteMergedCells` | Có ô gộp: giá trị chỉ nằm ở ô đầu của vùng gộp. |
| `TableNoteFormulaWithoutValue` | Có ô công thức chưa có giá trị tính sẵn trong file (để trống): mở file bằng Excel, lưu lại rồi đính kèm lại. |
| `TableNoteFirstSheetOnly` | Chỉ đọc trang đầu “tên trang” (file có N trang). |
| `TableNoteRowsDropped` | Chỉ lấy 500 dòng đầu; đã bỏ N dòng sau. |
| `TableNoteColumnsDropped` | Chỉ lấy 20 cột đầu; đã bỏ các cột bên phải. |
| `TableNoteCellsCut` | Ô dài hơn 200 ký tự đã bị cắt (có dấu …). |
| `TableNoteTooLongForMessage` | Bảng quá dài cho một tin nhắn: đã bỏ N dòng cuối. |

Chữ khung chat có sẵn gọi người dùng là "bạn"; chữ mới theo cách đó.

## Quyết định tự chọn

1. **Nút "Làm lại câu trước" nằm ở hàng nút ngay trên ô nhập**, không gắn vào câu trả lời cuối như kế hoạch tả: gắn vào
   câu trả lời phải sửa mẫu tin nhắn trong `ChatPane.xaml` (nhiều dòng, dễ chồng với N7). Cùng tác dụng; đổi được.
2. **Đếm bước Ctrl+Z bằng sự kiện `DocumentChanged` của Revit** (tên Transaction có tiền tố `AIchatREVIT: `, số ròng: hoàn
   tác thì trừ), không đọc nhật ký lệnh: nhật ký không biết người dùng đã Ctrl+Z hay chưa, và đọc nó phải sửa
   `SafetyServices.cs`. Sự kiện chỉ để đọc tên, không ghi gì vào mô hình. Đã đối chiếu `DocumentChangedEventArgs.GetTransactionNames`,
   `Operation` (`UndoOperation`), `ViewActivated`, `DocumentClosing`, `ApplicationClosing` trong tài liệu API kèm gói Revit
   2024 và 2027.
3. **CSV chỉ nhận UTF-8 (có / không BOM) và UTF-16 có BOM**; byte khác báo lưu lại bằng "CSV UTF-8" thay vì đoán bảng mã
   (đoán sai thì toạ độ / tên trục sai mà khách không thấy).
4. **Đổi dấu phẩy thập phân chỉ khi ô đúng dạng `số,số` và dấu phân cách là `;` hoặc tab** (Excel tiếng Việt lưu CSV
   bằng `;`). Với dấu phân cách `,` không đổi gì. Ô `1.234,5` (có cả chấm nghìn) giữ nguyên.
5. **`.xlsx` chỉ đọc trang hiện đầu tiên** (bỏ trang ẩn), đúng trang khách thấy khi mở file.
6. **Dòng đầu toàn số thì tự đặt tiêu đề "Cột 1, Cột 2…"**, để dòng số đầu tiên không bị coi là tiêu đề.
7. **Không thêm khoá theme**: dùng lại `CR.TextButton`, `CR.CodeFont`, `CR.TextError`, `CR.SkillListMaxHeight`… để không
   sửa `RevitTheme.cs` (file dùng chung với N7).
8. **Bắt dán bảng ở `DockPanel` cha của ô nhập** (PromptBar đăng ký `DataObject.AddPastingHandler` lên phần tử cha khi nạp,
   chỉ xử lý TextBox gắn `InputText`), để không sửa `ChatPane.xaml.cs`.
9. **Không gợi ý khi không có tài liệu hoặc đang ở family editor**: các câu mẫu đều vẽ trong dự án.
10. **Gợi ý cũng ẩn khi có bảng đang chờ chèn**, để khung xem trước không bị đẩy xuống.
11. **Nút "Đính kèm bảng" vẫn bấm được khi Claude đang chạy** (chỉ mờ khi ô nhập bị khoá hoặc đang đọc một bảng): bảng
    chỉ vào khung xem trước rồi ô nhập, không gửi; khách soạn sẵn tin kế tiếp được như khi gõ tay.

## Kết quả build và test (máy cloud Linux, .NET SDK 10.0.405)

- Build add-in bốn đời (`-p:RevitVersion=2024|2025|2026|2027 -p:EnableWindowsTargeting=true`): đạt, 0 cảnh báo.
- `dotnet build tests/AIchatREVIT.Tests -c Release -p:AllTestFrameworks=true -p:EnableWindowsTargeting=true`: đạt, 0 cảnh
  báo (net48, net8.0, net10.0 biên dịch được).
- `dotnet test tests/AIchatREVIT.Tests -c Release` (net10.0): **1315/1315** đạt (trước đợt 1259; thêm 56 ca của N8: 13 hàm
  CSV, 14 hàm `.xlsx`, 12 hàm view model, 4 hàm tĩnh, 2 nghiệm thu; vài hàm là `Theory`).
- Test đáng chú ý:
  - `XlsxTableTests`: zip bom (đếm byte giải nén thật), DTD / XXE bị chặn, tên mục lạ, quan hệ ngoài, trang ẩn, phiên âm,
    ô thưa, quá dòng / cột / ô dài, file rỗng / không phải zip / quá cỡ.
  - `PromptToolsViewModelTests`: gợi ý chỉ hiện khi trống; làm lại điền đúng câu, không gửi (đếm số lần backend nhận tin);
    câu nhắc Ctrl+Z đúng số bước (3, sau một Ctrl+Z còn 2, hết thì không nhắc).
  - `PromptToolsStaticTests`: bộ đọc bảng không mở tiến trình, mạng, không ghi file, cấm DTD; `PromptHost` chỉ đọc, đăng
    ký / huỷ đủ bốn sự kiện; view model không gọi gửi / hoàn tác.
  - `NghiemThu/Nc8Tests.cs` (đường thật: khung chat, `ClaudeCodeBackend`, Claude giả, MCP HTTP có Bearer, cổng an toàn,
    Revit giả): đính kèm CSV `;` dấu phẩy thập phân, 12 dòng toạ độ, xem trước, chèn, gửi; Claude giả gọi `list_types` rồi
    `place_columns` (nhánh này chưa có lệnh của N0–N3) và 12 cột nằm đúng toạ độ; làm lại câu trước điền đúng câu, nhắc
    Ctrl+Z 1 bước; Ctrl+Z trong Revit giả thì hết nhắc. Ca thứ hai: dán bảng từ Excel, Claude nhận đúng bảng.
- CI: xem mục "CI" cuối file.

## Chưa kiểm được

- Chưa chạy trên Revit thật: sự kiện `DocumentChanged` / `ViewActivated` thật, số bước Ctrl+Z thật, tên tầng thật.
- WPF không chạy trên Linux: dán từ Excel thật (`DataObject.AddPastingHandler`), hộp chọn file của Windows, bố cục
  PromptBar sáng / tối chỉ kiểm biên dịch và test tĩnh. Bước ảnh giao diện của CI chưa có PromptBar với dữ liệu mẫu (xem
  việc cho bước test).
- File `.xlsx` do Excel thật lưu (test dùng file dựng lúc chạy theo chuẩn OOXML), file có mật khẩu, file `.xlsx` của
  LibreOffice / Google Sheets.

## Việc cho bước gộp G3

- Chỗ chồng với N7: dòng `partial` của `ChatViewModel` / `ChatTexts` (giống nhau); dòng khởi tạo cuối hàm dựng
  `ChatViewModel` (giữ cả `InitGoiY()` và dòng của N7); hai dòng trong `ChatPaneHost.cs` cạnh `AttachDevice` / trong
  `Register` (giữ cả hai đợt); `ChatPane.xaml` khác chỗ.
- Khi có lịch sử chat N7: kiểm "Làm lại câu trước" lấy câu cuối từ lịch sử nạp lại (đã có test cho tin nạp lại, không
  nhắc Ctrl+Z) và gợi ý không hiện khi lịch sử có tin.
- Đề xuất ghi vào file dùng chung (đợt này không sửa):
  - `CLAUDE.md`, khối "Cấu trúc": dòng `src/AIchatREVIT.Chat.Core/Tables/` (đọc bảng CSV / `.xlsx` tự viết); mục "Build và
    test": "Đợt N8: con số ở `Chat.Core/Tables/PromptLimits.cs`, chữ ở `ChatTexts.GoiY.cs`; bộ đọc `.xlsx` không thêm thư
    viện, cấm DTD (`PromptToolsStaticTests`); Revit chỉ đọc qua `Addin/PromptHost.cs`".
  - `README.md`, `docs/tong-quan.md`: một dòng cho ba tính năng.
  - `build.ps1`: chép `docs/checklist-nc8.md` thành `out/HUONG-DAN-THU-NC8.md` (cùng kiểu `HUONG-DAN-THU-QLTB.md`), và
    `KiemLaiGd7Tests` / `BuildLayoutTests` nếu cần.

## Việc cho bước test N8

- Rà `XlsxTableReader` với file `.xlsx` lạ hơn: `sharedStrings` có `r` lồng sâu, ô kiểu `d` (ngày ISO), trang `chartsheet`
  đứng đầu, `workbook.xml.rels` trỏ đường tuyệt đối (`/xl/worksheets/…`), zip có mục trùng tên.
- Thử phá dán: bảng có ô chứa `|` hoặc xuống dòng, bảng rất rộng (nhiều tab), chữ có tab nhưng không cùng số cột.
- Kiểm ngưỡng `MaxTableMarkdownChars` với bảng 500 × 20 ô 200 ký tự (ghép thêm lời dặn của khách không vượt
  `ClaudeCodeLimits.MaxPromptLength`).
- Thêm PromptBar (gợi ý, xem trước bảng, dòng nhắc Ctrl+Z) vào `tests/AIchatREVIT.UiSnapshot` để chủ dự án xem ảnh.
- Đếm bước: Transaction của add-in khác (tên không có tiền tố) và nhóm Transaction (`TransactionGroup`) không làm sai số.

## CI

Lần chạy `48394411188` trên commit mã `efe9f93` (job `148626747028`): **xanh**, mọi bước đạt, không phải sửa theo CI (0/3
lượt). Đọc từ log bằng `gh api`:

- test: `Total tests: 1315`, `Passed: 1315` ở cả ba nền (net48, net8.0, net10.0);
- `RESULT: all checks passed.` (build bốn đời, kiểm file cấm, kiểm `out/`, đóng gói bộ cài);
- thử cài / cài đè / gỡ / cài lại: đạt; thử PDF Skill vẽ: đạt;
- ảnh giao diện: `UI snapshot exit=0 images=32` (PromptBar chưa có dữ liệu mẫu riêng trong ảnh, xem việc cho bước test).

Commit này chỉ sửa bàn giao (đường `docs/**` CI bỏ qua).
