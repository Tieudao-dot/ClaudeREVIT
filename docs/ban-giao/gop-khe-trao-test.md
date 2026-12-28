# Test độc lập: giữ file / thư mục khi nạp family và khi xuất

Nhánh `rvt/tmda-gop-khe-trao-test`, xuất phát `3efbc2c` (thay đổi được test: `8c7d63b..3efbc2c`). Máy Linux: **mọi hành
vi Windows chưa chạy**. Vào bản 26.12.6 (xem cuối file).

## Lỗi tìm được và đã sửa

| # | Lỗi | Mức | Sửa |
|---|---|---|---|
| 1 | `BY_HANDLE_FILE_INFORMATION` khai thời gian bằng `long` không `Pack`: lệch 4 byte, "số tên" đọc nhầm thành `nFileIndexHigh`. Trên Windows gần như mọi file Revit xuất bị coi là hardlink và bị từ chối | Cao | `Pack = 4`; test kiểm offset / cỡ 52 byte (chạy mọi máy), test file thường và hardlink thật (Windows) |
| 2 | Gốc thư viện không có vị trí mong đợi; tay cầm đi theo lối tắt, nên tráo gốc thành junction đúng lúc mở rồi trả lại thì giữ nhầm thư mục ngoài (Excel / liệt kê có thể ra ngoài) | Vừa | Mục không được là lối tắt nay mở bằng `FILE_FLAG_OPEN_REPARSE_POINT` và hỏi thuộc tính trên chính tay cầm |
| 3 | Thư mục thư viện rỗng đang giữ vẫn đổi thành junction tại chỗ được, liệt kê ra tên file ngoài | Thấp | Kiểm lại sau khi liệt kê, thành lối tắt thì bỏ kết quả (kẻ đổi đi đổi lại rất nhanh vẫn có thể lọt tên) |
| 4 | Hai phiên Revit trùng thư mục xuất: file giữ chỗ của phiên kia có thể bị liệt kê là "file đã xuất" | Thấp | Bỏ tên `~8hex.tmp` khỏi danh sách |
| 5 | Hardlink đặt sẵn trong thư mục xuất không bị chặn trước khi Revit ghi | Thấp | `CheckBeforeWrite` từ chối file có nhiều tên |
| 6 | Excel: thư mục chưa có thì mở thẳng theo đường dẫn, không kiểm | Thấp | Báo không có thư mục |
| 7 | `ExportHold`: lỗi lạ khi tạo file giữ chỗ để lại tay cầm; `Dispose` hai lần làm sai `_current` | Thấp | Sửa |
| 8 | Test: `Assert.Equal` đường dẫn sẽ đỏ trên CI có `TEMP` kiểu `RUNNER~1`; luồng tráo đứng chờ 10 giây mỗi lần lệnh tạo lại thư mục (Windows không đổi tên đè) | Test | Sửa test |

Test thêm: `Tools/Pin/PinWindowsTests.cs` và một bài tráo chính thư mục gốc thư viện trong `PinRaceTests`. Không bài cũ
nào bị xoá, tắt hay nới.

## Số đo

- Build Release bốn đời 2024–2027: 0 lỗi, 0 cảnh báo. Test biên dịch ba nền: 0 lỗi. `dotnet test` net10.0: 5383/5383 (trước bước test: 5356).
- Tìm family, 4096 file trong 584 thư mục (Linux, 7 lượt, bỏ lượt đầu): trước khoảng 19–24 ms, sau khoảng 26–34 ms (một
  lượt 100 ms). Linux không dùng tay cầm thư mục nên **không nói được gì về Windows**; ở đó mỗi thư mục thêm một lần mở,
  hai lần hỏi: cần đo trên máy thật.
- Thử lại 300 ms: chỉ khi không giữ được; nạp một family hỏng ba lần giữ thì tối đa khoảng 0,9 giây trên luồng Revit.
  Lúc tìm, chỉ gốc thư viện được thử lại (mỗi gốc tối đa 0,3 giây).

## Cấy lỗi

| Cấy | Linux đỏ? | Bài Windows phải bắt |
|---|---|---|
| Bỏ rollback family | Đỏ | `SwappedExactlyWhileRevitWorks` (đòi không tráo được) |
| Bỏ kiểm sau xuất | Đỏ | `AnOrdinaryExportedFile_HasOneName_AndAHardlinkIsRefused` |
| Bỏ so vị trí thật | Đỏ (bài mới `AParentSwappedUnderAPin`) | đua tráo (xác suất) |
| Bỏ kiểm vị trí file Excel mới | Đỏ (bài mới `AnExportFolderSwappedBeforeExcel`) | đua tráo (xác suất) |
| `Holding = false` | Xanh | `WhileAFileIsHeld`, `WhileAFolderIsHeld`, `AFileSomeoneIsWriting`, `SwappedExactly`, đua nạp family |
| Chia sẻ có Delete | Xanh | `WhileAFileIsHeld` |
| Bỏ file giữ chỗ | Xanh | `WhileAFolderIsHeld`, `TheHeldExportFolder_CannotBeTurnedIntoAJunctionInPlace` |
| Bỏ kiểm lối tắt sau khi giữ | Xanh | **Không bài nào**: với file / thư mục con, hỏi thuộc tính trên tay cầm đã làm việc đó; giữ làm lớp thừa |

`Holding = false` biên dịch được, chức năng trên Linux chạy như cũ.

## Đối chiếu tài liệu

Nguồn: mã nguồn tài liệu Microsoft (`MicrosoftDocs/sdk-api`: `BY_HANDLE_FILE_INFORMATION`, `CreateFileW`,
`GetFinalPathNameByHandleW`; `learn.microsoft.com` bị mạng chặn) và `dotnet/runtime` `PathHelper.Windows.cs`
(`GetFullPath` đổi tên ngắn có `~` thành tên dài, nên gốc / con kiểu 8.3 không bị từ chối nhầm). Cờ, chữ ký, `bool`,
`GetLastWin32Error`, bộ đệm, tiền tố `\\?\` và `\\?\UNC\`: không thấy sai thêm. Việc `FILE_TRAVERSE` được tính là quyền
"đọc" khi kiểm chia sẻ là hiểu biết về nhân Windows, tài liệu đã tải không nói: bài quyền liệt kê trên CI trả lời.

Ghi chú: tên ngắn **không có `~`** (đặt tay bằng `fsutil`) sẽ bị từ chối; rất hiếm, từ chối là hướng an toàn.

## Đổi hành vi cần biết

- `.rfa` đang được chương trình khác mở để ghi nay bị từ chối, kể cả nếu đó là chính Revit (family editor). Chưa biết
  Revit giữ quyền gì: trước thay đổi này nạp theo đường dẫn, không kiểm chia sẻ.
- Nếu `BasicFileInfo.Extract` hay `LoadFamily` của Revit đòi độc quyền thì **mọi** lần nạp hỏng: thử dòng 1 của
  checklist trước.

## Chờ CI Windows

Offset struct đã kiểm ở mọi máy; còn lại: khoá thật (đổi tên / xoá / thay đều thất bại, đọc lại được), hardlink thật,
tên 8.3, ổ `subst`, thư mục cấm liệt kê, junction tại chỗ, đua tráo 0 lọt, net48. Bài tự thoát in "CHƯA KIỂM": đọc
nhật ký, đừng chỉ nhìn màu xanh.

## Chờ Revit thật

`LoadFamily` / `BasicFileInfo` / bốn trình xuất khi đang giữ; family editor; OneDrive (kể cả xuất nhiều sheet); ổ mạng
gán chữ (không có bài nào, chỉ suy luận: vị trí thật là `\\máy\…`, đưa Revit đường theo chữ ổ); thời gian quét thư viện
lớn; đường dẫn hơn 260 ký tự trên Revit 2024 (net48); nút "Thư mục xuất".

## Còn hở (không sửa)

Như mục "Còn hở" của `gop-khe-trao.md`: lối tắt / hardlink đặt đúng tên file trong lúc Revit đang xuất chỉ phát hiện sau,
file bên ngoài đã bị ghi. Linux không bảo đảm gì.

## Sau CI Windows đầu tiên (lần chạy 51225759145)

Đỏ một bài, chỉ trên net48: `ShortNames_AndOtherLetterCase_AreNotRefused`, `PinChain.CreateFolders(gốc viết tên ngắn,
gốc\Xuat\lan)` báo "outside the allowed folder". net8.0 và net10.0 đạt. Các cặp đường dẫn đã có trong cùng bài đạt, nên
chỗ lệch là đích chưa có.

- **Suy ra, chưa chứng minh bằng mã nguồn:** trên net48, `GetFullPath` đổi tên ngắn của đường đã có nhưng không của
  đường có hai cấp chưa có. `dotnet/runtime` (`PathHelper.Windows.cs`, `TryExpandShortFileName`) lùi tới phần đã có nên
  đổi cả đích: khớp việc net8.0 / net10.0 đạt. Mã `LongPathHelper.Normalize` của .NET Framework không có trong
  `microsoft/referencesource`; đường cũ (`LegacyNormalizePath`) đọc mã thì có đổi từng chặng.
- **Sửa** (`PinChain.Normalize`): chuẩn hoá phần đã có rồi nối phần chưa có, dùng cho cả gốc lẫn đích. Kiểm "nằm trong
  gốc" và kiểm vị trí thật giữ nguyên. Sửa đúng cả khi suy đoán lệch về chỗ `GetFullPath` làm khác nhau giữa hai đường
  đã có và chưa có; chờ CI net48 xác nhận.
- `SafePaths.Problem` (không sửa) so chữ theo cùng cách: đích **tuyệt đối, chưa có** dưới gốc viết tên ngắn có thể bị từ
  chối trên net48. Mã sản phẩm truyền đích tương đối (ghép sau khi gốc đã chuẩn hoá), trừ nút "Thư mục xuất" (đích tuyệt
  đối); Windows trả Documents bằng tên dài nên thực tế không gặp.

## Kết quả CI Windows (23/12/2026)

| Lần chạy | Commit | Ba nền | Bài đỏ |
| --- | --- | --- | --- |
| 51225759145 | `4d8e48e` | 5382/5382, 5383/5383, 5381/5382 | `PinWindowsTests.ShortNames_AndOtherLetterCase_AreNotRefused` (net48): từ chối nhầm, đã sửa ở `aa8653d` |
| 51230049063 | `aa8653d` | 5383/5383, 5383/5383, 5383/5384 | Ngoài phần này: `PreviewViewModelTests.RealGate_HostileIntents_…` chờ quá 10 giây |
| 51232504340 (chạy đầy đủ) | `aa8653d` | 5383/5383, 5384/5384, 5382/5383 | Ngoài phần này: `McpServerTests.Stop_ClosesThePort_AndIsIdempotent`, cổng vừa đóng vẫn kết nối được |

- Ở cả ba lần, mọi bài đua tráo cho 0 lần lọt trên ba nền; ở `aa8653d` mọi bài của `Tools/Pin` đạt, không bài nào in "CHƯA KIỂM".
- **Chưa có lần CI nào xanh trọn trên `aa8653d`**, nên bước thử cài thật chưa chạy cho nhánh này.
- Chưa chạy trên Revit thật.

Cập nhật 23/12: chủ dự án đổi lại, phần này **vào bản 26.12.6**, chủ dự án thử trên Revit 2024 trước khi đưa khách. Bài
`Stop_ClosesThePort` đỏ là lỗi thật của add-in trên net48 (thread Quản lý thiết bị sửa ở `rvt/mcp-dong-cong`), không phải bài chập chờn.

## Rà chỗ gộp với `rvt/mcp-dong-cong-test` (commit gộp 74c9573)

- Gộp đúng: phần thêm / bớt của mỗi bên còn nguyên so với gốc chung `8c7d63b`, hai bên không sửa chung file mã hay test.
- Tay cầm của `PathPin`, `ExportHold`, file giữ chỗ: `CreateFileW` truyền `lpSecurityAttributes` rỗng, `FileStream` không
  có `FileShare.Inheritable`, nên theo tài liệu `CreateFileW` tiến trình con không kế thừa được, kể cả trên net48. Không
  sửa mã.
- `McpHttpServer` sau gộp: `Faulted` và `InheritanceFailed` đều gọi ngoài khoá `_gate`; không thấy khoá chết giữa `Stop`,
  `Start`, dựng lại cổng.
- Thêm `Tools/Pin/PinInheritanceTests.cs` (nhóm `HeavyTests`): tiến trình con chạy trong lúc đang giữ, nhả xong đổi tên /
  xoá được ngay, file giữ chỗ đã mất; kèm bài đối chứng với tay cầm cố ý cho kế thừa. **Chỉ Windows, chờ CI** (máy Linux
  in "CHƯA KIỂM").
- Linux: build Release bốn đời 0 lỗi, 0 cảnh báo; test biên dịch ba nền 0 lỗi; `dotnet test` net10.0 5394/5394.

## Lần chạy đủ xanh (23/12/2026)

CI 51258328284 @ `c2e63b5` (đã gộp `9834cb2`): net48 5393/5393, net8.0 5393/5393, net10.0 5394/5394; thử cài, cài đè, gỡ, cài lại, PDF,
ảnh, ký thử đều đạt. Mọi bài đua tráo 0 lọt; không bài nào in "CHƯA KIỂM". Bài cổng và ba bài `PinInheritanceTests` đạt cả ba nền.
Còn chờ: chủ dự án thử trên Revit 2024 thật (`docs/checklist-gop-khe-trao.md`).
