# Báo cáo tổng quan dự án AIchatREVIT

*10/12/2026. Viết cho cậu, người không cần đọc mã. Nhánh `rvt/bao-cao-tong-quan`, tách từ `rvt/test-toan-bo` (tip `8c5600f`, commit mã cuối `55194ef`). Báo cáo này chỉ gom và tóm tắt các bàn giao đã có; chỗ cần chi tiết thì có "xem <file>". Không có số nào do báo cáo này tự đặt.*

**Nói thẳng ngay từ đầu:** toàn bộ dự án mới được kiểm bằng test tự động (Revit giả, Claude Code giả) và trên máy Windows của CI. **Chưa chạy trên Revit thật, chưa chạy với Claude Code thật, chưa nối Google Sheet thật, bộ cài chưa ký số.** Mọi "đạt" dưới đây hiểu theo nghĩa đó.

---

## 1. Tóm tắt một trang

**AIchatREVIT là gì.** Một add-in (phần mở rộng) cho Autodesk Revit 2024, 2025, 2026, 2027. Cậu (hoặc khách) gõ yêu cầu bằng lời trong một khung chat nằm ngay trong Revit, ví dụ "vẽ lưới trục 5 x 4 bước 6 m". Add-in chạy Claude Code (phần mềm của Anthropic) đã cài và đăng nhập sẵn trên máy; Claude Code gọi các lệnh Revit do add-in cung cấp để vẽ và sửa mô hình. Chỉ Claude Code nói chuyện với Anthropic; add-in không giữ tài khoản, mật khẩu hay mã đăng nhập Claude của ai.

**Làm được gì.**
- Khung chat trông như một bảng có sẵn của Revit, theo giao diện sáng / tối của Revit.
- **50 lệnh** cho Claude: 48 lệnh Revit (12 đọc, 36 ghi hoặc xuất file) và 2 lệnh đọc skill. Vẽ trục, tầng, tường, sàn, cột, cửa, dầm, mái, cầu thang, tường kính; xoay, lật, dời, sao chép; tạo view, sheet, bảng thống kê; kích thước, tag; kiểm lỗi mô hình; xuất PDF, DWG, IFC, Excel; sửa hàng loạt, đánh số; đặt và nạp family.
- **An toàn:** mỗi lần Claude thay đổi mô hình là đúng một bước Ctrl+Z; xoá luôn hỏi; đổi quá 50 phần tử (cộng dồn trong một lượt chat) thì hỏi lại; nút **Xem trước** để Claude chỉ kể sẽ làm gì mà chưa đụng mô hình; không có lệnh chạy mã tùy ý.
- **Skill vẽ:** bài hướng dẫn bằng lời để Claude vẽ theo, ba nhãn `Default` (đi kèm bộ cài), `You` (của người dùng), `Admin` (cậu gán theo từng máy), mở bằng Markdown, Word hoặc PDF.
- **Quản lý thiết bị:** máy chủ là một Google Sheet và Apps Script của cậu: kích hoạt máy, thời hạn dùng, khoá / mở khoá, thông báo, đẩy skill `Admin` xuống máy.
- **Cài đặt trong khung chat:** nút Cài đặt (đăng nhập, đăng xuất, chọn model, mức suy nghĩ), kiểm tra hệ thống, xuất gói báo lỗi, lịch sử trò chuyện theo từng file, tiến độ và nút Dừng.
- **Bộ cài một file** `AIchatREVIT-Setup-<phiên bản>.exe`, cài theo từng người dùng, không cần quyền admin.

**Trạng thái.** Toàn bộ chuỗi kế hoạch đã làm xong và test xong: giai đoạn 0 đến 7, quản lý thiết bị (cả skill `Admin`), hai đợt nâng cấp lệnh Revit, đợt cải thiện UX, rồi bước test toàn bộ cuối chuỗi. Kết quả cuối: **3172 test mỗi nền** (net48, net8.0, net10.0), CI Windows xanh ngay lượt đầu, không còn lỗi nặng. Việc còn lại phần lớn là việc chỉ cậu làm được (thử trên Revit thật, điền cấu hình máy chủ, duyệt số liệu, chứng thư ký số) ở các mục 8 đến 10.

---

## 2. Tính năng (khách thấy gì)

### 2.1. Khung chat

- Tab **AIchatREVIT** trên ribbon có nút **Chat** bật / tắt khung chat neo bên phải Revit; bảng mặc định ẩn, Revit nhớ vị trí. Có nút Giới thiệu và nút **Thư mục xuất**.
- Màu, phông, cỡ chữ lấy theo Revit sáng / tối và đổi theo ngay. Câu trả lời hiện dần từng chữ, có nút **Dừng**, nút **Chép** cả tin, markdown cơ bản, danh sách, bảng.
- Lần mở đầu tiên là màn hình giới thiệu (add-in ghi gì trên máy, khi nào hỏi lại); bấm "Tôi đã hiểu và đồng ý" mới gửi được tin. Đổi lời văn màn hình này thì khách phải đồng ý lại.
- **Lịch sử trò chuyện theo từng file Revit**: còn khi mở lại Revit, Claude nhớ tiếp nếu chưa quá 30 ngày; tắt hoặc xoá ở nút Lịch sử.
- **Gợi ý câu lệnh mẫu** theo tình trạng mô hình, nút **Làm lại câu trước**, **đính kèm bảng** `.csv` / `.xlsx` hoặc dán từ Excel.
- **Lời chào** khi mở file chưa chat; **thẻ hết hạn / sắp hết hạn / bản mới** kèm cách liên hệ cậu.
- Tiến độ "Đang làm 12/40" và nút Dừng cho lệnh lớn (từ 10 phần tử); Dừng thì cả lệnh được hoàn tác.

### 2.2. 50 lệnh Revit theo nhóm

| Nhóm | Lệnh (ví dụ khách nói) |
| --- | --- |
| Đọc mô hình (12 lệnh đọc) | liệt kê loại, phần tử, phòng, view, tầng; phần tử đang chọn; kiểm lỗi mô hình (tường hở, phần tử trùng, cửa không trên tường, phòng không kín); ảnh view để Claude tự kiểm; đường nét file CAD; tìm family trong thư viện |
| Khung công trình | tầng, lưới trục, tường, sàn, cột, cửa, lỗ mở, phòng kèm diện tích, dầm, mái (bằng hoặc dốc, có đua), cầu thang thẳng / xoắn / theo nét, tường kính có lưới và đố, mái đùn, đường phân phòng |
| Sửa và chỉnh | xoay, lật đối xứng, dời, sao chép (kể cả lên tầng khác), đổi thông số, xoá; sửa hàng loạt (tìm phần tử, đổi loại, đổi thông số, đánh số lại phòng / cửa) |
| Tài liệu bản vẽ | tạo view (mặt bằng, mặt cắt, 3D), sheet có xếp view, bảng thống kê, kích thước (chuỗi trục, giữa các tường), tag |
| Family | đặt family gắn chủ (tường, sàn, trần), tìm và nạp family từ thư viện Revit trên máy |
| Xuất bản | xuất PDF, DWG, IFC, bảng thống kê ra Excel, vào `Documents\AIchatREVIT\Xuat\<dự án>\<ngày_giờ>` (không ghi đè, mỗi lần một thư mục mới) |
| Skill | `list_skills`, `read_skill` (chỉ đọc chữ) |

Danh sách lệnh gửi Claude mỗi lượt: **77 776 / 80 000 ký tự** (còn 2 224; trần 80 000 không nới).

### 2.3. An toàn và hoàn tác

- Mỗi lệnh ghi là một `Transaction` tên `AIchatREVIT: <lệnh>` = đúng một bước Ctrl+Z. Lỗi giữa chừng thì rollback.
- **Xoá luôn hỏi.** Đổi quá **50 phần tử** (một lệnh, hoặc cộng dồn trong một lượt chat) thì hỏi; không lách được bằng cách chia nhỏ. Xuất IFC luôn hỏi; xuất quá 20 mục thì hỏi.
- Từ chối ghi và nêu lý do khi tài liệu chỉ đọc, đang ở family editor, hay phần tử do người khác giữ (làm việc nhóm). Revit bận quá 60 giây thì báo "Revit đang bận".
- Nút **Xem trước** (mặc định tắt): chặn mọi lệnh ghi và xuất, hiện thẻ "Sẽ làm" với "Làm thật" / "Thôi".
- Nhật ký mọi lệnh ở `%LocalAppData%\AIchatREVIT\logs\` (tên lệnh, tham số, kết quả; không ghi nội dung chat hay đăng nhập).
- MCP server chỉ nghe `127.0.0.1`, cổng ngẫu nhiên, mã Bearer mới mỗi phiên Revit.
- Skill không nới được giới hạn nào: các giới hạn nằm trong mã, không nằm trong lời dặn.

### 2.4. Skill vẽ ba nhãn

- Mục **Skill vẽ** trong khung chat: tạo, thêm (từ `.md`, `.zip`, `.docx`), "Lưu cách vẽ vừa rồi" (Claude viết nháp để cậu xem), sửa, xoá, xuất; gõ `/` để gọi đích danh.
- Ba nhãn tính theo nơi lưu: `Default` (đi theo bộ cài, 2 skill mẫu), `You` (của người dùng), `Admin` (cậu gán theo máy). Sửa skill `Default` hay `Admin` rồi lưu thì tạo skill `You` mới; bản gốc giữ nguyên và tự tắt.
- Mở bằng Word (sửa được, xem lại rồi mới ghi), PDF (chỉ xem; qua máy in "Microsoft Print to PDF" của Windows), hoặc Markdown. Claude chỉ đọc `SKILL.md`.
- Skill thêm từ ngoài vào phải để khách xem nội dung trước khi bật. Skill chỉ là chữ, không chạy script nào.

### 2.5. Quản lý thiết bị

- **Phía khách:** thẻ ở đầu khung chat (chưa kích hoạt, bị khoá, hết hạn, đồng hồ chậm, chưa kết nối máy chủ, sắp hết hạn, tin nhắn, bản mới). Khách bấm **Gửi yêu cầu kích hoạt** hoặc **Nhập key**; máy chưa được dùng thì ô nhập khoá và ghi lý do. Đăng xuất Claude luôn bấm được.
- **Phía cậu:** Google Sheet "AIchatREVIT — Quản lý thiết bị" và Apps Script (mã ở `server/apps-script/`, bản gộp một file `server/apps-script/mot-file/MayChu.js`): trạng thái từng máy, thời hạn, thông báo, email, trang Skill và Gán skill (đẩy skill `Admin` xuống đúng máy).
- Add-in chỉ tin dữ liệu có **chữ ký số** đúng; khoá riêng chỉ nằm ở Script Properties của cậu. Hỏi máy chủ chạy luồng nền, không làm chậm khởi động Revit. Chữ từ máy chủ (tin nhắn, thông báo) không bao giờ đưa vào lời gửi Claude; riêng nội dung skill `Admin` được đưa tới Claude, nhưng chỉ sau khi khách đã xem và bật.
- Không gửi tài khoản Claude lên máy chủ quản lý; chỉ gửi số phiên bản Claude Code. Tên tài khoản Windows ghi nguyên văn và báo rõ cho khách.
- **Hiện tại chưa nối máy chủ nào** (`DeviceServerSettings.cs` để trống đúng thiết kế): add-in coi như chưa nối, báo rõ và không chặn khách oan.

### 2.6. Cài đặt và trải nghiệm (đợt UX)

- Nút **Cài đặt**: tài khoản (Đăng nhập, Đăng xuất, tên gói), model (mặc định "Theo Claude Code"), mức suy nghĩ (Thấp, Vừa, Cao), tuỳ chọn lưu lịch sử.
- Máy chưa có Claude Code: bấm Đăng nhập, add-in tải trình cài chính thức của Anthropic, kiểm chữ ký số "Anthropic, PBC" rồi cài giúp; lỗi thì hiện lệnh để khách tự chép. Đăng nhập chạy ẩn, quá khoảng một phút chưa xong thì hiện cửa sổ lệnh có chỗ dán mã.
- **Kiểm tra hệ thống** sáu mục (Claude Code, tài khoản, kết nối MCP, Revit, dữ liệu, máy chủ quản lý thiết bị), mục lỗi có "cách sửa"; **gói báo lỗi** `.zip` đã che đường dẫn, email, tên Windows, tên máy và **không tự gửi đi đâu**.
- Dòng nhắc khi Claude Code báo sắp hết hạn mức; Đăng xuất xoá đăng nhập trên máy rồi mở trang Claude để khách tự bấm Đăng xuất trên trình duyệt nếu muốn đổi tài khoản.

### 2.7. Bộ cài

- Một file `AIchatREVIT-Setup-0.0.1.exe` (khoảng 2,7 MB, Inno Setup 6). Dò Revit 2024 đến 2027, tích sẵn đời tìm thấy, chép đúng bản (net48 / net8 / net10) vào `%AppData%\Autodesk\Revit\Addins\<đời>\`. Không ghi HKLM hay Program Files, không cần admin.
- Không đóng gói Claude Code và không tự tải; chưa có Claude Code thì hiện trang hướng dẫn cài bằng trình cài chính thức. Revit đang mở thì hỏi khách đóng, không tự đóng.
- Gỡ cài đặt và cài đè chỉ đụng file của add-in; **không** xoá skill `You` / `Admin`, cài đặt, nhật ký, lịch sử trò chuyện, `Documents\AIchatREVIT\Xuat`.
- Có trang báo dữ liệu kèm ô "Tôi đồng ý" (quản lý thiết bị) và báo gỡ cài đặt.
- Chỗ ký số đã chuẩn bị (`installer/sign.ps1`, `docs/nang-cap/ky-so.md`); chưa có chứng thư thì không ký.

---

## 3. Cấu trúc dự án (ngắn)

```
src/AIchatREVIT.Addin/       điểm vào add-in, ribbon, đăng ký khung chat, đọc theme Revit (build theo đời Revit)
src/AIchatREVIT.Chat/        giao diện WPF của khung chat
src/AIchatREVIT.Chat.Core/   view model, markdown, file theme duy nhất, chữ giao diện, lịch sử, đọc bảng (không WPF)
src/AIchatREVIT.Agent/       chạy claude.exe ẩn, đọc luồng JSON, đăng nhập / đăng xuất, tài khoản, kiểm tra hệ thống
src/AIchatREVIT.Json/        đọc / ghi JSON tự viết (không thư viện ngoài)
src/AIchatREVIT.Mcp/         MCP server HTTP nhúng, 127.0.0.1, mã Bearer mỗi phiên
src/AIchatREVIT.Tools.Core/  lõi 48 lệnh Revit: schema, kiểm tham số, hình học, cổng an toàn, nhật ký (không Revit)
src/AIchatREVIT.Tools/       phần gọi Revit API (build theo đời Revit)
src/AIchatREVIT.Skills/      Skill vẽ: ba nhãn, nhập / xuất, Markdown <-> .docx, PDF
src/AIchatREVIT.Device/      quản lý thiết bị phía add-in
server/apps-script/          máy chủ quản lý thiết bị (Google Apps Script) và test Node
installer/                   bộ cài Inno Setup, trang hướng dẫn, kiểm file cấm, ký số
tests/                       test không cần Revit, Claude giả, ảnh giao diện, thử PDF, thử cổng
docs/                        kế hoạch, bàn giao từng bước, checklist thử tay, quản lý thiết bị
```

Một bộ mã, ba nền build, bốn đời Revit: Revit 2024 (.NET Framework 4.8), 2025 và 2026 (.NET 8), 2027 (.NET 10). Bảng đời Revit sang nền build nằm một chỗ: `build/Revit.props`. Chi tiết: `docs/tong-quan.md`.

---

## 4. Cách cài và dùng (khách)

**Yêu cầu:** Windows 10 trở lên 64-bit; Revit 2024, 2025, 2026 hoặc 2027; **tài khoản Claude trả phí** (Pro, Max hoặc Ultra; gói Free không dùng được Claude Code). Khớp `installer/HuongDan.txt`.

1. Chạy `AIchatREVIT-Setup-<phiên bản>.exe`. Vì chưa ký số nên Windows SmartScreen sẽ cảnh báo, bấm qua được ("More info" rồi "Run anyway"). Chọn các đời Revit (đời tìm thấy đã tích sẵn). Cài im lặng: `/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /REVIT=2024,2025`.
2. Mở Revit. Nếu Revit hỏi có nạp add-in AIchatREVIT không, chọn **Always Load**.
3. Trên ribbon mở tab **AIchatREVIT**, bấm **Chat**. Lần đầu: đọc màn hình giới thiệu, bấm "Tôi đã hiểu và đồng ý".
4. Lần đầu dùng: bấm **Đăng nhập** trong khung chat, đăng nhập bằng tài khoản Claude trả phí (một lần trên máy). Chưa có Claude Code thì nút Đăng nhập tự cài giúp; nếu lỗi, mở PowerShell và dán `irm https://claude.ai/install.ps1 | iex` (trình cài chính thức của Anthropic), rồi bấm Kiểm lại.
5. Gõ yêu cầu vào ô dưới cùng, ví dụ "Vẽ lưới trục 5 x 4, bước 6 m", rồi Gửi. Mỗi thay đổi hoàn tác được bằng Ctrl+Z. Gõ `/` để gọi skill; mục **Skill vẽ** để thêm hoặc tạo skill.
6. Gỡ: Settings > Apps > Installed apps > AIchatREVIT > Uninstall. Gỡ không xoá Claude Code, skill của khách, cài đặt, nhật ký, lịch sử.

Hướng dẫn này cũng nằm trong bộ cài tại `%LocalAppData%\Programs\AIchatREVIT\HuongDan.txt`.

---

## 5. Kết quả test từng bước và cuối cùng

Số test là số test .NET của máy cloud (net10.0) ở commit mã cuối của bước; CI Windows chạy ba nền cùng số đó (ghi chú nếu khác). "Xanh" kèm lần chạy là lần chạy CI cuối. Số liệu lấy từ `docs/ban-giao/chuoi-cloud.md`, `docs/nang-cap/bao-cao.md`, `docs/nang-cap-2/bao-cao.md`, `docs/ban-giao/ux-bao-cao.md`, `docs/ban-giao/test-toan-bo.md` và các bàn giao riêng.

### 5.1. Chuỗi giai đoạn 0 đến 7 và quản lý thiết bị

| Bước | Nhánh | Commit mã cuối | CI (run) | Test |
| --- | --- | --- | --- | --- |
| GĐ0 nền móng, test | `rvt/gd0-nen-mong`, `rvt/gd0-test` | `a1b538e`; test `5813fd2` | xem `gd0-test.md` | 15; 24 |
| Đổi tên thành AIchatREVIT | `rvt/doi-ten` | `a37afe1` | xanh `48187663408` (net48 138/141 trượt 3 test đã biết) | 141 |
| GĐ1 khung chat, test | `rvt/gd1-khung-chat`, `rvt/gd1-test` | `c8d6296`; test `3bca816` | xanh `48191117464` | 134; 152 |
| GĐ2 nối Claude Code, test | `rvt/gd2-claude-code`, `rvt/gd2-test` | `efde4aa`; test `2951fc3` | xanh `48200617670`; `48206909385` | 369; 428 |
| GĐ3 MCP và lệnh, test | `rvt/gd3-mcp`, `rvt/gd3-test` | `554b7f0`; test `496cfd3` | xanh `48216333018`; `48237172548` | 549; 620 |
| GĐ4 an toàn, test | `rvt/gd4-an-toan`, `rvt/gd4-test` | `15e2c58`; test `298dd9a` | xanh `48243058500`; `48253614891` | 692; 754 |
| GĐ5 Skill vẽ, test | `rvt/gd5-skill-ve`, `rvt/gd5-test` | `e86edb4`; test `b9508b1` | xanh `48246703547`; `48253318487` | 749; 843 (net48 841) |
| GĐ6 bộ cài, test | `rvt/gd6-bo-cai`, `rvt/gd6-test` | `afb15aa`; test `49895cf` | xanh `48214249929`; `48225540719` | 443; 444 |
| Gộp GĐ4, 5, 6 | `rvt/gop-gd4-gd5-gd6` | `45d0043` | xanh `48266789627` | 1025 (net48 1023) |
| GĐ7 nghiệm thu, test | `rvt/gd7-kiem-thu`, `rvt/gd7-test` | `ad97f94`; test `293c03a` | xanh `48273538502`; `48277883435` | 1054; 1062 |
| Ảnh giao diện | `rvt/anh-giao-dien` | `2a69642` | xanh `48281872849` | 32 ảnh |
| Test tổng thể lượt 1 | `rvt/test-tong` | `d5d8791` | xanh `48284364637` | 1112 |
| Quản lý thiết bị A, E (máy chủ) | `rvt/qltb-may-chu`, `rvt/qltb-may-chu-test` | `752a593` | xanh `48213611100` | 428; Node 118 |
| Quản lý thiết bị B, C, test | `rvt/qltb-muc-1`, `rvt/qltb-test` | `adba357`; test `77823d5` | xanh `48296861176`; `48326105470` | 1180; 1209; Node 122 |
| Quản lý thiết bị D (skill `Admin`), test | `rvt/qltb-skill-admin`, `rvt/qltb-skill-admin-test` | `9628777`; test `e3578c7` | xanh `48336113789`; `48345326272` | 1243; 1259; Node 139 |

### 5.2. Đợt nâng cấp 1 (N0 đến N10, 17 lệnh mới và 5 tính năng khung chat)

Chi tiết từng đợt: `docs/nang-cap/bao-cao.md` mục 3. Tóm tắt: N0 đến K1 (lượt 1), N4 đến K2 (lượt 2), N7 đến K3 (lượt 3) rồi N10 (gộp hai làn, Xem trước). Tất cả CI xanh (một số khi chạy lại, vì test chập chờn). Bước cuối **NT** (`rvt/nc-test-tong`, commit mã `b2c76f2`): **2146/2146 mỗi nền**, CI xanh `48472413306`, tìm 3 lỗi và sửa cả 3; 35 lệnh MCP, `tools/list` 60 604 / 80 000.

### 5.3. Đợt nâng cấp 2 (M0 đến M5, thêm 15 lệnh)

Chi tiết: `docs/nang-cap-2/bao-cao.md` mục 2. Tóm tắt: M0 chỗ cắm (CI `48407162850`), M1 sửa hàng loạt, M2 xuất bản, M3 cầu thang xoắn / theo nét, M4 tường kính / mái đùn / phân phòng, M5 đặt và nạp family; mỗi bước có bước test riêng, cấy lỗi 17 đến 33 lỗi mỗi bước; gộp GA, GB, khép KA, KB, gộp hai đợt MG (`rvt/m-gop-cuoi`, CI `48504269198`, 2760 test). Bước **MT** (`rvt/m-test-tong`, commit mã `c3f7d59`): **2811/2811**, CI xanh `48514483674`, cấy 46 lỗi (41 bắt ngay, 2 lỗ hổng test đã vá, 2 tương đương, 1 chỉ thử được trên Windows).

### 5.4. Đợt cải thiện UX (nhóm A đến E)

| Bước | Nhánh | Test | CI |
| --- | --- | --- | --- |
| Máy chủ (hai ô liên hệ), agent, giao diện, tiến độ, test, khép | `rvt/ux-may-chu`, `rvt/ux-agent`, `rvt/ux-giao-dien`, `rvt/ux-tien-do`, `rvt/ux-test`, `rvt/ux-khep` | 2831; 2971; 3039; 3076; 3154; 3154 (Node 146) | giao diện xanh `48525093902`; tiến độ xanh `48529630585` sau chạy lại; test xanh `48534355392` sau chạy lại; khép xanh `48538576317` (commit mã `dca255b`) |

### 5.5. Bước test toàn bộ cuối chuỗi (kết quả cuối)

Nhánh `rvt/test-toan-bo`, commit mã cuối `55194ef`, bàn giao `docs/ban-giao/test-toan-bo.md`:

| Hạng mục | Kết quả |
| --- | --- |
| Build bốn đời Revit (2024 đến 2027) | 0 cảnh báo, 0 lỗi (làm hai lần, một lần trên bản clone mới) |
| Test .NET | **3172 / 3172 mỗi nền net48, net8.0, net10.0** (trên CI Windows) |
| Test máy chủ Node | **146 / 146** |
| Ảnh giao diện | **68 ảnh**, không ảnh trắng, exit 0 |
| Bộ cài | đạt: `check-package.ps1` "95 files, none forbidden, 2 sample skills in each"; thử cài, cài đè, gỡ, cài lại, nâng cấp, tài khoản thường: 261 dòng ok; `Documents\AIchatREVIT\Xuat` còn nguyên |
| CI | lần chạy **`48548016174`** trên `55194ef`: xanh ngay lượt đầu, không chạy lại, không sửa theo CI |
| Artifact bộ cài | `AIchatREVIT-Setup-55194ef160bf5d5714c3b0637236a3de2c4910b3`, **2 301 579 byte**, chứa `AIchatREVIT-Setup-0.0.1.exe` (chưa ký số) |
| Cấy lỗi | **43 lỗi** hiệu lực: 31 bị test sẵn có bắt ngay; 2 lỗ hổng test thật (đã thêm test, giờ bắt được); 1 lỗi tương đương; 9 lỗi tài liệu / bí mật / kiểu mạng bị test mới bắt |
| Lỗi tìm được | 4 (3 mức vừa, 1 nhẹ), đều là lỗ hổng test hoặc tài liệu lệch, đã sửa; không có lỗi hành vi nặng |
| Bí mật | quét cả repo: không khoá riêng, không token, không file Autodesk, không `.rvt`, không `claude.exe` |

---

## 6. Phần chưa kiểm được

- **Revit thật** (cả bốn đời): hình học thật, hộp xác nhận, Ctrl+Z thật, Dừng một lệnh thật và rollback thật, xuất PDF / DWG / IFC / Excel thật, nạp family thật, tường kính, mái đùn, cầu thang (số bậc, chiếu nghỉ, lan can), hướng mặt cắt, làm việc nhóm (workshared), ổ đĩa ánh xạ mạng (xuất file). Add-in chưa từng được nạp vào Revit nào.
- **Claude Code thật:** đăng nhập ẩn có tự mở trình duyệt không, cài ngầm bằng PowerShell thật, chữ ký thật của `claude.exe`, danh sách model và gói tài khoản, thang phần trăm hạn mức, Claude có làm đúng lời từ chối của "Xem trước" không, nối lại phiên (`--resume`).
- **Windows có Word / không có Word:** mở skill bằng Word, tạo PDF qua máy in "Microsoft Print to PDF" chỉ đã thử trên máy CI.
- **Apps Script và Sheet thật:** máy chủ chỉ thử bằng bản giả của dịch vụ Google (`CacheService` thật, bộ kích hoạt sửa ô, ô dài 40 000 ký tự, email hạn mức).
- **Bằng mắt:** 68 ảnh giao diện trên CI chưa ai xem; bố cục bảng Cài đặt, chữ không bị cắt ở 240 px, màu giao diện tối, 150% DPI.
- **SmartScreen và Revit:** bộ cài chưa ký số nên chưa biết khách sẽ thấy cảnh báo nào; Revit hỏi "Always Load" chưa thử.
- **Test chạy thật trên net48 và net8.0 chỉ ở CI;** trên máy cloud chỉ biên dịch.
- Xuất IFC trong dự án workshared; giấy in và cỡ giấy PDF; thư viện family lớn (quét có chậm không).

---

## 7. Gom mọi con số, lời văn, quyết định chờ cậu duyệt

Theo quy tắc của dự án, mọi số khách thấy đã dùng theo **đề xuất** và để ở một chỗ dễ đổi trong mã. Cột "Ngày": ngày bàn giao ghi số đó (chuỗi chạy 09 đến 10/12/2026). Số kỹ thuật bên trong khách không thấy không cần duyệt, ghi ở bàn giao từng bước.

### 7.1. Con số khách gặp

| Số / điều gì | Ở đâu (mã hoặc bàn giao) | Đề xuất đang dùng | Ngày |
| --- | --- | --- | --- |
| **Giao diện** (phông Segoe UI, cỡ chữ 12 px, tiêu đề 15 / 13,5 / 12 px, bảng rộng tối thiểu 240 px, ô nhập 40 đến 160 px, khoảng cách, bảng màu sáng / tối khoảng 30 màu mỗi bộ) | `Chat.Core/Theming/RevitTheme.cs`; `gd1.md` | như ghi; **bảng màu là ước lượng từ ảnh Autodesk, chờ so bằng mắt** | 09/12 |
| **Claude Code**: chờ khởi động 60 giây; im lặng 120 giây thì nhắc; gom chữ 100 ms; câu hỏi tối đa 100 000 ký tự; lệnh ngắn chờ 20 giây; bản Claude Code tối thiểu 2.1.248, đã đối chiếu 2.1.340 | `ClaudeCodeLimits.cs`; `gd2.md` | như ghi | 09/12 |
| **Lệnh Revit giai đoạn 3**: chờ Revit bận 60 giây; lệnh chạy tối đa 4 phút; Claude Code chờ lệnh 5 phút; tường cao 3 000 mm; trục dư 1 500 mm; tên trục bỏ I, O; trục bắt đầu 1 và A; tầng mới có sẵn mặt bằng; trần mỗi lần gọi (50 tầng, 100 trục, 200 tường, 200 sàn điểm, 500 cột, 200 cửa, 500 phiên bản, 200 đổi thông số, 500 xoá); kết quả tối đa 40 000 ký tự; đoạn tối thiểu 10 mm; sàn tối thiểu 0,01 m²; toạ độ tối đa 1 000 km | `ToolLimits.cs`; `gd3.md` | như ghi | 09/12 |
| **An toàn**: ngưỡng hỏi lại **50 phần tử** (cộng dồn trong một lượt chat); nhật ký 1 MiB mỗi file, giữ 10 file, tham số 2 000 ký tự, câu lỗi 500 ký tự | `SafetyLimits` trong `ToolLimits.cs`; `gd4.md` | như ghi | 09/12 |
| **Skill vẽ**: 50 skill `You`, 50 skill `Default`, 20 skill `Admin`; nội dung 40 000 ký tự; mô tả 1 024; tên 64; file `.md` 512 KB; `.zip` 5 MB (200 mục, 20 MB giải nén); `.docx` 5 MB (1 000 mục, 20 MB giải nén); Word chờ yên 2 giây; giữ 1 bản trước; tạo PDF tối đa 60 giây; 8 gợi ý khi gõ `/`; PDF khổ A4 lề 2 cm | `SkillLimits.cs`; `gd5.md` | như ghi | 09/12 |
| **Bộ cài**: phiên bản `0.0.1` (đề xuất đổi `0.1.0` khi phát hành); Windows 10 trở lên 64-bit | `Directory.Build.props`, `installer/AIchatREVIT.iss`; `gd6.md` | như ghi | 09/12 |
| **Quản lý thiết bị** (24 số đã duyệt 09/12 "làm theo đề xuất"): hỏi lần đầu sau 5 đến 60 giây; chu kỳ 60 phút; hỏi lại khi Gửi nếu quá 15 phút; Kiểm tra lại 1 lần mỗi phút; dùng được 7 ngày khi mất mạng; đồng hồ lùi 10 phút; chờ máy chủ 15 giây; báo gỡ 5 giây; tin nhắn 500 ký tự; mốc thời hạn 7 / 30 / 90 / 365 ngày hoặc vĩnh viễn; báo trước hạn; tô màu 7 / 30 ngày không dùng; email chống trùng 30 phút, 10 mỗi giờ, 40 mỗi ngày; nhật ký 5 000 dòng; mã ngoại tuyến tối đa 30 ngày | `server/apps-script/src/CauHinh.js`, `src/AIchatREVIT.Device/DeviceLimits.cs`; `qltb-may-chu.md`, `qltb-muc-1.md` | như ghi | 09/12 |
| **Quản lý thiết bị, số mới ngoài 24 số**: mốc báo trước 7, 3, 1 ngày cho thời hạn gõ tay; chừa 10 lượt trong hạn mức email Google; nhập key tối đa 10 lần mỗi máy mỗi giờ; bỏ lượt hỏi nền khi phiên Revit khác vừa hỏi 30 phút | `CauHinh.js`, `DeviceLimits.cs` | như ghi | 09/12 |
| **Skill `Admin` (phần D)**: 20 skill mỗi máy, 40 000 ký tự mỗi skill, 400 KB mỗi máy, **tên skill 64 ký tự** (spec ghi 58, theo giai đoạn 5), mô tả 1 024 | `CAU_HINH.skill`, `DeviceLimits.cs`; `qltb-skill-admin.md` | như ghi; **tên 64 và mô tả 1 024 chưa duyệt** | 09/12 |
| **Đợt nâng cấp 1, 59 số** (xoay / lật 500; lỗ mở 100, tối thiểu 50 mm; phòng 200; dầm 200; mái dốc tối đa 75°, đua tối đa 3 000 mm; thang rộng 600 đến 3 000 mm; view 20; mặt cắt xa 5 000 mm; sheet 20, tối đa 8 view; bảng thống kê 30 cột; kích thước 50, tag 500; tường hở 1 đến 100 mm; ảnh view 1 024 px, tối đa 5 ảnh mỗi lượt; CAD 500 nét; lịch sử 200 tin, 30 ngày, 2 MB, 100 file; 6 gợi ý; bảng đính kèm 500 dòng, 20 cột; Xem trước tắt mặc định, thẻ tối đa 50 dòng; v.v.) | bảng đầy đủ `docs/nang-cap/bao-cao.md` mục 5 (số 1 đến 59); `ToolLimits.Nc1.cs` đến `Nc6.cs`, `HistoryLimits.cs`, `PromptLimits.cs` | như ghi | 10/12 |
| **Đợt nâng cấp 2, 36 số cộng số thêm** (xuất: hỏi khi quá 20 mục, IFC luôn hỏi, ổ còn dưới 1 GB không xuất, tên 80 ký tự, tối đa 10 lần xuất mỗi tin, thư mục `Documents\AIchatREVIT\Xuat\<dự án>\<ngày_giờ>`; sửa hàng loạt 2 000 phần tử, 5 điều kiện, 10 thông số, đánh số 1 000, dòng lệch 1 000 mm; PDF 50 mục gộp một file, DWG 20 mục, IFC2x3, Excel 20 bảng và 20 000 dòng; thang xoắn bán kính 500 đến 10 000 mm, 360°, ngược chiều kim đồng hồ, thang theo nét 4 vế 50 điểm; tường kính 50, lưới chia 300 đến 12 000 mm, 200 đường lưới; mái 50 điểm, đùn tối đa 300 m; 200 đường phân phòng; family gắn chủ 200, thư viện 50 kết quả / 8 tầng / 50 000 file, file family 50 MB, 10 lần nạp mỗi tin) | bảng đầy đủ `docs/nang-cap-2/bao-cao.md` mục 4; `ToolLimits.M0.cs` đến `M5.cs` | như ghi | 10/12 |
| **Ngưỡng bậc sâu cầu thang theo nét (MT-a): 1,5 lần mặt bậc của loại thang** | **chưa có trong mã**, chờ cậu duyệt rồi mới làm | đề xuất 1,5 | 10/12 |
| **UX**: tên liên hệ và Zalo / số điện thoại tối đa 60 ký tự; đăng nhập ẩn chờ 5 phút, hỏi trạng thái mỗi 3 giây, hiện cửa sổ lệnh sau 60 giây; cài ngầm tối đa 10 phút; model và mức suy nghĩ mặc định "Theo Claude Code", ba mức Thấp / Vừa / Cao; bảng Cài đặt rộng 340 px, cao tối đa 480 px; tiến độ và Dừng từ lệnh 10 phần tử; gói báo lỗi lấy 256 KB cuối nhật ký, tên `AIchatREVIT-bao-loi-<ngày>-<giờ>.zip` | `ClaudeCodeLimits.cs`, `DeviceLimits`, `RevitTheme.cs`, `ToolLimits.ProgressMinElements`, `SupportBundleLimits`; `ux-bao-cao.md` mục 4 | như ghi | 10/12 |

Bước test toàn bộ cuối chuỗi, bước đổi tên, bước gộp, giai đoạn 0 và giai đoạn 7 **không thêm con số khách gặp**.

### 7.2. Lời văn chờ duyệt

| Lời văn | Ở đâu | Ngày |
| --- | --- | --- |
| Màn hình lần chạy đầu bản 2 (thêm lịch sử lưu trên máy, ảnh view chỉ gửi khi cho phép); hộp xác nhận xoá, hộp quá ngưỡng, thông báo Revit bận / chưa rõ kết quả / chạy xong muộn / MCP dừng | `FirstRunTexts.cs`, `SafetyTexts.cs`; `gd4.md`, `nc7.md` | 09 đến 10/12 |
| Mục Skill vẽ: tên nút, hộp xem, cảnh báo, khung mẫu; skill mẫu; hướng dẫn `docs/viet-skill-ve.md` | `SkillTexts.cs`, `SkillErrors.cs`; `gd5.md` | 09/12 |
| Hộp hỏi xem ảnh view (ba nút, "Tắt hẳn"); nút Lịch sử; 15 câu gợi ý mẫu; nút Làm lại câu trước, Đính kèm bảng; nút Xem trước, thẻ "Sẽ làm" | `ImageConsentTexts`, `ChatTexts.LichSu.cs`, `ChatTexts.GoiY.cs`, `ChatTexts.XemTruoc.cs`; `nang-cap/bao-cao.md` mục 6 | 10/12 |
| Hộp hỏi xuất (IFC, quá 20 mục), nút **Thư mục xuất**, tên lệnh trên dòng trạng thái, câu trong hộp hỏi lệnh ghi, tên mặt phẳng "AIchatREVIT roof n" | `nang-cap-2/bao-cao.md` mục 5 | 10/12 |
| Cài đặt, lời chào ("đúng chữ cậu dặn"), thẻ hết hạn, kiểm tra hệ thống, báo hạn mức | `ChatTexts.CaiDat.cs`, `ChatTexts.ChaoHoi.cs`, `ChatTexts.KiemTra.cs`, `AgentTexts.cs`; `ux-bao-cao.md` mục 4 | 10/12 |
| Thẻ thiết bị, trang dữ liệu và báo gỡ của bộ cài, "Admin vừa thêm skill" | `DeviceTexts.cs`, `installer/AIchatREVIT.iss`; `qltb-muc-1.md`, `qltb-skill-admin.md` | 09/12 |

### 7.3. Quyết định tự chọn

Mỗi quyết định theo hướng rẻ, an toàn, đổi lại được; lý do và cách đổi lại ở bảng "Quyết định tự chọn" trong bàn giao từng bước. Dưới đây là các quyết định khách có thể cảm nhận, in đậm chỗ nên xem trước. Số quyết định theo từng bàn giao: GĐ0 15, GĐ1 15, GĐ2 16, GĐ3 14, GĐ4 11, GĐ5 13, GĐ6 13, GĐ7 5, gộp 6, đổi tên 8, test tổng thể 11, quản lý thiết bị khoảng 55, đợt nâng cấp 1 là 197, đợt nâng cấp 2 khoảng 100, UX 31, test toàn bộ 4.

| Việc | Quyết định | Ở đâu | Ngày |
| --- | --- | --- | --- |
| Nền | Chọn đời Revit bằng `-p:RevitVersion` (2025 và 2026 cùng nền nhưng khác gói API); gói API là bản ổn định đầu tiên của mỗi đời; add-in không dùng thư viện ngoài nào | `gd0.md` | 09/12 |
| Giao diện | **Tab riêng "AIchatREVIT" (không phải tab Add-Ins)**; bảng mặc định ẩn; liên kết trong markdown hiện dạng chữ, không bấm được; bảng màu tự ước lượng | `gd1.md` | 09/12 |
| Claude Code | **Không dùng `--restricted`** (bỏ qua cài đặt user nên mất cách đăng nhập), thay bằng `--settings {"disableAllHooks":true}`; chỉ chạy `claude --version` và `--help` khi build | `gd2-test.md`, `CLAUDE.md` | 09/12 |
| Lệnh Revit | Toạ độ theo `Level.ProjectElevation`; một cầu thang mỗi lần gọi; **không tự tạo lan can cho cầu thang thẳng**; kích thước chỉ trên mặt bằng; lệnh ghi bị Dừng khi còn xếp hàng vẫn chạy khi tới lượt | `gd3-test.md`, `nc2.md`, `nc4.md`, `ux-bao-cao.md` | 09 đến 10/12 |
| An toàn | Cổng không có chế độ bỏ qua; lỗi khi đọc nối đầu tường thì coi như đã nối (báo nhầm tệ hơn bỏ sót); Xem trước chặn cả lệnh xuất; Dừng = rollback nguyên lệnh | `gd4.md`, `nc5.md`, `nc10.md`, `ux-bao-cao.md` | 09 đến 10/12 |
| Skill | Word đọc phần chữ thôi (không macro, không liên kết, tắt DTD); PDF in qua "Microsoft Print to PDF"; **skill `Admin` đổi nội dung thì khách phải xem lại trước khi bật lại**; skill Ẩn vẫn tính vào 20 skill / 400 KB; máy không Active thì không nạp skill `Admin` | `gd5.md`, `qltb-skill-admin.md` | 09/12 |
| Quản lý thiết bị | **17 điểm Đ1 đến Đ17 theo đề xuất** (trừ Đ4 làm sau chuỗi): máy chủ riêng cho AIchatREVIT, một máy là một máy tính, có key, máy bị khoá giữa lượt thì cho lượt đang chạy xong, máy mới chưa đặt hạn dùng vĩnh viễn, Đăng xuất Claude vẫn bấm được khi bị khoá, chưa có repo phát hành thì không hiện nút Tải về; danh sách skill trong phong bì ký, nội dung tải qua `goiSkill` | `docs/quan-ly-thiet-bi/ke-hoach.md` mục 7, `qltb-*.md` | 09/12 |
| Xuất bản | File xuất ở Documents, tên không dấu; Excel do add-in tự viết (không thêm thư viện); PDF gộp một file; IFC2x3 mặc định; Documents trên ổ mạng thì từ chối xuất; không đọc được dung lượng ổ thì vẫn cho xuất; nhóm `family` của lệnh tìm / liệt kê bỏ tấm kính và đố của tường kính | `m0.md`, `m2.md`, `m-test-tong.md` | 10/12 |
| Lịch sử, bảng | Lịch sử hết hạn 30 ngày từ lần mở cuối; CSV chỉ nhận UTF-8 / UTF-16; `.xlsx` chỉ đọc trang đầu | `nc7.md`, `nc8.md` | 10/12 |
| Ký số | Script ký riêng `installer/sign.ps1` (mật khẩu không lộ trong log); chưa làm ký qua dịch vụ trên mây | `nc9.md` | 10/12 |
| UX | **Chỉ nhắc, không chặn Gửi khi đọc được gói Free**; tài khoản Team / Enterprise / API key dùng như trước, không luật riêng; danh sách model dự phòng cố định; nút Cài đặt bằng chữ, chưa có biểu tượng; gói báo lỗi bỏ hẳn tham số lệnh (không chỉ che) | `ux-bao-cao.md` mục 5 | 10/12 |
| Test toàn bộ | Vá lỗ hổng test bằng test mới, không đổi mã `src/`; không sửa `check-package.ps1` (lỗi nhẹ) | `test-toan-bo.md` | 10/12 |

**Cậu đã chốt:** 10/12/2026, Đăng xuất = xoá đăng nhập trên máy và mở trang Claude hướng dẫn đăng xuất trên trình duyệt; giữ Đăng xuất khi hết hạn.

---

## 8. Câu hỏi chờ cậu quyết

Cậu chỉ cần trả lời nếu muốn đổi: các điểm Đ1 đến Đ17 của quản lý thiết bị và Đ1 đến Đ14 của hai đợt nâng cấp đã làm theo đề xuất.

**Về chính sách và phát hành**
1. **Dùng riêng hay phát hành cho người khác?** Luồng chính đang hiểu là phát hành (vì có yêu cầu gói tài khoản); cậu chưa xác nhận rõ.
2. **Tài khoản Team, Enterprise và API key (trả theo lượng dùng):** hiện dùng như trước, chỉ hiện tên gói hoặc "API (Console)", không luật riêng. Cho dùng hay chặn?
3. **Gói Free:** hiện chỉ nhắc, không chặn nút Gửi (đọc sai gói thì chặn oan người trả phí). Giữ vậy hay chặn hẳn khi đọc được gói Free?
4. **Chính sách của Anthropic với sản phẩm chạy Claude Code:** có chặn đăng nhập bằng API key không; đồng ý Điều khoản thương mại và hỏi Anthropic trước khi phát hành rộng (xem `docs/ke-hoach-trien-khai.md` mục 2.2).
5. **Tên khi phát hành công khai:** tên AIchatREVIT còn chữ "REVIT" là nhãn hiệu của Autodesk; xem lại trước khi phát hành.
6. **Đăng xuất:** đã chốt 10/12 (xem mục 7.3).
7. **Revit 2025 và 2026 có thể chuyển sang .NET 10** qua bản cập nhật của Autodesk: thử lại hai đời này khi chúng cập nhật.
8. **Máy Windows của cậu đang cài những đời Revit nào?** (để biết thử tay được nền nào).

**Về tính năng và số liệu**
9. **Documents của cậu có đồng bộ OneDrive không?** Nếu có, file xuất cũng lên mây; nếu không muốn thì đổi chỗ xuất (Đ2).
10. **Số 22, nhiều cầu thang một lệnh:** giữ "mỗi lệnh một cầu thang" (nhiều thang thì nhiều bước Ctrl+Z) hay muốn một lệnh nhiều thang một Ctrl+Z (phải nới test cũ, làm ở bước riêng)? Cầu thang thẳng cũng hỏi: có làm thêm lan can không?
11. **Số MT-a (nhắc khi mặt bậc cầu thang theo nét sâu hơn 1,5 lần):** duyệt, đổi số, hay không làm?
12. **Có giữ việc nạp family từ thư viện Revit trên máy** (Đ9)? Nếu không, bỏ hai lệnh thư viện.
13. **Lời văn hộp hỏi xuất và tên nút "Thư mục xuất":** giữ hay đổi?
14. **Xuất khi tài liệu chỉ đọc:** hiện bị từ chối như lệnh ghi. Muốn cho xuất không?
15. **Kích thước trên mặt cắt:** hiện chỉ ghi được trên mặt bằng; có cần không (làm sau khi thử trên Revit thật)?
16. **Ảnh view:** đã tích "Tắt hẳn" thì muốn bật lại phải xoá một file trong thư mục cài đặt; có cần nút bật lại trong khung chat không?
17. **"Làm lại câu trước":** nút ở hàng nút trên ô nhập (kế hoạch tả cạnh câu trả lời). Chỗ này ổn không?
18. **File CSV** lưu bảng mã cũ (không UTF-8): add-in báo khách lưu lại "CSV UTF-8" thay vì đoán. Giữ vậy?
19. **Skill:** danh sách skill mẫu, giới hạn số skill và độ dài skill, có làm skill đi kèm từng file dự án không (đề xuất chưa làm).

**Về quản lý thiết bị**
20. **`goiSkill` chỉ cần mã máy và nonce**, không đòi chữ ký của máy: ai biết mã máy của một máy đang Active thì tải được nội dung skill `Admin` của máy đó. Nếu cậu coi nội dung skill là bí mật thì cần bàn (ví dụ ký yêu cầu bằng khoá riêng của máy) ở bản sau. Giữ hay đổi?
21. **Tên skill `Admin` dài tối đa 64 ký tự** (spec ghi 58): duyệt 64?
22. **Skill `Admin` đổi nội dung thì khách phải xem lại trước khi bật** (chặt hơn ý ban đầu của Đ9 là "đã bật thì bản sửa áp dụng ngay"): giữ hay nới?
23. **Dùng riêng hay bán theo thời hạn:** hỏi Anthropic trước khi bán theo thời hạn (Đ14); hỏi người hiểu luật về dữ liệu cá nhân trước khi phát hành rộng (Đ7).

---

## 9. Checklist thử tay trên Windows có Revit (tóm tắt)

Dùng dự án mới tạo từ template mặc định, không dùng file thật của khách. Thử ít nhất một đời mỗi nền: Revit 2024; 2025 hoặc 2026; 2027. Bộ cài có chép sẵn `HUONG-DAN-THU-*.md` vào `out/`. Gửi lại luồng chính: đời Revit đã thử, bước nào khác mô tả (kèm ảnh màn hình), câu Claude trả lời khi lệnh báo lỗi.

| Việc | File | Nội dung chính |
| --- | --- | --- |
| Tổng thể cả bản | [`docs/checklist-gd7.md`](checklist-gd7.md) | 8 kịch bản nghiệm thu (tầng, lưới 5 x 4, tường bao, sàn, cột, cửa, xoá cột: Không thì không đổi, Có thì xoá, Ctrl+Z trả lại), bước 6b cho ba lệnh dời / sao chép / liệt kê |
| Cài đặt, đăng nhập, UX | [`docs/checklist-cai-dat.md`](checklist-cai-dat.md) | A: máy chưa có Claude Code; B: gói Free / Pro, đăng xuất; C: model; D: lời chào; E: hết hạn; F: lịch sử, sáng / tối; G: kiểm tra hệ thống, gói báo lỗi; H: hạn mức; I: tiến độ và Dừng (khoảng 65 phút) |
| Bộ cài | [`docs/checklist-gd6.md`](checklist-gd6.md) | cài, cài đè, gỡ, SmartScreen; giữ dữ liệu khách |
| Từng giai đoạn | [`checklist-gd1.md`](checklist-gd1.md) đến [`gd5.md`](checklist-gd5.md) | khung chat, đăng nhập Claude, 13 lệnh đầu, an toàn (hỏi 50 phần tử, nhật ký), Skill vẽ |
| Quản lý thiết bị | [`docs/checklist-qltb.md`](checklist-qltb.md) | thẻ kích hoạt, khoá, key, skill `Admin` (cần web app đã nối) |
| Đợt nâng cấp 1 | [`checklist-nc0.md`](checklist-nc0.md) đến [`nc10.md`](checklist-nc10.md) | xoay / lật / lỗ mở / phòng; dầm / mái / **cầu thang cần xem kỹ nhất**; view / sheet (xem hướng mặt cắt); kích thước / tag; kiểm lỗi; ảnh view và CAD (cần một file DWG mẫu tự vẽ); lịch sử; gợi ý và bảng; ký số; Xem trước |
| Đợt nâng cấp 2 | [`checklist-m0.md`](checklist-m0.md) đến [`m5.md`](checklist-m5.md) | thư mục xuất; sửa hàng loạt; xuất PDF / DWG / IFC / Excel; thang xoắn / theo nét; tường kính (hướng đường lưới), mái đùn (phía đùn ra); đặt và nạp family |

Rủi ro chính Revit giả không bắt được (nên xem kỹ): cầu thang, hướng đường lưới tường kính, phía mái đùn, hướng mặt cắt, tham chiếu tim tường khi ghi kích thước, Revit có đòi quyền tường chủ khi làm việc nhóm không, xuất IFC trong dự án workshared, nạp family bản mới hơn đời Revit.

---

## 10. Việc chỉ chủ dự án làm được

1. **Thử tay trên Windows có Revit thật** theo mục 9; thử với Claude Code thật đã đăng nhập; thử một máy có Word và một máy không có Word.
2. **Tải artifact bộ cài** `AIchatREVIT-Setup-55194ef160bf5d5714c3b0637236a3de2c4910b3` ở trang Actions (lần chạy `48548016174`) và cài thử; xem 68 ảnh giao diện trong artifact `AIchatREVIT-ui-55194ef…`.
3. **Dựng máy chủ quản lý thiết bị** theo [`docs/quan-ly-thiet-bi/huong-dan-chu-du-an.md`](quan-ly-thiet-bi/huong-dan-chu-du-an.md): tài khoản Google, tạo Sheet "AIchatREVIT — Quản lý thiết bị", dán `server/apps-script/mot-file/MayChu.js`, sinh khoá RSA và dán khoá riêng vào Script Properties (chỉ cậu giữ, không vào repo hay chat), triển khai web app (khi cập nhật chọn **Phiên bản mới**, không chọn "Triển khai mới", để giữ link).
4. **Điền `DeviceServerSettings.cs`** link web app và khoá công khai, rồi build lại; điền trên Sheet hai ô **Tên liên hệ**, **Zalo / số điện thoại** (tối đa 60 ký tự mỗi ô) và ô **Bản mới nhất** dạng `x.y.z`.
5. **Chứng thư ký số:** chọn loại (thường OV, EV hay dịch vụ ký trên mây), mua, xác minh danh tính, đưa vào secret của repo (`docs/nang-cap/ky-so.md`). Đổi `<Version>` từ `0.0.1` sang `0.1.0` khi phát hành bản v0.1.
6. **Repo phát hành** (sau khi chốt tên) và token GitHub nếu muốn hiện nút Tải về bản mới.
7. **Hỏi Anthropic** về chính sách sản phẩm chạy Claude Code và bán theo thời hạn; **hỏi người hiểu luật** về dữ liệu cá nhân (tên tài khoản Windows, mã máy) trước khi phát hành rộng.
8. **Đổi tên repo** trên GitHub (tên repo còn mang tên cũ, trước khi đổi sang AIchatREVIT) trong Settings của repo.
9. **Duyệt** các bảng ở mục 7 và trả lời mục 8.
10. **Việc luôn phải hỏi, chuỗi không tự làm:** gộp hay đẩy `main`, tạo PR, tag, phát hành, đổi repo sang công khai.
11. Cài thư viện family chuẩn của Revit nếu muốn thử nạp; chuẩn bị một file DWG mẫu tự vẽ để thử đọc CAD.

---

## 11. Lỗi nhẹ còn lại và việc còn lại

**Lỗi nhẹ còn lại (không có lỗi nặng hay vừa):**
1. `installer/check-package.ps1` không bắt `.env`, `.jar`, `.dll.config`, `.dwg` nếu lỡ lọt vào thư mục đóng gói (bản build do `build.ps1` xuất không bao giờ có các file này; thêm vào danh sách của script nếu muốn chặt hơn).
2. Lệnh bị bấm **Dừng** khi còn xếp hàng chờ Revit vẫn chạy khi tới lượt (hành vi cũ, đã ghi ở đợt UX).
3. Sáu cảnh báo xUnit1031 / xUnit2029 trong code test (`UxAgentTests.cs`, `UxAccountTests.cs`), chỉ hiện khi build test, không ảnh hưởng add-in (0 cảnh báo).
4. `checklist-gd0.md` không chép vào `out/` (cố ý, checklist giai đoạn 1 thay nó).
5. "Làm lại câu trước" ngay sau "Lưu cách vẽ vừa rồi" điền câu ngắn đang hiện trong khung chat (không hại, không tự gửi).
6. `goiSkill` chỉ cần mã máy (mục 8, câu 20); hai test MCP từng chập chờn trên CI Windows đã sửa gốc (xem `ux-bao-cao.md` mục 9), theo dõi tiếp.

**Việc còn lại:**
- Thêm lời nhắc "bậc sâu" cho cầu thang theo nét **sau khi cậu duyệt số 1,5** (MT-a).
- Sửa theo kết quả thử tay trên Revit thật (vòng sửa khi cậu gửi lỗi).
- Quản lý thiết bị: nối máy chủ thật và thử cả đường đi (kích hoạt, khoá, hết hạn, skill `Admin`).
- Bản sau (chưa làm, đã ghi): kích thước trên mặt cắt, nút bật lại ảnh view, nhiều cầu thang một lệnh, ký số qua dịch vụ trên mây, skill đi kèm từng file dự án.
- Gộp `main` và phát hành: chờ cậu đồng ý.
