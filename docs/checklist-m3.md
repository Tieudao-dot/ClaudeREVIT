# Checklist thử tay đợt nâng cấp 2, bước M3 (cầu thang xoắn, cầu thang theo nét)

Dành cho chủ dự án, làm trên máy Windows có cài Revit. Không cần biết lập trình.

M3 thêm hai lệnh vẽ cho Claude: **Vẽ cầu thang xoắn** và **Vẽ cầu thang theo nét** (chữ L, chữ U, thang cong). Cả hai
**chưa chạy trên Revit thật**: tớ chỉ thử được bằng Revit giả trên máy Linux. Đây là phần rủi ro cao nhất của đợt 2, vì Revit
có thể từ chối hình học cầu thang mà không nói rõ lý do. Mọi mục dưới đây đều cần cậu xem. Quan trọng nhất là **bước 4**
(chữ L: có chiếu nghỉ, số bậc khớp) và **bước 7** (Ctrl+Z một lần bỏ hết).

Thời gian: khoảng 30–40 phút.

## Bước 1. Tải bản build và chuẩn bị dự án

- [ ] Làm như bước 1 của `docs/checklist-gd3.md`, nhưng chọn lần chạy CI mới nhất của nhánh **`rvt/m3-cau-thang`** (hoặc
  nhánh mới hơn luồng chính báo).
- [ ] Tạo dự án mới từ template mặc định (Metric). Không dùng dự án thật. Template có sẵn Level 1 và Level 2 (cách nhau
  khoảng 4000 mm) và ít nhất một loại cầu thang.
- [ ] Mở mặt bằng **Level 1**. Mở khung chat AIchatREVIT.

## Bước 2. Mọi thứ cũ vẫn đạt

- [ ] Bước 5 của `docs/checklist-nc2.md` (cầu thang thẳng của N2: một bước Ctrl+Z) vẫn đạt.

## Bước 3. Cầu thang xoắn

Mỗi dòng một tin nhắn, cùng một cuộc trò chuyện.

| # | Gõ | Phải thấy |
| --- | --- | --- |
| 1 | `Đặt cầu thang xoắn bán kính 1000 tâm (5000, 5000) từ Level 1 lên Level 2` | Dòng trạng thái hiện "AIchatREVIT đang dùng lệnh Vẽ cầu thang xoắn…". Một cầu thang xoắn, tâm đúng (5000, 5000), đường đi giữa vế cách tâm 1000 mm. Đi lên **ngược chiều kim đồng hồ** (nhìn từ trên xuống), chân thang ở Level 1, đỉnh ở Level 2. Claude báo số bậc, chiều cao bậc, góc quay thực. Chọn cầu thang, xem Properties: số bậc (Actual Number of Risers) khớp số Claude báo. |
| 2 | Mở 3D | Thang liền một khối, không có bậc chồng lên nhau. Ghi lại: Revit có tự thêm lan can không, lan can có chồng gì không. |
| 3 | Bấm **Ctrl+Z** một lần | Cả cầu thang (và lan can, nếu có) mất cùng lúc. Menu Undo ghi **AIchatREVIT: create_spiral_stairs**. Bấm Redo cho thang quay lại. |
| 4 | `Đặt thêm cầu thang xoắn tâm (12000, 5000) bán kính 1200, đi lên theo chiều kim đồng hồ, bắt đầu ở hướng 90 độ, rộng 900` | Thang mới đi lên **theo chiều kim đồng hồ**, chân thang ở phía trên tâm (hướng 90°), vế rộng 900 mm (Properties của vế: Actual Run Width). |
| 5 | `Đặt cầu thang xoắn bán kính 600 rộng 600 tâm (20000, 0)` | Claude báo thang phải quay quá một vòng và nêu **bán kính tối thiểu**. Không có gì được vẽ. Nếu Claude tự gọi lại với bán kính lớn hơn thì thang mới phải đúng như dòng 1. |

## Bước 4. Cầu thang chữ L

Tạo dự án mới cho bước này cũng được.

| # | Gõ | Phải thấy |
| --- | --- | --- |
| 1 | `Cầu thang chữ L rộng 1100: vế 1 từ (0,0) lên (0,3000), quay phải tới (2500,3000)` | Một cầu thang hai vế. Vế 1 đi lên theo trục Y, vế 2 đi sang phải, **chiếu nghỉ vuông** ở góc (0, 3000). Claude báo số bậc từng vế (khoảng 12 và 10), tổng bằng số bậc của loại thang, và nhắc mặt bậc ngắn hơn chuẩn (đường đi ngắn). |
| 2 | Mở 3D | Hai vế và chiếu nghỉ nối liền, vế 2 bắt đầu đúng ở cao độ chiếu nghỉ. Chiếu nghỉ không thò ra ngoài, không hở. |
| 3 | Chọn cầu thang, xem Properties | Actual Number of Risers khớp số Claude báo. Base Level = Level 1, Top Level = Level 2. |
| 4 | Bấm **Ctrl+Z** một lần | Cả hai vế, chiếu nghỉ và lan can mất cùng lúc. Menu Undo ghi **AIchatREVIT: create_sketched_stairs**. |

## Bước 5. Cầu thang chữ U

| # | Gõ | Phải thấy |
| --- | --- | --- |
| 1 | `Cầu thang chữ U rộng 1100: vế 1 từ (0,0) lên (0,3000), vế 2 từ (1300,3000) xuống (1300,0)` | Hai vế song song cách nhau 1300 mm (tim), chiếu nghỉ ngang nối đỉnh vế 1 với chân vế 2. Mỗi vế khoảng 11 bậc. |
| 2 | `Cầu thang chữ U rộng 1100: vế 1 từ (0,0) lên (0,3000), vế 2 từ (1000,3000) xuống (1000,0)` | Claude báo hai vế chồng nhau (tim cách nhau ít hơn một bề rộng). Không có gì được vẽ. |

## Bước 6. Cầu thang cong

| # | Gõ | Phải thấy |
| --- | --- | --- |
| 1 | `Vẽ cầu thang cong theo cung từ (0,0) qua (2000,2000) tới (4000,0), rộng 1000` | Một vế cong nửa vòng tròn, biên trong và biên ngoài là hai cung đồng tâm, các đường bậc hướng về tâm cung. Số bậc khớp Properties. |
| 2 | Mở 3D | Mặt bậc phẳng, không xoắn vặn bất thường. |

## Bước 6b. Kiểu nối khác và tầng quá gần (thêm ở bước test M3)

Bước test M3 sửa cách dựng **chiếu nghỉ dự phòng** (chiếu nghỉ add-in tự vẽ khi Revit không tự dựng được): trước đây ở góc
nghiêng (không vuông) và ở chiếu nghỉ thẳng ngắn, chiếu nghỉ dự phòng lấn lên mấy bậc cuối của vế dưới. Revit giả không cho
biết Revit thật có tự dựng được chiếu nghỉ hay không, nên cần cậu xem. Với mỗi dòng, ghi lại Claude báo chiếu nghỉ là
`automatic` (Revit tự dựng) hay `sketched` (add-in vẽ).

| # | Gõ | Phải thấy |
| --- | --- | --- |
| 1 | `Cầu thang hai vế rộng 1100: vế 1 từ (0,0) lên (0,3000), vế 2 từ (0,3000) đi chéo tới (2000,5000)` | Hai vế gặp nhau ở góc 45°, chiếu nghỉ ở góc nối liền hai vế. Nhìn 3D: chiếu nghỉ **không** đè lên các bậc cuối của vế 1, không hở. |
| 2 | `Cầu thang thẳng rộng 1100 có chiếu nghỉ: vế 1 từ (0,0) lên (0,3000), vế 2 từ (0,3800) lên (0,6000)` | Chiếu nghỉ dài đúng 800 mm nằm giữa hai vế, không đè lên bậc nào. |
| 3 | `Cầu thang chữ U rộng 1100: vế 1 từ (0,0) lên (0,3000), vế 2 từ (1300,3400) xuống (1300,400)` | Hoặc Revit tự dựng chiếu nghỉ (`automatic`) và thang liền, hoặc Claude báo lỗi "Revit could not build the landing between runs[0] and runs[1] by itself…" và **không có gì được vẽ**. Ghi lại là trường hợp nào. |
| 4 | Tạo thêm một tầng `Lửng` cao hơn Level 1 khoảng 150 mm. Gõ `Đặt cầu thang xoắn bán kính 1000 tâm (5000, 5000) từ Level 1 lên Lửng` | Claude báo tầng quá gần (loại thang chỉ có 1 bậc, thang xoắn cần ít nhất 2), không có gì được vẽ. |

## Bước 7. Một bước hoàn tác và lỗi giữa chừng

- [ ] Sau mỗi lệnh ở bước 3–6b, **Ctrl+Z một lần** bỏ hết cầu thang đó (vế, chiếu nghỉ, lan can). Không còn phần tử lẻ nào
  (xem Project Browser và 3D).
- [ ] Ghi lại: menu Undo có **một** dòng cho mỗi cầu thang hay hai dòng. Nếu hai dòng, ghi đúng chữ của hai dòng (để luồng
  chính chuyển cho bước sửa tên bước hoàn tác).
- [ ] Đang trong lệnh khác của Revit (ví dụ đang vẽ tường dở), gõ một yêu cầu cầu thang: Claude báo "Revit đang bận" hoặc
  báo lỗi rõ; không có cầu thang dở dang.
- [ ] Nếu ở bước nào Revit từ chối (Claude báo "Revit could not…" hoặc "Revit refused…"): chép nguyên văn câu Claude báo,
  chụp màn hình, ghi loại cầu thang đang dùng. Mô hình phải không đổi gì.

## Bước 8. Ghi kết quả

- [ ] Ghi đời Revit đã thử (2024 / 2025 / 2026 / 2027).
- [ ] Ghi mục nào đạt, mục nào không, kèm câu Claude báo; gửi luồng chính.
