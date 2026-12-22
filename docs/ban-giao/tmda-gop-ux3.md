# Bàn giao: sửa luồng đọc PDF và gộp UX 3 vào thư mục dự án

Nhánh `rvt/tmda-gop-ux3`, tách từ `6a85837`. Tên nhánh không kích CI: **chưa chạy CI, Windows hay Revit thật**.

## A. Đọc PDF chiếm thread pool

`PdfHelperReader` dùng `Task.Run` cho ba việc chặn (ghi stdin, đọc stdout, đọc stderr): mỗi file giữ 3 luồng pool tới khi
chương trình phụ xong. Nay chạy bằng `TaskCreationOptions.LongRunning` (luồng riêng). Huỷ, quá hạn, trần đầu ra, tắt cả
cây tiến trình không đổi.

Đo bằng chương trình thử ngoài repo (net10, Linux, `ThreadPool.SetMinThreads(4,4)`, chương trình phụ giả ngủ 3 giây), thời
gian một `Task.Run` rỗng phải xếp hàng, lớn nhất:

| Số file đọc cùng lúc | Trước | Sau |
| --- | --- | --- |
| 1 | 1 ms | 4 ms |
| 2 | 730 ms | 3 ms |
| 4 | 2 750 ms | 4 ms |
| 8 | 4 200–5 700 ms | 3 ms |

Test canh `PipesOfTheHelper_AreNotPumpedOnThreadPoolThreads`: đỏ với mã cũ (cả ba trên luồng pool), đạt với mã mới.

**Với CI đỏ (run 51080713012): chưa chứng minh được PDF là nguyên nhân.**

- Ba nền chạy test cùng lúc trên một máy. Trong pha song song của mỗi tiến trình chỉ một lớp (`ProjectPdfTests`) chạy
  chương trình phụ thật, tức nhiều nhất một file một lúc (3 luồng pool).
- Lần đỏ đầu (14:22:39–40) xảy ra trước dòng kết quả đầu tiên của `ProjectPdfTests` trong nhật ký (14:23:22). Đây là thứ tự
  ghi nhật ký, không phải giờ bắt đầu test.
- Theo luồng chính, `Ux2BTests.SelectionChip…` cũng đỏ ở run 51062663564 @ `981f384`, nhánh không có mã PDF.
- Trên máy cloud, bộ test trước khi sửa không đỏ lần nào (1 lượt trên 2 nhân; 2 đợt 3 tiến trình cùng lúc trên 2 nhân), nên không
  có so sánh đỏ / xanh.

Kết luận: PDF kiểu cũ có thể làm nặng thêm (giữ 3 luồng pool), lỗi đã sửa; không coi đây là bản sửa cho CI đỏ.
`Ux2BTests.cs` không sửa (thread khác đang sửa). `SkillHardeningTests` treo ngẫu nhiên trên net48: đã biết, không đụng.

Rà cùng kiểu trong mã thư mục dự án: `FolderAccess`, `ProjectStore` đã dùng `new Thread`; không còn chỗ khác.

Test chuyển vào nhóm `HeavyTests` (không chạy song song), không đổi điều được kiểm: `ProjectPdfTests` (tiến trình thật),
`ProjectRound4Tests`, `ProjectRound4AdversarialTests` (chặn luồng lâu).

## B. Gộp

- Commit gộp `origin/rvt/ux3-test` @ `d7c5a45`. Xung đột duy nhất: danh sách checklist trong `build.ps1`, giữ đủ `UX3`,
  `TMDA-1`, `TMDA-2`.
- Một commit mới lấy nội dung bốn commit trên `rvt/on-dinh-3-test` (tới `93f49b9`): ổn định test và hang detector 5 phút.
  Không cherry-pick. Không lấy `rvt/ux3-gop-test`.

## C. Chỗ giao nhau

- File chỉ một bên đổi: giống hệt bên đó. File cả hai bên đổi (`CLAUDE.md`, `README.md`, `build.ps1`, ba file test đã lấy
  trước): mọi dòng thêm của `CLAUDE.md`, `README.md` và ba file test ở cả hai bên đều còn.
- UX 3 không đổi `Tables/` và `App.cs`; `CloudFolders.SystemSyncRoots` vẫn được cắm. `DelimitedTableReader` / `XlsxTableReader`
  bản TM1 chạy cùng test đính kèm bảng và chữ dán của UX 3: đạt.
- Bốn đời đều có `AIchatREVIT\pdf\AIchatREVIT.PdfReader.exe` và giấy phép.

## `SafePaths.IsLink` (commit `feaa3b2`): cũ → mới

| Tình huống | Cũ | Mới |
| --- | --- | --- |
| Không có file / thư mục | không phải lối tắt | như cũ |
| Có, không phải reparse point | không phải lối tắt | như cũ |
| Có, là reparse point | lối tắt (từ chối) | như cũ |
| Bị đổi tên / xoá giữa lúc kiểm tồn tại và lúc đọc thuộc tính | ném `FileNotFoundException` / `DirectoryNotFoundException` | không phải lối tắt (như file đã vắng từ đầu) |
| Lỗi khác khi đọc thuộc tính (vd không có quyền) | ném lỗi | như cũ |

Hàm này dùng chung cho đọc tài liệu và quy tắc, ghi quy tắc, thư mục xuất, thư viện family.

## Đã kiểm (máy cloud, Linux)

- Xoá `obj` / `bin` / `out`; build add-in 2024, 2025, 2026, 2027: 0 cảnh báo, 0 lỗi.
- `build.ps1 -SkipTests` (PowerShell 7): chép đủ checklist; `check-package.ps1` đạt.
- Biên dịch test ba nền (`-p:AllTestFrameworks=true`) và `UiSnapshot`: 0 lỗi.
- `dotnet test` net10.0: 4730/4730, 3 lượt lần lượt; thêm 2 đợt, mỗi đợt 3 tiến trình cùng lúc trên 2 nhân: 6 × 4730/4730.

Chưa kiểm: chạy test net48 / net8 (chỉ biên dịch), Windows, CI, `ISCC.exe`, Revit thật.
