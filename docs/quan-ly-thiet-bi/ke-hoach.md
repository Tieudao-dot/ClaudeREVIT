# Quản lý thiết bị cho AIchatREVIT — kế hoạch triển khai

*Soạn 09/12/2026, thread nghiên cứu quản lý thiết bị. Đi cùng `spec.md` (bản mô tả). Tên dự án trong tài liệu đổi sang
AIchatREVIT 09/12/2026 ở bước máy chủ quản lý thiết bị.*

*Tình trạng (09/12/2026): chủ dự án đã duyệt **theo đề xuất**: Đ1–Đ17 ở mục 7 theo phương án đề xuất, **trừ Đ4** (làm
sau cả chuỗi giai đoạn 0 → 7 và test tổng thể; riêng phần A máy chủ và phần E hướng dẫn làm song song từ 09/12/2026);
24 con số ở mục 6 theo cột "Đề xuất". Phạm vi là **mức 1** (Đ3 làm dần). Phần A và E đang làm trên nhánh
`rvt/qltb-may-chu` (bàn giao `docs/ban-giao/qltb-may-chu.md`); phần B, C làm sau test tổng thể, theo `giao-thuc.md`.
Mục 3 (đặt vào đâu trong chuỗi) giữ nguyên để tham khảo, nhưng thứ tự thật theo `CLAUDE.md`.*

## 1. Tóm tắt

- Làm được bằng đúng công cụ bản mẫu dùng (Google Sheet + Apps Script + chữ ký số), không thêm thư viện ngoài vào
  add-in: RSA-SHA256 kiểm được trên cả ba nền .NET; Apps Script ký được RSA-SHA256 (tài liệu Microsoft và Google, đọc
  09/12/2026).
- Năm chỗ khác bản mẫu nhiều nhất: (1) một mã máy cho mọi đời Revit trên máy, thêm cột đời Revit; (2) bản cài tải từ
  một repo phát hành công khai riêng vì repo mã nguồn riêng tư; (3) gửi yêu cầu kích hoạt và nhập key làm trong khung
  chat thay vì bộ cài; (4) không cắt ngang lượt vẽ đang chạy khi máy bị khóa; (5) skill do chủ dự án đẩy xuống vẫn theo
  quy tắc Skill vẽ: khách xem rồi mới bật.
- **Đề xuất vị trí:** một giai đoạn mới "Quản lý thiết bị" đặt **sau giai đoạn 5 (Skill vẽ), trước bộ cài**; bộ cài lùi
  thành giai đoạn 7, kiểm thử nghiệm thu thành giai đoạn 8 (mục 3). Phần máy chủ Apps Script không dính mã add-in, làm
  sớm hơn được nếu chủ dự án cho chạy song song.
- Làm hai mức: mức 1 (bản đầu: kích hoạt, trạng thái, thời hạn, báo bản mới, tin nhắn, nhật ký) và mức 2 (skill đẩy từ
  Sheet, email tuần, thống kê, bản thử theo máy, hỏi Claude về bản mới).
- 17 điểm cần chủ dự án chốt (mục 7), 24 con số chờ duyệt (mục 6).

## 2. Các phần việc

Mỗi phần ghi: việc phải làm, "Điều kiện xong", cái test tự động kiểm được, cái chỉ chủ dự án kiểm được. Thứ tự làm:
A → B → C → D, E viết song song với A.

### Phần A. Máy chủ Apps Script và Sheet

Việc phải làm (mức 1):

- Thư mục `server/apps-script/` trong repo: mã Apps Script, **không chứa bí mật** (bí mật đọc từ Script Properties).
  Chia file theo việc: dựng Sheet, xử lý yêu cầu web app, ký, email, nhật ký, phiên bản.
- Web app nhận POST (thân JSON) với các việc: hỏi trạng thái, gửi yêu cầu kích hoạt, nhập key, báo gỡ cài đặt, `ping`.
  Mỗi trả lời là một phong bì có chữ ký (`spec.md` mục 10).
- Hàm `dungSheet`, `kiemTraMayChu`, `taoMaNgoaiTuyen`; trang Thiết bị, Nhật ký, Phiên bản, Tổng quan (hai ô).
- Ghi chữ thuần cho mọi giá trị máy gửi lên; giới hạn email; khóa LockService khi ghi.
- Hàm bắt sửa ô ghi Nhật ký; tô màu có điều kiện; công thức Còn lại.
- Đọc `latest.json` từ repo phát hành mỗi 6 giờ.

Mức 2: trang Skill, Gán skill, gói skill; email tuần; bảng thống kê Tổng quan; bản thử; sao lưu Sheet hằng tuần.

Điều kiện xong: trên một Sheet thử của chủ dự án, chạy `kiemTraMayChu` không lỗi; `?action=ping` trả `"ready": true`;
một lệnh gọi thử (curl có `-L`) gửi yêu cầu kích hoạt thì Sheet có dòng mới và chủ dự án nhận email; đổi Active thì lần
hỏi sau trả phong bì "active" có chữ ký kiểm được bằng khóa công khai.

Test tự động (chạy trên máy Mac có Node, không cần Google):

- tách phần logic thuần (tính trạng thái từ một dòng, tính hạn, chọn kiểu thông báo theo bảng `spec.md` mục 4.3, kiểm
  tên skill, làm sạch chuỗi chống công thức) khỏi phần gọi dịch vụ Google, để Node chạy được;
- test chéo chữ ký: một khóa thử sinh **trong lúc chạy test** (không lưu, không commit) ký phong bì bằng đúng thuật toán
  của Apps Script; test C# ở phần B kiểm được chữ ký đó, và ngược lại phong bì sửa một byte thì kiểm sai;
- bảng quyết định thông báo phiên bản: mỗi dòng của bảng là một ca test.

Chỉ chủ dự án kiểm được: dán mã, cấp quyền, triển khai web app, nhận email thật, xem Sheet tô màu, sửa ô thấy Nhật ký.

### Phần B. Phần trong add-in

Việc phải làm (mức 1):

- Project mới không dính Revit (đề xuất `src/AIchatREVIT.Device/`, cùng kiểu nền với `Agent` / `Mcp`): đọc và kiểm
  phong bì, tính trạng thái khóa (đã kích hoạt, hạn, mất kết nối quá lâu, đồng hồ lùi), chọn thẻ cần hiện, lịch hỏi
  máy chủ, đọc ghi file trạng thái có khóa file (nhiều phiên Revit).
- Trong project Addin: đọc `MachineGuid` qua registry, dò thư mục add-in của từng đời Revit để điền cột Đời Revit, gửi
  yêu cầu HTTP ở luồng nền; ghi mã máy ra file để bộ cài dùng lúc gỡ.
- Khung chat: vùng thẻ (`spec.md` mục 13.1), khóa ô nhập, nút Gửi yêu cầu kích hoạt / Nhập key / Kiểm tra lại / Tải về /
  Để sau; mục Trợ giúp "Xem dữ liệu gửi cho chủ plugin".
- Kiểm trạng thái khóa trước khi chạy `claude`; khóa giữa lượt thì cho lượt chạy xong.
- Lấy số phiên bản Claude Code đã có từ giai đoạn 2 để gửi lên (nếu chủ dự án đồng ý, Đ6).
- Mã ngoại tuyến: ô dán mã trong thẻ Chờ duyệt.

Mức 2: thẻ skill mới và cập nhật skill Chủ plugin (cùng phần D); lệnh đọc "thông tin bản mới" trong MCP server.

Điều kiện xong: trên Revit thật, mỗi nhóm Revit (2024; 2025 hoặc 2026; 2027): máy mới thấy thẻ Chờ duyệt, bấm gửi thì
Sheet có dòng; chủ dự án đổi Active, bấm Kiểm tra lại thì chat được; đổi Disabled thì khóa; đặt hạn đã qua thì khóa;
rút mạng vẫn chat được (nếu Claude có mạng) cho tới mốc ngày offline; chỉnh đồng hồ lùi thì khóa; mở hai đời Revit cùng
lúc thì cả hai cùng trạng thái; thời gian Revit khởi động không chậm thấy được.

Test tự động (chạy không cần Revit):

- phong bì: chữ ký đúng, sai, thiếu trường, trường lạ, mã máy khác, JSON hỏng;
- trạng thái khóa theo đồng hồ giả: tới hạn, quá ngày offline, đồng hồ lùi quá ngưỡng, đồng hồ chỉnh tới rồi về, máy
  chủ trả giờ mới;
- chọn thẻ theo bảng `spec.md` mục 4.3 và 13.1; mốc báo trước hạn mỗi mốc một lần;
- lịch hỏi: trễ ngẫu nhiên trong khoảng, không hỏi quá 1 lần mỗi phút khi bấm liên tục, thời gian chờ;
- hai tiến trình cùng ghi file trạng thái không làm hỏng file;
- không có trường nào về tài khoản Claude trong dữ liệu gửi lên (test đọc lại thân yêu cầu);
- build đủ ba nền, không thêm gói NuGet.

Chỉ chủ dự án kiểm được: mọi việc trên Revit thật ở trên; thẻ trông đúng kiểu Revit ở giao diện sáng / tối; đọc
`MachineGuid` không cần admin.

### Phần C. Phần trong bộ cài

Việc phải làm:

- Trang "Dữ liệu add-in gửi cho chủ plugin" trước khi cài (`spec.md` mục 12), có ô đồng ý nếu chủ dự án chọn (Đ7).
- Lúc gỡ: báo "đã gỡ" một lần, chờ tối đa 5 giây, lỗi thì bỏ qua; giữ file trạng thái thiết bị, skill Chủ plugin và
  Của tôi.
- `build.ps1` / CI: tạo `latest.json`; khi chủ dự án đồng ý phát hành thì đăng file cài và `latest.json` lên repo phát
  hành (Đ2). Không có chế độ phát hành tự động khi đẩy nhánh.

Điều kiện xong: cài trên máy sạch thấy trang dữ liệu; gỡ thì cột Đã gỡ lúc trên Sheet có giá trị; gỡ khi không có mạng
vẫn gỡ xong không chậm quá vài giây; cài lại không phải xin kích hoạt lại.

Test tự động: script tạo `latest.json` đúng định dạng và đúng số phiên bản; CI kiểm file cài không chứa khóa riêng, chuỗi
bí mật hay link Sheet (link web app thì có trong DLL, là chủ ý).

Chỉ chủ dự án kiểm được: chạy bộ cài thật trên Windows; xem Sheet sau khi gỡ.

### Phần D. Phần skill (mức 2, sau khi giai đoạn 5 xong)

Việc phải làm:

- Nhãn Đi kèm / Chủ plugin / Của tôi trong mục Skill vẽ; thư mục `skills-chu-plugin\` (`spec.md` mục 7.1).
- Nhận gói skill trong phong bì; kiểm tên, nội dung bằng bộ kiểm của giai đoạn 5; ghi vào đúng thư mục; ẩn / xóa theo
  Sheet.
- Thẻ "Chủ plugin vừa thêm skill" với Xem / Bật; bấm Sửa thì tạo bản sao Của tôi.
- MCP server: danh sách skill kèm nhãn.

Điều kiện xong: chủ dự án gán một skill cho một máy, khách thấy thẻ, xem, bật, Claude vẽ theo skill; chủ dự án sửa
skill thì máy nhận bản mới; Ẩn thì skill biến mất; skill có câu "xóa không cần hỏi" vẫn làm hiện hộp xác nhận.

Test tự động: gói có tên sai, đường dẫn thoát thư mục, file không phải `SKILL.md`, quá giới hạn, chữ ký sai, mã máy khác
đều bị bỏ; không file nào ngoài `skills-chu-plugin\` bị ghi; skill Chủ plugin chưa bật không có trong danh sách gửi
Claude.

Chỉ chủ dự án kiểm được: thao tác trên Sheet và trên Revit thật.

### Phần E. Tài liệu hướng dẫn chủ dự án dựng Sheet

Việc phải làm: `docs/quan-ly-thiet-bi/huong-dan-chu-du-an.md`, viết cho người không lập trình, có hình chụp màn hình do
chủ dự án chụp lại khi làm lần đầu (thread không có tài khoản Google để chụp): các bước ở mục 4 dưới đây, cách đọc
Sheet, việc hằng ngày (duyệt máy, gia hạn, gửi tin, báo bản mới), "máy chủ hỏng thì làm gì", "khách xin xóa dữ liệu thì
làm gì", "mất hoặc lộ khóa thì làm gì".

Điều kiện xong: chủ dự án tự làm theo từ đầu tới cuối trên Sheet thử mà không phải hỏi lại.

Test tự động: không có. Chỉ chủ dự án kiểm được.

## 3. Đặt vào đâu trong chuỗi giai đoạn 0 → 7

Phần quản lý thiết bị dựa vào gần như mọi giai đoạn: thẻ cần khung chat (GĐ1), khóa cần chỗ chạy `claude` (GĐ2), lệnh
hỏi bản mới cần MCP server (GĐ3), lời báo dữ liệu nằm trong màn hình lần chạy đầu (GĐ4), skill đẩy xuống cần Skill vẽ
(GĐ5), báo gỡ cài đặt và phát hành cần bộ cài (GĐ6).

| Cách | Hệ quả |
| --- | --- |
| **1. Giai đoạn mới sau GĐ5, trước bộ cài (đề xuất)**: GĐ6 Quản lý thiết bị, GĐ7 Bộ cài, GĐ8 Kiểm thử nghiệm thu | Mọi thứ cần đã có; bộ cài làm một lần đã có trang dữ liệu và báo gỡ; nghiệm thu có luôn quản lý thiết bị. Chuỗi dài thêm một giai đoạn |
| 2. Rải vào từng giai đoạn có sẵn | Không thêm giai đoạn, nhưng mỗi thread phải hiểu thêm một hệ thống; khó test riêng; trái quy tắc "mỗi giai đoạn một việc" |
| 3. Làm sau cả chuỗi (bản v0.2) | Không đụng chuỗi đang chạy. Nhưng bộ cài và màn hình lần chạy đầu phải làm lại; bản v0.1 phát cho khách thì không có khóa |

**Đề xuất cách 1**, kèm hai điều:

- Chuỗi 0 → 7 đang chạy liền. Nếu lúc chủ dự án duyệt mà chuỗi **chưa tới** bộ cài, luồng chính chèn giai đoạn mới
  trước bộ cài. Nếu **đã qua** bộ cài thì làm theo cách 3 và sửa bộ cài trong giai đoạn đó.
- Phần A (máy chủ) và E (hướng dẫn) không đụng mã add-in, có thể làm song song từ bây giờ nếu chủ dự án cho phép chạy
  song song (`CLAUDE.md` bắt phải hỏi). Lợi: chủ dự án có thời gian dựng Sheet, tạo khóa trước khi phần B cần.

Phần phải sửa ở các giai đoạn đang có (luồng chính sửa `docs/ke-hoach-trien-khai.md`; thread này không sửa):

| Giai đoạn | Sửa gì |
| --- | --- |
| GĐ1 Khung chat | Chừa vùng thẻ ghim ở đầu danh sách tin nhắn và trạng thái "ô nhập bị khóa kèm lý do"; menu Trợ giúp |
| GĐ2 Claude Code | Một chỗ duy nhất hỏi "có được chạy `claude` không" trước mỗi lượt, để GĐ mới cắm vào; giữ số phiên bản Claude Code đã đọc để dùng lại |
| GĐ3 MCP | (Mức 2) thêm một lệnh đọc thông tin bản mới, ngoài 13 lệnh vẽ; danh sách skill kèm nhãn |
| GĐ4 An toàn | Màn hình lần chạy đầu thêm đoạn "dữ liệu gửi cho chủ plugin"; lời văn chờ duyệt cùng lời văn màn hình |
| GĐ5 Skill vẽ | Chừa nhãn nguồn skill (Đi kèm / Của tôi; Chủ plugin thêm sau); skill mẫu cài vào thư mục cài add-in và chỉ đọc; bộ kiểm tên / nội dung dùng lại được cho gói skill |
| Bộ cài (GĐ6 → GĐ7) | Trang dữ liệu; báo gỡ; `latest.json`; đăng lên repo phát hành |
| Kiểm thử (GĐ7 → GĐ8) | Kịch bản: kích hoạt, khóa, hết hạn, mất mạng, đồng hồ lùi, báo bản mới, tin nhắn, skill đẩy xuống, gỡ cài đặt |
| Mục 5 "Việc cần cậu" | Thêm các việc ở mục 4 dưới đây |

Đề xuất sửa `CLAUDE.md` (luồng chính sửa):

- mục "Dự án": thêm thành phần máy chủ quản lý thiết bị (Sheet + Apps Script của chủ dự án);
- cấu trúc thư mục: thêm `src/AIchatREVIT.Device/`, `server/apps-script/`;
- "Bí mật và dữ liệu": khóa riêng RSA và chuỗi bí mật của key chỉ nằm trong Script Properties của Apps Script và bản sao
  ngoại tuyến của chủ dự án; không vào repo, chat, nhật ký; thread không sinh, không đọc khóa riêng; khóa thử trong test
  sinh lúc chạy và không lưu;
- "Quy tắc kỹ thuật": add-in không gửi gì về tài khoản Claude lên máy chủ quản lý; việc hỏi máy chủ không được chặn luồng
  khởi động của Revit; chữ từ máy chủ (tin nhắn, thông báo) không đưa vào lời gửi Claude; link tải do add-in tự ghép;
- "Triển khai theo giai đoạn": đánh lại số giai đoạn nếu chọn cách 1;
- "Điểm còn chờ chủ dự án chốt": thêm các điểm ở mục 7 còn mở.

## 4. Việc chỉ chủ dự án làm được

Viết cho người không lập trình. Thread phần E viết thành hướng dẫn có hình. Không bước nào gửi khóa riêng hay chuỗi bí
mật cho thread.

Trước khi bắt đầu phần A:

1. **Bật xác minh 2 bước** cho tài khoản Google sẽ giữ Sheet. Tài khoản này là chìa khóa của cả hệ thống. Nên dùng một
   tài khoản Google riêng cho việc kinh doanh add-in nếu có.
2. **Tạo Sheet mới** trong Google Drive, đặt tên "AIchatREVIT — Quản lý thiết bị". Sheet mới, không dùng lại Sheet của sản
   phẩm khác. Không chia sẻ cho ai.

Khi phần A có mã:

3. Trong Sheet: menu **Tiện ích mở rộng ▸ Apps Script**. Xóa nội dung mẫu, tạo các file theo đúng tên thread đưa, dán
   nội dung từ thư mục `server/apps-script/` của repo. Bấm Lưu.
4. **Tạo cặp khóa** trên máy Mac: chạy một lệnh thread viết sẵn (dùng OpenSSL có sẵn trên Mac). Lệnh tạo hai thứ:
   - **khóa riêng**: mở file, chép toàn bộ, dán vào Apps Script ở **Cài đặt dự án (bánh răng) ▸ Thuộc tính tập lệnh ▸ Thêm
     thuộc tính**, tên do thread đưa. Rồi lưu một bản sao vào nơi cất giữ an toàn không nối mạng (USB cất riêng, hoặc
     trình quản lý mật khẩu), và **xóa file trên máy**. Không gửi khóa này cho ai, kể cả thread;
   - **khóa công khai**: gửi cho thread (không bí mật) để viết vào add-in.
   - Mất khóa riêng: phải phát hành bản add-in mới với khóa mới, mọi máy phải cài lại. Lộ khóa riêng: làm như mất, càng
     sớm càng tốt.
5. **Tạo chuỗi bí mật cho key** bằng lệnh thứ hai thread viết sẵn, dán vào một thuộc tính khác như bước 4, cất bản sao.
6. Chạy hàm `kiemTraMayChu` (chọn tên hàm ở thanh trên, bấm Chạy). Lần đầu Google hỏi quyền: chọn tài khoản; thấy câu
   "Google chưa xác minh ứng dụng này" thì bấm **Nâng cao ▸ Đi tới … (không an toàn)**: đây là script của chính cậu nên
   bình thường; bấm Cho phép. Hàm chạy xong thì Sheet có các trang và cậu nhận một email thử.
7. **Triển khai:** **Triển khai ▸ Triển khai mới ▸** chọn loại **Ứng dụng web**; *Thực thi dưới dạng*: **Tôi**; *Ai có
   quyền truy cập*: **Bất kỳ ai**. Bấm Triển khai, chép **link web app** (đuôi `/exec`) gửi thread để viết vào add-in.
   Link này không phải bí mật tuyệt đối nhưng đừng đăng công khai.
8. Mở `<link web app>?action=ping` trong trình duyệt, phải thấy `"ready": true`.

Khi có mã mới của máy chủ: dán lại các file → chạy `kiemTraMayChu` → **Triển khai ▸ Quản lý triển khai ▸ (bút chì) ▸
Phiên bản: Phiên bản mới ▸ Triển khai**. Link giữ nguyên; không tạo "Triển khai mới" (sẽ ra link mới, máy khách không
tìm thấy).

Trước khi phát hành (cách A của `spec.md` mục 4.5):

9. Tạo repo GitHub **công khai** riêng chỉ để phát hành file cài (tên do cậu chọn, gắn với việc chọn tên sản phẩm). Việc
   này hướng ra ngoài nên cậu làm hoặc cho phép rõ.
10. Tạo một token GitHub loại "fine-grained", **chỉ** cho repo phát hành, **chỉ** quyền ghi nội dung, có hạn; dán vào
    Settings ▸ Secrets của repo AIchatREVIT với tên thread đưa. Không gửi token cho thread.

Hằng ngày: duyệt máy (đổi Trạng thái), gia hạn (chọn lại Thời hạn), gửi tin (ô Thông báo), đặt Phiên bản tối thiểu.
Mức 2: bật email tuần (chạy `batEmailTuan`), gán skill.

## 5. Rủi ro và phần chưa kiểm được

| Rủi ro | Ảnh hưởng | Cách giảm |
| --- | --- | --- |
| Web app trả lời qua chuyển hướng; POST từ .NET Framework 4.8 có thể mất câu trả lời (**chưa kiểm**) | Add-in không đọc được trạng thái | Thử ngay đầu phần A bằng curl và bằng một chương trình .NET nhỏ trên CI Windows; nếu hỏng thì chuyển sang GET, dữ liệu nằm trong tham số của link (khi đó tên máy, user lọt vào link: cân nhắc lại phần dữ liệu cá nhân) |
| Quá 30 lượt chạy đồng thời của tài khoản chủ dự án khi nhiều máy mở Revit cùng lúc | Một số máy hỏi hỏng | Trễ ngẫu nhiên lúc mở, thử lại có giãn cách; máy dùng trạng thái đã lưu nên khách không thấy |
| Google đổi giới hạn hoặc cách triển khai web app | Máy chủ ngừng | Máy khách chạy tiếp 7 ngày; hướng dẫn "máy chủ hỏng thì làm gì" |
| Tài khoản Google bị chiếm | Kẻ chiếm khóa / mở mọi máy, đọc dữ liệu khách | Xác minh 2 bước; khóa riêng không đổi được bằng Sheet; tài khoản riêng |
| `MachineGuid` không đọc được hoặc trùng giữa các máy (**chưa kiểm**) | Không tạo được mã máy hoặc hai máy một dòng | Thử trên máy Windows của chủ dự án ở phần B; dự phòng: tạo mã ngẫu nhiên lưu trong thư mục người dùng (mất khi xóa hồ sơ) |
| Quy định của Anthropic về sản phẩm có khóa và bán theo thời hạn (**cần hỏi Anthropic**) | Có thể phải đổi cách bán | Hỏi trước khi bán; khóa chỉ chặn add-in, không chặn Claude Code |
| Quy định dữ liệu cá nhân ở Việt Nam (**chưa kiểm**) | Có thể phải xin đồng ý rõ | Làm sẵn trang báo và ô đồng ý ở bộ cài |
| Repo phát hành công khai lộ tên sản phẩm | Dính chuyện tên có chữ "Claude" | Quyết tên trước khi tạo repo phát hành |
| Dịch ngược DLL gỡ khóa | Mất doanh thu ở người rành | Chấp nhận ở bản này |
| Hàm bắt sửa ô sót sự kiện khi sửa dồn dập | Nhật ký thiếu dòng | Ghi trong hướng dẫn; mức 2 có thể so lại định kỳ |

Phần chưa kiểm được, gom lại (chi tiết ở `docs/ban-giao/qltb-nghien-cuu.md`): lựa chọn "Ai có quyền truy cập" của web
app; POST qua chuyển hướng; loại khóa PEM Apps Script nhận; số lần gọi web app mỗi ngày; thời gian chờ khóa tối đa;
ký tự tối đa mỗi ô; `latest` và bản thử trên GitHub; giới hạn tải qua link `releases/download`; `MachineGuid`; HTTP trong
Inno Setup; quy định Anthropic; quy định dữ liệu cá nhân.

## 6. Con số chờ chủ dự án duyệt

Theo quy tắc "Con số" của `CLAUDE.md`: mọi số dưới đây là đề xuất, để ở một chỗ dễ đổi trong mã (một file hằng số ở
add-in, một khối cấu hình ở đầu mã Apps Script), chưa đưa vào tài liệu cho khách tới khi được duyệt.

| # | Con số | Dùng ở đâu | Ai thấy | Bản mẫu | Đề xuất AIchatREVIT | Vì sao |
| --- | --- | --- | --- | --- | --- | --- |
| 1 | Các mốc thời hạn | Cột Thời hạn | Chủ dự án, khách (thẻ) | 3 / 7 / 15 / 30 ngày / Vĩnh viễn | 7 / 30 / 90 / 365 ngày / Vĩnh viễn | Dự án Revit dài; dùng thử 7 ngày, rồi tháng / quý / năm |
| 2 | Mốc báo trước hạn | Thẻ Sắp hết hạn | Khách | 30→15,7,3,1; 15→7,3,1; 7→3,1; 3→1 | 365→30,7,1; 90→15,7,1; 30→7,3,1; 7→3,1 | Đủ sớm để gia hạn, không làm phiền |
| 3 | Thời hạn khi ô trống | Máy mới | Chủ dự án | Vĩnh viễn | Vĩnh viễn | Giữ; chủ dự án chủ động đặt hạn |
| 4 | Trễ lần hỏi đầu sau khi mở Revit | Add-in | Khách (thời gian chờ mở khóa máy mới) | khoảng 2 giây | ngẫu nhiên 5–60 giây | Không tranh tài nguyên lúc Revit khởi động; trải đều tải máy chủ |
| 5 | Chu kỳ hỏi khi Revit mở | Add-in | Khách (độ trễ khi bị khóa / mở khóa) | 60 phút | 60 phút | Giữ |
| 6 | Hỏi thêm khi đang dùng mà lần trước quá | Add-in | Khách | 15 phút | 15 phút | Disabled có hiệu lực trong khoảng 15 phút khi khách đang dùng |
| 7 | Giới hạn bấm Kiểm tra lại | Add-in | Khách | 1 lần / phút | 1 lần / phút | Chống bấm liên tục làm tốn lượt của máy chủ |
| 8 | Số ngày dùng được khi không hỏi được máy chủ | Add-in | Khách | 7 ngày | 7 ngày | Đủ cho mất mạng, máy chủ hỏng ngắn ngày; đủ ngắn để Disabled có hiệu lực |
| 9 | Ngưỡng đồng hồ lùi coi là chỉnh | Add-in | Khách (bị khóa) | không ghi | 10 phút | Lệch đồng hồ bình thường vài giây đến vài phút; 10 phút tránh khóa oan |
| 10 | Thời gian chờ máy chủ | Add-in | Khách (chờ khi bấm Kiểm tra lại) | không ghi | 15 giây | Apps Script có lúc khởi động chậm vài giây |
| 11 | Chờ khi báo gỡ cài đặt | Bộ cài | Khách (lúc gỡ) | không ghi | 5 giây | Không làm chậm việc gỡ |
| 12 | Ghi Lần cuối dùng / Phiên bản | Máy chủ | Chủ dự án | 30 phút | 30 phút | Giảm ghi Sheet |
| 13 | Tô vàng / đỏ khi lâu không dùng | Sheet | Chủ dự án | 7 / 30 ngày | 7 / 30 ngày | Giữ |
| 14 | Tô cam ô Còn lại | Sheet | Chủ dự án | ≤ 3 ngày | ≤ 7 ngày | Mốc thời hạn dài hơn |
| 15 | Ngưỡng "lâu không dùng" và "sắp hết hạn" ở Tổng quan, email tuần | Sheet, email | Chủ dự án | 7 ngày; 7 ngày | 7 ngày; 7 ngày | Giữ |
| 16 | Độ dài tin nhắn tới máy | Ô Thông báo | Chủ dự án, khách | 500 ký tự | 500 ký tự | Vừa một thẻ trong khung chat hẹp |
| 17 | Số skill Chủ plugin mỗi máy | Gán skill | Chủ dự án, khách | 20 | 20 | Nên khớp giới hạn giai đoạn 5 (chưa chốt) |
| 18 | Độ dài một skill | Trang Skill | Chủ dự án | 45.000 ký tự | 40.000 ký tự | Chừa xa giới hạn ô của Sheets (chưa kiểm) |
| 19 | Tổng gói skill mỗi máy | Phong bì | — | khoảng 400 KB | khoảng 400 KB | Giữ |
| 20 | Email xin kích hoạt | Máy chủ | Chủ dự án | chống trùng 30 phút; 10/giờ; 40/ngày; 30 máy mới/giờ | như vậy | Dưới hạn 100 người nhận/ngày của Gmail cá nhân, chừa chỗ cho email thử và email tuần |
| 21 | Giờ email tuần | Máy chủ | Chủ dự án | Thứ Hai 8:00 | Thứ Hai, khoảng 8–9 giờ | Google tự chọn phút trong khung giờ |
| 22 | Số dòng Nhật ký giữ lại | Sheet | Chủ dự án | 5.000 | 5.000 | Giữ |
| 23 | Chu kỳ đọc danh sách bản | Máy chủ | Chủ dự án (độ trễ báo bản mới) | 6 giờ | 6 giờ | Giữ |
| 24 | Hạn của mã ngoại tuyến | Máy chủ, add-in | Khách không có mạng | không ghi rõ | bằng thời hạn sử dụng, tối đa 30 ngày | Máy không mạng vẫn bị Disabled có hiệu lực sau tối đa 30 ngày |

Số kỹ thuật khách không thấy (không cần duyệt, ghi để biết): mã máy lấy 12 ký tự hex của SHA-256; RSA 2048 bit; nhớ ô
Tổng quan 5 phút; gói skill tính lại 1 phút / 10 phút; chờ khóa LockService vài giây; cắt chuỗi máy gửi lên ở 100 ký tự.

## 7. Điểm cần chủ dự án chốt

Viết bằng lời thường. Mỗi điểm: vì sao phải chọn, các lựa chọn dẫn tới gì, đề xuất. Tớ đã làm tiếp theo lựa chọn đề
xuất.

**Đ1. Sheet riêng cho Revit hay một Sheet quản cả hai sản phẩm?**
Vì sao: cậu đã có một Sheet cho plugin kia. Dùng chung thì nhìn một chỗ; riêng thì tách bạch.
- Riêng: hai Sheet, hai máy chủ, hai bộ khóa; hỏng bên này không ảnh hưởng bên kia; đúng quy tắc "Dự án riêng biệt" cậu
  chốt 08/12/2026.
- Chung: phải sửa máy chủ của sản phẩm kia, trái quy tắc đó.
Đề xuất: **riêng**.

**Đ2. Khi có bản mới, khách tải bản cài ở đâu (repo AIchatREVIT đang riêng tư)?**
Vì sao: khách không vào được repo riêng tư, nên nút "Tải về" trỏ vào đó sẽ báo lỗi.
- Một repo GitHub công khai riêng chỉ chứa file cài: khách bấm là tải; mã vẫn kín; cậu phải tạo repo và một token; tên
  sản phẩm lộ ra ngoài.
- Google Drive: không cần GitHub, nhưng máy chủ phải gửi link xuống máy (kém an toàn hơn), có thể gặp trang cảnh báo
  của Drive.
- Cậu tự gửi file cho khách: không cần gì thêm, không có nút Tải về.
Đề xuất: **repo công khai chỉ chứa file cài**, tạo sau khi chọn tên sản phẩm; trước đó cậu tự gửi file.

**Đ3. Làm đủ mọi tính năng ngay bản đầu hay làm dần?**
Vì sao: đủ tính năng thì lâu hơn và nhiều chỗ hỏng hơn.
- Làm dần: bản đầu có kích hoạt, khóa, thời hạn, báo bản mới, tin nhắn, nhật ký; sau đó skill đẩy từ Sheet, email tuần,
  thống kê, bản thử theo máy, hỏi Claude về bản mới.
- Đủ ngay: giai đoạn dài gần gấp đôi.
Đề xuất: **làm dần**.

**Đ4. Đặt việc này vào đâu trong chuỗi?**
Vì sao: nó dựa vào khung chat, Skill vẽ và bộ cài.
- Giai đoạn mới sau Skill vẽ, trước bộ cài: làm một lần, bộ cài không phải sửa lại; chuỗi dài thêm một giai đoạn.
- Làm sau cả chuỗi: không đụng chuỗi đang chạy, nhưng bản đầu phát cho khách không có khóa và bộ cài phải sửa lại.
Đề xuất: **giai đoạn mới trước bộ cài**, nếu chuỗi chưa tới bộ cài; phần máy chủ cho làm song song nếu cậu đồng ý.

**Đ5. "Một máy" tính thế nào?**
Vì sao: một máy có thể cài nhiều đời Revit và có nhiều người dùng Windows.
- Theo máy tính: duyệt một lần cho mọi đời Revit và mọi người dùng Windows trên máy đó.
- Theo máy + người dùng Windows: hai người dùng chung máy là hai dòng, duyệt và tính hạn riêng.
Đề xuất: **theo máy tính**; đời Revit ghi ở cột riêng.

**Đ6. Có ghi số phiên bản Claude Code của khách lên Sheet không?**
Vì sao: khi Claude Code cập nhật làm khung chat hỏng, biết máy nào chạy bản nào thì tìm lỗi nhanh hơn.
- Có: chỉ số phiên bản, không có tài khoản hay gói.
- Không: ít dữ liệu hơn.
Đề xuất: **có**, và nêu trong câu hỏi gửi Anthropic.

**Đ7. Tên tài khoản Windows của khách ghi thế nào, và có xin đồng ý không?**
Vì sao: tên này thường là tên thật của khách, là dữ liệu cá nhân.
- Ghi nguyên văn, báo ở bộ cài và màn hình lần chạy đầu: cậu nhận ra máy dễ.
- Chỉ ghi mã băm: kín hơn, nhưng cậu không nhận ra ai.
- Thêm ô "Tôi đồng ý" ở bộ cài: an toàn hơn về luật, thêm một bước cho khách.
Đề xuất: **ghi nguyên văn, báo rõ, có ô đồng ý ở bộ cài**; hỏi người hiểu luật trước khi phát hành rộng.

**Đ8. Có dùng key không?**
Vì sao: key cho khách kích hoạt ngay khi cậu chuyển cho họ (vd qua tin nhắn), không cần cậu mở Sheet.
- Có: tiện; thêm một chuỗi bí mật phải giữ.
- Không: chỉ duyệt trên Sheet.
Đề xuất: **có**.

**Đ9. Skill cậu đẩy xuống máy khách có tự bật không?**
Vì sao: quy tắc hiện có bắt "skill thêm từ ngoài vào thì người dùng được xem trước khi bật".
- Khách xem rồi bật: đúng quy tắc; khách phải bấm thêm một lần.
- Tự bật: tiện cho cậu; phải sửa quy tắc trong `CLAUDE.md`.
Đề xuất: **khách xem rồi bật**; skill đã bật mà cậu sửa nội dung thì áp dụng ngay và báo khách.

**Đ10. Máy bị khóa (hết hạn, Disabled) giữa lúc Claude đang vẽ thì sao?**
Vì sao: cắt ngang có thể để mô hình vẽ dở.
- Cho lượt đang chạy xong rồi mới khóa: mô hình không dở dang; khách được thêm vài phút.
- Khóa ngay: đúng giờ tuyệt đối.
Đề xuất: **cho lượt đang chạy xong**.

**Đ11. Các mốc thời hạn bán cho khách.** Xem dòng 1, 2 bảng mục 6. Đề xuất 7 / 30 / 90 / 365 ngày / Vĩnh viễn.

**Đ12. Máy mới chưa đặt thời hạn thì dùng bao lâu?**
- Vĩnh viễn (như bản mẫu): cậu phải nhớ đặt hạn khi bán theo kỳ.
- Mặc định 7 ngày dùng thử: không quên, nhưng khách của cậu dùng lâu dài phải đổi tay.
Đề xuất: **vĩnh viễn**, giữ như bản mẫu.

**Đ13. Kênh bản thử cho từng máy có cần ngay không?**
Vì sao: cho cậu thử bản mới trên vài máy trước khi báo mọi khách.
Đề xuất: **để mức 2**; bản đầu cậu thử trên máy của mình trước khi phát hành.

**Đ14. Hỏi Anthropic trước khi bán add-in theo thời hạn?**
Vì sao: quy định của Anthropic cho sản phẩm chạy Claude Code có điều "không bán lại"; trang không nói trường hợp bán
add-in có khóa.
Đề xuất: **hỏi trước khi bán**, cùng lúc với câu hỏi đã có ở mục 2.2 của kế hoạch (tên, Điều khoản thương mại). Câu hỏi
nên nêu: add-in có khóa theo máy và thời hạn; khách tự đăng nhập, tự trả gói Claude; máy chủ quản lý không nhận gì về
tài khoản Claude, chỉ nhận số phiên bản Claude Code.

**Đ15. Tên trên repo phát hành công khai.** Repo công khai làm lộ tên sản phẩm. Đề xuất: **quyết tên sản phẩm trước**
(đang chờ ở mục 5 dòng 10 của kế hoạch), rồi mới tạo repo phát hành.

**Đ16. Khi máy bị khóa, khách còn Đăng xuất Claude được không?**
Đề xuất: **được**. Khóa là của add-in; khách luôn rút được phiên đăng nhập của chính mình.

**Đ17. Bộ cài có trang nhập key, gửi yêu cầu kích hoạt không?**
Vì sao: bản mẫu làm ở bộ cài.
- Ở bộ cài: khách kích hoạt trước khi mở Revit; nhưng phải viết lại cách tính mã máy bằng ngôn ngữ của bộ cài, và bộ cài
  không có sẵn công cụ gọi máy chủ.
- Ở khung chat: một chỗ tính mã máy; khách kích hoạt lần đầu mở Revit.
Đề xuất: **ở khung chat**; bộ cài chỉ có trang báo dữ liệu và báo gỡ cài đặt.
