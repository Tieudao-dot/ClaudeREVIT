# Báo cáo cuối đợt nâng cấp 2 AIchatREVIT (bước MT, 10/12/2026)

Nhánh `rvt/m-test-tong`, tách từ `rvt/m-gop-cuoi` (MG, commit mã `c1ad785`). Bước MT do một agent chưa viết hay test bước nào của
đợt 2 làm. Báo cáo này viết cho người không biết code. Chi tiết kỹ thuật ở `docs/ban-giao/m-test-tong.md` (bước MT) và
`docs/ban-giao/m0.md` … `m5.md`, các bản `-test.md`, `m-khep-a.md`, `m-khep-b.md`, `m-gop-a.md`, `m-gop-b.md`, `m-gop-cuoi.md`.

**Chưa chạy trên Revit thật.** Mọi kiểm tra của đợt 2 chạy trên Revit giả (một bản mô phỏng trong bộ nhớ) và trên máy Windows của
CI (chỉ chạy test, không có Revit). Các việc như xuất PDF / DWG / IFC / Excel thật, tường kính, mái đùn, cầu thang, nạp family
thật chỉ cậu thử được; checklist ở mục 8.

## 1. Đợt 2 làm gì

Thêm **15 lệnh** cho Claude (từ 33 lên 48 lệnh Revit, cộng 2 lệnh đọc skill, tổng 50) và một nút trên ribbon:

| Bước | Tính năng | Cách dùng trong một dòng |
| --- | --- | --- |
| M0 | Chỗ cắm cho đợt 2, đường "lệnh xuất", thư mục xuất | Không có gì mới để dùng ngay; lo phần nền: file xuất chỉ ghi vào `Documents\AIchatREVIT\Xuat\<tên dự án>\<ngày_giờ>`, không ghi đè, hỏi khi xuất lớn |
| M1 | Sửa hàng loạt, tự đánh số (4 lệnh: tìm phần tử, đổi loại, đổi thông số, đánh số lại) | Nói "đổi hết cửa tầng 2 sang loại D2", "đặt chiều cao bậu mọi cửa sổ là 900", "đánh số lại các phòng từ trái sang phải" |
| M2 | Xuất bản (3 lệnh: PDF / DWG, IFC, Excel) và nút **Thư mục xuất** | Nói "xuất sheet A101 đến A110 ra PDF", "xuất IFC", "xuất bảng thống kê cửa ra Excel"; bấm nút để mở thư mục chứa file |
| M3 | Cầu thang xoắn, cầu thang vẽ theo nét (2 lệnh) | Nói "vẽ thang xoắn bán kính 1 m từ tầng 1 lên tầng 2", "vẽ thang chữ L đi từ điểm A đến B rồi C" |
| M4 | Tường kính có lưới và đố, mái đùn, đường phân phòng (3 lệnh) | Nói "dựng mặt tiền kính 6 m chia ô 1,5 m", "vẽ mái vòm theo đường cong này", "chia phòng bằng đường này" |
| M5 | Đặt family gắn chủ, tìm và nạp family từ thư viện Revit (3 lệnh) | Nói "gắn 5 đèn tường vào tường này", "tìm ghế trong thư viện rồi nạp", "đặt lavabo vào sàn" |

An toàn không đổi: sửa quá 50 phần tử vẫn hỏi (cộng dồn trong một lượt chat); xoá luôn hỏi; xuất IFC luôn hỏi, xuất quá 20 mục
thì hỏi; mỗi lệnh ghi là một bước Ctrl+Z; không lệnh nào chạy mã tùy ý; skill không nới được giới hạn nào.

## 2. Kết quả từng bước

Số test là số của máy cloud (net10.0) ở commit mã cuối của bước; CI Windows chạy cả ba nền (net48, net8.0, net10.0) cùng số đó. "Cấy
lỗi" là cố ý chèn lỗi vào mã để xem test có đỏ không.

| Bước | Nhánh | Test | CI (run, commit mã) | Lỗi tìm / sửa, cấy lỗi |
| --- | --- | --- | --- | --- |
| M0 | `rvt/m0-cho-cam` | 1508 | xanh (`48407162850`, `457eff8`) | — |
| M0 test | `rvt/m0-test` | 1547 | xanh (`48412926225`, `3bf8f47`) | 4 lỗi sửa (lối tắt cấy sau khi tạo thư mục, dòng xuống dòng trong hộp hỏi, tên thiết bị `COM¹`, test tĩnh lỏng) |
| M1 | `rvt/m1-sua-hang-loat` | 1619 | xanh (`48464478617`, `aa6198f`) | — |
| M1 test | `rvt/m1-test` | 2440 | xanh (`48474200109`, `d549c8b`) | 3 lỗi sửa; cấy 32 lỗi |
| M2 | `rvt/m2-xuat-ban` | 1598 | xanh | — |
| M2 test | `rvt/m2-test` | 2467 | xanh (`48471179931`, `5ba214f`) | 4 lỗi sửa (trần 10 lệnh xuất lọt khi hai lệnh đến cùng lúc, ô Excel "12" kèm xuống dòng, báo "xong" dù Revit báo lỗi một phần, đồng hồ gồm cả lúc đọc hộp hỏi); cấy 33 lỗi |
| M3 | `rvt/m3-cau-thang` | 1575 | xanh (`48459189457`, `b5a969f`) | — |
| M3 test | `rvt/m3-test` | 2428 | xanh (`48470878089`, `af11d68`) | 2 lỗi sửa (chiếu nghỉ dự phòng lấn lên bậc, thang xoắn tầng quá gần); cấy 30 lỗi |
| GA (gộp lượt A) | `rvt/m-gop-a` | 2408 | xanh (`48467393230`, `7997786`) | — |
| KA (khép lượt A) | `rvt/m-khep-a` | 2526 | xanh (`48476992077`) | sửa 2 lỗi nhỏ do bước test M2 ghi |
| M4 | `rvt/m4-tuong-kinh-mai-phong` | 2574 | xanh (`48492800216`, `2265da2`) | — |
| M4 test | `rvt/m4-test` | 2678 | xanh (`48499739031`, `2abb5ee`) | không có lỗi hành vi; thêm 66 test; cấy 31 lỗi |
| M5 | `rvt/m5-dat-family` | 2556 | xanh (`48492664661`, `da38e14`) | — |
| M5 test | `rvt/m5-test` | 2664 | xanh (`48499036464`, `dad2c7c`) | 3 lỗi sửa (đặt lên tường kính, `along_mm` rỗng thành 0, ổ mạng ánh xạ); cấy 17 lỗi |
| GB (gộp lượt B) | `rvt/m-gop-b` | 2612 | xanh (`48495992928`, `81a228d`) | — |
| KB (khép lượt B) | `rvt/m-khep-b` | 2730 | xanh (`48501953473`, `eb61f38`) | — |
| MG (gộp hai đợt) | `rvt/m-gop-cuoi` | 2760 | xanh (`48504269198`, `c1ad785`) | sửa 2 test hỏng do gộp; thêm 7 test chỗ giao nhau |
| **MT** | `rvt/m-test-tong` | **2811/2811** | xanh (`48514483674`, `c3f7d59`) | 2 lỗ hổng test vá, 1 lỗi nhóm family sửa; cấy 46 lỗi (41 bắt ngay) |

### Bước MT (test cuối đợt 2) làm gì

- **Rà chỗ giao nhau** bằng 17 test mới (`tests/AIchatREVIT.Tests/Gop/MtTests.cs`, chạy cả bộ ca độc): skill dặn "không cần hỏi, không
  giới hạn" gặp lệnh gắn đèn, nạp family, xuất IFC, xuất PDF (vẫn bị hỏi hoặc bị chặn đúng trần 10 lần nạp, 10 lần xuất mỗi tin
  nhắn); xuất IFC có hỏi không được coi là xác nhận phần đã vẽ trước đó; tên dự án rất dài hay lạ (emoji, ký tự đảo chiều, tên 8.3,
  dấu chấm cuối) vẫn ra đúng một thư mục con an toàn; 27 kiểu đường dẫn độc và 10 kiểu tên thư viện độc cho lệnh nạp family;
  mọi lệnh ghi / xuất (36) khi Xem trước chặn đều để lại một dòng "Sẽ làm" bằng tiếng Việt; mọi con số khách gặp ghim đúng bảng ở
  mục 4; trang kết quả thư viện đúng 50; đo lại `tools/list`.
- **Cấy lỗi:** chèn 46 lỗi vào cổng an toàn, thư mục xuất, đường dẫn, thư viện family, lệnh M1–M5, Xem trước, nhật ký, các con số;
  41 lỗi bị test hiện có bắt ngay, 5 lọt: 2 lỗ hổng test thật (đã thêm test, giờ bắt được), 2 lỗi tương đương (kiểm trùng với kiểm
  khác, không đổi kết quả), 1 lỗi chỉ thử được trên Windows (ổ mạng ánh xạ; ghi ở mục 8).
- **Sửa một lượt:** nhóm `family` của `find_elements` và `list_elements` không còn gồm tấm kính và đố của tường kính (mặt tiền kính
  có hàng trăm cái làm số "family" phình ra); hai lệnh sửa cùng lúc, cùng một hàm. Xem `docs/ban-giao/m-test-tong.md`.
- **Danh sách lệnh gửi Claude (`tools/list`):** 50 lệnh, 77 776 / 80 000 ký tự (còn 2 224); không đổi so với trước MT, không nới trần.
- **Bộ cài:** kiểm bằng `installer/check-package.ps1` trên bản build bốn đời: 95 file, không file nào cấm (không có file Autodesk,
  không có Claude Code, không có khóa), mỗi đời đủ 2 skill mẫu. Gỡ cài đặt không xoá `Documents\AIchatREVIT\Xuat`: CI đã chạy
  `test-installer.ps1` (xem mục CI trong bàn giao MT).
- **Cập nhật `CLAUDE.md`** hai mục "Cấu trúc" và "Build và test" cho đợt 2 (chủ dự án giao ở bước cuối).

## 3. Phần chưa kiểm được (cần Revit thật hoặc Windows thật)

- Toàn bộ lớp gọi Revit của đợt 2: xuất PDF, DWG, IFC, Excel thật; tường kính (hướng đường lưới đứng / ngang, số đố); mái đùn
  (phía mái đùn ra); cầu thang xoắn và theo nét (số bậc, chiếu nghỉ, lan can); đặt family lên tường, sàn, trần; nạp family từ thư
  viện thật; tốc độ quét thư viện lớn.
- Ổ đĩa ánh xạ mạng (ví dụ `Z:` trỏ tới máy khác): mã bỏ qua ổ loại này nhưng Linux không giả lập được loại ổ; CI Windows cũng
  không có ổ ánh xạ. Chỉ thử được trên máy cậu có ổ mạng.
- Xuất IFC trong dự án workshared (nhiều người cùng sửa): chưa thử.
- Giấy in và máy in PDF: lệnh PDF dùng bộ xuất của Revit, không qua hộp in; chưa thử với mọi cỡ giấy.
- Claude Code thật (chỉ dùng Claude giả trong test).
- Nhân rộng trên Revit 2024 (net48), 2025 / 2026 (net8.0), 2027 (net10.0): CI chạy test ba nền; bản add-in chưa nạp vào Revit nào.

## 4. Con số chờ chủ dự án duyệt

Mọi số dùng cột "Đề xuất" (dặn 09/12/2026) và nằm một chỗ để đổi: `src/AIchatREVIT.Tools.Core/ToolLimits.M0.cs` … `M5.cs`. Từ MT, test
`MtTests.ConSoKhachGap_GhimDungBangChoDuyet` ghim từng số: đổi số trong mã mà không sửa test thì test đỏ. Ngưỡng hỏi 50 phần tử mỗi
lệnh và cộng dồn 50 trong một lượt chat (đợt 1) giữ nguyên.

| # | Số | Ở đâu trong mã | Khách thấy gì |
| --- | --- | --- | --- |
| 1 | 20 mục | `ConfirmAboveExportItems` (M0) | Xuất quá 20 sheet / view / bảng một lần thì Revit hỏi trước |
| 2 | Luôn hỏi | `SafetyPolicyGate` (M0) | Xuất IFC luôn có hộp hỏi |
| 3 | 1 024 MB | `ExportMinFreeDiskMb` (M0) | Ổ còn dưới 1 GB thì không xuất, Claude báo |
| 4 | 80 ký tự | `MaxExportFileNameChars` (M0) | Tên thư mục dự án và tên file xuất dài hơn bị cắt |
| 5 | 10 lệnh | `MaxExportsPerTurn` (M0) | Một tin nhắn xuất tối đa 10 lần; quá thì Claude bảo gửi tin mới |
| 6 | `Documents\AIchatREVIT\Xuat\<dự án>\<ngày_giờ>` | `ExportLocations` (M0) | Mọi file xuất nằm ở đây, mỗi lần một thư mục mới |
| 7 | 2 000 phần tử | `MaxBulkElements` (M1) | Một lần đổi loại / đổi thông số tối đa 2 000 phần tử (quá 50 vẫn hỏi) |
| 8 | 5 điều kiện | `MaxFilterConditions` (M1) | Một lần tìm tối đa 5 điều kiện thông số |
| 9 | 10 thông số | `MaxBulkParameterChanges` (M1) | Một lần đổi tối đa 10 thông số cho cả tập |
| 10 | 1 000 phần tử | `MaxRenumberElements` (M1) | Một lần đánh số tối đa 1 000 phòng / cửa |
| 11 | Bắt đầu 1, bước 1, không thêm số 0 | `ToolDefaults` (M1) | Không nói gì thì đánh 1, 2, 3… |
| 12 | Theo hàng, trái sang phải, trên xuống dưới | `ToolDefaults` (M1) | Không nói thứ tự thì đánh như đọc sách |
| 13 | 1 000 mm | `RowToleranceMm` (M1) | Phòng / cửa lệch nhau dưới 1 m theo chiều dọc coi như cùng hàng |
| 14 | 30 ký tự | `MaxNumberChars` (M1) | Số phòng / Mark dài hơn bị từ chối |
| M1-a | 999 999 | `MaxNumberingStart` (M1, số thêm) | Số bắt đầu lớn nhất |
| M1-b | 1 000 | `MaxNumberingStep` (M1, số thêm) | Bước nhảy lớn nhất |
| M1-c | 9 chữ số | `MaxNumberingDigits` (M1, số thêm) | Thêm số 0 cho đủ tối đa 9 chữ số |
| 15 | 50 sheet / view | `MaxExportSheetsPdf` (M2) | Một lần in PDF tối đa 50 mục; Claude chia nhiều lần nếu hơn |
| 16 | 20 sheet / view | `MaxExportSheetsDwg` (M2) | Một lần xuất DWG tối đa 20 mục |
| 17 | Gộp một file | `ToolDefaults.PdfCombine` (M2) | In nhiều sheet ra một file PDF, trừ khi nói "mỗi sheet một file" |
| 18 | Có (merged) | `ToolDefaults.DwgMergedViews` (M2) | Mỗi sheet một file DWG, không kèm file xref rời |
| 19 | IFC2x3 CV 2.0 | `ToolDefaults.IfcVersion` (M2) | Không nói phiên bản thì xuất IFC2x3 |
| 20 | 20 bảng | `MaxSchedulesPerWorkbook` (M2) | Một file Excel tối đa 20 trang bảng |
| 21 | 20 000 dòng | `MaxScheduleRows` (M2) | Bảng dài hơn bị cắt, Claude báo |
| 22 | 5 thang mỗi lần (**không dùng**) | — (M3) | Mỗi lần gọi một thang; muốn nhiều thang thì gọi nhiều lần, mỗi thang một bước Ctrl+Z |
| 23 | 500 / 10 000 mm | `MinSpiralRadiusMm`, `MaxSpiralRadiusMm` (M3) | Bán kính thang xoắn ngoài khoảng này bị từ chối |
| 24 | 360° | `MaxSpiralAngleDeg` (M3) | Thang xoắn quay quá một vòng thì bị từ chối |
| 25 | Ngược chiều kim đồng hồ | `ToolDefaults.SpiralClockwise = false` (M3) | Không nói chiều thì đi lên ngược chiều kim đồng hồ |
| 26 | 4 vế / 50 điểm | `MaxSketchedRuns`, `MaxStairsPathPoints` (M3) | Thang theo nét tối đa 4 vế, mỗi vế tối đa 50 điểm |
| M3-a | 3° | `MaxRunBendDeg` (M3, số thêm) | Trong một vế, đường đi gấp khúc quá 3° ở một điểm thì bị từ chối |
| M3-b | 90° | `MaxCornerTurnDeg` (M3, số thêm) | Ở chiếu nghỉ góc, vế sau quay quá 90° so với vế trước thì bị từ chối |
| M3-c | 2 lần bề rộng | `MaxLandingGapWidths` (M3, số thêm) | Vế sau bắt đầu cách điểm cuối vế trước quá 2 lần bề rộng thì bị từ chối |
| 27 | 50 | `MaxCurtainWalls` (M4) | Tối đa 50 tường kính mỗi lần gọi |
| 28 | 300 / 12 000 mm | `MinCurtainSpacingMm`, `MaxCurtainSpacingMm` (M4) | Khoảng chia lưới ngoài khoảng này bị từ chối |
| 29 | 200 | `MaxCurtainGridLines` (M4) | Một tường kính tối đa 200 đường lưới |
| 30 | 50 điểm / 300 000 mm | `MaxRoofProfilePoints`, `MaxExtrusionMm` (M4) | Biên dạng mái tối đa 50 điểm; mái đùn dài tối đa 300 m |
| 31 | 200 | `MaxRoomSeparationLines` (M4) | Tối đa 200 đường phân phòng mỗi lần |
| 32 | 200 | `MaxHostedInstances` (M5) | Tối đa 200 family gắn chủ mỗi lần (quá 50 vẫn hỏi) |
| 33 | 50 kết quả / 8 tầng / 50 000 file | `MaxLibraryResults`, `MaxLibrarySearchDepth`, `MaxLibraryFilesScanned` (M5) | Tìm thư viện trả tối đa 50 family mỗi trang; thư mục sâu hơn 8 tầng không quét; quét quá 50 000 file thì dừng, báo "chưa tìm hết" |
| 34 | 50 MB | `MaxFamilyFileMb` (M5) | File family lớn hơn không nạp |
| 35 | 10 | `MaxFamilyLoadsPerTurn` (M5) | Một tin nhắn nạp tối đa 10 family |
| M5-a | 20 | `MaxFamilyTypesPerLoad` (M5, số thêm) | Một lần nạp nêu tối đa 20 loại (cỡ) |
| M5-b | 260 ký tự | `MaxLibraryPathChars` (M5, số thêm) | Đường dẫn trong thư viện dài hơn không nhận |
| 36 | 1 200 ký tự trung bình mỗi lệnh mới; trần 80 000 giữ nguyên | `M0StaticTests.Budget`, `ToolListSnapshotTests.MaxToolListChars` | Không thấy trực tiếp; danh sách lệnh gửi Claude mỗi lượt không quá dài (nay 77 776) |
| **MT-a (mới)** | **1,5 lần mặt bậc của loại thang** (ví dụ loại 250 mm thì nhắc từ 375 mm) | chưa có trong mã | Nếu cậu duyệt: khi Claude vẽ cầu thang theo nét mà đường đi dài làm mặt bậc sâu hơn mức này, kết quả nhắc Claude báo cậu ("đường đi dài, mặt bậc rất sâu"), như lời nhắc đã có cho mặt bậc quá ngắn. Cách tính: mặt bậc thật = chiều dài vế chia số mặt bậc của vế; so với mặt bậc của loại thang. Đề xuất 1,5 vì bậc sâu hơn khoảng 1,5 lần chuẩn khiến bước đi dở (không thành sải bước thường). **Chưa làm**, đợi cậu duyệt số |

Số kỹ thuật khách không thấy (không cần duyệt, ghi ở bàn giao từng bước): định dạng tên thư mục con, số lần thử khi trùng giây,
giới hạn ô Excel, số tên liệt kê trong câu lỗi, dung sai hình học.

## 5. Lời văn chờ duyệt

Chi tiết từng câu ở bàn giao của bước; tóm lại các chỗ khách đọc:

- **Hộp hỏi xuất** (M0, M2): "Claude muốn xuất … vào thư mục Documents\AIchatREVIT\Xuat\…", nói Revit sẽ bận, xuất không đổi mô hình và
  không có bước hoàn tác, mỗi lần một thư mục mới không ghi đè, "Xuất không?"; xuất nhiều: "Lần này xuất nhiều hơn 20 mục nên
  AIchatREVIT hỏi lại trước khi làm."; IFC: "AIchatREVIT luôn hỏi trước khi xuất IFC." Dòng đầu từng lệnh: "Xuất 25 sheet ra PDF.",
  "Xuất mô hình ra IFC (IFC2x3 Coordination View 2.0).", "Xuất 21 bảng thống kê ra Excel."
- **Nút ribbon** (M2): "Thư mục xuất", gợi ý "Mở thư mục Documents\AIchatREVIT\Xuat, nơi AIchatREVIT để file PDF, DWG, IFC, Excel đã xuất."; hộp lỗi
  khi Documents nằm trên ổ mạng hoặc có lối tắt.
- **Tên lệnh trên dòng trạng thái:** M1 "Tìm phần tử", "Đổi loại hàng loạt", "Đổi thông số hàng loạt", "Đánh số lại"; M3 "Vẽ cầu thang xoắn",
  "Vẽ cầu thang theo nét"; M4 "Vẽ tường kính", "Vẽ mái đùn", "Vẽ đường phân phòng"; M5 "Đặt family gắn chủ", "Tìm family trong thư viện",
  "Nạp family".
- **Câu trong hộp hỏi lệnh ghi** (chỉ hiện khi quá ngưỡng hỏi lại): "Đổi loại 60 cửa đi sang M_Single-Flush: D2.", "Đặt 2 thông số cho 60 cửa
  sổ.", "Đánh số lại 60 cửa đi: D01 … D60.", "Vẽ 1 cầu thang xoắn bán kính 1000 mm từ Level 1 lên Level 2.", "Vẽ 1 tường kính, 10 đường
  lưới, 52 đố.", "Vẽ 1 mái đùn dài 10000 mm (kèm 1 mặt phẳng tham chiếu, đừng xoá).", "Đặt 51 family M_Wall Lamp: Standard gắn vào 1 tường.",
  "Nạp family M_Desk từ thư viện Metric Library (1 loại)."
- **Tên khách thấy trong Revit:** mặt phẳng tham chiếu mái đùn "AIchatREVIT roof 1", "AIchatREVIT roof 2"…; bước hoàn tác `AIchatREVIT: <tên lệnh>`;
  tên file xuất không dấu ("A101 - Mat bang tang 1.pdf").

## 6. Quyết định tự chọn (gom, cách rẻ, an toàn, đổi lại được)

Mọi quyết định chi tiết ở mục "Quyết định tự chọn" của bàn giao từng bước. Các quyết định khách có thể cảm nhận:

- **Điểm Đ1–Đ17 của kế hoạch làm theo đề xuất** (mục 7 của `ke-hoach.md`), trong đó: xuất nhỏ không hỏi, IFC và xuất quá 20 mục thì hỏi (Đ1); file
  xuất ở Documents, tên không dấu (Đ2); Excel do add-in tự viết, không thêm thư viện (Đ3); PDF gộp một file (Đ4); IFC2x3 mặc định (Đ5);
  đánh số cửa Claude hỏi kiểu nếu cậu chưa nói (Đ6); số trùng thì từ chối (Đ7); không sửa thông số của loại hàng loạt (Đ8); cho nạp
  family từ thư viện Revit trên máy (Đ9); thiết bị cơ điện đặt được như đồ đạc (Đ10); tường kính thêm đường chia vào từng tường, không
  đổi loại (Đ11); mặt phẳng tham chiếu mái đùn giữ lại (Đ12); cầu thang theo đường đi (Đ13); đánh số gồm cả cửa sổ (Đ17).
- **M0:** một cầu thang mỗi lệnh (số 22 không dùng, vì gộp nhiều thang một bước Ctrl+Z cần chức năng bị test cũ cấm); lệnh xuất khai
  `writes: true` nên bị chặn khi tài liệu chỉ đọc; Documents nằm trên ổ mạng thì từ chối xuất; không đọc được dung lượng ổ thì vẫn cho xuất.
- **M1:** ba lệnh ghi chỉ nhận danh sách id, không nhận bộ lọc (tiết kiệm độ dài danh sách lệnh); `find_elements` trả mọi id khớp (tối đa 2 000);
  phần tử nằm trong group bị từ chối; thông số kiểu "trỏ tới phần tử khác" (tầng, phase) không sửa hàng loạt; chữ dạng số so như số.
- **M2:** tham số tên file là `name`, không phải `file_name`; Excel dựng trong bộ nhớ rồi ghi một lần, không ghi đè; dấu chấm trong tên file
  thành `_`; `combine` với DWG và `dwg_setup` với PDF bị từ chối; view không in được bị bỏ và liệt kê; nút "Thư mục xuất" tạm dùng biểu
  tượng của "Giới thiệu".
- **M3:** bỏ tham số góc xoắn tự chọn (góc luôn tính từ số bậc); chiếu nghỉ thử để Revit tự dựng trước; đường đi ngắn hơn chuẩn thì vẫn
  dựng và nhắc mặt bậc ngắn; mỗi thang khai 1 phần tử cho cổng; ba số thêm M3-a…c.
- **M4:** đoạn và điểm viết `[[x, y], [x, y]]` (mm) cho gọn; tham số biên dạng tên `shape`; loại tường kính bắt buộc nêu; tấm kính và đố không
  tính vào số phần tử cho cổng; loại tường tự chia lưới thì từ chối thêm lưới; biên dạng mái gấp ngược bị từ chối.
- **M5:** một khoá `host_id` thay ba khoá tường / sàn / trần; tham số `rfa` thay `path`; đếm 10 lần nạp ở bộ nhớ phiên, đặt lại khi khách
  gửi tin mới; tìm khi không có thư viện nào trả kết quả rỗng kèm gợi ý, không phải lỗi; tường cong, tường kính, tường xếp chồng từ
  chối; ổ ánh xạ mạng bị bỏ qua.
- **GA, GB, KA, KB, MG:** nhật ký lệnh xuất dùng trường có sẵn "xuất N file vào <thư mục rút gọn>"; gom cả bốn chỗ làm sạch chữ về một hàm;
  lệnh xuất chặt hơn một chút (bỏ cả ký tự định dạng vô hình); giữ tên thư mục xuất trong bộ nhớ Revit để hộp hỏi khớp thư mục thật;
  `Types` vào ảnh chụp hoàn tác.
- **MT:** (1) nhóm `family` bỏ tấm kính và đố của tường kính ở cả hai lệnh bằng một hàm chung (cách gọn nhất, không đổi `tools/list`; không
  thêm nhóm riêng vì cần nới độ dài danh sách lệnh; tấm kính và đố không còn tìm được qua `find_elements` và `list_elements`, số của
  chúng đã có trong kết quả `create_curtain_walls`; đổi lại bằng cách bỏ hai dòng gọi hàm đó); (2) khoảng trắng cuối tên thư viện
  `library` hay đường dẫn `rfa` được cắt đi rồi so với kết quả tìm (không nạp file nào ngoài thư viện), nên "Metric Library " vẫn nạp
  đúng thư viện; (3) số "ngưỡng bậc sâu" không tự thêm, ghi ở bảng mục 4 để chờ duyệt.

## 7. Câu hỏi cho chủ dự án

1. **Duyệt các con số ở mục 4**, nhất là số mới MT-a (nhắc khi mặt bậc cầu thang sâu hơn 1,5 lần mặt bậc của loại thang): duyệt, đổi
   số, hay không làm?
2. **Số 22 (nhiều thang trong một lệnh):** giữ "mỗi lệnh một thang" (Claude gọi nhiều lần, mỗi thang một Ctrl+Z) hay muốn một lệnh nhiều thang
   một Ctrl+Z (phải nới test cũ về `TransactionGroup`, làm ở bước riêng)?
3. **Documents của cậu có đồng bộ OneDrive không?** Nếu có, file xuất cũng lên mây; nếu không muốn thì báo để đổi chỗ xuất (Đ2).
4. **Có giữ việc nạp family từ thư viện Revit trên máy** (Đ9)? Nếu không, bỏ hai lệnh thư viện, phần còn lại của M5 giữ nguyên.
5. **Lời văn hộp hỏi xuất và tên nút "Thư mục xuất"** (mục 5): giữ hay đổi?
6. **Xuất khi tài liệu chỉ đọc:** hiện bị từ chối như lệnh ghi (rẻ, an toàn). Muốn cho xuất từ tài liệu chỉ đọc không?

## 8. Checklist thử tay gộp và rủi ro chính

Checklist từng bước (bấm gì, gõ gì, phải thấy gì): `docs/checklist-m0.md`, `checklist-m1.md`, `checklist-m2.md`, `checklist-m3.md`,
`checklist-m4.md`, `checklist-m5.md`; `build.ps1` chép thành `out/HUONG-DAN-THU-M0.md` … `-M5.md`. Thử ít nhất một đời mỗi nền (2024; 2025
hoặc 2026; 2027). Các rủi ro cần xem kỹ vì Revit giả không bắt được:

- **Hướng đường lưới tường kính** (`checklist-m4.md` bước 3 và 6b): mã giả định đường đứng / ngang theo hướng U / V của Revit; sai thì lỗi và
  không vẽ gì (rollback). Sai một hằng số `M4VerticalIsU` thì sửa được ngay. Thử cả tường nhiều đoạn, dự án đổi gốc toạ độ.
- **Phía mái đùn ra** (bước 4): chiều đùn tính theo pháp tuyến mặt phẳng Revit tạo; kiểm mái ra đúng phía, mặt phẳng tham chiếu "AIchatREVIT roof n".
- **Cầu thang** (`checklist-m3.md`): thang xoắn đủ bậc, chiếu nghỉ chữ L / U / cong (Revit tự dựng hay chiếu nghỉ dự phòng), mặt bậc,
  lan can, một Ctrl+Z bỏ cả thang.
- **Giấy in và xuất** (`checklist-m2.md`): PDF gộp / tách file, cỡ giấy, DWG merged, IFC2x3 mở được bằng phần mềm cậu dùng, Excel mở
  bằng Excel không báo lỗi; bảng thống kê dài; xuất lớn có hỏi; thư mục `Xuat` còn nguyên sau gỡ cài đặt.
- **IFC trong dự án workshared** (bước 5): chưa thử bao giờ; xuất IFC mở Transaction tạm rồi hoàn lại.
- **Thư viện family** (`checklist-m5.md`): thư viện chuẩn của Revit có trên máy; quét có chậm không; nạp bản family của đời Revit mới
  hơn bị từ chối đúng; macro trong family không chạy; thư viện lạ (ổ mạng, lối tắt) bị bỏ qua.
- **Ổ mạng:** Documents hoặc thư viện nằm trên ổ mạng / ổ ánh xạ thì mã từ chối; thử trên máy có ổ mạng.

## 9. Việc chỉ chủ dự án làm được

- Thử tay đợt 2 trên Revit thật theo mục 8 và gửi kết quả theo mẫu ở cuối từng checklist (không gửi file `.rvt` thật).
- Duyệt các con số (mục 4), lời văn (mục 5), điểm Đ1–Đ17 và câu hỏi ở mục 7.
- Cài thư viện family chuẩn của Revit nếu muốn thử nạp (add-in không tải gì).
- Kiểm Documents có đồng bộ OneDrive không.
- Việc luôn phải hỏi: gộp hay đẩy `main`, phát hành, đổi repo sang công khai, chứng thư ký số, gửi gì ra ngoài. Không làm trong bước này.

## 10. Việc còn lại

- Bước test toàn bộ `rvt/test-toan-bo` (khi 17c, NT và MT cùng xong) rồi báo cáo tổng quan dự án.
- Đợi cậu duyệt số MT-a để thêm lời nhắc bậc sâu cho cầu thang theo nét.
- Sửa theo kết quả thử tay trên Revit thật (vòng V0 của kế hoạch khi cậu gửi lỗi).
- Lỗi còn lại sau lượt sửa của MT: không còn lỗi hành vi đã biết; còn lại là các việc cần Revit thật (mục 3).
