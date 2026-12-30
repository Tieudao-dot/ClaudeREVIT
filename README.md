# AIchatREVIT

Add-in cho Autodesk Revit: đưa khung chat vào trong Revit và dùng Claude Code đã đăng nhập trên máy để vẽ, chỉnh mô hình
theo yêu cầu bằng lời. Hỗ trợ Revit 2024, 2025, 2026, 2027.

**Trạng thái:** đã làm xong chuỗi giai đoạn 0 → 7, quản lý thiết bị (mức 1 và skill `Admin`), hai đợt nâng cấp lệnh Revit và đợt cải
thiện UX (nút Cài đặt, đăng nhập và cài Claude Code ngầm, kiểm tra hệ thống, gói báo lỗi, tiến độ và nút Dừng, lời chào, báo hết
hạn); chi tiết từng đợt ở các đoạn bên dưới. Tab AIchatREVIT có nút **Chat** bật / tắt một khung chat neo bên phải Revit (dockable
pane), theo giao diện sáng / tối của Revit. Mỗi tin nhắn, add-in chạy nền Claude Code (`claude.exe`) đã cài trên máy; Claude gọi
57 lệnh Revit (14 đọc, 43 ghi / xuất) cùng 2 lệnh đọc skill qua MCP server nhúng trong Revit (chỉ nghe `127.0.0.1`, mã Bearer mỗi
phiên). Mỗi lệnh ghi là một bước Ctrl+Z tên `AIchatREVIT: <lệnh>`; xoá hỏi người dùng trước (trừ lượt gửi có tick ô **Tự động**: add-in tự đồng ý các thẻ, xem
`docs/tu-dong/`), lệnh đổi quá 50 phần tử (cộng dồn
trong một lượt chat) thì hỏi lại, nút **Xem trước** chặn mọi lệnh ghi và xuất. Skill vẽ có ba nhãn `Default`, `You`, `Admin`, mở
bằng Markdown, Word hoặc PDF. Một file cài `AIchatREVIT-Setup-<phiên bản>.exe` cho bốn đời Revit 2024 đến 2027. **Chưa thử trên
Revit thật, chưa chạy với Claude Code thật.** Kế hoạch: [`docs/ke-hoach-trien-khai.md`](docs/ke-hoach-trien-khai.md); tổng quan:
[`docs/tong-quan.md`](docs/tong-quan.md); báo cáo các đợt: [`docs/nang-cap/bao-cao.md`](docs/nang-cap/bao-cao.md),
[`docs/nang-cap-2/bao-cao.md`](docs/nang-cap-2/bao-cao.md), [`docs/ban-giao/ux-bao-cao.md`](docs/ban-giao/ux-bao-cao.md); thử tay trên
Windows: [`docs/checklist-cai-dat.md`](docs/checklist-cai-dat.md). Các đoạn dưới đây giữ nguyên lời của từng bước làm (theo thứ tự
thời gian), kể cả chỗ ghi "bản sau" của lúc đó.

**Chặn `@đường-dẫn` trong lời gửi (nhánh `rvt/fb-chan-file-mention`, bàn giao
[`docs/ban-giao/fb-chan-file-mention.md`](docs/ban-giao/fb-chan-file-mention.md), checklist
[`docs/checklist-fb-chan-file-mention.md`](docs/checklist-fb-chan-file-mention.md)):** Claude Code tự đưa nội dung file vào hội
thoại khi lời gửi có `@đường-dẫn`, không qua công cụ nào. Add-in chặn hai lớp: biến `CLAUDE_CODE_DISABLE_FILE_MENTIONS=1` cho mọi
lần chạy `claude` (Claude Code 2.1.299 trở lên) và tách `@` trong lời gửi đi (mọi bản; chữ trên màn hình không đổi). Lớp
`permissions.blockReadsOutsideWorkingDirectories` để sau, cần thử trên Claude Code thật. Chưa chạy trên Revit thật, chưa chạy với Claude Code thật.

**Cuộc trò chuyện dài tự nén (nhánh `rvt/fb-tu-nen`, bàn giao [`docs/ban-giao/fb-tu-nen.md`](docs/ban-giao/fb-tu-nen.md),
checklist [`docs/checklist-fb-tu-nen.md`](docs/checklist-fb-tu-nen.md)):** Claude Code tự tóm tắt phần trò chuyện cũ khi ngữ
cảnh gần đầy; khung chat hiện trạng thái lúc đang tóm tắt và một dòng khi đã xong. Chưa chạy trên Revit thật, chưa chạy với
Claude Code thật.

**Giai đoạn 5 (Skill vẽ, nhánh `rvt/gd5-skill-ve`):** mục **Skill vẽ** trong khung chat: bài hướng dẫn có tên để Claude
vẽ theo, ba nhãn `Default` (skill mẫu đi kèm), `You` (của người dùng), `Admin` (bản sau); tạo, thêm từ `.md` / `.zip` /
`.docx`, "Lưu cách vẽ vừa rồi" (Claude viết nháp), sửa, xoá, xuất; gõ `/` để gọi đích danh; mở bằng Markdown, Word, PDF.
Claude đọc skill qua hai lệnh MCP chỉ đọc `list_skills`, `read_skill`. Bàn giao:
[`docs/ban-giao/gd5.md`](docs/ban-giao/gd5.md); hướng dẫn người dùng: [`docs/viet-skill-ve.md`](docs/viet-skill-ve.md);
thử tay: [`docs/checklist-gd5.md`](docs/checklist-gd5.md). Chưa thử trên Revit thật. Bước test giai đoạn 5 (nhánh
`rvt/gd5-test`): [`docs/ban-giao/gd5-test.md`](docs/ban-giao/gd5-test.md) (tìm 16 lỗi, sửa 15: Notepad gọi bằng đường dẫn
đầy đủ, không đi theo symlink / junction, xuất thư mục hỏi trước khi ghi đè, bảng mã, gói Admin dùng SHA-256…; thử làm hỏng
mã 12 điểm).

**Tên trợ lý và màn hình giới thiệu (15/12/2026, nhánh `rvt/ten-tro-ly`):** trợ lý tự xưng AIchatREVIT (chữ khách thấy và lời dặn
cho Claude Code, không chối khi bị hỏi thẳng); màn hình lần chạy đầu thành màn hình giới thiệu (tên, câu giới thiệu, liên hệ, số
phiên bản; nút "Bắt đầu"), xem lại ở Cài đặt > Giới thiệu; bỏ màn hình đồng ý dữ liệu và việc chặn gửi tin khi chưa đồng ý (các
dòng cũ bên dưới về màn hình đồng ý là lịch sử). Thông tin giới thiệu ở một chỗ: `src/AIchatREVIT.Chat.Core/AddinInfo.cs`. Chi tiết
`docs/ban-giao/ten-tro-ly.md`.

**UX khung chat đợt 3, đợt A (22/12/2026, nhánh `rvt/ux3`):** bảng trong câu trả lời hiện thành bảng thật, nút Chép luôn thấy và
"Chép mã", nút "↓ Có tin mới", đồng hồ thời gian đã chạy, file xuất ghi người trả lời là "Trợ lý". Chi tiết
`docs/ban-giao/ux3.md`, thử tay `docs/checklist-ux3.md`. Chưa thử trên Revit thật.

**UX khung chat đợt 3, đợt B (22/12/2026, nhánh `rvt/ux3`):** thanh nút một dòng (Skill vẽ, Lịch sử, Mẫu câu vào "Thêm ▾"), mỗi
lúc một bảng, khối "Bắt đầu nhanh" ở cuộc trò chuyện trống, gợi ý một dòng kèm "+N", thẻ hiện ra không làm mất việc tự cuộn. Chi
tiết `docs/ban-giao/ux3.md`. Chưa thử trên Revit thật.

**UX khung chat đợt 3, đợt C (22/12/2026, nhánh `rvt/ux3`):** giờ trên từng tin, tin dài của khách gập ở 12 dòng, nút đầu thanh ghi
"Cuộc mới", mục Skill vẽ chung trần 40 % với vùng thẻ, thêm cảnh ảnh giao diện (có cỡ 240 px). Chi tiết `docs/ban-giao/ux3.md`. Chưa thử
trên Revit thật.

**Feedback cụm 1 (22/12/2026, nhánh `rvt/fb-cua-so`):** thẻ xác nhận, câu hỏi, thông báo và thẻ "Sẽ làm" hiện ở cửa sổ riêng thuộc
Revit (ô nhập không bị đẩy đi; đóng cửa sổ là "Không"); trợ lý có lệnh `ask_user` (hỏi bằng nút, chờ 3 phút 30) và
`record_choice` (khách bảo "tự chọn đi" thì hết lượt có cửa sổ kê lại những điều đã tự chọn); thẻ chờ thì có tiếng báo (tắt được
trong Cài đặt) và nháy biểu tượng Revit. Chi tiết `docs/ban-giao/fb-cua-so.md`, thử tay `docs/checklist-fb-cua-so.md`. Chưa thử
trên Revit thật.

**Đính kèm ảnh, Word (22/12/2026, nhánh `rvt/fb-dinh-kem`):** nút "Đính kèm file", kéo thả hoặc Ctrl+V ảnh chụp màn
hình; tối đa 5 file mỗi tin, 10 MB mỗi file; Word chỉ lấy chữ; PDF chưa nhận. Chi tiết `docs/ban-giao/fb-dinh-kem.md`, thử
tay `docs/checklist-fb-dinh-kem.md`. Chưa thử với Claude Code thật, chưa thử trên Revit thật.

**Bớt thông báo lúc mới vào (22/12/2026, nhánh `rvt/fb-bot-thong-bao`):** lời chào chỉ hiện lần đầu trên máy; bỏ thẻ
"Bắt đầu" (còn dòng nhắc đăng nhập một câu, một nút); thẻ skill `Admin` còn một dòng, mỗi bộ skill mới một lần; bỏ hai tin
chỉ để báo. Chi tiết `docs/ban-giao/fb-bot-thong-bao.md`, thử tay `docs/checklist-fb-bot-thong-bao.md`. Chưa thử trên Revit thật.

**Bước gộp giai đoạn 4, 5, 6 (nhánh `rvt/gop-gd4-gd5-gd6`):** gộp an toàn (giai đoạn 4), Skill vẽ (giai đoạn 5) và bộ
cài (giai đoạn 6) vào một nhánh; kiểm chỗ giao nhau bằng test tự động (`tests/AIchatREVIT.Tests/Gop/`): skill dặn "xoá
không cần hỏi" không nới được việc hỏi lại; chưa đồng ý màn hình lần chạy đầu thì gọi skill hay "Lưu cách vẽ vừa rồi"
đều không gửi gì; MCP dựng lại cổng nghe vẫn đủ 13 + 2 lệnh. Lệnh skill ghi vào nhật ký lệnh (chỉ tên skill). Tạo PDF
của skill không còn làm đứng khung chat: chạy nền, có nút Huỷ. Bộ cài kiểm skill mẫu có ở mọi đời và giữ nguyên dữ liệu
của khách khi cài đè / gỡ. Bàn giao: [`docs/ban-giao/gop-gd4-gd5-gd6.md`](docs/ban-giao/gop-gd4-gd5-gd6.md).

**Giai đoạn 7 (kiểm thử nghiệm thu, nhánh `rvt/gd7-kiem-thu`):** test tự động chạy cả đường thật
(`tests/AIchatREVIT.Tests/NghiemThu/`): Claude giả gọi lệnh qua MCP server HTTP thật trên 127.0.0.1 (có mã Bearer), qua
hàng đợi luồng chính, cổng an toàn thật và nhật ký lệnh, vào Revit giả. Đủ 8 kịch bản nghiệm thu trên một mô hình (tầng,
lưới trục 5 x 4, tường bao 12 x 8 m, sàn, 20 cột, cửa phía nam, xoá cột: Không thì không đổi, Có thì xoá, Ctrl+Z trả
lại), sáu tình huống lỗi ra câu tiếng Việt, Skill vẽ (tạo, thêm, dùng, tắt, xoá, sửa `Default` ra `You`, mở bằng
Markdown / Word / PDF), skill dặn "xoá không cần hỏi" vẫn bị hỏi. Sửa: hiểu các câu báo mất mạng và hết hạn mức kiểu mới
của Claude Code, thêm câu tiếng Việt khi chưa mở dự án / đang ở family / tài liệu chỉ đọc, một lượt không lặp cùng một
thông báo, đổi cao độ tầng đếm cả phần tử trên tầng vào ngưỡng hỏi lại. Bàn giao:
[`docs/ban-giao/gd7.md`](docs/ban-giao/gd7.md); thử tay cả bản: [`docs/checklist-gd7.md`](docs/checklist-gd7.md).

**Bước test tổng thể (nhánh `rvt/test-tong`):** rà lại cả bản, sửa một lượt và thêm ba việc chủ dự án dặn 09/12/2026:
lệnh đọc `list_elements` (liệt kê phần tử theo loại, tầng, tên hoặc phần tử đang chọn, kèm id và vị trí mm; Claude không
còn phải đoán id khi được bảo "xoá hết cột"), lệnh ghi `move_elements` / `copy_elements` (dời, sao chép theo véc tơ mm,
chép nhiều bản, chép lên tầng khác), và ngưỡng hỏi lại cộng dồn trong một lượt chat (nhiều lệnh nhỏ cộng lại quá 50 phần
tử thì hỏi; không lách được bằng cách chia nhỏ). Nay có 16 lệnh Revit (5 đọc, 11 ghi) cùng 2 lệnh đọc skill. Sửa thêm:
"Context limit reached" / "Prompt is too long" không còn bị báo nhầm là hết hạn mức, đổi cao độ tầng đếm cả tường, cột có
đỉnh gắn vào tầng đó, nút "Mở bằng" của Skill vẽ đổi theo lựa chọn, và gốc lỗi của bốn test chập chờn trên CI Windows. Đã
gộp nhánh ảnh giao diện (`rvt/anh-giao-dien`). Bàn giao: [`docs/ban-giao/test-tong.md`](docs/ban-giao/test-tong.md); thử
tay: bước 6b của [`docs/checklist-gd7.md`](docs/checklist-gd7.md).

**Đợt nâng cấp 1, lượt 1 (bước gộp G1, nhánh `rvt/nc-gop-1`):** gộp chỗ cắm N0 (`rvt/nc0-test`: các đợt thêm lệnh ở file
riêng, đăng ký một dòng trong `ToolGroups.cs`; `list_types` đọc thêm loại dầm, mái, cầu thang, khung tên, loại view, kích
thước, tag) với ba đợt chạy song song. Thêm 12 lệnh:
- N1: `rotate_elements` (xoay), `mirror_elements` (lật đối xứng, mặc định giữ bản gốc), `create_openings` (lỗ mở sàn,
  tường, shaft), `create_rooms` (phòng kèm diện tích; vùng hở thì từ chối cả lệnh), `list_rooms`;
- N2: `create_beams` (dầm), `create_roof` (mái theo đường bao, độ dốc, đua mái), `create_stairs` (cầu thang thẳng một vế,
  một bước Ctrl+Z kể cả lan can);
- N3: `list_views`, `create_views` (mặt bằng, mặt cắt, 3D), `create_sheets` (sheet có khung tên, đặt view),
  `create_schedule` (bảng thống kê).

Nay có 28 lệnh Revit (7 đọc, 21 ghi) cùng 2 lệnh đọc skill; danh sách lệnh gửi Claude mỗi lượt dài 51 916 ký tự (trần
80 000). Lệnh ghi mới vẫn qua cổng an toàn, ngưỡng hỏi lại và nhật ký lệnh như lệnh cũ. Chưa thử trên Revit thật. Bàn giao:
[`docs/ban-giao/nc0.md`](docs/ban-giao/nc0.md), [`nc0-test.md`](docs/ban-giao/nc0-test.md),
[`nc1.md`](docs/ban-giao/nc1.md), [`nc2.md`](docs/ban-giao/nc2.md), [`nc3.md`](docs/ban-giao/nc3.md),
[`nc-gop-1.md`](docs/ban-giao/nc-gop-1.md); kế hoạch đợt nâng cấp: [`docs/nang-cap/ke-hoach.md`](docs/nang-cap/ke-hoach.md);
thử tay: [`docs/checklist-nc1.md`](docs/checklist-nc1.md), [`-nc2.md`](docs/checklist-nc2.md),
[`-nc3.md`](docs/checklist-nc3.md), [`-nc0.md`](docs/checklist-nc0.md).

**Khép lượt 1 (bước K1, nhánh `rvt/nc-khep-1`):** gộp ba bước test N1, N2, N3; dời, sao chép, xoá riêng một cửa nay kiểm
cả tường chủ trong file làm việc nhóm (như xoay, lật); test chung chặn mọi chỗ xoá mới ở phần Revit. Số lệnh không đổi (28 +
2). Bàn giao: [`nc1-test.md`](docs/ban-giao/nc1-test.md), [`nc2-test.md`](docs/ban-giao/nc2-test.md),
[`nc3-test.md`](docs/ban-giao/nc3-test.md), [`nc-khep-1.md`](docs/ban-giao/nc-khep-1.md).

**Đợt nâng cấp 1, lượt 2 (bước gộp G2, nhánh `rvt/nc-gop-2`):** gộp ba đợt chạy song song từ cuối K1. Thêm 5 lệnh:
- N4: `create_dimensions` (ghi kích thước nối tiếp giữa các trục hoặc tường song song ở view mặt bằng; số Revit đo khác
  hình học thì rollback cả lệnh), `tag_elements` (gắn tag cửa đi, cửa sổ, phòng, tường, cột, dầm theo id hoặc theo nhóm
  trong view; mặc định bỏ phần tử đã có tag);
- N5: `check_model` (chỉ đọc: tường hở, phần tử trùng chỗ, cửa không nằm trên tường, phòng không kín / chưa đặt; chỉ báo
  kèm gợi ý sửa, không tự sửa);
- N6: `get_view_image` (Claude xem ảnh chụp một view; hỏi khách trước khi gửi ảnh, mặc định Không, tối đa 5 ảnh mỗi lượt,
  có công tắc tắt hẳn; file ảnh tạm bị xoá ngay), `read_cad_lines` (đọc đường nét file CAD đã link / nhập theo lớp, toạ độ
  dự án mm, để dựng tường theo nét CAD).

Nay có 33 lệnh Revit (10 đọc, 23 ghi) cùng 2 lệnh đọc skill; danh sách lệnh gửi Claude mỗi lượt dài 60 584 ký tự (trần
80 000). Hai lệnh ghi của N4 qua cổng an toàn và ngưỡng hỏi lại cộng dồn như lệnh cũ; ảnh view chỉ gửi khi khách cho xem,
nhật ký lệnh không ghi dữ liệu ảnh. Chưa thử trên Revit thật. Bàn giao: [`nc4.md`](docs/ban-giao/nc4.md),
[`nc5.md`](docs/ban-giao/nc5.md), [`nc6.md`](docs/ban-giao/nc6.md), [`nc-gop-2.md`](docs/ban-giao/nc-gop-2.md); thử tay:
[`docs/checklist-nc4.md`](docs/checklist-nc4.md), [`-nc5.md`](docs/checklist-nc5.md), [`-nc6.md`](docs/checklist-nc6.md).

**Khép lượt 2 (bước K2, nhánh `rvt/nc-khep-2`):** gộp ba bước test N4, N5, N6; kết quả lệnh ghi quá dài nay được thu gọn mà
vẫn là JSON hợp lệ (cắt danh sách, kèm tổng số và ghi chú; cảnh báo Revit có trần), thay vì bị cắt giữa chừng; tên do Claude
đặt không chèn được dòng giả vào hộp hỏi trong Revit; số nguyên viết `100.0` hay `1e2` được nhận như `100`; file công tắc
ảnh view không ghi đè file đã có (kể cả liên kết cứng). Số lệnh không đổi (33 + 2). Bàn giao:
[`nc4-test.md`](docs/ban-giao/nc4-test.md), [`nc5-test.md`](docs/ban-giao/nc5-test.md),
[`nc6-test.md`](docs/ban-giao/nc6-test.md), [`nc-khep-2.md`](docs/ban-giao/nc-khep-2.md).
**Đợt nâng cấp 1, lượt 3 — làn khung chat (bước gộp G3, nhánh `rvt/nc-gop-3`):** gộp ba đợt chạy song song.
- N7, lịch sử trò chuyện theo từng file dự án: khung chat theo file của view đang mở, mỗi file một cuộc trò chuyện riêng
  lưu ở `%LocalAppData%\AIchatREVIT\history\<mã>.json` (tên file là mã băm, không lộ tên dự án); mở lại Revit thì tin cũ hiện
  lại và Claude nối lại đúng phiên (`--resume`) nếu bản add-in không đổi. Nút **Lịch sử** (trong "Thêm ▾" trên thanh nút): tắt /
  bật lưu (`settings\chat-history.json`), xoá lịch sử của file, xoá toàn bộ. Màn hình lần chạy đầu có lời văn mới (bản 2),
  khách đồng ý lại một lần.
  Từ 22/12/2026: file lịch sử chưa đọc được (đang bận) thì không bị ghi đè hay xoá, file hỏng được giữ lại 30 ngày
  (`.json.hong`); chi tiết ở [`ux3.md`](docs/ban-giao/ux3.md).
  Xoá là xoá thật trên đĩa (cả khi đang tắt lưu, cả khi có cửa sổ Revit thứ hai với hai nút xoá lớn); chưa xoá được thì báo.
  "Xoá toàn bộ" dọn thêm bản ghi Claude Code giữ cho thư mục làm việc của add-in (cần Claude Code 2.1.353 trở lên); chi tiết ở
  [`lich-su1.md`](docs/ban-giao/lich-su1.md).
  Số cuộc trò chuyện mỗi file: gộp (lưu đè, file bận) và ghi không bỏ cuộc nào; chỉ khi gửi tin đầu tiên của một cuộc mới lúc đã đủ 20
  thì bỏ một cuộc cũ nhất và báo; chi tiết ở [`lich-su2.md`](docs/ban-giao/lich-su2.md).
  **Cài lùi** về 26.12.3 hoặc 26.12.4: định dạng file giữ nguyên, nhưng file có hơn 20 cuộc bị cắt còn 20 mà không báo
  (26.12.3 ngay khi mở file, 26.12.4 khi chat); muốn giữ thì chép thư mục `%LocalAppData%\AIchatREVIT\history\` trước khi cài lùi.
- N8, ngay trên ô nhập: **gợi ý câu lệnh mẫu** khi khung chat trống (chọn theo mô hình, chỉ điền vào ô nhập, không gửi);
  **Làm lại câu trước** (điền lại câu cuối, nhắc bấm Ctrl+Z bao nhiêu lần nếu lượt đó đã đổi mô hình; không tự gửi, không
  tự hoàn tác); **Đính kèm bảng** `.csv` / `.txt` / `.tsv` / `.xlsx` (xem trước rồi mới chèn vào tin nhắn dạng bảng
  Markdown) và dán bảng từ Excel.
- N9, chuẩn bị ký số bộ cài (tuỳ chọn, chưa có chứng thư thì không đổi gì; hướng dẫn chủ dự án
  [`docs/nang-cap/ky-so.md`](docs/nang-cap/ky-so.md)) và ghi chú về MCP server của Autodesk
  ([`docs/nang-cap/mcp-autodesk.md`](docs/nang-cap/mcp-autodesk.md)).

Không thêm lệnh Revit. Chưa thử trên Revit thật. Bàn giao: [`docs/ban-giao/nc7.md`](docs/ban-giao/nc7.md),
[`nc8.md`](docs/ban-giao/nc8.md), [`nc9.md`](docs/ban-giao/nc9.md), [`nc-gop-3.md`](docs/ban-giao/nc-gop-3.md); thử tay:
[`docs/checklist-nc7.md`](docs/checklist-nc7.md), [`-nc8.md`](docs/checklist-nc8.md), [`-nc9.md`](docs/checklist-nc9.md).

Khép lượt 3 (K3, nhánh `rvt/nc-khep-3`, bàn giao [`docs/ban-giao/nc-khep-3.md`](docs/ban-giao/nc-khep-3.md)): gộp ba bước
test N7, N8, N9; mã phiên Claude đưa vào `--resume` qua một quy tắc duy nhất (`ClaudeSessionId`), kể cả khi khung chat nối
lại phiên từ lịch sử; gợi ý câu lệnh chỉ quên tình trạng mô hình khi Revit đóng file xong thật (bấm Cancel ở hộp "lưu thay
đổi?" thì giữ nguyên), cùng cách với lịch sử trò chuyện.

**Đợt nâng cấp 1, N10 — gộp hai làn và "Xem trước" (nhánh `rvt/nc10-xem-truoc`, bàn giao
[`docs/ban-giao/nc10.md`](docs/ban-giao/nc10.md), thử tay [`docs/checklist-nc10.md`](docs/checklist-nc10.md)):** gộp làn lệnh
Revit (K2) và làn khung chat (K3) vào một nhánh (35 lệnh MCP: 33 lệnh Revit + 2 lệnh skill). Nút **Xem trước** cạnh nút Gửi
(mặc định tắt): đang bật thì mọi lệnh ghi, kể cả xoá, bị chặn trước khi hỏi khách và trước khi mở Transaction (mô hình
không đổi, không cộng vào ngưỡng hỏi lại của lượt); Claude chỉ liệt kê các bước; thẻ **Sẽ làm** hiện các lệnh ghi Claude
định chạy (tối đa 50 dòng) với **Làm thật** (tắt Xem trước và nhờ Claude làm đúng các bước đó, mọi lệnh vẫn qua cổng an
toàn) và **Thôi**. Bước cần kết quả của bước trước (vd cửa đặt vào tường vừa vẽ) chỉ được mô tả bằng lời. Chưa thử trên
Revit thật, chưa thử với Claude Code thật.

**Đợt nâng cấp 1, test tổng thể NT (nhánh `rvt/nc-test-tong`, bàn giao
[`docs/ban-giao/nc-test-tong.md`](docs/ban-giao/nc-test-tong.md), báo cáo đợt
[`docs/nang-cap/bao-cao.md`](docs/nang-cap/bao-cao.md)):** 12 test chỗ giao nhau giữa các đợt (ngưỡng cộng dồn với lệnh mới,
skill không nới cổng an toàn, Xem trước cùng lịch sử, đổi file, mở lại Revit); sửa 3 lỗi (thẻ "Sẽ làm" đóng khi đổi file,
đếm đủ bước khi quá 1 000 lệnh ghi, "Lưu cách vẽ vừa rồi" khi bật Xem trước không hiện thẻ rỗng). Test 2146/2146. Báo cáo
gom 59 con số, 8 nhóm lời văn, 197 quyết định tự chọn chờ chủ dự án xem, và checklist thử tay gộp.

**Đợt nâng cấp 2, lượt A (bước gộp GA, nhánh `rvt/m-gop-a`, bàn giao
[`docs/ban-giao/m-gop-a.md`](docs/ban-giao/m-gop-a.md)):** gộp chỗ cắm M0 (`rvt/m0-test`: đường đi chung của lệnh xuất file,
thư mục xuất `Documents\AIchatREVIT\Xuat\<dự án>\<ngày_giờ>`, hỏi trước khi xuất lớn, `list_types` đọc thêm loại tường kính
và đố) với ba đợt chạy song song và với N10 của đợt 1. Thêm 9 lệnh:

| Lệnh | Tên tiếng Việt | Đọc / ghi | Đợt |
| --- | --- | --- | --- |
| `find_elements` | Tìm phần tử | đọc | M1 |
| `change_types` | Đổi loại hàng loạt | ghi | M1 |
| `set_parameters_by_filter` | Đổi thông số hàng loạt | ghi | M1 |
| `renumber_elements` | Đánh số lại (phòng, cửa đi, cửa sổ) | ghi | M1 |
| `export_sheets` | Xuất sheet ra PDF / DWG | xuất | M2 |
| `export_ifc` | Xuất IFC (luôn hỏi trước) | xuất | M2 |
| `export_schedules` | Xuất bảng thống kê ra Excel | xuất | M2 |
| `create_spiral_stairs` | Vẽ cầu thang xoắn | ghi | M3 |
| `create_sketched_stairs` | Vẽ cầu thang theo nét (chữ L, chữ U, cong) | ghi | M3 |

Lệnh "xuất" không đổi mô hình, không tạo bước Ctrl+Z, không tính vào ngưỡng hỏi lại cộng dồn; chỉ ghi vào thư mục xuất do
add-in dựng (Claude không đưa được đường dẫn), quá 20 mục hoặc IFC thì hỏi, tối đa 10 lệnh xuất mỗi lượt. Nút **Thư mục
xuất** trên tab AIchatREVIT mở thư mục đó. Lệnh ghi và xuất mới đều bị chặn khi đang bật **Xem trước**. Nay có 42 lệnh Revit
(11 đọc, 31 ghi / xuất) cùng 2 lệnh đọc skill; danh sách lệnh gửi Claude mỗi lượt dài 70 977 ký tự (trần 80 000). Chưa thử
trên Revit thật. Bàn giao: [`m0.md`](docs/ban-giao/m0.md), [`m0-test.md`](docs/ban-giao/m0-test.md),
[`m1.md`](docs/ban-giao/m1.md), [`m2.md`](docs/ban-giao/m2.md), [`m3.md`](docs/ban-giao/m3.md); kế hoạch đợt nâng cấp 2:
[`docs/nang-cap-2/ke-hoach.md`](docs/nang-cap-2/ke-hoach.md); thử tay: [`docs/checklist-m0.md`](docs/checklist-m0.md),
[`-m1.md`](docs/checklist-m1.md), [`-m2.md`](docs/checklist-m2.md), [`-m3.md`](docs/checklist-m3.md).

**Đợt nâng cấp 2, lượt B (bước gộp GB, nhánh `rvt/m-gop-b`, bàn giao
[`docs/ban-giao/m-gop-b.md`](docs/ban-giao/m-gop-b.md)):** gộp hai đợt chạy song song từ bước khép lượt A (KA). Thêm 6 lệnh:

| Lệnh | Tên tiếng Việt | Đọc / ghi | Đợt |
| --- | --- | --- | --- |
| `create_curtain_walls` | Vẽ tường kính (lưới chia ô, đố) | ghi | M4 |
| `create_extrusion_roof` | Vẽ mái đùn (biên dạng hở, có thể có cung) | ghi | M4 |
| `create_room_separation_lines` | Vẽ đường phân phòng | ghi | M4 |
| `place_hosted_families` | Đặt family gắn chủ (tường, sàn, trần) | ghi | M5 |
| `find_library_families` | Tìm family trong thư viện Revit trên máy | đọc | M5 |
| `load_family` | Nạp family từ thư viện (không ghi đè family đã có) | ghi | M5 |

Mái đùn tạo kèm một mặt phẳng tham chiếu "AIchatREVIT roof N" (đừng xoá). `load_family` chỉ nạp file mà
`find_library_families` đã trả trong phiên, từ thư viện Revit khai trên máy, tối đa 10 lần mỗi tin nhắn (đếm lại khi khách gửi
tin mới). Lệnh ghi mới đều qua cổng an toàn, ngưỡng hỏi lại cộng dồn và bị chặn khi bật **Xem trước**. Nay có 48 lệnh Revit
(12 đọc, 36 ghi / xuất) cùng 2 lệnh đọc skill; danh sách lệnh gửi Claude mỗi lượt dài 77 776 ký tự (trần 80 000). Chưa thử
trên Revit thật. Bàn giao: [`m4.md`](docs/ban-giao/m4.md), [`m5.md`](docs/ban-giao/m5.md); thử tay:
[`docs/checklist-m4.md`](docs/checklist-m4.md), [`-m5.md`](docs/checklist-m5.md).

**Hai đợt nâng cấp gộp làm một, bước MG (nhánh `rvt/m-gop-cuoi`, bàn giao
[`docs/ban-giao/m-gop-cuoi.md`](docs/ban-giao/m-gop-cuoi.md)):** gộp đợt nâng cấp 1 (bước NT) với đợt nâng cấp 2 (bước KB) thành một
nhánh: 48 lệnh Revit (12 đọc, 36 ghi / xuất) cùng 2 lệnh đọc skill, danh sách lệnh gửi Claude mỗi lượt dài 77 776 ký tự (trần
80 000). Việc thêm khi gộp: ba chỗ làm sạch chữ trong hộp hỏi gom về một hàm; nhật ký lệnh ghi thêm "xuất N file vào
Documents\AIchatREVIT\Xuat\…" cho lệnh xuất (không ghi tên file, nội dung file hay tên tài khoản Windows); thử cài thật kiểm gỡ cài
đặt và cài đè không đụng file đã xuất; test chỗ giao nhau của hai đợt ở `tests/AIchatREVIT.Tests/Gop/Dot2Tests.cs` (đọc lại file
Excel xuất ra bằng bộ đọc bảng, lịch sử không lưu nội dung file xuất, Xem trước chặn cả 36 lệnh ghi / xuất, skill không nới
ngưỡng, cộng dồn qua lệnh của cả hai đợt). Chưa thử trên Revit thật.

**Test cuối đợt nâng cấp 2, bước MT (nhánh `rvt/m-test-tong`, bàn giao
[`docs/ban-giao/m-test-tong.md`](docs/ban-giao/m-test-tong.md), báo cáo cho chủ dự án
[`docs/nang-cap-2/bao-cao.md`](docs/nang-cap-2/bao-cao.md)):** thử phá chỗ giao nhau của cả đợt (skill, xuất, thư viện family, đường
dẫn độc, Xem trước) bằng `tests/AIchatREVIT.Tests/Gop/MtTests.cs`, cấy 46 lỗi, sửa nhóm `family` của `find_elements` và
`list_elements` không còn gồm tấm kính và đố của tường kính. Danh sách lệnh vẫn 77 776 / 80 000 ký tự. Chưa thử trên Revit thật.

**Test toàn bộ cuối chuỗi (nhánh `rvt/test-toan-bo`, bàn giao [`docs/ban-giao/test-toan-bo.md`](docs/ban-giao/test-toan-bo.md)):** chạy lại cả chuỗi
trên bản đã gộp mọi đợt (build bốn đời 0 cảnh báo, 3172 test mỗi nền, Node 146, danh sách lệnh 50 lệnh 77 776 / 80 000 ký tự), cấy 43 lỗi, thêm
`tests/AIchatREVIT.Tests/Gop/TtbTests.cs` (quét bí mật và kiểu mạng toàn repo, số lệnh trong tài liệu, checklist trong `build.ps1`, bộ che chữ gói
báo lỗi, khoá thiết bị khi không đọc được trạng thái). Không còn lỗi nặng. Chưa thử trên Revit thật, chưa thử Claude Code thật.

**Đợt nâng cấp lệnh vẽ, bước 0 (nhánh `rvt/lv1-0-nen`, bàn giao [`docs/ban-giao/lv1-0.md`](docs/ban-giao/lv1-0.md), checklist [`docs/checklist-lv1.md`](docs/checklist-lv1.md)):**
công tắc thử nghiệm "nạp lệnh theo nhu cầu" trong Cài đặt (mặc định tắt; bật thì Claude chỉ đọc sẵn khoảng 12 000 ký tự mô tả của các lệnh lõi, lệnh khác tự tìm), điểm
mặt bằng nhận thêm dạng `[x, y]`, hàm đọc điểm và bộ tham số chiều cao Z dùng chung, ba trần chữ cho danh sách lệnh (nạp hết 110 000, nạp sẵn 24 000, kho 180 000). Danh sách
lệnh 50 lệnh: 77 825 ký tự khi nạp hết. Chưa thử trên Revit thật, chưa thử Claude Code thật.

**Đợt nâng cấp lệnh vẽ, cổng an toàn trong khung chat (nhánh `rvt/lv1-at-cong`, bàn giao [`docs/ban-giao/lv1-at.md`](docs/ban-giao/lv1-at.md), checklist [`docs/checklist-lv1.md`](docs/checklist-lv1.md) mục "Cổng an toàn trong khung chat"):**
mọi câu hỏi của cổng an toàn (xác nhận xoá / sửa nhiều / xuất file, cho Claude xem ảnh view) hiện thành thẻ ngay trong khung chat thay cho hộp thoại của Revit;
còn thẻ thì tin mới chưa gửi được. Lệnh gộp sau này đưa "kế hoạch tạo mới" ("24 tường, 3 sàn, 9 cửa"): khách đồng ý một lần cho phần tạo mới, xoá / sửa cái có sẵn vẫn hỏi riêng,
có trần cứng 300 phần tử mỗi kế hoạch. Chưa chạy trên Revit thật.
**Đợt nâng cấp lệnh vẽ, luồng L1 "Z và loại" (nhánh `rvt/lv1-l1-z-loai`, bàn giao [`docs/ban-giao/lv1-l1.md`](docs/ban-giao/lv1-l1.md), checklist phần L1 của
[`docs/checklist-lv1.md`](docs/checklist-lv1.md)):** hai lệnh mới `create_type` (tạo loại tường / sàn / mái / trần có lớp cấu tạo và vật liệu, có mẫu Tường 220 =
tô 15 + gạch 190 + tô 15 và Tường 110) và `create_material`; mọi lệnh dựng khối nhận chiều cao Z đầy đủ (tầng chân / đỉnh, lệch chân / đỉnh, cao tự do, tường cao nhiều tầng,
tường cong, vẽ theo mép ngoài), sàn có lỗ và có dốc, dầm dốc, cầu thang nhiều tầng có lan can và khoét sàn; `list_types`, `get_model_info`, `list_elements` cho Claude đọc
lớp cấu tạo, loại mặc định, thông tin dự án và cao độ Z. Sửa lỗi nhẹ: ghi file cấu hình MCP thứ hai thất bại không còn làm MCP chết khi công tắc tắt. Lệnh cũ chạy y như
cũ. Danh sách lệnh nạp hết: 87 449 ký tự (trần 110 000); công tắc bật: nạp sẵn 14 876 (trần 24 000). Chưa thử trên Revit thật.
**Đợt nâng cấp lệnh vẽ, luồng L3 "Nhìn 3D" (nhánh `rvt/lv1-l3-nhin-3d`, bàn giao [`docs/ban-giao/lv1-l3.md`](docs/ban-giao/lv1-l3.md), checklist phần "Luồng L3" của [`docs/checklist-lv1.md`](docs/checklist-lv1.md)):**
lệnh ghi view mới `set_view_3d` (tạo hoặc chỉnh view 3D: bốn góc trục đo, từ trên, mặt trước / sau / trái / phải, phối cảnh theo mắt và đích, hộp cắt theo tầng, theo phần tử hoặc theo hai góc,
ẩn mái / trần…, kiểu hiển thị) và lệnh đọc `inspect_element` (hộp bao có cao độ, thể tích, mặt lớn nhất, nối với ai, cắt ai); `get_view_image` nhận `angles` (tối đa 4 góc 3D một lệnh,
vẫn hỏi người dùng trước, vẫn tối đa 5 ảnh mỗi lượt, mỗi góc một ảnh); `create_views` loại 3D nhận `angle`. Nay có 50 lệnh Revit (13 đọc, 37 ghi / xuất); danh sách lệnh 84 083 ký tự khi nạp hết.
Chưa chạy trên Revit thật.

**Đợt nâng cấp lệnh vẽ, luồng "Gộp bước" (nhánh `rvt/lv1-rs-run-steps`, bàn giao [`docs/ban-giao/lv1-rs.md`](docs/ban-giao/lv1-rs.md), checklist phần RS của [`docs/checklist-lv1.md`](docs/checklist-lv1.md)):**
lệnh mới `run_steps` cho Claude gộp 2 đến 40 bước (vẽ tường, đặt cửa, sàn, cột, sửa thông số, xoá…) vào một lượt: cả nhà một lần Ctrl+Z, bước nào lỗi (hay khách bấm Không / Dừng) thì cả nhóm hoàn tác;
bước sau dùng được kết quả bước trước; phần tạo mới của cả lượt hiện thành MỘT thẻ danh sách để khách đồng ý một lần, còn xoá và sửa phần tử có sẵn vẫn hỏi như cũ. Sửa kèm theo: thời gian khách đọc thẻ không
còn tính vào hạn chờ lệnh (Claude không còn nhận "chưa rõ kết quả" chỉ vì khách đọc thẻ lâu); đối chiếu "tạo thừa so với kế hoạch" đếm phần tử mới theo id. Sau khi gộp các luồng L1, L3 và gộp bước: 53 lệnh
Revit (13 đọc, 40 ghi / xuất) + 2 lệnh skill; danh sách lệnh nạp hết 96 363 ký tự (trần 110 000). Chưa chạy trên Revit thật, chưa thử Claude Code thật.

**Đợt nâng cấp lệnh vẽ, luồng L2 "Thông minh" (nhánh `rvt/lv1-l2-thong-minh`, bàn giao [`docs/ban-giao/lv1-l2.md`](docs/ban-giao/lv1-l2.md), checklist phần "Luồng L2" của [`docs/checklist-lv1.md`](docs/checklist-lv1.md)):**
bốn lệnh mới: `create_room_layout` (dựng tường, sàn, phòng từ DANH SÁCH PHÒNG chữ nhật: tường chung gộp một lần, kích thước thông thuỷ đúng bằng phòng, một thẻ kế hoạch trong khung chat,
một bước Ctrl+Z), `place_openings_by_room` (cửa "giữa A và B", tường ngoài, phía bắc / nam…, chiều mở), `resolve_points` (đổi "A/1", góc phòng, giữa tường chung thành toạ độ mm) và
`create_ceiling` (trần cho từng phòng, mặc định cao tầng − 500 mm, không dưới 2 600). Nâng cấp lệnh cũ: `place_door_window` (tính từ cuối tường, theo điểm, lật tay nắm / mặt trước, mở về phía phòng),
`list_rooms` (biên, phòng kề), `create_rooms` (tự đặt phòng cho mọi vùng kín). Số Z (`base_z_mm`, `top_z_mm`…) nay tính từ cao độ hình học thật của tầng khi gốc cao độ dự án lệch; khoét sàn của cầu thang
tính là sửa sàn có sẵn (hỏi lại khi quá ngưỡng). Danh sách lệnh 104 282 ký tự khi nạp hết (trần 110 000). Chưa chạy trên Revit thật.
**Đợt nâng cấp lệnh vẽ, thông báo và xác nhận khác vào khung chat (nhánh `rvt/lv1-tb-thong-bao`, bàn giao [`docs/ban-giao/lv1-tb.md`](docs/ban-giao/lv1-tb.md), checklist [`docs/checklist-lv1.md`](docs/checklist-lv1.md) mục "Thông báo và xác nhận khác nằm trong khung chat"):**
thông báo của các nút ribbon (Thư mục xuất…) và các hỏi xác nhận của skill, đăng xuất, lịch sử hiện thành thẻ ngay trong khung chat, không còn cửa sổ riêng; còn thẻ thì tin mới chưa gửi được.
Thẻ mới bỏ qua cú bấm trong nửa giây đầu (chống bấm đúp). Còn ngoài khung chat: hộp mở / lưu file của Windows, cửa sổ soạn skill, và thông báo lúc khung chat chưa mở được (cửa sổ Giới thiệu đã bỏ ở bước gộp: nút Giới thiệu mở Cài đặt > Kiểm tra hệ thống). Chưa chạy trên Revit thật.

**Đợt nâng cấp lệnh vẽ, nút Hoàn tác trong khung chat (nhánh `rvt/lv1-ht-hoan-tac`, bàn giao [`docs/ban-giao/lv1-ht.md`](docs/ban-giao/lv1-ht.md), khảo sát [`docs/cai-thien/hoan-tac-khao-sat.md`](docs/cai-thien/hoan-tac-khao-sat.md), checklist [`docs/checklist-lv1.md`](docs/checklist-lv1.md) mục "Nút Hoàn tác trong khung chat"):**
sau một việc Claude vừa làm xong, nút **Hoàn tác** ngay trên ô nhập lùi hết các bước của việc đó (bằng Undo của Revit), rồi thẻ trong khung chat hỏi **Đồng ý** (giữ, nút tắt) hay **Hủy hoàn tác** (trả lại đúng như cũ bằng Redo).
Không bao giờ lùi phần bạn tự sửa trừ khi bạn tích ô "Lùi cả phần tôi tự sửa sau đó". Hoàn tác không phải lệnh của Claude. Công tắc ở Cài đặt, mục Thử nghiệm, **mặc định tắt** (khi tắt nút chỉ hướng dẫn bấm Ctrl+Z mấy lần). Chưa chạy trên Revit thật.

**Đợt nâng cấp lệnh vẽ, bước gộp (nhánh `rvt/lv1-gop`, bàn giao [`docs/ban-giao/lv1-gop.md`](docs/ban-giao/lv1-gop.md), checklist gộp [`docs/checklist-lv1.md`](docs/checklist-lv1.md)):**
gộp mọi luồng của đợt 1 (cổng an toàn và thông báo trong khung chat, loại và cao độ, lệnh thông minh theo phòng, nhìn 3D, gộp bước, hoàn tác). Nối giữa các luồng: thẻ hỏi ảnh nêu số ảnh; ảnh nhiều góc trên tài liệu chỉ đọc báo lỗi trước khi hỏi;
Esc là "Không" trên mọi thẻ, Enter không bao giờ là "Đồng ý"; thẻ hỏi của Claude chen lên trước thẻ thông báo; không có nơi hỏi thì không đăng xuất / xoá lịch sử; bỏ cửa sổ Giới thiệu (nút mở Cài đặt > Kiểm tra hệ thống);
mọi so sánh giữa các tầng dùng cao độ hình học thật; `run_steps` nhận thêm ba lệnh thông minh. 57 lệnh Revit (14 đọc, 43 ghi / xuất) + 2 lệnh skill; danh sách lệnh nạp hết 106 878 ký tự (trần 110 000). Chưa chạy trên Revit thật, chưa thử Claude Code thật.

Dự án đổi tên thành AIchatREVIT ngày 09/12/2026 (bàn giao: [`docs/ban-giao/doi-ten.md`](docs/ban-giao/doi-ten.md));
tên repo trên GitHub chưa đổi. Máy đã chép bản thử trước khi đổi tên: gỡ bản đó theo bước "Gỡ bản tên cũ" trong
[`docs/checklist-gd2.md`](docs/checklist-gd2.md) rồi mới chép bản mới.

Thư mục dự án (TM3 lệnh cho trợ lý; TM4 giao diện: nút hình thư mục, bảng **Dự án**, thẻ **Các ý rút ra**, thẻ hai bản quy tắc lệch, [`docs/ban-giao/tmda-4.md`](docs/ban-giao/tmda-4.md), [`docs/checklist-tmda-4.md`](docs/checklist-tmda-4.md)): trợ lý liệt kê, đọc (có thẻ hỏi trước) và đề xuất ý từ tài liệu, đọc quy tắc dự án trước khi vẽ: [`docs/ban-giao/tmda-3.md`](docs/ban-giao/tmda-3.md).

Vẽ shop (nhánh `rvt/ve-shop-a2`, bàn giao [`docs/ban-giao/ve-shop-a2.md`](docs/ban-giao/ve-shop-a2.md)): skill khung quy trình vẽ shop trong một dự án, người dùng tự thêm ở mục Skill vẽ ([`docs/ve-shop/skill/README.md`](docs/ve-shop/skill/README.md), thử tay [`docs/checklist-ve-shop-a2.md`](docs/checklist-ve-shop-a2.md)). Chưa thử trên Revit thật.

Vẽ shop việc B2: chỗ cắm gói lệnh (lệnh của gói chỉ hiện khi file đang mở thuộc một dự án); gói shop đã có lệnh bản vẽ 2D của việc A5. Viết gói: [`docs/ve-shop/goi-lenh.md`](docs/ve-shop/goi-lenh.md), bàn giao [`docs/ban-giao/ve-shop-b2.md`](docs/ban-giao/ve-shop-b2.md), thử tay [`docs/checklist-ve-shop-b2.md`](docs/checklist-ve-shop-b2.md).

Vẽ shop việc A5 (bản vẽ 2D): gói shop nay có 7 lệnh (cài đặt view, mẫu view, ẩn hiện, ghi chú, cao độ, tự ghi kích thước mặt bằng, nét chi tiết); `create_views`, `create_dimensions`, `tag_elements` được nâng. Bàn giao [`docs/ban-giao/ve-shop-a5.md`](docs/ban-giao/ve-shop-a5.md), thử tay [`docs/checklist-ve-shop-a5.md`](docs/checklist-ve-shop-a5.md). Chưa thử trên Revit thật.

Vẽ shop việc A6 (đánh số, bảng vật tư): đánh mã mọi loại theo quy tắc (phần tử giống nhau chung mã), bảng khối lượng có tổng / gộp / lọc, đặt view và bảng lên tờ kèm ô khung tên, đối chiếu mã trên bản vẽ với bảng. Bàn giao [`docs/ban-giao/ve-shop-a6.md`](docs/ban-giao/ve-shop-a6.md), thử tay [`docs/checklist-ve-shop-a6.md`](docs/checklist-ve-shop-a6.md). Chưa thử trên Revit thật.

Vẽ shop việc B1 (danh sách tờ, sổ trình duyệt, tự kiểm): `shop_sheet_list`, `shop_register`, `export_shop_register`, `check_shop_sheets`; dữ liệu lưu riêng cho từng dự án, mọi lần ghi có thẻ xác nhận. Bàn giao [`docs/ban-giao/ve-shop-b1.md`](docs/ban-giao/ve-shop-b1.md), thử tay [`docs/checklist-ve-shop-b1.md`](docs/checklist-ve-shop-b1.md). Chưa thử trên Revit thật.
Vẽ shop: lệnh ghi và xuất không chạy khi bạn đã đổi sang file Revit khác trong lúc lệnh chờ. Bàn giao [`docs/ban-giao/ve-shop-doi-file.md`](docs/ban-giao/ve-shop-doi-file.md), thử tay [`docs/checklist-ve-shop-doi-file.md`](docs/checklist-ve-shop-doi-file.md).
Đổi file sau khi gửi tin, trước khi trợ lý ghi: hiện thẻ "ghi vào file này?". Bàn giao [`docs/ban-giao/ve-shop-hoi-file.md`](docs/ban-giao/ve-shop-hoi-file.md).
Vẽ shop việc A7: lệnh `check_3d` dò va chạm (chỉ đọc), kể cả file Revit liên kết; bàn giao [`docs/ban-giao/ve-shop-a7.md`](docs/ban-giao/ve-shop-a7.md), thử tay [`docs/checklist-ve-shop-a7.md`](docs/checklist-ve-shop-a7.md). Chưa thử trên Revit thật.
Vẽ shop việc A8 (bộ bản vẽ và lần sửa): lệnh `create_revisions`, `list_revisions`, `export_shop_set` trong gói shop; bàn giao [`docs/ban-giao/ve-shop-a8.md`](docs/ban-giao/ve-shop-a8.md), thử tay [`docs/checklist-ve-shop-a8.md`](docs/checklist-ve-shop-a8.md). Chưa thử trên Revit thật.
Vẽ shop sửa nhỏ: nút "Cho tôi xem" không chọn nhầm khi đã đổi file, tờ giữ chỗ được báo đúng, ghi đè mã luôn hỏi. Cho chủ dự án: [điểm chờ duyệt](docs/ve-shop/cho-duyet.md), [thử tay bản gom](docs/ve-shop/thu-tay.md). Bàn giao [`docs/ban-giao/ve-shop-sua-nho.md`](docs/ban-giao/ve-shop-sua-nho.md).

## Cấu trúc

```
src/AIchatREVIT.Addin/            điểm vào add-in, ribbon, khung chat (dockable pane), đọc theme Revit, file .addin
src/AIchatREVIT.Chat/             giao diện WPF: khung chat, cửa sổ, kiểu nút / ô nhập (net48, net8.0-windows, net10.0-windows)
src/AIchatREVIT.Chat.Core/        view model, markdown, file theme RevitTheme.cs, chữ giao diện, lịch sử trò chuyện (History/), đọc bảng CSV / .xlsx (Tables/) (netstandard2.0, không WPF)
src/AIchatREVIT.Agent/            chạy claude.exe -p, đọc luồng JSON, phiên, Dừng, tài khoản (netstandard2.0)
src/AIchatREVIT.Json/             đọc / ghi JSON tự viết, dùng chung cho Agent và Mcp (netstandard2.0)
src/AIchatREVIT.Mcp/              MCP server HTTP nhúng, file cấu hình MCP cho Claude Code (netstandard2.0)
src/AIchatREVIT.Tools.Core/       lõi 57 lệnh: schema, kiểm tham số, hình học, hàng đợi sang luồng chính, con số; nhóm lệnh của đợt nâng cấp ở Groups/ (netstandard2.0, không Revit)
src/AIchatREVIT.Tools/            phần gọi Revit API của 57 lệnh (build riêng cho từng đời Revit)
src/AIchatREVIT.Skills/           Skill vẽ: lưu trữ, ba nhãn, nhập / xuất, Markdown ↔ .docx, lệnh list_skills / read_skill (netstandard2.0)
src/AIchatREVIT.PdfReader/        chương trình phụ đọc PDF của thư mục dự án, nơi duy nhất dùng PdfPig (net48 đi trong bộ cài; net10.0 để test)
src/AIchatREVIT.CadReader/        chương trình phụ đọc DWG, DXF của thư mục dự án, nơi duy nhất dùng ACadSharp (net48 đi trong bộ cài; net10.0 để test)
src/AIchatREVIT.Device/           quản lý thiết bị phía add-in: mã máy, phong bì có chữ ký, hỏi máy chủ, trạng thái (netstandard2.0)
tests/AIchatREVIT.Tests/          test phần không phụ thuộc Revit
tests/AIchatREVIT.FakeClaude/     chương trình giả claude.exe cho test (không đóng gói)
tests/AIchatREVIT.LoopbackProbe/  chương trình thăm dò cổng 127.0.0.1 (giai đoạn 0)
tests/AIchatREVIT.PdfProbe/       chương trình thăm dò tạo PDF của Skill vẽ trên Windows (giai đoạn 5, chỉ CI chạy)
tests/AIchatREVIT.UiSnapshot/     chương trình vẽ ảnh PNG giao diện khung chat để xem ngoài Revit (chỉ CI chạy)
build/Revit.props, Revit.targets  đời Revit → nền build → phiên bản gói Revit API (một chỗ duy nhất)
build.ps1                         build bốn đời + test + xếp bản add-in vào out/ (Windows)
installer/                        bộ cài Inno Setup (giai đoạn 6): AIchatREVIT.iss, Vietnamese.isl, HuongDan.txt, check-package.ps1
tests/AIchatREVIT.InstallerTest/  thử cài / cài đè / gỡ / cài lại bộ cài thật, chỉ chạy trên CI
.github/workflows/ci.yml          CI trên Windows
server/apps-script/               máy chủ quản lý thiết bị (Google Apps Script, Sheet); test bằng Node, không thuộc bộ cài
docs/                             tài liệu, bàn giao (docs/ban-giao/), checklist thử tay
```
Loại phần tử dùng cho tìm, liệt kê, thống kê, gắn tag, đánh số nằm ở một danh mục mở (`src/AIchatREVIT.Tools.Core/ElementCatalog.cs`,
vẽ shop việc A1, `docs/ban-giao/ve-shop-a1.md`).

## Build và test

Cần .NET SDK 10. Đặt `DOTNET_CLI_TELEMETRY_OPTOUT=1`.

| Đời Revit | Nền build | Lệnh |
| --- | --- | --- |
| 2024 | `net48` | `dotnet build src/AIchatREVIT.Addin -c Release -p:RevitVersion=2024` |
| 2025 | `net8.0-windows` | `dotnet build src/AIchatREVIT.Addin -c Release -p:RevitVersion=2025` |
| 2026 | `net8.0-windows` | `dotnet build src/AIchatREVIT.Addin -c Release -p:RevitVersion=2026` |
| 2027 | `net10.0-windows` | `dotnet build src/AIchatREVIT.Addin -c Release -p:RevitVersion=2027` |

- Mỗi lần build tự xếp bản add-in vào `out/Revit<đời>/` (file `AIchatREVIT.addin` + thư mục `AIchatREVIT/`), đúng
  như cách chép vào `%AppData%\Autodesk\Revit\Addins\<đời>\`.
- `bin` và `obj` tách theo đời, build lần lượt các đời không cần xoá gì.
- Test: `dotnet test tests/AIchatREVIT.Tests -c Release`. Trên Windows chạy net48, net8.0, net10.0; trên Mac/Linux chỉ
  net10.0 (thêm `-p:AllTestFrameworks=true` để kiểm biên dịch đủ ba nền).
- Trên Windows: `./build.ps1` làm hết (kiểm file cấm, build bốn đời, test từng nền một, kiểm `out/`).
- Trên máy không phải Windows, cờ `EnableWindowsTargeting` tự bật; không cần thêm gì. Phần WPF chỉ kiểm biên dịch;
  view model, markdown và theme (`Chat.Core`) chạy test thật trên mọi máy.
- Đổi màu, phông, cỡ chữ, khoảng cách của khung chat: sửa một file `src/AIchatREVIT.Chat.Core/Theming/RevitTheme.cs`;
  chữ giao diện ở `src/AIchatREVIT.Chat.Core/ChatTexts.cs`. Test báo lỗi nếu XAML viết cứng các giá trị này.
- Phần chạy Claude Code: các con số (thời gian chờ, độ dài tin…) ở
  `src/AIchatREVIT.Agent/ClaudeCode/ClaudeCodeLimits.cs`; chữ báo lỗi tiếng Việt ở `AgentTexts.cs` cùng thư mục; dòng
  lệnh ở `ClaudeCommandLine.cs`. Test chạy `tests/AIchatREVIT.FakeClaude` thay cho `claude.exe` thật, không gọi
  Anthropic, không cần đăng nhập.
- 13 lệnh (giai đoạn 3): mọi con số khách gặp (thời gian chờ "Revit đang bận", chiều cao tường mặc định, số phần tử tối
  đa mỗi lần…) ở `src/AIchatREVIT.Tools.Core/ToolLimits.cs`; tên lệnh, tên Transaction, tên tiếng Việt ở `ToolNames.cs`
  cùng thư mục. Test chạy 13 lệnh trên một Revit giả trong bộ nhớ (`tests/AIchatREVIT.Tests/Tools/FakeRevit.cs`) và qua
  HTTP thật; `StaticRulesTests.cs` báo lỗi nếu có hệ số đơn vị viết tay, kiểu Transaction xuất hiện ngoài
  `RevitTransactions.cs` (kể cả tên đầy đủ, bí danh `using`), thiếu `IFailuresPreprocessor`, lệnh ghi không qua cổng an
  toàn, toạ độ hình học lấy `Level.Elevation` thay cho `ProjectElevation`. `AdversarialToolTests.cs` và
  `tests/AIchatREVIT.Tests/Mcp/McpServerHardeningTests.cs` thử phá lệnh và MCP server (tham số hiểm, mã Bearer gần
  đúng, khung HTTP nói dối, kết nối im lặng, tắt rồi bật lại).
- An toàn và hoàn tác (giai đoạn 4, bàn giao [`docs/ban-giao/gd4.md`](docs/ban-giao/gd4.md)): xoá luôn hỏi, lệnh đổi
  hơn 50 phần tử cũng hỏi (nút mặc định "Không"); phần tử workshared người khác giữ, tài liệu chỉ đọc, family editor,
  Revit đang ở chế độ sửa thì từ chối ghi kèm lý do; mỗi lệnh ghi một dòng vào nhật ký
  `%LocalAppData%\AIchatREVIT\logs\commands.log` (không ghi nội dung chat, không ghi thông tin đăng nhập); lần đầu mở
  khung chat có màn hình chào mừng, đồng ý rồi mới gửi được tin. Con số ở khối `SafetyLimits` cuối `ToolLimits.cs`; test
  ở `tests/AIchatREVIT.Tests/Tools/SafetyPolicyTests.cs`, `SafetyBypassTests.cs` (không nới được giới hạn bằng lời),
  `CommandLogTests.cs`, `tests/AIchatREVIT.Tests/Chat/FirstRunTests.cs`, `tests/AIchatREVIT.Tests/Mcp/McpServerRecoveryTests.cs`.
  Bước test giai đoạn 4 thêm `tests/AIchatREVIT.Tests/Tools/Gd4AttackTests.cs` và
  `tests/AIchatREVIT.Tests/Mcp/McpRecoveryAttackTests.cs` (thử lách: thứ tự kiểm → hỏi → ghi, lệnh khai sai cờ, ngưỡng
  50 / 51 của từng lệnh, nhật ký bị chèn dòng / lộ tên tài khoản / hai Revit ghi cùng lúc, MCP sau khi dựng lại cổng
  nghe). Nhật ký ẩn tên tài khoản Windows trong đường dẫn thành `[người dùng]`.
- Skill vẽ (giai đoạn 5): con số (số skill, độ dài, cỡ file, 2 giây chờ Word…) ở
  `src/AIchatREVIT.Skills/SkillLimits.cs`; chữ giao diện ở `src/AIchatREVIT.Chat.Core/SkillTexts.cs`; skill mẫu ở
  `src/AIchatREVIT.Addin/DefaultSkills/` (bản build: `out/Revit<đời>/AIchatREVIT/skills/`). Test ở
  `tests/AIchatREVIT.Tests/Skills/`; bước CI "Thử tạo PDF của Skill vẽ" chạy `tests/AIchatREVIT.PdfProbe` trên ba nền
  (không làm đỏ CI, kết quả trong log và artifact `AIchatREVIT-pdf-probe-<commit>`).
- Nghiệm thu (giai đoạn 7): `tests/AIchatREVIT.Tests/NghiemThu/` chạy 8 kịch bản, tình huống lỗi và Skill vẽ qua đường
  thật (khung chat → Claude giả → MCP HTTP → hàng đợi → cổng an toàn → nhật ký → Revit giả). Claude giả
  (`tests/AIchatREVIT.FakeClaude`) gọi lệnh MCP thật bằng các dòng `@mcp-call`, `@mcp-list`, `@say-last` trong kịch bản.
- Bước test tổng thể: `list_elements`, `move_elements`, `copy_elements` ở `src/AIchatREVIT.Tools.Core/ElementTools.cs`
  (phần Revit: `src/AIchatREVIT.Tools/RevitElementQuery.cs`, `RevitWriter.cs`, khác biệt giữa các đời ở `RevitCompat.cs`);
  ngưỡng cộng dồn `SafetyLimits.ConfirmAboveTurnElementCount` (50), khung chat báo đầu lượt qua `GuardedChatBackend` →
  `SafetyPolicyGate.BeginTurn`. Test ở `tests/AIchatREVIT.Tests/Tools/ElementToolsTests.cs`, `TurnTotalTests.cs`,
  kịch bản nghiệm thu ở `tests/AIchatREVIT.Tests/NghiemThu/BaViecThemTests.cs`.
- Đợt nâng cấp, lượt 1 (N1, N2, N3): cách thêm lệnh ở [`docs/nang-cap/cho-cam.md`](docs/nang-cap/cho-cam.md). Mỗi đợt
  một file nhóm `src/AIchatREVIT.Tools.Core/Groups/<Nhóm>Tools.cs` (đăng ký một dòng ở chỗ giữ trong `ToolGroups.cs`), con
  số khách gặp ở `ToolLimits.Nc1.cs`, `ToolLimits.Nc2.cs`, `ToolLimits.Nc3.cs`, phần Revit ở
  `src/AIchatREVIT.Tools/Revit*.Nc<N>.cs`, Revit giả ở `tests/AIchatREVIT.Tests/Tools/FakeRevit.Nc<N>.cs`, mẫu lệnh ghi ở
  `WriteToolSamples.Nc<N>.cs` (thiếu thì `SafetyBypassTests` đỏ), test ở `tests/AIchatREVIT.Tests/Tools/Nc<N>/`. Chỗ giao
  nhau của ba đợt (thứ tự nhóm, tên trùng, độ dài `tools/list` qua MCP thật) ở
  `tests/AIchatREVIT.Tests/Gop/NcGop1Tests.cs`.
- Đợt nâng cấp, lượt 2 (N4, N5, N6): cùng cách làm, con số ở `ToolLimits.Nc4.cs`, `ToolLimits.Nc5.cs`, `ToolLimits.Nc6.cs`.
  N6 thêm kết quả có ảnh (`McpToolResult.Image`, khối `image` trong MCP), luật ảnh view `ViewImagePolicy` và hộp hỏi
  `IImageConsent` (`src/AIchatREVIT.Tools.Core/IImageConsent.cs`, hộp Revit ở `src/AIchatREVIT.Addin/RevitImageConsent.cs`).
  Chỗ giao nhau của lượt 2 (ngưỡng cộng dồn khi lệnh ghi N4 xen lệnh đọc N6, `check_model` không coi tag / kích thước là
  lỗi, `tools/list` qua MCP thật, dọn ảnh tạm không xoá xuyên lối tắt) ở `tests/AIchatREVIT.Tests/Gop/NcGop2Tests.cs`.
- Đợt nâng cấp, lượt 3 (N7, N8, N9): lịch sử trò chuyện ở `src/AIchatREVIT.Chat.Core/History/` (con số ở
  `HistoryLimits.cs`, chữ ở `ChatTexts.LichSu.cs`), nối vào add-in ở `src/AIchatREVIT.Addin/HistoryHost.cs`; gợi ý, làm lại,
  đính kèm bảng ở `src/AIchatREVIT.Chat.Core/Tables/` (con số ở `PromptLimits.cs`, chữ ở `ChatTexts.GoiY.cs`), Revit chỉ đọc
  qua `src/AIchatREVIT.Addin/PromptHost.cs`; bộ đọc `.xlsx` tự viết, không thêm thư viện, cấm DTD. Ký số tuỳ chọn: biến môi
  trường `AICHAT_SIGN_PFX` (+ `AICHAT_SIGN_PFX_PASSWORD`) hoặc `AICHAT_SIGN_CERT_SHA1`, chỉ `installer/sign.ps1` gọi
  signtool; không có thì `build.ps1` in `NOT SIGNED (chua ky)`; `build.ps1 -PackageOnly` ký và đóng gói lại `out/` sẵn có.
  Test ở `tests/AIchatREVIT.Tests/Chat/History/`, `Chat/Tables/`, `NghiemThu/Nc7Tests.cs`, `Nc8Tests.cs`,
  `InstallerTests.cs`; chỗ giao nhau của N7 và N8 (lịch sử lưu cả tin có bảng, "Làm lại câu trước" sau khi mở lại lịch sử,
  gợi ý chỉ hiện khi file chưa có lịch sử, chưa đồng ý lời văn mới thì không gửi gì) ở
  `tests/AIchatREVIT.Tests/Gop/NcGop3Tests.cs`.
- Trên máy thử, biến môi trường `AIchatREVIT_CLAUDE_PATH` trỏ tới một `claude.exe` cụ thể nếu add-in không tự tìm thấy.

File thư viện Revit lấy từ gói NuGet cộng đồng `Nice3point.Revit.Api.RevitAPI` / `RevitAPIUI`, chỉ dùng lúc build;
không có trong repo, không có trong thư mục build (build sẽ báo lỗi nếu lọt vào).

## Bộ cài (giai đoạn 6)

Một file `AIchatREVIT-Setup-<phiên bản>.exe` (Inno Setup 6), cài cho Revit 2024–2027 **theo từng người dùng, không cần
quyền admin**. Nhánh `rvt/gd6-bo-cai`, bàn giao [`docs/ban-giao/gd6.md`](docs/ban-giao/gd6.md), checklist thử tay
[`docs/checklist-gd6.md`](docs/checklist-gd6.md).

- Bộ cài dò các đời Revit trên máy, hiện danh sách đã tích sẵn các đời tìm thấy, chép đúng bản vào
  `%AppData%\Autodesk\Revit\Addins\<đời>\` (2024 bản net48, 2025 / 2026 bản net8, 2027 bản net10). Nó đóng gói
  nguyên các thư mục `out/Revit<đời>/`, không gắn cứng tên file. Đời đã có AIchatREVIT luôn được cập nhật cùng (dòng đó
  tích sẵn và khoá), để mọi đời chạy cùng một bản.
- Chưa có Claude Code thì hiện trang hướng dẫn cài bằng trình cài chính thức của Anthropic, cho bỏ qua; bộ cài không
  chứa và không tự tải Claude Code. Revit đang mở thì hỏi khách đóng Revit, không tự đóng.
- Gỡ cài đặt (Settings → Apps) chỉ xoá file bộ cài đã chép; không đụng Claude Code, skill người dùng tự thêm, dữ liệu
  trong `%LocalAppData%\AIchatREVIT\`. Cài đè cũng vậy.
- Skill mẫu (nhãn `Default`) đi theo bản build trong `out/Revit<đời>/AIchatREVIT/skills/` và được cài vào cạnh file
  add-in; cài đè chép lại bản gốc, gỡ thì xoá. Skill `You` (`%AppData%\AIchatREVIT\skills\`), `Admin`
  (`skills-admin\`), `skills-settings.json`, câu trả lời màn hình lần chạy đầu, nhật ký lệnh và lịch sử trò chuyện
  (`history\`, `settings\chat-history.json`, đợt N7) không bao giờ bị đụng
  (bước gộp giai đoạn 4, 5, 6 kiểm bằng `check-package.ps1` và kịch bản thử cài trên CI).
- Build: `./build.ps1` (bước 5) kiểm file cấm và kiểm dll mỗi đời đúng nền bằng `installer/check-package.ps1` rồi gọi `ISCC.exe` nếu máy có Inno
  Setup 6; file ra ở `out/installer/`. Số phiên bản lấy từ `<Version>` trong `Directory.Build.props`. Máy không có
  Inno Setup (Linux, Mac) thì bước này được bỏ qua.
- Cài im lặng: `AIchatREVIT-Setup-<phiên bản>.exe /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /REVIT=2024,2025`.
- Chưa ký số (chưa có chứng thư): Windows SmartScreen và Revit sẽ cảnh báo, bấm qua được. Chỗ ký đã chuẩn bị (đợt N9):
  [`docs/nang-cap/ky-so.md`](docs/nang-cap/ky-so.md). Ký chạy được bằng cả Windows PowerShell 5.1 (có sẵn trong Windows) và
  PowerShell 7 (`pwsh`); mật khẩu chứng thư có dấu `"` thì dùng PowerShell 7 (5.1 dừng và báo rõ).
- CI đóng gói bộ cài, thử cài thật trên máy Windows của GitHub (cả bằng tài khoản thường) và lưu file cài thành
  artifact `AIchatREVIT-Setup-<commit>`. Bước test giai đoạn 6 (`rvt/gd6-test`, bàn giao
  [`docs/ban-giao/gd6-test.md`](docs/ban-giao/gd6-test.md)) thêm kịch bản: `/REVIT` sai, gỡ khi Revit đang mở, nâng cấp
  từ bản cũ, không để rác sau khi gỡ, tài khoản thường có tên chứa dấu cách và chữ có dấu.

## Máy chủ quản lý thiết bị

Mã Google Apps Script ở `server/apps-script/src/` (chủ dự án dán vào Apps Script theo
[`docs/quan-ly-thiet-bi/huong-dan-chu-du-an.md`](docs/quan-ly-thiet-bi/huong-dan-chu-du-an.md)); định dạng trao đổi với
add-in ở [`docs/quan-ly-thiet-bi/giao-thuc.md`](docs/quan-ly-thiet-bi/giao-thuc.md). Test chạy bằng Node 18 trở lên, không
cần gói npm, không gọi mạng: `node --test "server/apps-script/test/*.test.js"` (xem [`server/apps-script/README.md`](server/apps-script/README.md)).

## Quản lý thiết bị trong add-in và bộ cài (mức 1, phần B, C)

Phần add-in ở `src/AIchatREVIT.Device/` (không WPF, không Revit): mã máy `RVT-XXXX-XXXX-XXXX` từ `MachineGuid` của
Windows, đọc phong bì có chữ ký RSA của máy chủ (chỉ tin chữ ký đúng khóa công khai build sẵn), hỏi máy chủ ở luồng nền
(lần đầu 5–60 giây sau khi mở Revit, rồi mỗi 60 phút, không chặn Revit khởi động), trạng thái lưu ở
`%LocalAppData%\AIchatREVIT\thiet-bi\trang-thai.json`. Khung chat có thẻ ở đầu (chưa kích hoạt / bị khóa / hết hạn / sắp hết
hạn / tin nhắn / phiên bản mới / chưa nối máy chủ), gửi yêu cầu kích hoạt, dán mã ngoại tuyến (nút "Nhập key" đã ẩn từ khi bộ cài hỏi key); máy chưa được
dùng thì ô nhập khóa, lượt đang chạy vẫn làm xong (Đ10), Đăng xuất vẫn dùng được (Đ16). Chữ từ máy chủ không bao giờ vào
lời gửi Claude. Bộ cài có trang "Dữ liệu add-in gửi cho chủ plugin" với ô **Tôi đồng ý**, và lúc gỡ báo "đã gỡ" một lần
(chờ tối đa 5 giây). Add-in chỉ tự hỏi máy chủ sau khi khách đồng ý bước dữ liệu ở màn hình lần chạy đầu của khung chat
(bước test 17, `docs/ban-giao/qltb-test.md`).

**Hai loại bản** (26/12/2026, [`docs/ban-giao/hai-nhanh.md`](docs/ban-giao/hai-nhanh.md)): nhánh `rvt/…` ra bản chưa nối máy
chủ (ba ô trong `src/AIchatREVIT.Device/DeviceServerSettings.cs` luôn để trống, không khóa ai); bản chính thức chỉ build từ
`main`, link web app và khóa công khai lấy từ GitHub Actions Secrets `AICHAT_WEBAPP_URL`, `AICHAT_PUBLIC_KEY`. Không ghi link
hay khóa vào mã. Cách dựng máy chủ và đặt Secrets:
[`docs/quan-ly-thiet-bi/huong-dan-chu-du-an.md`](docs/quan-ly-thiet-bi/huong-dan-chu-du-an.md). Bàn giao:
[`docs/ban-giao/qltb-muc-1.md`](docs/ban-giao/qltb-muc-1.md); checklist thử tay `docs/checklist-qltb.md` (build chép thành
`out/HUONG-DAN-THU-QLTB.md`).

**Key lúc cài đặt** (chỉ bộ cài bản chính thức, [`docs/key-cai-dat/`](docs/key-cai-dat/ke-hoach.md)): lần cài đầu trên một
máy, sau trang dữ liệu, bộ cài xin key (chủ plugin nhận email) và chỉ cài khi key đúng hay dán mã ngoại tuyến; cài đè không
hỏi. Cài im lặng lần đầu cần `/KEYCAI=CD-…`. Phần quyết định ở `src/AIchatREVIT.Device/SetupKey.cs`, chương trình phụ
`src/AIchatREVIT.SetupKey/`; bản `-thu` và bản từ nhánh `rvt/…` không có bước này. Bàn giao
[`docs/ban-giao/key-cai-dat.md`](docs/ban-giao/key-cai-dat.md), checklist `docs/checklist-key-cai-dat.md`.

## Quyền "Thư mục dự án" theo máy

Bản add-in đã nối máy chủ quản lý chỉ có Thư mục dự án (và vẽ shop) trên máy được tick ở trang **Tính năng** của Sheet
(mặc định tắt; chưa cấp thì ẩn hẳn). Bản chưa nối máy chủ (gồm bản thử) dùng được như trước.
[`docs/ban-giao/quyen-tinh-nang.md`](docs/ban-giao/quyen-tinh-nang.md), thử tay `docs/checklist-quyen-tinh-nang.md`.

## Skill `Admin` gán theo máy (quản lý thiết bị phần D)

Chủ dự án soạn skill trên trang **Skill** và gán cho từng máy trên trang **Gán skill** của Sheet (Thêm / Ẩn / Xóa). Phong
bì trạng thái có chữ ký chỉ mang danh sách (`may.skill`: tên, SHA-256, số byte, Ẩn); nội dung `SKILL.md` tải riêng bằng việc
`goiSkill` có chữ ký, chia gói dưới 256 KB ([`giao-thuc.md`](docs/quan-ly-thiet-bi/giao-thuc.md) mục 2.4, 5.5). Add-in chỉ
ghi `%AppData%\AIchatREVIT\skills-admin\<tên>\SKILL.md` khi nội dung khớp danh sách có chữ ký của đúng máy, chỉ nạp file có
byte khớp SHA-256, xoá skill không còn gán, để yên file lạ; skill mới hoặc vừa đổi phải được khách xem rồi mới bật (thẻ
"Admin vừa thêm skill" ở đầu khung chat). Giới hạn: 20 skill mỗi máy, 40.000 ký tự mỗi skill, 400 KB mỗi máy
(`DeviceLimits`, `CAU_HINH.skill`). Mã: `src/AIchatREVIT.Device/AdminSkills.cs`, `AdminSkillFolder` trong
`src/AIchatREVIT.Skills/AdminSkillSource.cs`, `src/AIchatREVIT.Chat.Core/Device/AdminSkillBridge.cs`, máy chủ
`server/apps-script/src/Skill.js`. Bàn giao: [`docs/ban-giao/qltb-skill-admin.md`](docs/ban-giao/qltb-skill-admin.md);
thử tay: phần D của `docs/checklist-qltb.md`.

## CI

Tự chạy khi đẩy nhánh `rvt/**-test` hoặc nhánh gộp (tên có `-gop`); bỏ qua lần đẩy chỉ sửa tài liệu. Hai mức
([`docs/ban-giao/ci-rut-ngan.md`](docs/ban-giao/ci-rut-ngan.md)):

- **Lần đẩy thường:** test Node, build Revit 2024, test trên net48 (trừ `HistoryRandomTests`). File trong `installer/**` đổi thì
  thêm build bốn đời, đóng gói và thử cài.
- File tải về của lần không đủ có hậu tố `-chi-2024-chua-du`.
- **Lần chạy đủ** (nhánh gộp, chạy tay với `full`, hoặc đổi `.github/**`, `build.ps1`, `build/**`): bốn đời Revit, test ba nền (mỗi nền một máy CI riêng, cùng lúc), bộ cài, thử cài, PDF, ảnh giao diện, thử
  ký. Bắt buộc một lần chạy đủ xanh trước khi giao bản.

Nút chạy tay (`workflow_dispatch`) chỉ hiện trên tab Actions khi file `ci.yml` đã nằm trên nhánh mặc định của repo (hiện là
`rvt/quy-tac-lam-viec`, chưa có file này); trong lúc chờ, chạy đủ bằng cách đẩy nhánh gộp. Artifact giữ 14 ngày. Không có chế
độ phát hành.

`tests/AIchatREVIT.LoopbackProbe/run-as-standard-user.ps1` tạo rồi xoá một tài khoản Windows tạm, nên chỉ chạy trên máy
CI của GitHub và khi có cờ `-CreateTemporaryUser`; chạy ở máy khác nó từ chối, không tạo gì.

Chạy CI trên máy Windows riêng (runner tự dựng, chọn bằng biến repo `CI_RUNNER`): xem [`docs/huong-dan-may-ci-rieng.md`](docs/huong-dan-may-ci-rieng.md).
Trên máy riêng, bước cài / gỡ thật và bước tạo tài khoản tạm mặc định bị bỏ qua, có dòng cảnh báo trong log.

Bước "Chụp ảnh giao diện khung chat" chạy `tests/AIchatREVIT.UiSnapshot`: vẽ các control WPF thật của khung chat (dữ
liệu mẫu, không Revit, không Claude) ra PNG, sáng / tối, 100% / 150%, kèm `index.html`; lưu thành artifact
`AIchatREVIT-ui-<commit>`. Không làm đỏ CI. Ảnh chưa phải Revit thật; chi tiết ở `docs/ban-giao/anh-giao-dien.md`.

## Thử trên Revit

**Đợt cải thiện UX (nhánh `rvt/ux-khep`, báo cáo cho chủ dự án [`docs/ban-giao/ux-bao-cao.md`](docs/ban-giao/ux-bao-cao.md), thử tay
[`docs/checklist-cai-dat.md`](docs/checklist-cai-dat.md)):** nút **Cài đặt** trong khung chat gom tài khoản (Đăng nhập, Đăng xuất,
tên gói), model và mức suy nghĩ (Thấp / Vừa / Cao), **Kiểm tra hệ thống** (sáu mục, mỗi mục có cách sửa) và **Xuất gói báo
lỗi** (.zip chỉ có thời điểm, tên lệnh, kết quả, số phần tử; đã che đường dẫn, email, tên tài khoản Windows). Máy chưa có Claude Code
thì bấm Đăng nhập là add-in cài giúp (chạy ẩn, kiểm chữ ký số của Anthropic) rồi đăng nhập ẩn. Khung chat chào theo file Revit
đang mở, báo sắp hết hạn mức, báo máy hết thời hạn kèm liên hệ do chủ dự án điền trên Sheet (hai ô mới), nhắc có bản mới. Lệnh từ 10
phần tử hiện "Đang làm 12/40" và nút **Dừng** huỷ nguyên lệnh (rollback). Chưa thử trên Revit và Windows thật.

Xem [`docs/checklist-gd7.md`](docs/checklist-gd7.md) (thử cả bản, từ cài đặt tới gỡ; bản build cũng có file này, tên
`HUONG-DAN-THU.md`). Checklist bộ cài [`docs/checklist-gd6.md`](docs/checklist-gd6.md) (bản build: `HUONG-DAN-THU-GD6.md`),
an toàn [`docs/checklist-gd4.md`](docs/checklist-gd4.md) (bản build: `HUONG-DAN-THU-GD4.md`). Skill vẽ:
[`docs/checklist-gd5.md`](docs/checklist-gd5.md) (bản build: `HUONG-DAN-THU-GD5.md`) và hướng dẫn viết skill
[`docs/viet-skill-ve.md`](docs/viet-skill-ve.md) (bản build: `VIET-SKILL-VE.md`). Checklist
các giai đoạn trước: [`docs/checklist-gd3.md`](docs/checklist-gd3.md), [`docs/checklist-gd2.md`](docs/checklist-gd2.md),
[`docs/checklist-gd1.md`](docs/checklist-gd1.md) (bản build: `HUONG-DAN-THU-GD3.md`, `-GD2.md`, `-GD1.md`, vì checklist
giai đoạn 7 chỉ sang chúng), [`docs/checklist-gd0.md`](docs/checklist-gd0.md). Đợt nâng cấp 1, làn lệnh Revit:
[`docs/checklist-nc0.md`](docs/checklist-nc0.md), [`docs/checklist-nc1.md`](docs/checklist-nc1.md),
[`docs/checklist-nc2.md`](docs/checklist-nc2.md), [`docs/checklist-nc3.md`](docs/checklist-nc3.md),
[`docs/checklist-nc4.md`](docs/checklist-nc4.md), [`docs/checklist-nc5.md`](docs/checklist-nc5.md),
[`docs/checklist-nc6.md`](docs/checklist-nc6.md); làn khung chat: lịch sử trò chuyện
[`docs/checklist-nc7.md`](docs/checklist-nc7.md), gợi ý / làm lại / kèm bảng [`docs/checklist-nc8.md`](docs/checklist-nc8.md),
ký số [`docs/checklist-nc9.md`](docs/checklist-nc9.md); gộp hai làn và Xem trước
[`docs/checklist-nc10.md`](docs/checklist-nc10.md) (bản build: `HUONG-DAN-THU-NC0.md` … `-NC10.md`). Đợt nâng cấp 2, lượt A: chỗ cắm và lệnh xuất [`docs/checklist-m0.md`](docs/checklist-m0.md), sửa hàng loạt và
đánh số [`docs/checklist-m1.md`](docs/checklist-m1.md), xuất PDF / DWG / IFC / Excel [`docs/checklist-m2.md`](docs/checklist-m2.md),
cầu thang xoắn và theo nét [`docs/checklist-m3.md`](docs/checklist-m3.md) (bản build: `HUONG-DAN-THU-M0.md` … `-M3.md`).
Lượt B: tường kính, mái đùn, đường phân phòng [`docs/checklist-m4.md`](docs/checklist-m4.md), đặt family gắn chủ và nạp family
từ thư viện [`docs/checklist-m5.md`](docs/checklist-m5.md) (bản build: `HUONG-DAN-THU-M4.md`, `-M5.md`).
Thư mục dự án đọc được cả `.rvt`, `.rfa` (mở ngầm bản sao rồi đóng không lưu): [`docs/checklist-ve-shop-a4.md`](docs/checklist-ve-shop-a4.md)
(chưa chạy trên Revit thật).
Góp ý ghi trên PDF (ghi chú, đánh dấu) đọc được kèm số trang, số hiệu tờ nếu chắc chắn, người viết và trạng thái:
[`docs/checklist-ve-shop-a9.md`](docs/checklist-ve-shop-a9.md) (chưa thử với PDF của Acrobat, Bluebeam, Foxit thật).
Sửa lỗi của đợt dùng thử bản 26.12.6 trên Revit 2024 (S1–S12): [danh sách và trạng thái](docs/dung-thu/selftest-26-12-6.md), bàn giao
[`docs/ban-giao/fb-dung-thu.md`](docs/ban-giao/fb-dung-thu.md), thử tay [`docs/checklist-fb-dung-thu.md`](docs/checklist-fb-dung-thu.md). Chưa thử trên Revit thật.
