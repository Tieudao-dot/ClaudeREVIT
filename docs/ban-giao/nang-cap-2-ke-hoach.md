# Bàn giao: kế hoạch đợt nâng cấp 2 (09/12/2026)

## Tiến độ

| Việc | Trạng thái |
| --- | --- |
| Đọc quy tắc, kế hoạch đợt 1, chỗ cắm N0, mã `Tools.Core` / `Tools` liên quan | xong |
| Tra API trong `RevitAPI.xml` / `RevitAPIUI.xml` bốn đời (2024.0.0, 2025.0.2, 2026.0.4, 2027.0.0) | xong |
| Gộp `origin/rvt/quy-tac-lam-viec` (`290e327`: triển khai ngay, không chờ duyệt) | xong, commit gộp `2024c9a` |
| Viết `docs/nang-cap-2/ke-hoach.md` | xong |
| Commit, đẩy `rvt/nang-cap-2-ke-hoach` | xong (hash ở tin báo cáo) |

Nhánh `rvt/nang-cap-2-ke-hoach`, tách từ `617d620` (cuối test N0), có quy tắc `388ced1` rồi gộp `290e327`. Chỉ đổi tài liệu
nên CI tự bỏ qua.

## Đã làm

Kế hoạch đợt 2 ở `docs/nang-cap-2/ke-hoach.md`, cùng khung với kế hoạch đợt 1:

- **15 lệnh MCP mới** trong 5 đợt tính năng:
  - M1 sửa hàng loạt và đánh số: `find_elements`, `change_types`, `set_parameters_by_filter`, `renumber_elements`;
  - M2 xuất bản: `export_sheets` (PDF / DWG), `export_ifc`, `export_schedules` (`.xlsx` tự viết), cùng nút ribbon "Thư mục
    xuất";
  - M3 cầu thang: `create_spiral_stairs`, `create_sketched_stairs`;
  - M4 tường kính, mái, phòng: `create_curtain_walls`, `create_extrusion_roof`, `create_room_separation_lines`;
  - M5 family: `place_hosted_families`, `find_library_families`, `load_family`.
- **Đợt chuẩn bị M0:** chỗ cắm hậu tố `M<k>`, thêm `WriteScope.Export` / `ExportTemporaryTransaction` (IFC cần Transaction
  đang mở nên mở Transaction rồi luôn huỷ), lý do hỏi `LargeExport`, thư mục xuất an toàn, `SafePaths`, `TypeKind`
  tường kính / đố.
- **Vòng V0** sửa theo kết quả thử tay: mẫu gửi lỗi, bốn mức phân loại, chia agent theo ba vùng file, cách test và gộp,
  không chặn đợt nào.
- **Thứ tự:** M0 → test M0 (KM0) → lượt A (M1, M2, M3) → GA, test, KA → lượt B (M4, M5) → GB, test, KB → MG (gộp với NT
  của đợt 1) → MT (test cuối đợt 2). Sau đó là `rvt/test-toan-bo`, không thuộc kế hoạch này.
- **Bắt đầu sớm nhất:** M0 chạy ngay sau K1 của đợt 1. Lệnh của đợt 2 chỉ thêm file mới nên không chồng với N4–N10, 17b,
  17c. Đợt 1 và đợt 2 chung tối đa 3 agent, đợt 1 được ưu tiên (mục 3.2, 3.3).
- **Brief giao việc** từng bước ở mục 3.7 (nhánh, xuất phát, file được sửa, test, điều kiện xong).
- **36 con số** (mục 6) và **17 điểm cần chốt** (mục 7). Mỗi số và mỗi điểm có đề xuất dùng được ngay.

## Quyết định tự chọn khi viết kế hoạch

- **Lệnh xuất đi cùng đường với lệnh ghi** (`writes: true`, khai 0 phần tử, scope riêng) để xem trước, nhật ký và từ chối
  tài liệu chỉ đọc cùng áp dụng. Hệ quả: tài liệu chỉ đọc không xuất được. Ghi vào rủi ro; đổi được bằng một cờ ở M0.
- **Không đổi thời gian chờ lệnh**, vì phần đó nằm ở `McpHost.cs` / `ToolService.cs` mà N6 và N10 đang sửa. Xuất dài thì
  giới hạn số sheet mỗi lần (Đ16).
- **Nút "Thư mục xuất" đặt ở ribbon (M2)**, không đặt trong khung chat, vì khung chat đang bị N7, N8, 17b sửa. Kế hoạch ban
  đầu định làm đợt M6 sau NT; nay bỏ M6 để bớt một đợt.
- **Thứ tự lấy chỗ trong lượt A:** M3 trước vì rủi ro cao nhất, rồi M2, rồi M1.
- **Hậu tố `M<k>`** cho file, nhóm và chỗ giữ, để không trùng `Nc<N>` của đợt 1.

## Chưa kiểm được

- **Trang Autodesk không đọc được.** Proxy trả 403 cho <https://help.autodesk.com/view/RVT/2025/ENU/> và
  <https://www.revitapidocs.com/2025/> (thử 09/12/2026). Mọi kết luận về API chỉ dựa trên XML trong gói NuGet, tức là có
  mặt và mô tả.
- **Hành vi trên Revit thật chưa thử.** Các điểm ghi "cần kiểm" ở mục 4:
  - hướng U/V và toạ độ điểm khi thêm lưới tường kính;
  - pháp tuyến của mặt phẳng tham chiếu cho mái đùn;
  - `NewReferencePlane` có nhận view rỗng không;
  - `load_family` có cần Transaction không;
  - macro trong `.rfa` có chạy khi nạp không;
  - IFC có xuất được khi có phần tử workshared do người khác giữ không.
- **Mã N1–N3 chưa lên GitHub.** Cách M3 dùng `RunStairsScope` của N2 chỉ suy từ kế hoạch đợt 1. M0 phải đọc mã thật và
  tổng quát hoá nếu cần (việc 8 của M0).
- **Độ dài `tools/list` sau đợt 1 chỉ là ước tính** (khoảng 52 000 ký tự). M0 đo lại.

## Con số chờ chủ dự án duyệt / Điểm cần chốt

Xem mục 6 (36 số) và mục 7 (Đ1–Đ17) của `docs/nang-cap-2/ke-hoach.md`. Chuỗi làm theo đề xuất ngay.

## Thời gian

Ước thời gian chạy máy của đợt 2 khoảng 16 giờ (từ 12 đến 24 giờ), khoảng 27 giờ công agent. Mỗi vòng V0 thêm khoảng 3,5–5
giờ máy. Phần tốn nhất khi viết kế hoạch là tra API trong XML bốn đời và đối chiếu file với đợt 1. Không xem được số token
chính xác.
