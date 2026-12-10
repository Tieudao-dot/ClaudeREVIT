# Danh sách các bản bộ cài AIchatREVIT

File này liệt kê mọi bản bộ cài AIchatREVIT do CI dựng ra và chạy xanh. Mỗi dòng ghi: nhánh, commit, lần chạy CI kèm
link, tên artifact, kết quả test, ngày.

- **Người giữ:** phiên cloud bộ cài (`gd6-bo-cai`, `session_01D56HmEyb8JRc1bDRZUsws2`), kiêm thread "Lưu trữ bộ cài"
  từ 09/12/2026. Có bản bộ cài mới thì phiên này thêm dòng rồi báo chủ dự án.
- **Nguồn:** lấy bằng `gh api` các lần chạy CI xanh trên nhánh `rvt/*` có dựng bộ cài, đọc nhật ký CI để lấy số test.
  Không tải file cài về, không tạo release, tag hay PR.
- **Nơi lưu:** nhánh riêng `rvt/luu-tru-bo-cai`, tách từ `rvt/quy-tac-lam-viec`, không gộp vào nhánh khác. Đây là quyết
  định tự chọn của luồng chính; chủ dự án đổi được.
- **Cách tải và cài:** xem `docs/bo-cai/HUONG-DAN-CAI-DAT.md`.

Cập nhật lần cuối: 10/12/2026, 17:40 UTC.

## Bản nên dùng

**Bản mới nhất: dòng số 11** (nhánh `rvt/bc-fix-trang-du-lieu`, commit mã `8d55fbf`, ngày 10/12/2026), thay cho bản
`55194ef`. Lần chạy CI [48603528115](https://github.com/Tieudao-dot/ClaudeREVIT/actions/runs/48603528115) xanh: 3176 test mỗi nền, thử cài cả hai bản đạt (505 điểm kiểm, 0 lỗi). Hai
artifact (đăng nhập GitHub `Tieudao-dot` mới tải được; hết hạn 24/12/2026):

1. **Bản THỬ, cài trước:** `AIchatREVIT-SetupThu-8d55fbfa38484f4b5197dadb7ca329b3f8a9a191` (2 302 506 byte), file
   `AIchatREVIT-Setup-0.0.1-thu.exe`. Không có quản lý thiết bị: không trang dữ liệu, không kích hoạt, không kiểm khóa
   hay hạn dùng. **Chỉ để thử, không phát hành.**
   Link tải thẳng: <https://github.com/Tieudao-dot/ClaudeREVIT/actions/runs/48603528115/artifacts/16433247931>
2. **Bản đầy đủ:** `AIchatREVIT-Setup-8d55fbfa38484f4b5197dadb7ca329b3f8a9a191` (2 302 513 byte), file
   `AIchatREVIT-Setup-0.0.1.exe`. Có quản lý thiết bị; đã sửa bố cục trang "Dữ liệu add-in gửi cho chủ plugin": ô
   "Tôi đồng ý" luôn thấy.
   Link tải thẳng: <https://github.com/Tieudao-dot/ClaudeREVIT/actions/runs/48603528115/artifacts/16433802043>

**Nên cài bản thử trước** để thử khung chat và lệnh vẽ mà không vướng bước kích hoạt thiết bị; thử bản đầy đủ sau.
Hai bản cùng cài vào một chỗ nên bản sau cài đè bản trước (xem hướng dẫn cài, mục "Cài đè").

Chưa bản nào được thử trên Revit thật. Bản `55194ef` (dòng 10) vẫn tải được tới 24/12/2026 nhưng không còn nên dùng.

## Bảng các bản

Giờ ghi theo UTC (giờ Việt Nam cộng 7 tiếng). Artifact của GitHub tự xoá sau 14 ngày (các bản dòng 1–9 hết hạn ngày
**23/12/2026**, dòng 10, 11 hết hạn **24/12/2026**). Hết hạn thì xem mục "Artifact hết hạn" trong hướng dẫn cài.

Cột **Test**: số test tự động đạt / tổng số, trên ba nền: net48 (Revit 2024), net8 (Revit 2025, 2026), net10 (Revit
2027). Mọi bản trong bảng đều 0 test hỏng. Số test ở dòng 10 nhiều hơn hẳn vì có thêm các đợt nâng cấp.

Cột **Thử cài**: số điểm kiểm đạt ở bước CI "Thử cài, cài đè, gỡ, cài lại bộ cài". Bước này chạy trên máy Windows của
GitHub, có cả tài khoản Windows thường; Revit ở đó là giả, không có Revit thật.

| # | Ngày (UTC) | Nhánh | Commit mã | Phiên bản | Lần chạy CI | Artifact file cài | Test (net48 / net8 / net10) | Thử cài | Ghi chú |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 1 | 09/12/2026 02:35 | `rvt/gd6-bo-cai` | `afb15aa` | 0.0.1 | [48214249929](https://github.com/Tieudao-dot/ClaudeREVIT/actions/runs/48214249929) | `AIchatREVIT-Setup-afb15aaa644a5e5a415c0c76f5d8bb3110114e5f` | 443 / 443 / 443 | 79 đạt, 0 lỗi | Bản bộ cài đầu tiên (giai đoạn 6). Chỉ có khung chat và kết nối Claude Code, chưa có lệnh vẽ |
| 2 | 09/12/2026 04:03 | `rvt/gd6-test` | `49895cf` | 0.0.1 | [48225540719](https://github.com/Tieudao-dot/ClaudeREVIT/actions/runs/48225540719) | `AIchatREVIT-Setup-49895cf774a08da28224b81bc8d75eb55620d8be` | 444 / 444 / 444 | 151 đạt, 0 lỗi | Bản đã qua test giai đoạn 6 (sửa 4 lỗi bộ cài). Chưa có lệnh vẽ |
| 3 | 09/12/2026 09:03 | `rvt/gop-gd4-gd5-gd6` | `45d0043` | 0.0.1 | [48266789627](https://github.com/Tieudao-dot/ClaudeREVIT/actions/runs/48266789627) | `AIchatREVIT-Setup-45d0043b91ca413f148de6193bb6fe84c4a4c924` | 1023 / 1025 / 1025 | 203 đạt, 0 lỗi | Gộp giai đoạn 4 (an toàn, hoàn tác), 5 (Skill vẽ) và 6 (bộ cài). Bản đầu có lệnh vẽ và skill mẫu |
| 4 | 09/12/2026 09:42 | `rvt/gd7-kiem-thu` | `ad97f94` | 0.0.1 | [48273538502](https://github.com/Tieudao-dot/ClaudeREVIT/actions/runs/48273538502) | `AIchatREVIT-Setup-ad97f944d9e1b653054de765f9bff18db5f162e5` | 1054 / 1054 / 1054 | 203 đạt, 0 lỗi | Giai đoạn 7 (kiểm thử nghiệm thu) |
| 5 | 09/12/2026 10:02 | `rvt/anh-giao-dien` | `440616a` | 0.0.1 | [48277009316](https://github.com/Tieudao-dot/ClaudeREVIT/actions/runs/48277009316) | `AIchatREVIT-Setup-440616acc59a08c2a8866660d90f1ca36b5148bd` | 1026 / 1028 / 1028 | 203 đạt, 0 lỗi | Nhánh chụp ảnh giao diện. Bước chụp ảnh bị dừng giữa chừng (khung chat lỗi khi vẽ thanh cuộn, sửa ở dòng 7; CI vẫn xanh vì bước này không chặn CI). Không nên dùng |
| 6 | 09/12/2026 10:07 | `rvt/gd7-test` | `293c03a` | 0.0.1 | [48277883435](https://github.com/Tieudao-dot/ClaudeREVIT/actions/runs/48277883435) | `AIchatREVIT-Setup-293c03addcb67fc7fed5e416014c1f4445fbc250` | 1062 / 1062 / 1062 | 203 đạt, 0 lỗi | Bản đã qua test giai đoạn 7 (sửa 8 lỗi) |
| 7 | 09/12/2026 10:09 | `rvt/anh-giao-dien` | `c6c7e43` | 0.0.1 | [48278265856](https://github.com/Tieudao-dot/ClaudeREVIT/actions/runs/48278265856) | `AIchatREVIT-Setup-c6c7e43db6adeccf53742181ead7d6921a594f4a` | 1027 / 1029 / 1029 | 203 đạt, 0 lỗi | Nhánh chụp ảnh giao diện: sửa lỗi thanh cuộn làm khung chat lỗi khi vẽ. Bước chụp ảnh còn 4 ảnh trắng (CI vẫn xanh) |
| 8 | 09/12/2026 10:30 | `rvt/anh-giao-dien` | `2a69642` | 0.0.1 | [48281872849](https://github.com/Tieudao-dot/ClaudeREVIT/actions/runs/48281872849) | `AIchatREVIT-Setup-2a696426e995da652212b9ab5c8d6273214a1d75` | 1027 / 1029 / 1029 | 203 đạt, 0 lỗi | Nhánh chụp ảnh giao diện, bản cuối (32 ảnh giao diện sáng / tối) |
| 9 | 09/12/2026 10:45 | `rvt/test-tong` | `d5d8791` | 0.0.1 | [48284364637](https://github.com/Tieudao-dot/ClaudeREVIT/actions/runs/48284364637) | `AIchatREVIT-Setup-d5d87916800beb0602ba09d5ce9dc966b25441ad` | 1112 / 1112 / 1112 | 203 đạt, 0 lỗi | Đã qua test tổng thể (gộp giai đoạn 7 và nhánh ảnh giao diện) |
| 10 | 10/12/2026 12:40 | `rvt/test-toan-bo` | `55194ef` | 0.0.1 | [48548016174](https://github.com/Tieudao-dot/ClaudeREVIT/actions/runs/48548016174) | `AIchatREVIT-Setup-55194ef160bf5d5714c3b0637236a3de2c4910b3` | 3172 / 3172 / 3172 | 261 đạt, 0 lỗi | Bản thử cuối chuỗi, đã qua test toàn bộ. Hết hạn 24/12/2026 |
| 11 | 10/12/2026 17:23 | `rvt/bc-fix-trang-du-lieu` | `8d55fbf` | 0.0.1 | [48603528115](https://github.com/Tieudao-dot/ClaudeREVIT/actions/runs/48603528115) | đầy đủ `AIchatREVIT-Setup-8d55fbfa38484f4b5197dadb7ca329b3f8a9a191`; thử `AIchatREVIT-SetupThu-8d55fbfa38484f4b5197dadb7ca329b3f8a9a191` | 3176 / 3176 / 3176 | 505 đạt, 0 lỗi (cả hai bản) | **Bản nên dùng.** Sửa trang dữ liệu; thêm bản THỬ không quản lý thiết bị (cài trước). Hết hạn 24/12/2026 |

## Ghi chú

- **Mọi bản đều tên file `AIchatREVIT-Setup-0.0.1.exe`**, vì số phiên bản chưa đổi (số `0.0.1` còn chờ chủ dự án duyệt;
  đề xuất `0.1.0` khi phát hành). Phân biệt các bản bằng đoạn commit ở cuối tên artifact. Cài bản sau đè lên bản trước
  được; bộ cài cập nhật luôn mọi đời Revit đã có AIchatREVIT.
- **Mỗi lần chạy CI có hai artifact chứa file cài:**
  - `AIchatREVIT-Setup-<commit>`: chỉ có file cài, khoảng 1,7–1,9 MB. Nên tải cái này.
  - `AIchatREVIT-addin-<commit>`: cả thư mục `out/` (bản add-in từng đời, kết quả kiểm), khoảng 2,8–4,7 MB. File cài nằm
    ở `installer/AIchatREVIT-Setup-0.0.1.exe` bên trong.
  - Từ dòng 3 trở đi, CI còn có artifact `AIchatREVIT-pdf-probe-<commit>` (thử tạo PDF của skill). Từ dòng 5 trở đi có
    thêm `AIchatREVIT-ui-<commit>` (ảnh giao diện, trừ dòng 6). Hai loại này không chứa file cài.
- **Chưa ký số:** khi mở file cài, Windows hiện cảnh báo SmartScreen. Lần đầu nạp add-in, Revit hiện hộp "Unsigned
  Add-In". Cách bấm qua có trong hướng dẫn cài.
- **Chỉ ghi lần chạy CI xanh.** Các lần CI đỏ, hoặc xanh trên nhánh không dựng bộ cài, không vào bảng. Nhánh không có bộ
  cài là các nhánh giai đoạn 0 → 5 trước bước gộp và nhánh máy chủ quản lý thiết bị.
- **Chưa thử trên Revit thật:** chưa bản nào được thử bằng tay trên máy có Revit. Checklist thử tay nằm ở
  `docs/checklist-gd6.md` trên nhánh của từng bản (bản mới nhất: nhánh `rvt/test-tong`).

## Cách cập nhật danh sách (cho phiên giữ file)

1. Lấy các lần chạy CI xanh: `gh api 'repos/Tieudao-dot/ClaudeREVIT/actions/runs?status=success&per_page=100'`. Lọc nhánh
   `rvt/*`.
2. Với lần chạy mới, xem artifact: `gh api repos/Tieudao-dot/ClaudeREVIT/actions/runs/<id>/artifacts`. Có
   `AIchatREVIT-Setup-<commit>` thì lần đó có bộ cài.
3. Đọc nhật ký CI: `gh api repos/Tieudao-dot/ClaudeREVIT/actions/jobs/<job_id>/logs`. Lấy các dòng `Total tests:` /
   `Passed:` (ba nền, thứ tự net48, net8, net10) và dòng `RESULT: all checks passed.` của bước thử cài. Đếm các dòng
   `ok [`, và kiểm không có dòng `FAIL [`.
4. Phiên bản lấy ở `<Version>` trong `Directory.Build.props` của commit đó.
5. Thêm dòng vào bảng, sửa mục "Bản nên dùng" nếu bản mới hơn đã qua bước test. Commit chỉ sửa tài liệu, đẩy lên
   `rvt/luu-tru-bo-cai`, rồi báo chủ dự án ngắn gọn.
