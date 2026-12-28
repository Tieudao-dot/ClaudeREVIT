# Checklist thử tay đợt nâng cấp 2, bước M1 (sửa hàng loạt, tự đánh số)

Dành cho chủ dự án, làm trên máy Windows có cài Revit. Không cần biết lập trình.

Bước M1 thêm 4 lệnh cho Claude: **Tìm phần tử** (chỉ đọc), **Đổi loại hàng loạt**, **Đổi thông số hàng loạt**, **Đánh số
lại**. Cả 4 lệnh **chưa chạy trên Revit thật** (tớ chỉ thử được bằng Revit giả trên máy Linux), nên mọi mục dưới đây đều cần
cậu xem.

Cách Claude làm: trước khi sửa, Claude gọi **Tìm phần tử** để đếm và lấy danh sách phần tử, nói với cậu "sẽ đổi N cửa", rồi
mới sửa đúng các phần tử đó. Cậu sẽ thấy hai dòng lệnh trong khung chat cho mỗi yêu cầu sửa.

Thời gian: khoảng 55 phút (bước test M1 thêm dòng 6a, 20, 21).

## Bước 1. Tải bản build và chuẩn bị dự án thử

1. Làm như bước 1 của `docs/checklist-gd3.md`, nhưng chọn lần chạy CI mới nhất của nhánh **`rvt/m1-sua-hang-loat`** (hoặc
   nhánh gộp mới hơn luồng chính báo).
2. Mở Revit, tạo dự án mới từ template mặc định (Architectural Template). Không dùng dự án thật.
3. Trong Revit (không qua Claude), tạo thêm một loại cửa tên **D2**: chọn một cửa đi bất kỳ trong Project Browser → Families
   → Doors, nhân bản loại (Duplicate) và đặt tên `D2`.
4. Mở khung chat AIchatREVIT, gõ lần lượt (mỗi dòng một tin nhắn, chờ Claude xong mới gõ tiếp):
   - `Vẽ hai dãy phòng: khung tường 24 m x 12 m ở Level 1, góc dưới trái (0, 0), vách ngăn ở x = 6000, 12000, 18000 và một vách dọc ở y = 6000`
   - `Tạo phòng ở cả 8 ô của Level 1`
   - `Đặt một cửa đi vào mỗi vách ngăn ở x = 6000, 12000, 18000, cả hai nửa trên và dưới`
   - `Đặt 4 cửa sổ trên tường phía nam Level 1`
   - `Tạo tầng Level 2 cao 4 m nếu chưa có, chép toàn bộ tường, cửa của Level 1 lên Level 2`

Phải thấy: 8 phòng ở Level 1, 6 cửa đi và 4 cửa sổ ở mỗi tầng. Nếu một trong các lệnh này hỏng thì đó là lỗi của các giai
đoạn cũ, ghi lại và báo.

## Bước 2. Tìm và đổi loại

Sau mỗi dòng có chữ "Ctrl+Z", bấm Ctrl+Z **một lần** trong Revit rồi mới làm dòng tiếp.

| # | Gõ / làm | Phải thấy |
| --- | --- | --- |
| 1 | `Có bao nhiêu cửa ở tầng 2?` | Claude trả lời đúng số cửa đi của Level 2 (so với bảng thống kê cửa hoặc đếm trên mặt bằng). Không có hộp hỏi, mô hình không đổi |
| 2 | `Đổi tất cả cửa tầng 2 thành loại D2` | Claude nói trước sẽ đổi bao nhiêu cửa, rồi đổi. Mọi cửa Level 2 thành D2, cửa Level 1 giữ nguyên. Không có hộp hỏi (dưới 50 cửa) |
| 3 | Bấm Ctrl+Z một lần | Mọi cửa Level 2 về loại cũ trong **một** lần bấm |
| 4 | `Đổi tất cả cửa sổ tầng 1 thành loại D2` | Claude báo D2 không dùng được cho cửa sổ và liệt kê các loại cửa sổ có sẵn. Mô hình không đổi |
| 5 | Trong Revit, gom 2 cửa ở Level 1 thành một Group (chọn, Create Group). Rồi gõ `Đổi tất cả cửa tầng 1 thành loại D2` | Claude báo có cửa nằm trong group, không đổi gì (hoặc hỏi cậu có bỏ các cửa đó ra không). Mô hình không đổi |
| 6 | (Nếu có thời gian) chép dãy cửa để Level 2 có hơn 50 cửa, gõ `Đổi tất cả cửa tầng 2 thành loại D2` | Có hộp hỏi "AIchatREVIT muốn thay đổi … phần tử cùng lúc" với dòng "Đổi loại … cửa đi sang …" và dòng "Loại cũ …". Bấm **Không**: mô hình không đổi, Claude báo cậu từ chối |
| 6a | (Bước test M1 thêm, nếu có thời gian) Vẽ một tường kính có ô lưới (Curtain Wall có Grid), gõ `Đổi 2 tấm kính đầu tiên của tường kính thành tường Generic - 200mm` | Hai ô thành tường thường; Claude báo Revit đã thay phần tử bằng phần tử mới (có id mới). Bấm Ctrl+Z **một lần**: hai ô về tấm kính như cũ. Nếu Claude báo không đổi được thì ghi lại câu báo |

## Bước 3. Đổi thông số hàng loạt

| # | Gõ / làm | Phải thấy |
| --- | --- | --- |
| 7 | `Đặt chiều cao bậu cửa sổ tầng 1 là 900` | Mọi cửa sổ Level 1 có Sill Height = 900 mm (xem Properties). Cửa sổ Level 2 giữ nguyên |
| 8 | Bấm Ctrl+Z một lần | Mọi cửa sổ Level 1 về giá trị cũ |
| 9 | `Ghi chú "kiểm tra" vào Comments của mọi cửa tầng 1` | Mọi cửa đi Level 1 có Comments là `kiểm tra` |
| 10 | `Đổi chiều rộng mọi cửa tầng 1 thành 1000` | Claude báo Width là thông số của loại, không sửa hàng loạt, gợi ý đổi loại. Mô hình không đổi |
| 11 | `Đổi tầng của mọi cửa sổ tầng 2 thành Level 1` | Claude báo không đổi tầng hàng loạt. Mô hình không đổi |
| 12 | Nếu Revit của cậu là bản tiếng Việt hoặc có tên thông số khác tiếng Anh: gõ yêu cầu ở dòng 7 | Claude dùng đúng tên thông số trong Revit của cậu (có thể sau một lần thử sai, Claude tự đọc tên đúng) |

## Bước 4. Đánh số lại

| # | Gõ / làm | Phải thấy |
| --- | --- | --- |
| 13 | `Đánh số phòng tầng 1 từ 101 theo hàng từ trái sang` | Hàng phòng phía trên (y lớn) được 101 → 104 từ trái sang phải, hàng dưới 105 → 108. So với mặt bằng |
| 14 | Bấm Ctrl+Z một lần | Mọi số phòng về như cũ trong **một** lần bấm. Làm lại dòng 13 cho các dòng sau |
| 15 | `Đánh số cửa tầng 1` (không nói kiểu) | Claude **hỏi cậu** muốn đánh số chạy (D01, D02…) hay theo phòng (101A, 101B…), chưa đổi gì |
| 16 | Trả lời `Theo phòng` | Cửa đi Level 1 có Mark dạng số phòng + chữ: hai cửa thuộc một phòng ra `…A`, `…B`. Cửa không thuộc phòng nào (nếu có) Claude liệt kê là bỏ qua |
| 17 | `Đánh số cửa sổ tầng 1 kiểu W01, W02 theo hàng` | Cửa sổ Level 1 có Mark W01 → W04 từ trái sang phải |
| 18 | Tạo một phòng ở Level 2 và đặt số **102** bằng tay trong Revit. Rồi gõ `Đánh số lại phòng tầng 1 từ 101` (khi số đang khác) | Claude báo số 102 đã có ở phòng khác (Level 2), không đổi gì. Mô hình không đổi |
| 19 | Đổi tay số hai phòng Level 1 cho nhau (vd 101 ↔ 102) rồi gõ `Đánh số lại phòng tầng 1 từ 101 theo hàng` | Đánh số xong đúng thứ tự, không báo trùng số. Ghi lại nếu Revit hiện cảnh báo "trùng số" nào (Claude sẽ nói lại cảnh báo) |
| 20 | (Bước test M1 thêm) Đặt tay Mark ba cửa sổ Level 1 thành `W2`, `W3`, `W1` (xoay vòng), rồi gõ `Đánh số cửa sổ tầng 1 kiểu W1, W2 theo hàng` | Mark ra W1 → W4 từ trái sang, không có hộp hỏi lỗi; bấm Ctrl+Z một lần thì về W2, W3, W1 như trước. Ghi lại nếu Revit hiện cảnh báo "Elements have duplicate 'Mark' values" |
| 21 | (Bước test M1 thêm) Đặt một cửa đi trên tường ngoài (một phía là phòng, phía kia là ngoài nhà) rồi gõ `Đánh số cửa đi tầng 1 theo phòng` | Cửa ra ngoài vẫn lấy số của phòng phía trong (From Room / To Room), không bị bỏ qua. Nếu cửa bị bỏ qua thì ghi lại cửa nào và phòng hai phía của nó trong Properties |

## Bước 5. Ghi lại

- Thời gian Claude chạy một lệnh tìm / sửa trên tầng có nhiều phần tử (nếu cậu thử với mô hình lớn hơn: bao nhiêu phần tử,
  mất bao lâu). Kế hoạch ghi rủi ro "lọc 2 000 phần tử chậm"; cần số đo thật.
- Bản Revit cậu thử (2024 / 2025 / 2026 / 2027), ngôn ngữ của Revit.
- Mọi chỗ "Phải thấy" không đúng: chụp màn hình, ghi số dòng.
