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

## Siết đường đọc: thư mục dự án kiểm vị trí thật của file đang mở

Theo mục 17 của kế hoạch. Thay cho mục "`SafePaths.IsLink`" ở trên. Chỉ siết, không sửa thư viện family / xuất file.

### Cũ → mới

"Cũ" là bản `af2f27e`.

| Việc | Cũ | Mới |
| --- | --- | --- |
| `SafePaths.cs` (`Tools.Core`, dùng chung) | bản `feaa3b2`: vắng giữa hai lời gọi được cho qua | đúng nội dung ở `69168e8` (`git diff` rỗng): vắng giữa hai lời gọi là "có lối tắt" |
| File đang được lưu (vắng, bị giữ một khoảnh khắc) | chỉ lúc mở mới thử lại | thử lại cả vòng kiểm → mở → kiểm lại, 20 lần × 15 ms (`GuardedFiles`, `Chat.Core`); hết hạn thì từ chối |
| Chốt chống đọc ra ngoài | kiểm lối tắt theo đường dẫn | thêm: hỏi vị trí thật của chính file đang mở (`GetFinalPathNameByHandle`), phải nằm trong vị trí thật của thư mục dự án (lần ra cả trước và sau khi mở); không hỏi được thì từ chối |
| Ghi quy tắc vào thư mục | kiểm lối tắt rồi ghi | thêm: file tạm vừa tạo phải nằm thật trong thư mục dự án thì mới ghi chữ vào; không thì xoá, báo không an toàn |
| Lối tắt đứng yên | từ chối ngay | từ chối sau khoảng 0,3 giây |

Áp cho: đọc tài liệu; đọc bản quy tắc trong thư mục (kiểm, nhập, giải quyết lệch, trước khi ghi).

Không thêm P/Invoke: dùng lại hai khai báo ở `RealPaths.cs`. Ngoài Windows (chỉ máy build / test) vị trí thật hỏi qua
`/proc/self/fd`; không hỏi được cũng là từ chối.

### Thử phá (Linux, net10.0)

| Kiểu thử | Cũ: lọt / lượt | Mới: lọt / lượt |
| --- | --- | --- |
| Tiến trình khác tráo liên tục file ↔ lối tắt ↔ vắng: đọc tài liệu | 1258 / 2741 (45,9%), 30 giây | 0 / 161 (30 giây); 0 / 1135 (150 giây, đọc ra nội dung thật 1100) |
| Như trên: đọc bản quy tắc | 944 / 2856 (33,1%), 30 giây | 0 / 146 (30 giây); 0 / 1197 (150 giây, đọc ra nội dung thật 1158) |
| Chèn hành động vào kẽ giữa các lời gọi (`LD_PRELOAD`): đọc tài liệu | 113 / 3000 (3,8%) | 0 / 3000 |
| Như trên: đọc bản quy tắc | 128 / 3000 (4,3%) | 0 / 3000 |

Phép chèn lấy mẫu ngẫu nhiên cố định hạt giống (1500 kế hoạch 1–2 hành động, 1500 kế hoạch 3–4 hành động), không vét
cạn; chèn vào `stat`, `lstat`, `open64`, `readlink`. Số tỷ lệ không so được với bảng trong `tmda-gop-ux3-test.md` (chương
trình thử khác). Đợt đầu 6000 kế hoạch của bản cũ: 4,4% và 4,6%; bản mới chạy chưa hết thì quá giờ.

Tốc độ, đọc 100 file 2 KB (trung vị 20 lượt, ba lần chạy): cũ 70–74 ms, mới 80–91 ms (khoảng 0,1–0,2 ms mỗi file).

### Test

- Đổi `ProjectReplaceRaceReviewTests.LinkCheck_AFileRenamedUnderneath_IsNotReportedAsALink`: kiểm ở lớp đọc (đọc tài liệu,
  kiểm quy tắc) thay cho gọi thẳng `SafePaths`; điều kiện giữ nguyên: không lần nào báo lối tắt. Lối đổi tên nghỉ 1 ms mỗi vòng.
- Đổi `LinkGuards_StayStrict`: hàm kiểm lối tắt không được có `catch` nào (cũ: đúng một `catch` cho "vừa vắng"); ghi quy tắc
  tìm `Files.LinkFree` thay cho `SafePaths.PassesThroughLink`.
- Mới `ProjectHandleGuardTests` (nhóm `HeavyTests`, 9 bài), gồm bài tráo liên tục 2 giây chỉ kiểm "không bao giờ trả nội
  dung ngoài thư mục".
- Cấy 8 lỗi (bỏ kiểm tay cầm khi đọc / khi ghi, bỏ đối chiếu gốc trước khi mở, bỏ thử lại, bỏ kiểm lối tắt sau khi mở,
  coi vắng là an toàn, không hỏi được thì cho qua): cả 8 làm test đỏ.

### Quyết định tự chọn

- Mọi nghi ngờ (kể cả thấy lối tắt) đều thử lại cả vòng, không tách riêng "vắng" với "lối tắt": một đường duy nhất, và chốt
  cuối là file đang mở.
- Không hỏi được vị trí file đang mở: dùng cùng thông báo "không an toàn", không thêm câu mới.
- Vùng cho phép phải khớp cả lần lần ra thư mục trước khi mở và sau khi mở.

### Còn hở, chưa sửa

- **Thư viện family và xuất file** vẫn "kiểm đường dẫn rồi mới mở": đo ở đợt test trước 6,5% (bản trước `feaa3b2`) và 6,9%
  (`feaa3b2`); `SafePaths` nay đã về bản trước. Dựng lại: một tiến trình đổi tên liên tục file ↔ lối tắt ra ngoài ↔ vắng;
  tiến trình kia lặp `SafePaths.Problem(root, path)` rồi mở `path`, đếm lần đọc phải nội dung ngoài.
- **Liên kết cứng** (hard link) trong thư mục dự án trỏ tới file ngoài: không phải lối tắt, vị trí file đang mở vẫn là tên
  trong thư mục nên được đọc. Có từ trước.
- Tráo chính thư mục dự án thành lối tắt nhiều lần đúng nhịp (cần quyền ghi ở thư mục cha): vị trí thư mục được lần ra trước
  và sau khi mở làm khe hẹp lại, không bịt tuyệt đối.
- Phần Windows (`GetFinalPathNameByHandle`, ổ mạng, ổ ánh xạ, `subst`, tên 8.3) **chưa chạy**: xem `checklist-tmda-1.md`
  việc 23–26. Ổ nào trả đường dẫn của file khác kiểu với thư mục sẽ bị báo "không an toàn" nhầm.

### Đã kiểm (máy cloud, Linux)

Xoá `obj` / `bin` / `out`; build add-in 2024–2027: 0 cảnh báo, 0 lỗi. Biên dịch test ba nền và `UiSnapshot`: 0 lỗi, không
cảnh báo mới ở file của phần này. `dotnet test` net10.0: 4743 / 4743. Chưa chạy: test net48 / net8, Windows, CI, Revit thật.
