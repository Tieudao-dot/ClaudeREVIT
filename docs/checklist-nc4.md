# Checklist thử tay đợt nâng cấp N4 (kích thước, tag)

Dành cho chủ dự án, làm trên máy Windows có cài Revit. Không cần biết lập trình.

Đợt N4 thêm hai lệnh cho Claude: **Ghi kích thước** (giữa các trục song song, hoặc giữa các tường thẳng song song: tim tường
hoặc mặt tường) và **Gắn tag** (cửa đi, cửa sổ, phòng, tường, cột, dầm). Hai lệnh chỉ làm trong **view mặt bằng**. Hai lệnh
này **chưa chạy trên Revit thật** (tớ chỉ thử được bằng Revit giả trên máy Linux), nên mọi bước dưới đây đều cần cậu xem.
Chỗ đáng ngờ nhất là kích thước theo **tim tường** (bước 3, mục 2): nếu Revit không cho, lệnh phải báo lỗi rõ và không vẽ
gì, chứ không được vẽ sai.

Thời gian: khoảng 40 phút (thêm khoảng 10 phút cho các mục bước test N4 thêm; bước 6 chỉ khi có file làm việc nhóm).

## Bước 1. Tải bản build, chuẩn bị dự án thử

- [ ] Làm như bước 1 của `docs/checklist-gd3.md`, nhưng chọn lần chạy CI mới nhất của nhánh **`rvt/nc4-kich-thuoc-tag`**
  (hoặc nhánh mới hơn luồng chính báo).
- [ ] Tạo dự án mới từ template kiến trúc hệ mét mặc định của Revit (không dùng dự án thật). Template này có sẵn Level 1,
  Level 2, mặt bằng của hai tầng, tag cửa đi, cửa sổ và tag phòng.
- [ ] Mở mặt bằng **Level 1**, mở khung chat AIchatREVIT, gõ lần lượt (mỗi dòng một tin nhắn, chờ Claude xong mới gõ tiếp):
  1. `Vẽ lưới trục 5 trục số cách nhau 6 m và 5 trục chữ cách nhau 4,5 m`
  2. `Vẽ tường bao theo trục 1, 5, A, E ở Level 1, loại Generic - 200mm, và một tường giữa theo trục 3`
  3. `Đặt 3 cửa đi trên tường trục A, một cửa sổ trên tường trục 5`
  4. `Đặt phòng "Phòng khách" số 101 ở nửa trái và "Phòng ngủ" số 102 ở nửa phải`

## Bước 2. Kích thước trục

| # | Gõ | Phải thấy |
| --- | --- | --- |
| 1 | `Ghi kích thước trục A–E và 1–5 ở mặt bằng tầng 1` | Dòng trạng thái hiện "AIchatREVIT đang dùng lệnh Ghi kích thước…". Trên mặt bằng có **hai** đường kích thước nối tiếp: một dãy qua trục 1–5 ghi 6000 ở mỗi khoảng, một dãy qua trục A–E ghi 4500. Mỗi đường nằm gần đầu trục (cách đầu trục khoảng 800 mm, phía trong), ngoài tường bao. Claude nhắc lại các số đo đúng như số Revit ghi trên bản vẽ. |
| 2 | Bấm **Ctrl+Z** một lần | Cả hai đường kích thước mất cùng lúc (một bước hoàn tác). Ctrl+Y để lấy lại. |
| 3 | Kéo đầu một trục (ví dụ trục 3) ra xa một chút | Đường kích thước vẫn bám trục (số đo đổi theo nếu dời trục), chứng tỏ kích thước gắn vào trục chứ không phải đường vẽ rời. Ctrl+Z để trả lại. |
| 4 | `Ghi kích thước trục 1 với trục A` | Claude báo hai trục không song song, không vẽ gì; có thể gợi ý ghi hai dãy riêng. |
| 5 | `Ghi kích thước trục 1–5 ở phía đầu dưới của trục` | Đường kích thước mới nằm gần đầu kia của trục. |

## Bước 3. Kích thước tường

| # | Gõ | Phải thấy |
| --- | --- | --- |
| 1 | `Ghi kích thước mặt tường của tường trục A và tường trục E` | Một đường kích thước 3 khoảng: 200 (bề dày tường A), 17800 (thông thủy), 200 (bề dày tường E). Các vạch kích thước nằm đúng trên **mặt** tường (zoom vào xem). |
| 2 | `Ghi kích thước tim tường của ba tường theo trục 1, 3, 5` | **Một trong hai** kết quả, cả hai đều chấp nhận được: (a) đường kích thước 12000, 12000, vạch nằm đúng **tim** tường; hoặc (b) Claude báo Revit không cho tham chiếu tim tường, gợi ý đo mặt tường, và **không có** đường kích thước nào mới. Không chấp nhận: có đường kích thước mà số đo khác 12000 hay vạch nằm lệch tim. Ghi lại cậu thấy (a) hay (b). |
| 3 | Đổi tường trục 1 sang một loại tường nhiều lớp (ví dụ `Exterior - Brick on Mtl. Stud`), rồi gõ `Ghi kích thước mặt tường của tường trục 1 và trục 3` | Có kích thước đúng mặt ngoài tường hoàn thiện, **hoặc** Claude báo không lấy được mặt tường và không vẽ gì. Không chấp nhận: kích thước vẽ ra nhưng số đo sai. |
| 4 | `Ghi kích thước tường trục A với tường trục 1` | Claude báo hai tường không song song, không vẽ gì. |
| 5 | Mở view 3D `{3D}`, gõ `Ghi kích thước trục 1–5 ở view đang mở` | Claude báo đây là view 3D, chỉ làm được ở mặt bằng, gợi ý chọn mặt bằng. Mô hình không đổi. |
| 6 | Mở một mặt cắt (nếu có, hoặc tạo bằng `Cắt một mặt cắt dọc qua trục 2`), gõ `Ghi kích thước trục ở mặt cắt này` | Claude báo lệnh chỉ làm ở mặt bằng; trong mặt cắt cậu tự ghi bằng tay (tab Annotate). Không vẽ gì. |
| 7 | (Thêm ở bước test N4) Mở một **sheet** (nếu chưa có, gõ `Tạo sheet A101`), gõ `Ghi kích thước trục 1–5 ở view đang mở`, rồi `Tag mọi cửa ở view đang mở` | Cả hai lần Claude báo đây là sheet, không phải mặt bằng, gợi ý chọn mặt bằng (hoặc tự chọn mặt bằng Level 1 nếu cậu đồng ý). Sheet không có kích thước, tag nào. |
| 8 | (Thêm ở bước test N4) Mở Project Browser, chuột phải mặt bằng Level 1 > **Create View Template From View**, đặt tên `Mau mat bang`. Gõ `Ghi kích thước trục 1–5 ở view Mau mat bang` | Claude báo không có view tên đó, nói rõ view template không phải view nên không ghi kích thước được, gợi ý xem danh sách view. Không vẽ gì. |

## Bước 4. Gắn tag

Mở lại mặt bằng Level 1 trước khi làm bước này.

| # | Gõ | Phải thấy |
| --- | --- | --- |
| 1 | `Tag mọi cửa và mọi phòng ở mặt bằng tầng 1` | Dòng trạng thái hiện "AIchatREVIT đang dùng lệnh Gắn tag…". Có 3 tag cửa (số Mark của từng cửa) và 2 tag phòng (tên + số phòng), mỗi tag nằm ở giữa phần tử, chữ nằm ngang, **không** có đường dẫn (leader). Cửa sổ không bị tag. Claude kể lại chữ trên từng tag giống chữ trên bản vẽ. |
| 2 | Bấm **Ctrl+Z** một lần | Cả 5 tag mất cùng lúc. Ctrl+Y để lấy lại. |
| 3 | `Tag lại mọi cửa` | Claude báo các cửa đã có tag, không tạo tag trùng. Không có bước hoàn tác mới. |
| 4 | `Tag cửa sổ, có đường dẫn` | Tag cửa sổ có leader. |
| 5 | `Tag mọi tường` | Nếu template không có tag tường: Claude báo dự án chưa nạp tag tường, chỉ cách nạp (Insert > Load Family > Annotations). Nạp `M_Wall Tag` rồi gõ lại: mọi tường ở Level 1 có tag. |
| 6 | `Tag cửa ở tầng 2` khi đang ở mặt bằng Level 1 mà tầng 2 không có cửa | Claude chọn mặt bằng Level 2 hoặc báo không có cửa nào để tag. Không tag nhầm sang view Level 1. |

## Bước 5. Hỏi lại khi gắn nhiều tag

| # | Làm | Phải thấy |
| --- | --- | --- |
| 1 | Gõ `Đặt 60 cửa đi dọc tường trục E, cách nhau 280 mm` (hoặc chép nhiều cửa bằng tay) rồi `Tag mọi cửa ở mặt bằng tầng 1` | Hộp xác nhận của AIchatREVIT hiện trong Revit, ghi "Gắn tag cho … phần tử ở view "Level 1": … cửa đi." Bấm **Không**: không có tag nào mới, Claude báo cậu đã từ chối. Gõ lại và bấm **Có**: tag được tạo, một bước hoàn tác. |
| 2 | (Thêm ở bước test N4) Xoá hết tag vừa tạo (chọn tag, Delete). Trong **một** tin nhắn gõ `Tag mọi cửa sổ, rồi tag mọi phòng, rồi tag mọi cửa ở mặt bằng tầng 1` (mỗi nhóm dưới 50 nhưng cộng lại quá 50) | Claude gắn tag từng nhóm; tới nhóm làm tổng trong lượt vượt 50 thì hộp xác nhận hiện, ghi cả số phần tử đã làm trước đó trong lượt. Bấm **Không**: nhóm đó không có tag, các nhóm trước vẫn còn. |
| 3 | (Thêm ở bước test N4) Gõ lại `Tag mọi cửa` sau khi một nửa số cửa đã có tag | Hộp xác nhận (nếu hiện) chỉ đếm số cửa **chưa** có tag, không đếm cửa đã có tag. |

## Bước 6. Làm việc nhóm (thêm ở bước test N4, chỉ khi cậu có sẵn một file trung tâm thử)

Bỏ qua bước này nếu không có file làm việc nhóm (workshared) để thử; ghi "chưa thử".

| # | Làm | Phải thấy |
| --- | --- | --- |
| 1 | Trên máy thứ hai (hoặc tài khoản Revit thứ hai) mở bản local của cùng file trung tâm, **mượn** (Make Element Editable) một bức tường và một cửa, chưa đồng bộ. Ở máy thứ nhất gõ `Ghi kích thước mặt tường của tường đó với tường song song` và `Tag cửa đó` | Kích thước và tag được tạo (Revit không đòi mượn phần tử được đo / gắn tag). Nếu Revit hiện lỗi đòi mượn phần tử hay view: ghi lại nguyên văn, chụp màn hình; lệnh phải không để lại gì (một bước hoàn tác hoặc không có gì). |

## Ghi lại kết quả

- [ ] Bước nào sai: ghi số bước, chụp màn hình bản vẽ và khung chat, gửi luồng chính.
- [ ] Ghi rõ đời Revit đã thử (2024, 2025, 2026, 2027) và kết quả (a) hay (b) ở bước 3, mục 2.
