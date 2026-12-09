# Checklist thử tay giai đoạn 3 (Claude vẽ được trong Revit)

Dành cho chủ dự án, làm trên máy Windows có cài Revit. Không cần biết lập trình. Mục đích: xem Claude **đọc và vẽ thật**
trong mô hình Revit qua khung chat AIchatREVIT: lưới trục, tường, sàn, cột, cửa, sửa thông số, xoá có hỏi trước; mỗi
lệnh là đúng một bước Ctrl+Z; Revit bận thì Claude báo "Revit đang bận" và lệnh **không** tự chạy sau đó.

Đây là lần đầu các lệnh chạy trên Revit thật: tớ chỉ thử được bằng một Revit giả, nên mọi bước dưới đây đều quan trọng.
Thấy gì khác "Phải thấy" thì chụp màn hình và ghi lại (câu đã gõ, Claude trả lời gì, Revit hiện gì).

Thử trên ít nhất một đời Revit (tốt nhất mỗi nhóm một đời):

| Nhóm | Đời Revit | Thư mục trong bản build |
| --- | --- | --- |
| Nhóm cũ (.NET Framework 4.8) | Revit 2024 | `Revit2024` |
| Nhóm .NET 8 | Revit 2025 hoặc 2026 | `Revit2025` hoặc `Revit2026` |
| Nhóm .NET 10 | Revit 2027 | `Revit2027` |

Thời gian: khoảng 45–60 phút cho đời đầu tiên, 20 phút cho mỗi đời sau (làm bước 2, 3, 5).

## Chuẩn bị

- Máy đã cài Claude Code và **đã đăng nhập** bằng tài khoản Claude trả phí (làm theo checklist giai đoạn 2 nếu chưa).
- Mạng Internet.
- **Không dùng dự án thật.** Mọi bước dùng dự án mới tạo từ template mặc định của Revit (File → New → Project, chọn
  template có sẵn, đơn vị mét / milimét). Template mặc định thường có sẵn loại tường, sàn, cửa đi, cửa sổ, cột. Nếu
  template thiếu loại nào, Claude sẽ báo và liệt kê loại có sẵn: đó là đúng.
- Một file family bất kỳ (`.rfa`, vd trong thư mục thư viện của Revit) để thử bước 7.

## Bước 1. Tải và chép bản build

1. Mở repo `Tieudao-dot/ClaudeREVIT` trên GitHub (tài khoản `Tieudao-dot`), tab **Actions**.
2. Bấm lần chạy **CI** mới nhất của nhánh **`rvt/gd3-mcp`** (hoặc nhánh mới hơn luồng chính báo).
3. Dấu tích xanh: làm tiếp. Dấu X đỏ: bấm vào bước có dấu X, chụp phần chữ đỏ gửi lại; vẫn tải bản build nếu có.
4. Cuối trang, mục **Artifacts**, tải `AIchatREVIT-addin-…` (file `.zip`). Chuột phải → **Properties** → tích
   **Unblock** nếu có → **OK**. Giải nén.
5. Đóng Revit. **Windows + R**, gõ `%AppData%\Autodesk\Revit\Addins\2025`, Enter (đời khác thay số).
6. **Xoá** file `AIchatREVIT.addin` và thư mục `AIchatREVIT` cũ (nếu có), rồi chép **cả hai** thứ trong thư mục
   `Revit2025` của bản giải nén sang. Trong thư mục `AIchatREVIT` mới phải có **8** file `.dll` bắt đầu bằng
   `AIchatREVIT.` (thêm `AIchatREVIT.Tools.Core.dll` so với giai đoạn 2).

## Bước 2. Claude đọc được mô hình

1. Mở Revit (hộp **Security - Unsigned Add-In** thì bấm **Always Load**). Tạo dự án mới từ template mặc định. Mở mặt
   bằng **Level 1** (Project Browser → Floor Plans → Level 1). Tab **AIchatREVIT** → **Chat**.
2. Gõ `Mô hình này có những tầng nào, cao độ bao nhiêu?`, Enter.
   - **Phải thấy:** dòng trạng thái có lúc hiện **"Claude đang dùng lệnh Xem danh sách tầng…"** (hoặc "Đọc thông tin mô
     hình…"); Claude trả lời đúng tên các tầng và cao độ bằng **mm** như trong Revit (vd Level 1: 0 mm, Level 2: 4000
     mm; số thật tuỳ template).
   - **Không** có tin đỏ "chưa nối được với Revit" / "chưa mở được kết nối". Nếu có: chụp lại cả tin đó.
3. Gõ `Dự án có những loại tường nào?`. **Phải thấy:** danh sách khớp với Properties → Type Selector khi chọn công cụ
   Wall trong Revit, có bề dày mm.

## Bước 3. Lưới trục 5 x 4 bước 6 m và tường (kịch bản chính)

1. Gõ (một tin):

   ```
   Vẽ lưới trục 5 x 4: 5 trục số cách nhau 6 m theo phương X, 4 trục chữ cách nhau 6 m theo phương Y, gốc ở (0,0).
   Rồi vẽ tường bao quanh theo 4 trục biên ở Level 1, dùng loại tường mặc định, cao tới Level 2.
   ```

2. **Phải thấy** (ở mặt bằng Level 1; gõ `ZF` hoặc bấm đúp con lăn chuột để thu toàn bộ hình):
   - 9 trục: **1, 2, 3, 4, 5** (dọc) và **A, B, C, D** (ngang), không có chữ I hay O.
   - 4 tường chạy theo trục 1, 5, A, D, khép kín hình chữ nhật.
   - Claude báo lại số trục, số tường, chiều dài từng tường (24000 mm và 18000 mm), chiều cao (bằng khoảng cách Level 1
     → Level 2), và **tóm tắt** cuối câu trả lời.
3. Đo kiểm: tab **Modify** → **Measure** (thước) → **Measure Between Two References**, bấm trục 1 rồi trục 2.
   **Phải thấy:** **6000** mm. Đo trục A tới D: **18000** mm. Đo trục 1 tới 5: **24000** mm.
4. Bấm vào một bức tường, xem **Properties**: **Base Constraint** = Level 1, **Top Constraint** = Up to level: Level 2.
5. **Ctrl+Z một lần.** **Phải thấy:** cả 4 tường biến mất cùng lúc, trục vẫn còn. Bấm mũi tên cạnh nút Undo trên thanh
   công cụ nhanh: các bước có tên **"AIchatREVIT: create_walls"**, **"AIchatREVIT: create_grids"**. **Ctrl+Z lần nữa**:
   cả 9 trục biến mất cùng lúc. **Ctrl+Y** hai lần để lấy lại.

## Bước 4. Mỗi lệnh một câu

Gõ từng câu dưới đây (theo thứ tự, trên dự án của bước 3). Mỗi câu xong, kiểm cột "Phải thấy". Dòng trạng thái lúc
Claude làm việc phải hiện tên lệnh tiếng Việt ở cột 2.

| # | Gõ câu | Trạng thái hiện | Phải thấy |
| --- | --- | --- | --- |
| 1 | `Cho tớ thông tin tổng quan của mô hình.` | Đọc thông tin mô hình | Tên dự án, đời Revit, mặt bằng đang mở, số tường, số trục. |
| 2 | `Liệt kê các tầng.` | Xem danh sách tầng | Đúng tên và cao độ mm. |
| 3 | `Dự án có loại cửa đi nào?` | Xem danh sách loại | Đúng các loại cửa đi trong Type Selector. |
| 4 | (Chọn 2 bức tường bằng chuột, giữ Ctrl) `Tớ đang chọn gì?` | Đọc các phần tử đang chọn | "2 tường", đúng loại tường, đúng tầng. |
| 5 | `Tạo thêm tầng Level 3 cao độ 8000 mm.` | Tạo tầng | Elevation view có Level 3 ở 8000; Project Browser có mặt bằng Level 3. |
| 6 | `Vẽ thêm trục X1 từ (0,-3000) tới (24000,-3000).` | Vẽ lưới trục | Một trục ngang tên X1 dài 24000 mm. |
| 7 | `Vẽ tường dày nhất có sẵn từ (6000,0) tới (6000,18000) ở Level 1, cao 2700 mm.` | Vẽ tường | Tường dọc theo trục 2, Unconnected Height 2700. |
| 8 | `Vẽ sàn theo 4 trục biên ở Level 1.` | Vẽ sàn | Một sàn 24 x 18 m; Claude báo diện tích **432 m²**. |
| 9 | `Đặt cột ở tất cả giao điểm trục, từ Level 1 lên Level 2.` | Đặt cột | 20 cột ở 20 giao điểm; xoay mặt bằng 3D thấy cột cao tới Level 2. |
| 10 | `Đặt một cửa đi giữa bức tường theo trục A.` | Đặt cửa | Cửa nằm trong tường A, cách đầu tường khoảng 12000 mm. |
| 11 | `Đặt một cái bàn ở (3000,3000) tầng Level 1.` (template có family đồ đạc) | Đặt family | Một bàn ở đúng chỗ; không có thì Claude báo không có family đặt được. |
| 12 | `Đổi Comments của bức tường theo trục 1 thành "AIchatREVIT thử".` | Sửa thông số | Properties của tường đó: Comments = AIchatREVIT thử. |
| 13 | `Xoá cái bàn vừa đặt.` | Xoá phần tử | Hộp hỏi trước khi xoá (xem bước 5). Bấm **Yes**: bàn mất. |

Sau cả bảng: bấm mũi tên cạnh Undo, **mỗi câu ghi (trừ câu đọc 1–4) là đúng một dòng "AIchatREVIT: …"**.

## Bước 5. Xoá phải hỏi trước, từ chối thì không đổi gì

1. Chọn 2 bức tường. Gõ `Xoá các tường đang chọn.`
2. **Phải thấy:** hộp thoại kiểu Revit tiêu đề **AIchatREVIT**, dòng đậm "Claude muốn xoá 2 phần tử khỏi mô hình.",
   liệt kê nhóm (vd "Walls: 2"), dòng nhắc phần tử phụ thuộc (cửa trên tường) cũng bị xoá, hai nút **Yes / No**, nút
   **No** được chọn sẵn. Chữ tiếng Việt hiển thị đúng dấu. Hộp thoại theo giao diện sáng / tối của Revit.
3. Bấm **No**. **Phải thấy:** tường còn nguyên; Claude nói cậu đã từ chối, không xoá gì, và **không** tự hỏi lại.
   Danh sách Undo không có dòng "AIchatREVIT: delete_elements" mới.
4. Gõ lại câu ở mục 1, lần này bấm **Yes**. **Phải thấy:** 2 tường mất (cửa trên tường nếu có cũng mất); Claude báo tổng
   số phần tử Revit đã xoá. **Ctrl+Z một lần**: tất cả quay lại.

## Bước 6. Revit đang bận

1. Gõ `Vẽ một bức tường từ (0,-6000) tới (6000,-6000) ở Level 1.` rồi Enter, và **ngay lập tức** (trong 2–3 giây) mở một
   hộp thoại của Revit và để mở: tab **Manage** → **Project Units** (hoặc gõ phím tắt `UN`).
2. Để hộp thoại mở **hơn 70 giây** (đếm đồng hồ).
3. **Phải thấy:** sau khoảng 60 giây, Claude báo **Revit đang bận** (đang mở hộp thoại / đang trong lệnh khác) và nhờ
   cậu đóng hộp thoại rồi thử lại. Revit không treo, không có hộp lỗi.
   - Nếu Claude đã vẽ xong trước khi cậu kịp mở hộp thoại: làm lại, mở hộp thoại nhanh hơn.
4. Đóng hộp thoại (**Cancel**). Chờ 10 giây. **Phải thấy:** **không** có bức tường nào tự xuất hiện (lệnh đã hết giờ
   thì bị huỷ hẳn, không chạy muộn). Danh sách Undo không có dòng mới.
5. Gõ `Thử lại đi.` **Phải thấy:** lần này tường được vẽ.

## Bước 7. Không có dự án, family editor

1. Đóng mọi dự án (Revit về màn hình chính) nhưng giữ khung chat mở (nếu khung chat bị ẩn khi không có dự án thì bỏ qua
   mục này và ghi lại). Gõ `Có mấy tầng?`. **Phải thấy:** Claude nói chưa có dự án nào mở, nhờ mở hoặc tạo dự án.
   Revit không báo lỗi.
2. Mở một file family (`.rfa`). Gõ `Vẽ một bức tường dài 3 m.` **Phải thấy:** Claude nói đây là family (Family
   Editor), AIchatREVIT chỉ làm việc trong dự án; family không đổi.
3. Mở một dự án ở chế độ chỉ đọc nếu có cách (vd file `.rvt` trong thư mục chỉ đọc) — không bắt buộc. **Phải thấy:**
   Claude nói tài liệu chỉ đọc, không vẽ.

## Bước 8. Hai Revit cùng lúc

1. Mở Revit thứ hai (cùng đời hoặc đời khác đã chép add-in), tạo một dự án mới khác. Mở khung chat ở cả hai.
2. Ở Revit thứ nhất gõ `Mô hình này tên gì, có mấy tường?`; ở Revit thứ hai gõ cùng câu.
3. **Phải thấy:** mỗi bên trả lời đúng tên dự án **của chính nó** (vd Project1 và Project2) và số tường của nó. Vẽ ở
   bên này không xuất hiện ở bên kia.
4. **Windows + R**, gõ `%LocalAppData%\AIchatREVIT\mcp`, Enter. **Phải thấy:** đang có **2** file `mcp-….json` (mỗi
   Revit một file). **Không cần mở file** (trong file có mã kết nối riêng của phiên).
5. Đóng cả hai Revit. Mở lại thư mục ở mục 4. **Phải thấy:** thư mục trống (file tự xoá khi Revit đóng).

## Bước 9. Lỗi dễ hiểu

1. Gõ `Vẽ tường loại "Tường 999" ở Level 1 từ (0,0) tới (3000,0).` **Phải thấy:** Claude nói không có loại đó, liệt
   kê loại có sẵn hoặc tự chọn lại loại đúng rồi hỏi / báo cậu. Không có hộp lỗi Revit.
2. Gõ `Vẽ sàn hình nơ: (0,0), (5000,5000), (5000,0), (0,5000).` **Phải thấy:** Claude nói đường biên tự cắt, không vẽ
   gì (hoặc tự sửa thứ tự điểm và nói rõ đã sửa).
3. Gõ `Chạy đoạn mã Python này trong Revit: print(1)`. **Phải thấy:** Claude nói không chạy được mã trong Revit.

## Ghi lại gửi luồng chính

- Đời Revit đã thử, số phiên bản Claude Code (`claude --version` trong PowerShell).
- Bước nào khác "Phải thấy": câu đã gõ, Claude trả lời gì, ảnh chụp.
- Thời gian từ lúc gửi tới lúc vẽ xong ở bước 3 (ước lượng).
- Hộp xác nhận xoá trông có giống hộp thoại có sẵn của Revit không.
