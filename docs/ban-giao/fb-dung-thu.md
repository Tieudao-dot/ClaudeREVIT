# Sửa lỗi dùng thử S1–S12 (bàn giao chung)

**Kết luận (25/12/2026):** 10 trong 12 lỗi đã đạt trên Revit 2024 thật (thread Dùng thử báo, bản `c489f53`). S5 đã rõ gốc và đã sửa, chờ thử lại. S12
đã sửa, máy thật chưa có dịp kiểm.

Nhánh `rvt/fb-dung-thu`, tách từ `rvt/ve-shop` @ `cc9d1a9`. Danh sách lỗi `docs/dung-thu/selftest-26-12-6.md`; thử lại trên máy
thật `docs/dung-thu/can-thu-lai.md`; câu chữ (đã duyệt 24/12/2026) `docs/dung-thu/cho-duyet.md`; checklist `docs/checklist-fb-dung-thu.md`.

| Phần | Bàn giao chi tiết |
| --- | --- |
| S1 (nghiên cứu, cách sửa thử) | `fb-dung-thu-s1-nghien-cuu.md` |
| S2, S3, S4 | `fb-dung-thu-s234.md` |
| S5 | `fb-dung-thu-s5.md`, điều tra `fb-dung-thu-s5-dieu-tra.md` |
| S6, S7, S8, S9 | `fb-dung-thu-s6789.md` |
| S10, S11 | `fb-dung-thu-s10-s11.md` |
| S12 | `fb-dung-thu-s12.md` |
| Test độc lập | `fb-dung-thu-test-d.md` (gốc S5, N1), `fb-dung-thu-test-a.md` (S4, S5, S8, S9, S10, S12), `fb-dung-thu-test-b.md` (S1, S2, S3, S6, S7, S11) |

## Quyết định tự chọn

| # | Chọn | Vì sao |
| --- | --- | --- |
| 1 | S9 đổi hai bài canh đường xoá (`SafetyBypassTests`, `Nc3AttackTests.SectionSelfCheck_…`), mỗi bài thêm đúng một chỗ gọi, kiểm id chỉ là phòng do chính lệnh vừa tạo | Hệ quả trực tiếp của chốt S9; luồng chính chấp nhận 24/12/2026 |
| 2 | S10 đổi cùng hai bài đó và `Lv1L1StaticTests` (điều kiện mở nhóm) | Đúng ngoại lệ chủ dự án chốt cho S10 |
| 3 | S10: không gỡ được lan can thì giữ cầu thang và báo | Không bỏ phần khách xin chỉ vì việc phụ hỏng |
| 4 | S8: có một id không xoá được thì từ chối cả lệnh trước khi hỏi | Một lệnh, một kết quả; trợ lý gọi lại được ngay vì có id |
| 5 | S5: cửa sổ thẻ bị đóng từ ngoài vẫn tính là khách từ chối, chỉ ghi mã riêng | Chưa phân biệt chắc với khách bấm X |
| 6 | S1: đưa cách sửa thử vào mã dù chưa chứng minh | Thay đổi nhỏ, đúng mẫu gọi thường gặp, không có bằng chứng chống; S12 sẽ cho biết gốc nếu vẫn hỏng |
| 7 | Thêm bước quét đường dẫn máy build vào `installer/check-package.ps1` ngay, không chờ bản thử kế | Luồng chính chọn 24/12/2026; chỉ thêm kiểm, không đổi bộ cài |
| 8 | N1 nêu cửa chép kèm ở mục riêng `also_copied_with_them` (không id), không đổi tầng của cửa; bản đầu nối id cửa vào danh sách đã bỏ vì làm đổi nghĩa `$bước.ids` của `run_steps` | Cách chép đang đạt trên máy thật; đổi tầng cửa là đụng vào phần đó khi chưa biết có cần không |
| 9 | B13, B14 giữ như đề xuất; `WindowClosedExternally` chưa đổi, chờ lượt thử 2; N2 giữ như hiện nay | Luồng chính chọn 25/12/2026 |

## So với nhánh `rvt/fb-dung-thu-12-loi` @ `67bb8c0`

Nhánh đó sửa cùng danh sách, làm song song. Chỉ đọc để tham khảo, không gộp.

| Mã | Lấy | Không lấy, vì sao |
| --- | --- | --- |
| S1 | Tạo sẵn `ModelCurveArray` trước khi gọi (hai bên cùng ra) | |
| S2 | | Họ dựng cấu trúc mới rồi chép `EndCap` của loại gốc, đổi cả mái. Bản này sửa cấu trúc của chính loại vừa nhân bản, giữ nguyên đường tường và mái đang chạy được |
| S3 | So cao độ trước / sau khi gắn tầng, lệch thì hoàn tác (thêm cả đỉnh); chọn tầng đỉnh gần nhất | |
| S4 | Ghi chú từ máy thật: 5 nét phác mỗi sàn; bỏ `OST_SketchLines` | Họ ghi loại phần tử thừa vào nhật ký; bản này ghi vào câu lỗi để trợ lý thấy ngay |
| S5 | Giả thuyết cửa sổ chủ là cửa sổ tạm (ghi vào tài liệu); căn cứ loại bấm đúp | Họ chỉ ghi nhật ký; bản này sửa cả câu báo sai "khách từ chối" và cho thử lại đúng một lần |
| S6, S7 | | Hai bản tương đương |
| S8 | Báo rõ khi Revit từ chối lúc xoá | |
| S9 | | Họ không chụp danh sách phòng có trước và không đánh lại số; bản này chặt hơn |
| S10 | Gỡ trước khi nối tầng (hai bên cùng ra) | Họ không chụp danh sách lan can có trước và không có đường dự phòng khi không chung được một bước Ctrl+Z |
| S11 | Bỏ dấu `< >` khi so tên | Bản này thêm `IsSolidFill` cho Revit ngôn ngữ khác |
| S12 | Đối chiếu số khung, IL offset, lỗi Revit bọc trong lỗi của lệnh | Định dạng file khác nhau; bản này đưa thêm vào gói báo lỗi |

### Bản mới nhất của nhánh đó: `85e2d14` (sau test độc lập bên họ)

Luồng chính chốt 24/12/2026: `rvt/fb-dung-thu` là nhánh sửa chính thức duy nhất; nhánh `12-loi` giữ nguyên, chỉ tham khảo.
CI của họ trên `85e2d14` xanh (lần chạy `51620676851`), không có bài đỏ nào liên quan mã dùng chung. `5b68c1c` chỉ thêm tài liệu.

| Điểm của họ | Bản này trước khi đối chiếu | Kết quả |
| --- | --- | --- |
| S3: chép xuống, đỉnh tạm tụt vì đặt tầng đỉnh trước độ lệch | Tường không dính (bỏ ràng buộc đỉnh trước); cột dính một phần | Lấy ý, đã sửa cho cột (`LevelCopyPlan.SetTopLevelBeforeOffset`) |
| S3: đường nét khách chọn được chép mà không đổi tầng | Dính | Đã sửa: từ chối như mã cũ |
| S3: họ chỉ kiểm đáy bản sao | Kiểm cả đỉnh | Giữ bản này |
| S12: đọc lỗi lạ có thể thay câu trả lời của lệnh | Không dính | Thêm bài canh |
| S12: `errors.log` qua bộ che chữ | Chưa có | Đã thêm; dùng bản không che tên dài, vì `Redact` của họ xoá mất tên loại lỗi từ 32 ký tự |
| S8: kiểm sớm ở `run_steps` phải có bài canh | Có sẵn; nhưng lọt khi trộn id thật với tham chiếu | Đã sửa chỗ lọt |
| S10: gỡ lan can hỏng thì giữ cầu thang, kèm cảnh báo | Cùng hành vi; cảnh báo nói sai là đã hoàn tác | Đã sửa câu báo |
| Ba giới hạn S8 họ để lại (xem trước của `run_steps` không báo phần tử khoá; thẻ hỏi file hiện trước lần kiểm; bước trước làm hết khoá vẫn bị từ chối) | Cũng có | Không sửa ở cả hai bản: đổi là đổi hành vi |
| 23 ca của `SelftestFixAttackTests` | Thiếu một số ca | Đã viết ca tương đương ở `KiemATests.cs`, `FbS3AttackTests.cs`, hoặc đã có sẵn ở các tệp `Fb*Tests`, `S5*Tests` |

Sau đối chiếu, không thấy điểm nào bản kia tốt hơn mà bị bỏ sót. So bằng đọc mã và test trên Revit giả, chưa so trên Revit thật.

Hai nhánh cùng tạo `logs\errors.log` với hai định dạng: **không gộp cả hai**.

## Phát hiện ngoài phạm vi, chưa sửa

- `copy_elements to_level` từ chối dầm; chép lẫn phần tử đã ở tầng đích thì bản sao chồng lên gốc (có từ trước).
- Danh sách lệnh gửi trợ lý gần chạm trần: phần lõi kèm lệnh thư mục dự án còn dư 51 ký tự trên nền Revit 2024 (109.949 / 110.000). Đo trên máy
  cloud (net10.0) thấy ngắn hơn 24 ký tự, vì net48 in 24 số giới hạn id dài hơn mỗi số một ký tự: xanh trên cloud vẫn có thể đỏ ở CI. Lần thêm
  lệnh hay mô tả kế tiếp phải rút gọn chỗ khác hoặc xin nới trần.
- Q1 đến Q5 của danh sách chưa làm (chỉ ghi nhận).

## Kết quả kiểm trên bản gộp

Mã cuối ở `c489f53` (các commit sau chỉ là tài liệu). Build 2025–2027 và biên dịch ba nền làm ở `5abcd56`, trước khi rút gọn hai câu mô tả lệnh:

- `dotnet test` net10.0: 6303/6303 đạt, 0 bỏ qua.
- Build add-in Revit 2024, 2025, 2026, 2027: 0 lỗi, 0 cảnh báo. Biên dịch test ba nền: 0 lỗi, 150 cảnh báo của bộ phân tích test.
- CI lượt 1, `51635196140` trên `83c5a75`: đỏ một bài net48, `ToolListStaysUnderTheBudget_WithTheProjectToolsAdded` (110.016 / 110.000), 6292 bài khác
  xanh. Gốc: mô tả của `create_stairs`, `create_material` dài thêm 79 ký tự. Sửa: rút gọn đúng hai câu đó, không nới trần, không sửa bài test.
  Chạy lại sau khi sửa: net10.0 6303/6303, build Revit 2024 0 lỗi 0 cảnh báo.
- CI lượt 2, `51637726460` trên `c489f53`: xanh (mức thường: build Revit 2024, net48 6290 + 3 bài). Chưa có lần chạy đủ; phải có một lần xanh trước khi giao bản.
- Chưa kiểm: Revit thật; lần chạy CI đủ (không được làm trong việc này).

## Đường dẫn máy build trong bộ cài (chủ dự án chốt 24/12/2026: "Sửa, gộp vào bản thử sau")

- Trước đây `.dll`, `.exe`, `.pdb` mang thư mục mã nguồn của máy build ở ba chỗ: đường dẫn `.pdb` ghi trong `.dll` / `.exe`, tên file mã trong
  `.pdb`, bảng Source Link trong `.pdb`.
- Sửa ở một chỗ, `Directory.Build.props`: `PathMap` đổi thư mục gốc thành `/_/`; `EnableSourceLink=false`, vì `PathMap` không đổi bảng Source Link.
  Áp cho mọi project, kể cả hai chương trình phụ đọc PDF, CAD.
- Dò lỗi vẫn được: tên file mã và số dòng còn trong `.pdb` (dạng `/_/src/…`), `errors.log` không đổi, số phiên bản vẫn kèm mã commit.
- Bài canh `BuildPathTests` (đỏ trước khi sửa): quét file cạnh bộ test và mọi đời có trong `out/`. `out/` còn bản build cũ thì bài đỏ, build lại là hết.
- Không đụng `.github/`, `build.ps1`, bộ cài; không thêm thư viện. CI Windows `51702547153` xanh.
- Test độc lập ĐẠT trên máy cloud (`fb-dung-thu-test-c.md`): net10.0 6308/6308, build 2024–2027 0 lỗi 0 cảnh báo; sửa hai chỗ yếu của bài canh.
- `BuildPathTests` không thấy add-in đã đóng gói ở lần chạy CI đủ (job `build` không chạy test, job test không có `out/`). Vá:
  `installer/check-package.ps1` quét mọi file sẽ vào bộ cài, cùng tiêu chí, và từ chối cả file build ở máy hay thư mục khác. Chỉ thêm bước kiểm, bộ
  cài không đổi. Ca thử: `InstallerTests.CheckPackage_RejectsFilesThatCarryTheBuildMachinePath` (file sạch qua, file bẩn bị từ chối), kiểm tĩnh
  `CheckPackage_LooksForTheBuildMachinePath`. Đã chạy bằng PowerShell 7.6 trên máy cloud, kể cả trên `out/` thật (227 file, đạt). Agent khác test: ĐẠT sau ba sửa nhỏ (`fb-dung-thu-test-c.md`), gồm xét cả bảng Source Link; net10.0 6310/6310. Đã chạy trên Windows ở CI `51702547153`. Chưa chạy bằng Windows
  PowerShell 5.1.
- Bộ cài đã phát (tới 26.12.7) không đổi.

## Đợt 25/12/2026: gốc S5 và N1

- S5: `fb-dung-thu-s5.md` mục đầu. N1: mục `also_copied_with_them` trong kết quả `copy_elements`. N2, N3: chỉ ghi nhận (`selftest-26-12-6.md`).
- Test độc lập ĐẠT (`fb-dung-thu-test-d.md`): net10.0 6322/6322, build 2024–2027 0 lỗi, biên dịch ba nền 0 lỗi.
- Giới hạn đã biết: `also_copied_with_them` đếm mọi phần gắn kèm người dùng thấy được, cùng luật với số khai cho cổng, nên với tường kính có cả đố và tấm
  kính. Chưa đo thời gian khi chép hàng trăm tường có cửa.
- CI `51702547153` trên `4902d53`: xanh ngay lượt đầu. Build bốn đời, net48 6307 + 3 bài, thử cài / cài đè / gỡ thật, `check-package.ps1` quét 227 file
  trên Windows đạt. Chưa có lần chạy đủ (thiếu net8.0, net10.0 trên Windows, PDF, ảnh giao diện, thử ký); phải có một lần xanh trước khi giao bản.
