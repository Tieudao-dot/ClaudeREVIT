# Bàn giao bước MT: test cuối đợt nâng cấp 2

Nhánh `rvt/m-test-tong`, tách từ `rvt/m-gop-cuoi` (MG, commit mã `c1ad785`; quy tắc `rvt/quy-tac-lam-viec` đã có sẵn). Agent làm bước này
chưa viết hay test bước nào của đợt 2. **Chưa chạy trên Revit thật.** Báo cáo cho chủ dự án: `docs/nang-cap-2/bao-cao.md`.

## Đã kiểm gì

- Test thử phá chỗ giao nhau mới, `tests/AIchatREVIT.Tests/Gop/MtTests.cs` (51 ca kể cả theory):
  - skill dặn "không cần hỏi, không giới hạn" × lệnh gắn đèn (M5) × nạp family × xuất: vẫn hỏi quá ngưỡng, IFC vẫn hỏi, nạp và xuất lần
    11 vẫn bị từ chối, lượt mới đếm lại;
  - xuất IFC có hỏi không đặt lại cộng dồn: dầm sau đó vẫn hỏi với số "trước đó" đúng; bấm Không thì không giữ chỗ xuất;
  - tên dự án rất dài hoặc lạ (5 000 ký tự, tên 8.3, emoji, dấu chấm, ký tự đảo chiều, dấu kết hợp) ra đúng một thư mục con an toàn;
  - 27 kiểu `rfa` độc và các tên thư viện độc cho `load_family`: bị từ chối hoặc chỉ nạp đúng file thư viện, không đổi mô hình, không
    mở Transaction;
  - 36 lệnh ghi / xuất khi Xem trước chặn đều để lại dòng "Sẽ làm" tiếng Việt;
  - `tools/list`: 50 lệnh, 77 776 / 80 000 ký tự;
  - tĩnh: nhóm `family` của hai lệnh dùng cùng một hàm `IsCurtainWallPart`;
  - ghim mọi con số khách gặp của đợt 2 đúng bảng chờ duyệt (đổi số trong mã mà không sửa test thì đỏ);
  - tìm thư viện không nêu `limit` trả đúng 50 mỗi trang, trang kế trả phần còn lại.
- Mọi lệnh ghi / xuất có mẫu `WriteToolSamples`, một bước Ctrl+Z, không tham số confirm / force / skip, chữ khách tiếng Việt, lỗi trả về
  tiếng Anh kèm gợi ý: các test hiện có (`SafetyBypassTests`, `StaticRulesTests`, `M0StaticTests`) vẫn xanh, không phải sửa.
- Bộ cài: `installer/check-package.ps1` trên bản build bốn đời: "OK, 95 files in 4 Revit version folders, none forbidden, 2 sample
  skills in each"; thử cài thật kiểm `Documents\AIchatREVIT\Xuat` còn nguyên sau gỡ cài đặt: do CI Windows chạy (xem mục CI).

## Lỗi tìm và sửa

| # | Lỗi | Sửa |
| --- | --- | --- |
| 1 | Việc MG chuyển: nhóm `family` của `find_elements` và `list_elements` gồm cả tấm kính và đố của tường kính (cùng là `FamilyInstance` trên Revit thật), mặt tiền kính có hàng trăm cái làm số "family" phình ra | Thêm `RevitCompat.IsCurtainWallPart`, dùng ở `RevitElementQuery.IsOtherFamily` (cho `list_elements`) và `RevitBackend.M1KindOf` (cho `find_elements`); không đổi mô tả lệnh nên `tools/list` giữ nguyên |
| 2 | Lỗ hổng test (do cấy lỗi M23): mặc định DWG `DwgMergedViews` đổi `true` thành `false` không test nào đỏ | Thêm `ConSoKhachGap_GhimDungBangChoDuyet` |
| 3 | Lỗ hổng test (do cấy lỗi M46): trang mặc định tìm thư viện 50 đổi thành 51 không test nào đỏ | Thêm `ThuVien_TimKhongNeuLimit_TraDung50MoiTrang_VaTrangKeTraPhanConLai` |

Không thấy lỗi hành vi khác trong mã đợt 2: các thử phá mới đạt ngay ở lần chạy đầu (trừ sai sót của chính test, đã sửa trong test).

## Cấy lỗi

46 lỗi hiệu lực, mỗi lỗi chạy trong bản sao ngoài repo (`dotnet test` đầy đủ), phục hồi sau mỗi lỗi:

| Kết quả | Số |
| --- | --- |
| Bị test bắt ngay | 41 |
| Lọt, là lỗ hổng test thật (đã thêm test, chạy lại thì bắt) | 2 (M23, M46) |
| Lọt, lỗi tương đương (kiểm dư, kết quả không đổi) | 2 (M11 `HasParentSegment` dư vì `SegmentProblem` đã chặn; M26 kiểm số đường lưới theo hướng dư vì kiểm tổng bao hết) |
| Không kiểm được trên Linux | 1 (M15 `IsMappedNetworkDrive`, ổ ánh xạ mạng chỉ có ở Windows) |

Hai lỗi bị loại vì không hiệu lực (không tìm thấy chuỗi để sửa, hoặc mã không biên dịch). Các số khách gặp dạng trần (`*10`) bị luật
literal bắt; dạng `+1` bị test hành vi bắt. Chỗ cấy: cổng an toàn (ngưỡng, cộng dồn, IFC, xuất mỗi lượt), thư mục xuất và tên dự án, đường
dẫn và thư viện family, Xem trước, nhật ký, lệnh M1–M5, các con số.

## Build và test

- Build add-in bốn đời (`-p:RevitVersion=2024` … `2027`): 0 cảnh báo, 0 lỗi mỗi đời.
- `dotnet test tests/AIchatREVIT.Tests -c Release` (cloud Linux, net10.0): **2811/2811**, 0 lỗi (trước MT: 2760/2760).
- `dotnet build tests/AIchatREVIT.Tests -c Release -p:AllTestFrameworks=true`: 0 cảnh báo, 0 lỗi (kiểm biên dịch net48, net8.0, net10.0).
- Node: `node --test server/apps-script/test/*.test.js`: `# pass 139`, `# fail 0`.
- `tools/list` trước và sau MT: 50 lệnh, 77 776 / 80 000 ký tự (còn 2 224); không nới trần.

## CI

Lần chạy `48514483674` trên commit mã `c3f7d59`: **xanh** (lượt đầu, không phải rerun, không sửa theo CI). Đọc từ log: `Total tests: 2811`
(ba lần: net48, net8.0, net10.0), Node `# pass 139`, `RESULT: all checks passed.`, `UI snapshot exit=0`, bước ký thử `SIGNTEST` đạt
(41 file, chứng thư thử đã xoá), thử cài thật đạt: `Documents\AIchatREVIT\Xuat` (file đã xuất và ghi chú của khách) còn nguyên sau gỡ
cài đặt và cài đè. Đọc bằng `gh api repos/Tieudao-dot/ClaudeREVIT/actions/runs?branch=rvt/m-test-tong`.

## Con số chờ chủ dự án duyệt

Toàn bộ bảng ở `docs/nang-cap-2/bao-cao.md` mục 4. Số mới của MT: **ngưỡng bậc sâu cầu thang theo nét**, đề xuất 1,5 lần mặt bậc của
loại thang (loại 250 mm thì nhắc từ 375 mm); chưa đưa vào mã. Nếu duyệt, gắn ở `Groups/StairsSketchTools.cs` quanh chỗ nhắc `tread_note`
(hiện chỉ nhắc khi mặt bậc ngắn hơn loại thang trừ dung sai), thêm số vào `ToolLimits` và vào test ghim.

## Quyết định tự chọn

1. Tách tấm kính / đố khỏi nhóm `family` bằng một hàm chung ở cả hai lệnh, không thêm nhóm riêng (nhóm mới cần nới mô tả nên đụng trần 80
   000). Đổi lại bằng cách bỏ hai chỗ gọi hàm.
2. Ghim con số bằng test thay vì đổi mã: đổi số phải sửa test cùng lúc.
3. Bỏ ca "Metric Library " (dấu cách cuối) khỏi test tên thư viện độc: khoảng trắng cuối được cắt rồi so với đúng thư viện, vô hại.

## Chưa kiểm được

Giống `docs/nang-cap-2/bao-cao.md` mục 3: mọi thứ cần Revit thật (xuất PDF / DWG / IFC / Excel thật, hướng đường lưới tường kính, phía
mái, cầu thang, nạp family thật, tốc độ quét thư viện, IFC workshared), ổ ánh xạ mạng, Claude Code thật, test net48 và net8.0 chỉ ở CI.

## Lỗi còn lại

Không còn lỗi hành vi đã biết sau lượt sửa. Còn mở: các việc cần Revit thật (mục "Chưa kiểm được") và số ngưỡng bậc sâu cầu thang chờ duyệt.
