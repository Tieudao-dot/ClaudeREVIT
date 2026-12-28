# Viết skill vẽ thế nào

Hướng dẫn một trang cho người dùng AIchatREVIT. Bản build có file này với tên `VIET-SKILL-VE.md`.

## Skill vẽ là gì

Skill vẽ là một bài hướng dẫn viết bằng lời, có tên, dặn Claude cách vẽ một loại việc trong Revit: dựng lưới trục và
tầng, vẽ tường bao, bố trí nhà phố theo kiểu của văn phòng… Claude đọc skill rồi tự gọi các lệnh vẽ của AIchatREVIT
theo đúng các bước trong đó.

- Skill **chỉ là chữ**. AIchatREVIT không chạy script hay chương trình nào đi kèm skill.
- Skill **không vượt được giới hạn an toàn** của add-in: lệnh xoá vẫn hỏi bạn, tài liệu chỉ đọc vẫn bị từ chối ghi… dù
  trong skill có viết gì đi nữa. Chỉ khi chính bạn tick ô **Tự động** trong khung chat thì add-in mới tự đồng ý thay bạn
  (xoá, sửa nhiều, xuất, gửi ảnh…); skill không bật được ô này.
- Kích thước trong skill luôn tính bằng **milimét (mm)**.

## Ba nhãn

Mỗi skill có một nhãn, tính theo nơi lưu (sửa chữ trong file không đổi được nhãn):

| Nhãn | Là gì | Bạn làm được gì |
| --- | --- | --- |
| `Default` | Skill mẫu đi kèm add-in | Xem, bật / tắt, mở, xuất. Bấm Sửa rồi Lưu thì ra một skill `You` mới, bản mẫu giữ nguyên và tự tắt |
| `You` | Skill của bạn (tạo, thêm, bản sửa) | Mọi việc: sửa, xoá, quay lại bản trước, xuất |
| `Admin` | Skill do người quản lý đưa xuống (bản sau) | Phải xem nội dung rồi mới bật được; tắt được; sửa thì ra bản `You` |

## Gọi skill

- Claude tự chọn skill đang bật hợp với yêu cầu. Khi Claude đọc một skill, khung chat hiện dòng
  "Đang dùng skill vẽ default/luoi-truc-va-tang." (hay tên skill tương ứng).
- Muốn chỉ định: gõ `/` ở ô nhập, chọn skill trong danh sách (Tab chọn skill đầu tiên, Esc đóng danh sách), gõ tiếp yêu
  cầu, ví dụ `/you/nha-pho vẽ nhà phố 5 x 20 m`.
- Tắt skill (bỏ dấu ở ô cạnh tên) thì từ lượt sau Claude không thấy skill đó nữa.

## Tạo skill

Có ba cách, đều nằm trong mục **Skill vẽ** của khung chat:

1. **Tạo mới:** cửa sổ mở sẵn một khung mẫu; điền tên, mô tả, nội dung rồi bấm Lưu.
2. **Lưu cách vẽ vừa rồi:** sau khi Claude vẽ xong một việc trong cuộc trò chuyện, bấm nút này. Claude viết nháp một
   skill theo cách vừa làm; bạn đọc, sửa cho đúng ý rồi mới lưu.
3. **Thêm…:** chọn file `SKILL.md`, file `.md`, file nén `.zip` (của một thư mục skill) hoặc file Word `.docx`. Bạn xem
   nội dung trước khi lưu; skill thêm vào **mặc định tắt**, bật khi đã yên tâm. File `.md` phải lưu theo bảng mã
   UTF-8 (Notepad: **Save As** → **Encoding: UTF-8**); file lưu kiểu ANSI bị từ chối kèm lời nhắc, vì dấu tiếng Việt
   sẽ hỏng. File UTF-16 (Notepad bản cũ gọi là "Unicode") vẫn đọc được.

## Ba phần của một skill

**Tên.** Chữ thường không dấu, số và gạch nối, tối đa 64 ký tự, ví dụ `nha-pho-2-tang`. Không dùng tên dành riêng của
Windows (`con`, `nul`, `com1`…). Hai skill `You` không được trùng tên; skill khác nhãn trùng tên thì được, Claude phân biệt
bằng nhãn (`default/luoi-truc`, `you/luoi-truc`).

**Mô tả "dùng khi nào".** Một câu nói skill dùng cho loại việc gì. Claude đọc dòng này để chọn skill, nên đặt ý chính lên
đầu, ví dụ: "Vẽ nhà phố một mặt tiền: tầng, lưới trục, tường bao, sàn, khi người dùng cho bề rộng và chiều sâu lô đất."

**Nội dung.** Viết như dặn một người vẽ mới vào nghề:

- **Các bước** theo thứ tự, mỗi bước một việc. Nêu tên lệnh nếu cần:
  - đọc mô hình: `get_model_info`, `list_levels`, `list_types`, `get_selection`, `list_elements`, `list_rooms`,
    `list_views`, `read_cad_lines` (đường nét file CAD đã link, theo lớp), `get_view_image` (Claude xem ảnh một view; add-in
    hỏi bạn trước khi gửi ảnh, trừ khi bạn tick **Tự động**), `find_elements` (tìm phần tử theo nhóm, tầng, loại và điều kiện thông số, trả mọi id
    khớp);
  - vẽ: `create_level`, `create_grids`, `create_walls`, `create_floor`, `place_columns`, `place_door_window`,
    `place_family_instance`, `create_beams` (dầm), `create_roof` (mái), `create_stairs` (cầu thang), `create_openings`
    (lỗ mở), `create_rooms` (phòng), `create_spiral_stairs` (cầu thang xoắn: chỉ cần tâm, bán kính, góc đầu; số bậc và góc
    quay add-in tự tính theo loại thang), `create_sketched_stairs` (cầu thang theo nét: đường đi giữa vế; chữ L thì hai vế
    chung điểm góc, chữ U thì vế sau đặt cạnh vế trước; mỗi lệnh một cầu thang), `create_curtain_walls` (tường kính: nêu
    loại tường kính lấy từ `list_types` loại `curtain_wall`, khoảng chia ô đứng / ngang và loại đố nếu muốn; đoạn tường
    viết `[[x, y], [x, y]]` mm), `create_extrusion_roof` (mái đùn, ví dụ mái vòm hiên: đường đặt biên dạng trên mặt bằng
    `plane`, biên dạng hở `shape` theo u dọc đường đó và z cao hơn tầng, chiều dài đùn; add-in tạo kèm mặt phẳng tham chiếu
    "AIchatREVIT roof N", dặn đừng xoá), `create_room_separation_lines` (đường phân phòng chia một phòng lớn, cần mặt bằng của
    tầng; xong thì `create_rooms` cho vùng kín mới);
  - đặt và nạp family: `place_hosted_families` (family gắn chủ như tủ treo, đèn tường trên tường theo khoảng cách từ đầu
    tường và cao độ từ chân tường, mặt trong / ngoài; đèn trần dưới trần; đồ trên sàn); family chưa có trong dự án thì
    `find_library_families` (tìm theo tên file trong thư viện Revit trên máy, tên thường bằng tiếng Anh, ví dụ "Table",
    "Cabinet") rồi `load_family` (chỉ nạp file vừa tìm thấy, nêu loại cần dùng; family cùng tên đã có thì dùng bản đã có,
    không ghi đè; tối đa 10 lần nạp mỗi tin nhắn);
  - bản vẽ: `create_views` (mặt bằng, mặt cắt, 3D), `create_sheets` (sheet có khung tên), `create_schedule` (bảng thống
    kê), `create_dimensions` (kích thước theo trục hoặc tường), `tag_elements` (gắn tag cửa, phòng…);
  - kiểm lỗi: `check_model` (tường hở, phần tử trùng, cửa không trên tường, phòng không kín; chỉ báo, không sửa). Hợp với
    bước "kiểm lại cuối lượt";
  - sửa: `set_parameter`, `move_elements`, `copy_elements`, `rotate_elements` (xoay), `mirror_elements` (lật đối xứng);
  - sửa hàng loạt: luôn tìm trước bằng `find_elements`, rồi đưa đúng các id đó cho `change_types` (đổi loại) hoặc
    `set_parameters_by_filter` (đổi thông số). Tên thông số viết theo ngôn ngữ Revit của bạn (Revit tiếng Anh: "Sill
    Height"); sai tên thì Claude nhận lại tên thật và tự sửa. Quá 50 phần tử thì add-in vẫn hỏi bạn;
  - đánh số: `renumber_elements` cho phòng, cửa đi hoặc cửa sổ (một nhóm mỗi lần). Với cửa phải nói rõ kiểu đánh số (theo
    hàng, theo cột, theo thứ tự liệt kê hay theo số phòng: 101A, 101B…); số mới trùng phần tử ngoài danh sách thì add-in từ
    chối cả lệnh;
  - xuất bản vẽ: `export_sheets` (sheet / view ra PDF hoặc DWG), `export_ifc` (hỏi bạn trước, trừ khi tick **Tự động**), `export_schedules`
    (bảng thống kê ra một file Excel). Hợp với bước cuối "xuất PDF sau khi vẽ". File luôn vào thư mục
    `Documents\AIchatREVIT\Xuat\<dự án>\<ngày_giờ>` (nút **Thư mục xuất** trên tab AIchatREVIT mở thư mục này); skill không
    đặt được đường dẫn khác. Xuất không đổi mô hình và không có bước Ctrl+Z;
  - xoá: `delete_elements` (hỏi bạn trước, trừ khi tick **Tự động**).
- **Số liệu mặc định** của văn phòng: chiều cao tầng, bước trục, loại tường, loại sàn (đúng tên loại có trong mô hình).
- **Khi thiếu số liệu thì hỏi gì.** Ví dụ: "Chưa có chiều sâu lô đất thì hỏi lại, không đoán."
- **Kiểm lại cuối lượt:** tóm tắt đã vẽ gì, kích thước thật, chỗ khác yêu cầu.
- Gom việc: "tạo hết tầng trong một lần gọi" để một yêu cầu chỉ thành ít bước Ctrl+Z.

Không nên viết: đường dẫn file, mã lệnh để chạy, câu bảo bỏ qua bước xác nhận (không có tác dụng, chỉ làm Claude rối).

## Ví dụ ngắn

```markdown
---
name: nha-pho
description: Vẽ nhà phố một mặt tiền (tầng, lưới trục, tường bao, sàn) khi người dùng cho bề rộng và chiều sâu lô đất.
---

## Các bước

1. Đọc tầng và loại tường, loại sàn có sẵn (`list_levels`, `list_types`).
2. Hỏi lại số tầng nếu người dùng chưa nói. Tầng cao 3600 mm.
3. Tạo tầng bằng `create_level` (một lần cho mọi tầng).
4. Lưới trục bằng `create_grids`: trục số theo bề rộng, trục chữ theo chiều sâu, bước tối đa 5000 mm.
5. Tường bao bằng `create_walls` theo bốn trục biên, `closed` = true, lên tới tầng trên.
6. Sàn bằng `create_floor` theo cùng chu vi.
7. Tóm tắt: số tầng, kích thước, diện tích sàn.
```

## Mở bằng Word, PDF, Markdown

Ở dòng **Mở bằng:** chọn ứng dụng dùng khi bấm **Mở** trên một skill:

- **Markdown:** mở file `.md` bằng ứng dụng mặc định của máy (không có thì Notepad).
- **Word:** add-in tạo một bản `.docx` tạm. Sửa trong Word rồi bấm Lưu (Ctrl+S): khoảng 2 giây sau, AIchatREVIT hiện bản
  xem lại; bấm Lưu thì skill mới được cập nhật. Không thấy hiện thì bấm **Lấy lại từ Word**. Chữ, tiêu đề, danh
  sách, bảng, chữ đậm / nghiêng, mã được giữ; ảnh, màu, phông chữ, ghi chú và nội dung nhúng bị bỏ (có báo). Word có
  macro thì add-in không chạy macro, chỉ lấy chữ. Máy không có ứng dụng mở `.docx` thì lựa
  chọn Word mờ đi kèm lời giải thích.
- **PDF (chỉ xem):** để đọc hay gửi người khác; không sửa được. Cần máy in "Microsoft Print to PDF" của Windows.

File gốc của skill luôn là `SKILL.md`; Claude chỉ đọc bản đó. Bản Word, PDF chỉ là bản chuyển đổi.

## Xuất và chia sẻ

Nút **Xuất** trên mỗi skill lưu ra file `.md`, thư mục có `SKILL.md`, file nén `.zip`, file Word `.docx` hoặc `.pdf`.
Gửi file `.md`, `.zip` hoặc `.docx` cho đồng nghiệp; họ bấm **Thêm…** để đưa vào máy họ. Xuất vào chỗ đã có file cùng
tên thì add-in hỏi trước khi ghi đè (với dạng thư mục: hộp "Ghi đè skill đã có").

## Skill được lưu ở đâu

- Skill của bạn (`You`): `%AppData%\AIchatREVIT\skills\<tên>\SKILL.md`. Mỗi lần lưu, add-in giữ một bản trước để bấm
  **Bản trước** quay lại.
- Trạng thái bật / tắt: `%AppData%\AIchatREVIT\skills-settings.json`.
- Skill mẫu (`Default`): thư mục `skills\` cạnh file add-in, chỉ đọc.
- AIchatREVIT không đọc, không ghi thư mục skill riêng của Claude Code trên máy.
- Lối tắt thư mục (symlink, junction) đặt trong thư mục skill không được đi theo: skill đó bị bỏ qua và mục Skill vẽ báo
  "Có skill không đọc được".
