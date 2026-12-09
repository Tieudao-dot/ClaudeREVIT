# Kế hoạch triển khai AIchatREVIT (bản rà soát 08/12/2026)

Tài liệu này rà lại kế hoạch phát triển gốc (<https://claude.ai/artifact/WTZur2iA1WtvLDUrLkV8wh>) theo ba nguồn: các
điểm chủ dự án chốt ngày 08/12/2026, quy tắc làm việc trong `CLAUDE.md`, và tài liệu chính thức của Anthropic,
Autodesk đọc ngày 08/12/2026. Chỗ nào tớ chưa kiểm được thì ghi rõ "chưa kiểm".

## 1. Tóm tắt

- Hướng đi của kế hoạch gốc vẫn đúng: add-in trong Revit, khung chat, Claude Code chạy nền, MCP server nhúng, bộ cài
  một file.
- Có 8 chỗ kế hoạch gốc sai hoặc đã cũ, phải sửa trước khi viết mã (mục 2.1). Nặng nhất: Revit 2027 chạy trên .NET 10
  chứ không phải .NET 8, nên bộ cài phải chứa **ba** bản add-in thay vì hai.
- Chính sách của Anthropic cho phép cách đăng nhập kế hoạch chọn, kèm điều kiện. Một điều kiện đụng tới yêu cầu "chỉ
  tài khoản trả phí" và tên cũ "ClaudeREVIT" (mục 2.2; cậu đã đổi tên thành AIchatREVIT ngày 09/12/2026).
- Triển khai thành 8 giai đoạn (0 đến 7) rồi một lượt test tổng thể và sửa. Mỗi giai đoạn một thread, có sub-thread
  test riêng (mục 3 và 4).
- Bổ sung 08/12/2026 theo lời cậu (mục 2.5): tính năng thêm / tạo **Skill vẽ** (giai đoạn 5, mới) và khung chat **theo
  kiểu giao diện của Revit** (giai đoạn 1). Bộ cài lùi thành giai đoạn 6, kiểm thử nghiệm thu thành giai đoạn 7.
- Hỗ trợ Revit 2024 đến 2027 (chốt 08/12/2026); cậu có máy Windows cài Revit để thử tay.
- Có 12 việc cần cậu quyết hoặc chuẩn bị (mục 5). Trong 5 việc phải có trước giai đoạn 0, đã chốt 4 và repo đã
  chuyển riêng tư; bước đăng nhập `gh` bằng `Tieudao-dot` cậu chọn tạm bỏ qua (08/12/2026), nên kết quả
  build trên GitHub do cậu xem ở trang Actions rồi báo lại.

## 2. Kết quả rà soát kế hoạch gốc

### 2.1. Chỗ sai hoặc đã cũ

| # | Kế hoạch gốc ghi | Thực tế kiểm 08/12/2026 | Sửa thành |
| --- | --- | --- | --- |
| 1 | Revit 2025 đến 2027 chạy trên .NET 8 | Revit 2027 chạy trên .NET 10 (trang trợ giúp Autodesk). Theo kết quả tìm kiếm, Autodesk còn đang chuyển Revit 2025 và 2026 sang .NET 10 qua bản cập nhật; tớ chưa đọc toàn văn | Ba bản build: .NET Framework 4.8 (Revit 2024), .NET 8 (2025, 2026), .NET 10 (2027). Phải thử lại 2025 / 2026 sau khi chúng cập nhật |
| 2 | `claude -p` tính vào một khoản "tín dụng Agent SDK" riêng mỗi tháng | Bài hỗ trợ kế hoạch dẫn nay ghi thay đổi đó đã tạm dừng: `claude -p` đăng nhập bằng gói vẫn trừ vào hạn mức của gói | Bỏ ý "tín dụng riêng". Khung chat báo rõ khi hết hạn mức gói |
| 3 | Thử thư viện MCP chính thức cho C# trước; tự viết là dự phòng | Phần server HTTP của thư viện nằm trong gói dành cho ASP.NET Core. Tớ suy ra nó không dùng được trên .NET Framework 4.8; chưa thử thật | Tự viết MCP server tối giản là đường chính: một bộ mã cho cả ba nền, không thêm thư viện vào Revit |
| 4 | Kiểm tra đăng nhập bằng `claude auth status` | Lệnh có thật, mã thoát 0 / 1 đúng. Tài liệu chỉ ghi trường `authMethod` (tài khoản Claude, API key…), **không có trường nào ghi tên gói** | Add-in biết "đăng nhập bằng tài khoản Claude hay API key", không đọc được "Pro / Max / Ultra" theo cách có tài liệu. Xem 2.2 |
| 5 | Phạm vi ghi "khoảng 12 lệnh" | Bảng lệnh, sơ đồ và lộ trình đều là 13 | 13 lệnh: 4 đọc, 9 ghi |
| 6 | Máy phát triển có Visual Studio 2022 và Revit | Máy của chủ dự án là Mac; mã do các thread viết | Thêm giai đoạn 0; build và test tự động trên CI Windows; thử trên Revit thật do cậu làm theo checklist |
| 7 | `--resume` giữ ngữ cảnh giữa các tin nhắn | Đúng. Nhưng lời dặn hệ thống (file `revit-rules.md`) được ghi lại ở tin đầu và dùng lại suốt cuộc trò chuyện | Sửa `revit-rules.md` chỉ có hiệu lực ở cuộc trò chuyện mới, hoặc phải dùng cờ `--system-prompt-snapshot off`. Giai đoạn 2 chọn một cách |
| 8 | Không dùng `--bare` | Đúng. Tài liệu còn ghi `--bare` **sẽ thành mặc định** cho `-p` ở một bản tương lai; chế độ đó không dùng đăng nhập bằng gói | Rủi ro mới: một bản cập nhật Claude Code có thể làm khung chat hết đăng nhập được. Giai đoạn 2 ghi phiên bản đã thử, kiểm phiên bản lúc khởi động, và tìm cách tắt chế độ đó |

Các cờ còn lại trong lệnh `claude -p` của kế hoạch gốc đều có trong tài liệu hiện hành. Hai chi tiết cần thử thật ở giai
đoạn 2: mẫu `mcp__aichatrevit__*` trong `--allowedTools` (tài liệu chỉ ghi một phần), và chỗ lấy `session_id` (tài liệu
không ghi rõ nó nằm trong sự kiện mở đầu).

### 2.2. Chính sách của Anthropic và quyết định về tài khoản

Trang "Legal and compliance" của Claude Code, đọc 08/12/2026, ghi:

- **Cấm:** bên thứ ba đưa màn hình đăng nhập Claude.ai vào ứng dụng của mình; thu thập, lưu hay đứng giữa thông tin
  đăng nhập của người dùng.
- **Cho phép:** người dùng cuối tự đăng nhập vào bản Claude Code nguyên gốc bằng gói của chính họ, kể cả khi một sản
  phẩm khác chạy Claude Code.
- **Điều kiện khi sản phẩm của mình chạy Claude Code:**
  - đồng ý Điều khoản thương mại (Commercial Terms) của Anthropic;
  - không sửa Claude Code;
  - không bỏ, tắt hay hạn chế phương thức đăng nhập nào Claude Code có sẵn, kể cả đăng nhập bằng API key của người dùng;
  - không trả tiền hộ, không bán lại; mỗi người tự đăng nhập và tự trả.
- **Tên và logo:** không dùng tên hay logo của Claude Code, Anthropic trong tên sản phẩm; được ghi câu mô tả kiểu "sản
  phẩm này chạy Claude Code".
- **Hỏi thêm:** trang chỉ tới bộ phận bán hàng của Anthropic.

Hệ quả cho AIchatREVIT:

- Cách kế hoạch chọn (nút Đăng nhập chỉ gọi lệnh đăng nhập của chính Claude Code, add-in không giữ gì) khớp với phần
  được phép.
- **Yêu cầu "chỉ tài khoản trả phí":** theo trang giá, gói Free không dùng được Claude Code, còn Pro, Max, Ultra, Team,
  Enterprise thì dùng được. Tức yêu cầu này tự đạt mà add-in không phải chặn ai. Nếu add-in chủ động chặn người đăng
  nhập bằng API key thì có thể bị coi là "hạn chế phương thức đăng nhập". **Tớ đề xuất không chặn;** cậu quyết.
- **Tên.** Tên cũ "ClaudeREVIT" có chữ "Claude". Cậu đã đổi thành **AIchatREVIT** ngày 09/12/2026. Tên mới vẫn có chữ
  "REVIT" là nhãn hiệu của Autodesk: xem lại trước khi phát hành công khai.
- Trang không nêu đích danh trường hợp "add-in chạy `claude -p`". Việc nó thuộc mục "sản phẩm chạy Claude Code" là suy
  luận của tớ. Trước khi phát hành rộng nên hỏi Anthropic.

### 2.3. Chỗ kế hoạch gốc còn thiếu

- **Đăng xuất và trạng thái tài khoản:** kế hoạch gốc chỉ có Đăng nhập. Thêm nút Đăng xuất và dòng "đang đăng nhập
  bằng…" (chốt 08/12/2026).
- **Bộ cài nhiều bản:** dò các đời Revit trên máy, tích sẵn, chép đúng bản cho từng đời (chốt 08/12/2026).
- **Thử theo từng nhóm Revit:** mỗi kịch bản nghiệm thu phải chạy trên ít nhất một đời của mỗi nền.
- **Cấu hình Claude Code riêng của người dùng:** khi add-in chạy `claude -p`, các thiết lập cá nhân của người dùng
  (file dặn dò, hook, plugin, skill) vẫn được nạp, nên Claude trong Revit có thể cư xử khác nhau giữa các máy. Có công
  tắc tắt từng phần; tớ chưa thấy cách tắt hook và plugin mà vẫn giữ đăng nhập bằng gói. Giai đoạn 2 phải thử và chọn.
- **Phiên đăng nhập riêng cho add-in:** tài liệu có biến `CLAUDE_CONFIG_DIR` để chạy nhiều tài khoản song song. Chỗ
  lưu thông tin đăng nhập trên Windows có đi theo biến này không thì chưa kiểm. Liên quan tới câu hỏi "đăng xuất chung
  hay riêng".
- **MCP server của chính Autodesk:** vẫn là bản thử, chỉ chạy trên Revit 2027.2. Không dùng, vì dự án hỗ trợ nhiều đời.

### 2.4. Chỗ giữ nguyên

Kiến trúc tổng thể; 13 lệnh; mọi chiều dài nhập bằng milimét; các giới hạn an toàn cài trong mã add-in; hộp xác nhận
trước khi xóa; 8 kịch bản nghiệm thu; bộ cài theo từng người dùng, không cần quyền admin; bộ cài không chứa Claude Code.

### 2.5. Yêu cầu bổ sung ngày 08/12/2026

Cậu dặn: "thêm tính năng cho plugin là có thể thêm / tạo Skill vẽ. về khung chat UI phải tương thích phù hợp với style
của Revit". Hai việc này không có trong kế hoạch gốc. Dưới đây là cách tớ hiểu. Phần Skill vẽ cậu đã xác nhận ngày
08/12/2026 ("Đúng rồi"); phần giao diện chờ cậu xem trên Revit thật.

**Skill vẽ** (làm ở giai đoạn 5):

- Một skill vẽ là một bài hướng dẫn có tên, viết bằng lời, dặn Claude cách vẽ một loại việc. Ví dụ skill "Nhà phố": lưới
  trục thế nào, mấy tầng, cao bao nhiêu, tường bao loại gì, theo quy ước của công ty cậu.
- Mỗi skill là một thư mục có file `SKILL.md`: tên, mô tả "dùng khi nào", rồi nội dung hướng dẫn. Đây là định dạng skill
  của Claude, nên skill viết cho AIchatREVIT chép sang nơi khác dùng được và ngược lại.
- **Thêm:** chọn một skill có sẵn (thư mục, file `.md` hoặc file nén) để đưa vào add-in.
- **Tạo:** điền mẫu ngay trong khung chat, hoặc bấm "lưu cách vẽ vừa rồi thành skill" để Claude soạn nháp cho cậu sửa.
- **Dùng:** Claude tự chọn skill hợp với yêu cầu; cậu cũng gọi đích danh được. Khung chat báo đang dùng skill nào.
- Skill chỉ là chữ. Add-in không chạy script kèm theo skill, và skill không bỏ qua được bước xác nhận hay giới hạn an
  toàn nào.
- Chưa làm ở bản này (đề xuất): skill đi kèm từng file dự án Revit, kho skill dùng chung trên mạng.

**Khung chat theo kiểu Revit** (làm ở giai đoạn 1, các giai đoạn sau giữ theo):

- Khung chat trông như một bảng có sẵn của Revit. Chuẩn so sánh: đặt cạnh bảng Properties và Project Browser mà không
  lạc kiểu (phông chữ, cỡ chữ, màu nền, viền, nút, thanh cuộn).
- Theo giao diện sáng / tối của Revit, đổi theo ngay khi cậu đổi trong Revit. Revit 2024 trở lên có giao diện tối (theo
  trí nhớ của tớ, chưa kiểm tài liệu; thread giai đoạn 1 tra và ghi nguồn).
- Neo, thả nổi, gộp tab được như các bảng khác của Revit. Nút trên ribbon dùng biểu tượng đúng cỡ và kiểu của ribbon.
- Không dùng màu thương hiệu riêng hay kiểu dáng trang web.
- Phần này thread không tự kiểm được vì máy làm việc không có Revit: thread làm theo hướng dẫn giao diện của Autodesk,
  còn đúng kiểu hay chưa thì cậu xem trên Revit thật rồi báo, thread chỉnh theo.

### 2.6. Đổi tên dự án ngày 09/12/2026

Cậu dặn 09/12/2026: "Đổi tên dự án thành AIchatREVIT". Tên cũ là ClaudeREVIT.

- Đổi ở mọi chỗ khách thấy và trong mã: tab ribbon, tiêu đề khung chat, tên solution, project, namespace, assembly,
  file `.addin`, thư mục dữ liệu trong `%AppData%` và `%LocalAppData%`, tên MCP server (`aichatrevit`), tên
  `Transaction`, tên file cài `AIchatREVIT-Setup.exe`, tên artifact CI, tài liệu.
- Giữ nguyên: chữ "Claude" và "Claude Code" khi nói về sản phẩm của Anthropic mà add-in dùng; AddInId; tên nhánh;
  lịch sử commit và các bản bàn giao đã viết.
- Tên repo trên GitHub còn là `ClaudeREVIT`. Đổi tên repo là việc của cậu (Settings của repo); đổi xong báo tớ để sửa
  link đẩy mã. Không đổi cũng không ảnh hưởng tới add-in.
- Cách làm: một bước riêng ngay sau giai đoạn 1, trước bước test giai đoạn 1, bằng một agent riêng; bước test giai
  đoạn 1 kiểm luôn việc đổi tên. Các giai đoạn sau viết thẳng theo tên mới.

## 3. Cách triển khai

Theo mục "Triển khai theo giai đoạn" của `CLAUDE.md`:

- Mỗi giai đoạn một thread triển khai riêng, model Opus 5.5 mức high, trên nhánh `rvt/gd<N>-<tên>`.
- Xong giai đoạn nào thì một sub-thread dùng agent mới (Opus 5.5 mức high) test lại giai đoạn đó trên nhánh
  `rvt/gd<N>-test`, sửa lỗi tìm được, chạy lại đủ test.
- Giai đoạn sau xuất phát từ commit cuối của bước test giai đoạn trước.
- Xong giai đoạn 7 thì một thread mới test tổng thể, ghi lỗi, sửa một lượt, chạy lại đủ test.
- Luồng chính (Fable) chỉ điều phối, hỏi cậu và báo cáo. Luồng chính mở mọi thread, kể cả thread test; thread test báo
  thẳng về luồng chính.
- Mỗi thread làm trong thư mục riêng (git worktree) cạnh thư mục repo, trên nhánh của nó.
- Quy tắc và kế hoạch đổi giữa chừng thì luồng chính sửa trên nhánh `rvt/quy-tac-lam-viec` và gộp vào nhánh của thread
  mới trước khi giao việc.
- Từ 09/12/2026 (cậu chọn "Dùng agent con"): app không cho luồng chính tự mở thread mới khi cậu vắng, nên từ bước test
  giai đoạn 0 trở đi mỗi giai đoạn và mỗi bước test chạy bằng một agent con mới của luồng chính (Opus 5.5 mức high,
  thư mục và nhánh riêng). Chữ "thread" ở các mục dưới hiểu là agent con đó.

**Chạy liền cả chuỗi (cậu dặn 08/12/2026: "triển khai hết plan đi").** Giai đoạn 0 → 7 và test tổng thể chạy nối nhau,
không dừng để hỏi:

- Con số khách sẽ gặp: dùng số đề xuất, gom vào bảng "Con số chờ chủ dự án duyệt"; cậu duyệt một lần ở báo cáo cuối.
- Điểm chưa chốt mà giai đoạn cần (mục 5, dòng 6 và 7): thread chọn cách rẻ, an toàn, đổi lại được, ghi vào "Quyết định
  tự chọn". Mặc định: không chặn cách đăng nhập nào; dùng chung phiên đăng nhập với Claude Code trên máy.
- Thử tay trên Revit và kết quả CI không chặn giai đoạn kế tiếp. Giai đoạn chưa được cậu thử thì ghi "chưa thử trên Revit
  thật"; tới khi cậu thử đạt mới coi là xong hẳn.
- Vẫn hỏi trước: merge hay đẩy `main`, phát hành, đổi repo sang công khai, chứng thư ký số, gửi gì ra ngoài.
- Thread nào dừng vì hết hạn mức token thì khi có lại hạn mức, luồng chính cho làm tiếp từ chỗ dừng. Luồng chính tự kiểm
  định kỳ; việc này chỉ chạy khi app Claude trên máy còn mở.

Ba tầng kiểm tra, vì máy Mac không chạy được Revit:

1. **Test tự động** (thread chạy): phần không dính tới Revit, gồm đọc luồng JSON của Claude Code, giao thức MCP, đổi
   đơn vị, kiểm tra tham số lệnh.
2. **CI trên Windows** (GitHub Actions): build đủ ba nền, chạy test tự động, đóng gói bộ cài. Thread chưa tự xem được
   kết quả (chốt 08/12/2026): cậu mở trang Actions của repo xem rồi báo lại. Trước đó thread build và chạy test trên
   máy Mac được tới đâu thì làm tới đó.
3. **Thử tay trên Revit thật** (cậu làm): mỗi giai đoạn có checklist `docs/checklist-gd<N>.md` ghi bấm gì, gõ gì, phải
   thấy gì. Giai đoạn chỉ được coi là xong hẳn sau khi cậu thử đạt; trong lúc chạy liền cả chuỗi, bước này không chặn
   giai đoạn kế tiếp.

Thứ tự: 0 → 1 → 2 → 3 → 4 → 5 → 6 → 7 → test tổng thể. Kế hoạch gốc cho bộ cài (nay là giai đoạn 6) chạy song song sau giai đoạn
1; theo quy tắc thì phải có cậu đồng ý, nên mặc định làm tuần tự. **Cập nhật 09/12/2026:** cậu cho chạy song song các
giai đoạn không phụ thuộc nhau. Bộ cài (6) và phần máy chủ quản lý thiết bị chạy riêng ngay; 4 và 5 chạy cùng lúc sau
3; một bước gộp trước 7. Cách chia ở mục "Chạy song song trên cloud" của `CLAUDE.md`.

**Chạy trên cloud (cậu dặn 09/12/2026):** phần còn lại của chuỗi, từ bước đổi tên tới test tổng thể và báo cáo tổng
quan, chạy trong một phiên cloud làm luồng điều phối; mỗi bước vẫn là một agent riêng, bước test vẫn là agent chưa
viết phần được test. Cách làm ở mục "Chạy chuỗi trên cloud" của `CLAUDE.md`. Tiến độ ghi ở
`docs/ban-giao/chuoi-cloud.md`; báo cáo cuối ở `docs/bao-cao-tong-quan.md`.

## 4. Các giai đoạn

### Giai đoạn 0: Nền móng

Mục tiêu: có khung dự án build được đủ ba nền trên CI, và một add-in rỗng nạp được vào Revit.

- Dựng solution theo cấu trúc trong `CLAUDE.md`: `Addin`, `Chat`, `Agent`, `Mcp`, `Tools`, `Tests`.
- Cấu hình build ba nền: .NET Framework 4.8, .NET 8, .NET 10. Phần không dính Revit build được một lần dùng chung nếu
  làm được.
- Tham chiếu Revit API theo từng đời bằng gói `Nice3point.Revit.Api.*` trên NuGet (chốt 08/12/2026): chỉ dùng lúc
  build, không để file của Revit lọt vào bản build hay bộ cài.
- CI Windows: build ba nền, chạy test, lưu bản build để tải về. Không có chế độ phát hành.
- Add-in rỗng: file `.addin` và một nút trên ribbon, để thử việc nạp trên từng nhóm Revit.
- Thử nhanh hai câu hỏi kỹ thuật và ghi kết quả vào bàn giao: nghe HTTP trên `127.0.0.1` có cần quyền admin không (trên
  cả ba nền); giao diện WPF có build được cho .NET Framework 4.8 trên CI không.
- `README.md`, `.gitignore`, `docs/tong-quan.md`.

Điều kiện xong: CI xanh trên cả ba nền; cậu chép bản build vào một đời Revit của mỗi nhóm, mở Revit thấy nút, không
báo lỗi.

Sub-thread test kiểm: build sạch từ đầu trên CI; không có file của Autodesk hay bí mật nào bị commit; cấu trúc đúng quy
tắc; kết quả hai câu hỏi kỹ thuật có bằng chứng.

### Giai đoạn 1: Khung add-in và khung chat

Mục tiêu: khung chat mở được trong Revit và lặp lại câu người dùng gõ, chưa nối Claude.

- Tab ribbon "AIchatREVIT", nút "Chat" bật tắt khung chat.
- Khung chat neo bên phải, đăng ký lúc Revit khởi động.
- Giao diện: danh sách tin nhắn, ô nhập nhiều dòng (Enter gửi, Shift+Enter xuống dòng), nút Gửi đổi thành Dừng khi
  đang chạy, dòng trạng thái.
- Hiển thị markdown cơ bản: đoạn văn, danh sách, mã.
- **Giao diện theo kiểu Revit** (bổ sung 08/12/2026, mục 2.5):
  - tra hướng dẫn giao diện cho add-in của Autodesk và API đọc giao diện sáng / tối của Revit trên cả bốn đời hỗ trợ;
    ghi nguồn vào bàn giao;
  - hai bộ màu sáng và tối, tự chọn theo Revit lúc mở và đổi ngay khi người dùng đổi giao diện trong Revit;
  - phông chữ, cỡ chữ, khoảng cách, kiểu nút, ô nhập, thanh cuộn làm theo các bảng có sẵn của Revit; không màu thương
    hiệu riêng;
  - màu, phông, cỡ chữ gom về một file theme để chỉnh nhanh sau khi cậu xem trên Revit thật;
  - khung chat neo, thả nổi, gộp tab được như bảng của Revit; chữ không vỡ khi Windows phóng to 125%, 150%, 200%;
  - nút trên ribbon có biểu tượng cỡ lớn và cỡ nhỏ đúng kiểu ribbon của Revit;
  - chừa sẵn chỗ trong khung chat cho mục "Skill vẽ" của giai đoạn 5.

Điều kiện xong: trên mỗi nhóm Revit, bấm nút thì khung chat hiện; gõ một câu thấy câu đó hiện lại; đóng mở Revit không
báo lỗi. Đặt cạnh bảng Properties ở cả giao diện sáng và tối, cậu xem và đồng ý là khung chat không lạc kiểu; đổi sáng /
tối trong Revit thì khung chat đổi theo ngay.

Sub-thread test kiểm: view model có test tự động; khung chat không tham chiếu thứ chỉ có ở một nền; đóng mở nhiều lần
không rò tài nguyên; không còn màu hay cỡ chữ viết cứng ngoài file theme; việc chọn bộ màu theo giao diện Revit có test
tự động; nguồn tra cứu về giao diện có ghi trong bàn giao.

### Giai đoạn 2: Kết nối Claude Code, đăng nhập và đăng xuất

Mục tiêu: chat được với Claude trong Revit, chữ hiện dần, nhớ ngữ cảnh, đăng nhập và đăng xuất được.

- Tìm `claude.exe` trên máy; không thấy thì khung chat báo và hướng dẫn cài.
- Chạy `claude -p` ẩn cửa sổ cho mỗi tin nhắn với các cờ trong `CLAUDE.md`; đọc từng dòng JSON, đẩy về giao diện.
- Xử lý các loại sự kiện: mở đầu (lấy mã phiên, kiểm MCP server đã nối), chữ hiện dần, Claude gọi lệnh, kết thúc lượt
  (lấy chi phí), đang thử lại. Bỏ qua loại không nhận ra.
- Nút Dừng: kết thúc cả cây tiến trình; lượt sau vẫn nối tiếp được.
- **Đăng nhập:** nút mở cửa sổ chạy lệnh đăng nhập của Claude Code. **Đăng xuất:** nút gọi lệnh đăng xuất. **Trạng
  thái:** dòng "đang đăng nhập bằng…" đọc từ `claude auth status`.
- Báo rõ bằng tiếng Việt khi: chưa cài Claude Code, chưa đăng nhập, hết hạn mức gói, mất mạng.
- Kiểm phiên bản Claude Code lúc khởi động; ghi phiên bản đã thử vào bàn giao.
- Thư mục làm việc trống riêng; file `revit-rules.md` (đơn vị, đọc level và loại tường trước khi vẽ, tóm tắt sau mỗi
  lượt).
- Thử và chọn: cách cô lập khỏi cấu hình Claude Code riêng của người dùng; cách áp dụng khi sửa `revit-rules.md`; mẫu
  `--allowedTools`.

Điều kiện xong: hỏi "bạn là ai" thấy câu trả lời hiện dần; hỏi tiếp một câu liên quan thì Claude còn nhớ; đăng xuất rồi
đăng nhập lại được; rút mạng thì thấy thông báo dễ hiểu.

Sub-thread test kiểm: bộ đọc JSON chịu được dòng hỏng, dòng cắt giữa chừng, loại sự kiện lạ; không có thông tin đăng
nhập nào bị ghi ra nhật ký; các cờ khớp tài liệu Claude Code tại thời điểm đó.

Phải chốt trước: đăng xuất dùng chung phiên với Claude Code trên máy hay add-in giữ phiên riêng; có chặn đăng nhập
bằng API key không (đề xuất: không).

### Giai đoạn 3: MCP server nhúng và 13 lệnh

Mục tiêu: gõ yêu cầu vẽ trong khung chat thì mô hình thay đổi đúng.

- MCP server tự viết, tối giản: ba phương thức `initialize`, `tools/list`, `tools/call`; nghe trên `127.0.0.1`, cổng
  ngẫu nhiên, mã Bearer mới mỗi phiên; sinh file `mcp.json` cho Claude Code mỗi lần Revit khởi động.
- Bộ chuyển lệnh sang luồng chính của Revit (hàng đợi + `ExternalEvent`), kiểm bằng một lệnh giả trước.
- Bốn lệnh đọc: `get_model_info`, `list_levels`, `list_types`, `get_selection`.
- Chín lệnh ghi theo thứ tự: `create_level`, `create_grids`, `create_walls`, `create_floor`, `place_columns`,
  `place_door_window`, `place_family_instance`, `set_parameter`, `delete_elements`.
- Mỗi lệnh có mô tả và JSON Schema bằng tiếng Anh; lỗi trả về cụ thể kèm gợi ý; lệnh trả về kích thước thực đã tạo.
- Cảnh báo của Revit không bật hộp thoại chặn; nội dung gửi về cho Claude.
- Chỗ Revit API khác nhau giữa các đời gom về một nơi.

Điều kiện xong: gõ "vẽ lưới trục 5 x 4 bước 6 m rồi dựng tường bao quanh ở Level 1" và mô hình có đủ trục, tường, đúng
kích thước, trên mỗi nhóm Revit.

Sub-thread test kiểm: giao thức MCP và kiểm tra tham số có test tự động; đổi đơn vị đúng; không lệnh nào gọi Revit API
ngoài luồng chính; mỗi lệnh ghi đúng một bước hoàn tác.

Phải chốt trước: các con số mặc định khách sẽ gặp (chiều cao tường khi không nói, cách đặt tên trục…), thread gom
thành danh sách gửi cậu duyệt.

### Giai đoạn 4: An toàn và hoàn tác

Mục tiêu: mọi giới hạn nằm trong mã add-in, không dựa vào Claude tự giác.

- Hộp xác nhận trong Revit trước khi xóa, và trước mọi lệnh sửa quá ngưỡng số phần tử.
- Từ chối ghi, có nêu lý do: tài liệu chỉ đọc, family editor, phần tử do người khác giữ, không có tài liệu nào mở.
- Quá thời gian chờ thì trả lỗi "Revit đang bận".
- Nhật ký trong `%LocalAppData%\AIchatREVIT\logs\`: thời điểm, tên lệnh, tham số, kết quả; không ghi thông tin đăng nhập.
- Màn hình lần chạy đầu: nói rõ nội dung chat và dữ liệu mô hình được gửi tới Anthropic qua Claude Code.

Điều kiện xong: "xóa hết tường" làm hiện hộp xác nhận; bấm Không thì mô hình không đổi; Ctrl+Z sau một lệnh vẽ đưa mô
hình về trạng thái trước đó.

Sub-thread test kiểm: thử lách từng giới hạn (gọi thẳng MCP server không có mã Bearer, gọi từ máy khác, xóa bằng lệnh
khác tên); nhật ký không lộ gì nhạy cảm.

Phải chốt trước: ngưỡng số phần tử phải xác nhận (kế hoạch gốc đề xuất 50), thời gian chờ (đề xuất 60 giây), lời văn
màn hình lần chạy đầu.

### Giai đoạn 5: Skill vẽ (thêm 08/12/2026)

Mục tiêu: người dùng thêm skill có sẵn hoặc tự tạo skill vẽ, và Claude trong Revit vẽ theo đúng skill đó. Cách hiểu về
skill ở mục 2.5.

- **Nơi lưu:** thư mục skill riêng của add-in theo từng người dùng Windows, dùng chung cho mọi đời Revit trên máy
  (đề xuất `%AppData%\AIchatREVIT\skills\<tên>\SKILL.md`). Tách hẳn khỏi thư mục skill riêng của Claude Code trên máy.
- **Mục "Skill vẽ" trong khung chat:** danh sách skill (tên, mô tả, bật / tắt), các nút Thêm, Tạo mới, Sửa, Xóa, Xuất.
  Giao diện theo đúng kiểu Revit như khung chat.
- **Thêm:** chọn thư mục có `SKILL.md`, file `.md` hoặc file nén. Add-in kiểm định dạng, hiện nội dung cho người dùng
  đọc; skill thêm từ ngoài mặc định tắt cho tới khi người dùng bật.
- **Tạo:** (1) điền mẫu gồm tên, mô tả "dùng khi nào", nội dung hướng dẫn; (2) "Lưu cách vẽ vừa rồi thành skill":
  Claude soạn nháp từ cuộc trò chuyện, người dùng xem, sửa rồi mới lưu.
- **Dùng:** Claude tự chọn skill hợp yêu cầu; người dùng gọi đích danh bằng cách gõ `/` để hiện danh sách. Khung chat
  hiện dòng "đang dùng skill …".
- **Đưa skill tới Claude:** đề xuất add-in tự làm qua MCP server nhúng: Claude nhận danh sách tên và mô tả, cần skill
  nào thì gọi một lệnh đọc để lấy nội dung. Lý do: kế hoạch đang tắt hết công cụ có sẵn của Claude Code, và add-in không
  nên phụ thuộc thư mục skill riêng của khách. Thread tra tài liệu Claude Code về skill khi chạy nền trước khi chốt, ghi
  nguồn; lưu ý danh sách skill đổi giữa cuộc trò chuyện phải có hiệu lực ngay (xem dòng 7 bảng 2.1).
- **An toàn:** skill chỉ là chữ; script hay file thực thi kèm theo thì không chạy, có báo cho người dùng. Skill không
  nới được giới hạn nào của giai đoạn 4. Giải nén file nén không được ghi ra ngoài thư mục skill.
- **Skill mẫu:** vài skill mẫu đi kèm để người dùng nhìn mà viết theo (đề xuất hai skill: "Lưới trục và tầng", "Tường
  bao và sàn theo lưới trục").
- Hướng dẫn một trang "Viết skill vẽ thế nào" bằng tiếng Việt cho người dùng cuối.

Điều kiện xong: tạo skill "Nhà phố" bằng mẫu, gõ "vẽ nhà phố 5 x 20 m" thì Claude vẽ theo đúng các bước trong skill và
khung chat báo đang dùng skill đó; thêm một skill từ file do máy khác xuất ra thì dùng được; tắt skill thì Claude không
dùng nữa; skill có câu "xóa không cần hỏi" vẫn làm hiện hộp xác nhận; trên mỗi nhóm Revit.

Sub-thread test kiểm: đọc và ghi `SKILL.md` có test tự động (file hỏng, thiếu tên, tên trùng, tên có ký tự lạ, file nén
có đường dẫn thoát ra ngoài thư mục); script kèm skill không bao giờ được chạy; skill không vượt được giới hạn của giai
đoạn 4; add-in không đọc, không ghi thư mục skill riêng của Claude Code.

Phải chốt trước (chạy liền cả chuỗi thì dùng đề xuất, cậu duyệt sau): cách hiểu ở mục 2.5; danh sách skill mẫu; giới
hạn số skill và độ dài một skill; có làm skill đi kèm từng file dự án Revit không (đề xuất: chưa làm ở bản này).

### Giai đoạn 6: Bộ cài một file

Mục tiêu: một file `AIchatREVIT-Setup.exe` cài được trên máy chỉ có Revit.

- `build.ps1`: build Release đủ ba nền rồi đóng gói thành một file có số phiên bản trong tên.
- Bộ cài dò các đời Revit trên máy, hiện danh sách đã tích sẵn, chép đúng bản vào thư mục add-in của từng đời.
- Kiểm Claude Code; chưa có thì hiện trang đề nghị cài bằng trình cài chính thức của Anthropic, cho bỏ qua.
- Gỡ cài đặt chỉ xóa file của add-in, không đụng Claude Code.
- Cài kèm các skill mẫu của giai đoạn 5. Cài đè và gỡ cài đặt không xóa skill người dùng tự thêm hoặc tự tạo (đề xuất).
- Ký số file `.dll` và file cài (cần chứng thư, xem mục 5).
- Trang hướng dẫn một màn hình cho người dùng cuối; câu mô tả "chạy Claude Code" viết đúng quy định về tên.

Điều kiện xong: trên máy chỉ có Revit, chạy file cài rồi mở Revit là thấy nút; sau một lần đăng nhập thì vẽ được; máy
có hai đời Revit khác nhóm thì cả hai đều dùng được.

Sub-thread test kiểm: cài, cài đè, gỡ, cài lại; không cần quyền admin; không file nào của Autodesk hay Claude Code nằm
trong bộ cài.

### Giai đoạn 7: Kiểm thử nghiệm thu

Mục tiêu: 8 kịch bản của kế hoạch gốc đạt trên máy sạch, với dự án mới tạo từ template mặc định, trên mỗi nhóm Revit;
thêm kịch bản cho Skill vẽ và cho giao diện theo kiểu Revit.

- Checklist nghiệm thu đầy đủ cho cậu: 8 kịch bản, kèm kết quả phải thấy.
- Kịch bản Skill vẽ: tạo, thêm từ file, dùng, tắt, xóa; skill dặn làm việc nguy hiểm vẫn bị chặn.
- Kịch bản giao diện: so khung chat và mục Skill vẽ với bảng Properties ở giao diện sáng và tối, ở mức phóng to 100% và
  150%.
- Thử các tình huống lỗi: chưa cài Claude Code, chưa đăng nhập, mất mạng giữa chừng, hết hạn mức, Revit đang mở hộp
  thoại, không có tài liệu nào mở.
- Thử gỡ cài đặt: Revit mở lại không còn nút và không báo lỗi.
- Bổ sung test tự động cho các lỗi tìm thấy.

Điều kiện xong: cả 8 kịch bản cùng các kịch bản Skill vẽ và giao diện đạt trên một đời Revit của mỗi nhóm; mọi lỗi tìm
thấy đã sửa hoặc được cậu đồng ý để lại.

### Test tổng thể và sửa một lượt

Một thread mới, chưa viết hay test giai đoạn nào: rà chỗ giao nhau giữa các giai đoạn, build đủ ba nền, chạy lại toàn bộ
test, đối chiếu từng "Điều kiện xong". Ghi danh sách lỗi, sửa một lượt, chạy lại đủ test. Lỗi còn lại ghi rõ để cậu
quyết có làm thêm lượt nữa không. Sau bước này luồng chính mới báo "hoàn thành" bản v0.1.

### Sau chuỗi: Quản lý thiết bị (chốt thứ tự 09/12/2026)

Cậu dặn 09/12/2026 nghiên cứu "file sheet quản lý thiết bị" cho plugin Revit theo bản mẫu cậu đưa. Thread nghiên cứu
đã viết bản mô tả và kế hoạch ở `docs/quan-ly-thiet-bi/` trên nhánh `rvt/quan-ly-thiet-bi` (commit `9cb5ae8`): Google
Sheet và Apps Script của cậu làm máy chủ kích hoạt; add-in chỉ tin dữ liệu có chữ ký số.

- **Thứ tự (cậu chọn 09/12/2026, "Sau cả chuỗi"):** làm sau khi test tổng thể của chuỗi 0 → 7 xong. Chuỗi đang chạy giữ
  nguyên: không chèn giai đoạn, không thêm việc cho giai đoạn nào.
- **Hệ quả đã báo cậu:** bản v0.1 không có khóa thiết bị; khi làm phần này phải sửa lại bộ cài (trang báo dữ liệu, báo
  gỡ cài đặt) và màn hình lần chạy đầu.
- **Đã duyệt (cậu chọn "Làm theo đề xuất" ngày 09/12/2026):** 17 điểm và 24 con số ở mục 6, 7 của
  `docs/quan-ly-thiet-bi/ke-hoach.md` theo phương án đề xuất, trừ thứ tự vẫn là sau cả chuỗi. Lần này làm mức 1 (máy
  chủ, phần trong add-in, phần trong bộ cài, hướng dẫn cho cậu); mức 2 (skill đẩy từ Sheet, email tuần, thống kê, bản
  thử theo máy) làm ở bản sau.
- **Chạy ở đâu:** phiên cloud làm tiếp ngay sau test tổng thể, gồm một bước triển khai và một bước test bằng agent
  riêng; báo cáo tổng quan viết sau cùng và gồm cả phần này.
- Cách chia việc dự kiến (theo kế hoạch của thread nghiên cứu): máy chủ Apps Script và Sheet; phần trong add-in; phần
  trong bộ cài; hướng dẫn cho cậu dựng Sheet; phần skill đẩy từ Sheet làm ở mức sau. Mỗi phần vẫn theo trình tự triển
  khai rồi test bằng agent riêng.

## 5. Việc cần cậu

| # | Việc | Cần trước | Vì sao |
| --- | --- | --- | --- |
| 1 | Máy Windows có cài Revit để thử tay. **Đã có (chốt 08/12/2026).** Còn cần: cậu cho biết máy đang cài những đời nào | Giai đoạn 0 | Mỗi nền cần ít nhất một đời để thử: 2024; 2025 hoặc 2026; 2027 |
| 2 | Danh sách đời Revit hỗ trợ. **Đã chốt 08/12/2026: Revit 2024 đến 2027** | Giai đoạn 0 | Quyết số bản build và số lần thử |
| 3 | Nguồn lấy file Revit API để build trên CI. **Đã chốt 08/12/2026: gói cộng đồng `Nice3point.Revit.Api.*` trên NuGet** | Giai đoạn 0 | CI không có Revit. Gói do bên thứ ba đăng (giấy phép MIT cho phần đóng gói, khoảng 1,7 triệu lượt tải), có đủ 2024 đến 2027; trang gói không nói gì về quyền phát lại file của Autodesk |
| 4 | Repo công khai hay riêng tư. **Đã chốt và đã đổi xong 08/12/2026: repo riêng tư** | Lần đẩy đầu tiên | Công khai rồi thì khó thu hồi; riêng tư thì CI Windows của GitHub chỉ miễn phí có hạn mỗi tháng (chưa kiểm con số) |
| 5 | Quyền cho thread: đăng nhập `gh` bằng tài khoản `Tieudao-dot` trên máy làm việc để chạy và xem CI (chốt 08/12/2026: dùng thẳng tài khoản này, không mời tài khoản khác); file quyền `.claude/settings.json` nếu thread bị chặn lưu và đẩy mã | Giai đoạn 0 | Đẩy mã đã dùng khoá SSH của `Tieudao-dot`; riêng `gh` còn đăng nhập tài khoản khác nên chưa thấy repo. File quyền theo quy tắc do cậu tự thêm |
| 6 | Có chặn đăng nhập bằng API key, Team, Enterprise không | Giai đoạn 2 | Tớ đề xuất không chặn, lý do ở mục 2.2 |
| 7 | Đăng xuất chung phiên với Claude Code trên máy hay phiên riêng | Giai đoạn 2 | Chung: tiện, nhưng đăng xuất trong Revit là đăng xuất cả máy. Riêng: khách đăng nhập thêm một lần |
| 8 | Duyệt các con số khách sẽ gặp | Giai đoạn 3, 4 và 5 | Quy tắc "Con số" trong `CLAUDE.md` |
| 9 | Chứng thư ký số | Giai đoạn 6 | Không ký thì Windows và Revit hiện cảnh báo khi cài và khi nạp. Mua chứng thư cần thời gian chờ |
| 10 | Tên khi phát hành (**cậu đặt AIchatREVIT ngày 09/12/2026**; còn chữ "REVIT" của Autodesk cần xem lại), đồng ý Điều khoản thương mại, hỏi Anthropic | Trước khi phát hành công khai | Mục 2.2 |
| 11 | Có cho giai đoạn 6 (bộ cài) chạy song song không. **Đã cho 09/12/2026** (cùng 4 và 5, phần máy chủ quản lý thiết bị) | Sau giai đoạn 1 | Rút ngắn thời gian; đổi lại phải gộp hai nhánh |
| 12 | Xác nhận cách tớ hiểu "Skill vẽ" và "kiểu Revit" (mục 2.5). **Skill vẽ: đã xác nhận 08/12/2026.** Còn lại: duyệt skill mẫu; xem khung chat trên Revit thật ở giao diện sáng và tối rồi báo chỗ lạc kiểu | Giai đoạn 1 (giao diện), giai đoạn 5 (skill) | Hai yêu cầu này cậu dặn 08/12/2026, tớ tự diễn giải chi tiết; riêng giao diện thì chỉ cậu kiểm được bằng mắt |
| 13 | Duyệt 17 điểm cần chốt và 24 con số của phần quản lý thiết bị (`docs/quan-ly-thiet-bi/ke-hoach.md` mục 6, 7, nhánh `rvt/quan-ly-thiet-bi`). **Đã duyệt 09/12/2026: làm theo đề xuất.** Còn lại các việc chỉ cậu làm được ở mục 4 của tài liệu đó (tài khoản Google, Sheet, khóa, triển khai web app, repo phát hành) | Trước bước quản lý thiết bị, tức sau test tổng thể | Cậu chọn 09/12/2026 làm phần này sau cả chuỗi |

## 6. Thời gian

Kế hoạch gốc ước 18 đến 25 ngày công cho một người quen C#, tính cho một nền. Ba nền và giai đoạn 0 làm tăng khối
lượng. Tớ chưa có số đo thực tế cho cách làm bằng thread ở dự án này nên chưa đưa con số; sau giai đoạn 0 sẽ có số
thật để ước các giai đoạn sau. Chỗ dễ chậm nhất không phải viết mã mà là hai việc chờ cậu: thử tay trên Revit sau mỗi
giai đoạn, và chốt các điểm ở mục 5.

## 7. Nguồn đã đọc ngày 08/12/2026

- Legal and compliance, tài liệu Claude Code: <https://code.claude.com/docs/en/legal-and-compliance>
- CLI reference, tài liệu Claude Code: <https://code.claude.com/docs/en/cli-reference>
- Run Claude Code programmatically, tài liệu Claude Code: <https://code.claude.com/docs/en/headless>
- Environment variables, tài liệu Claude Code: <https://code.claude.com/docs/en/env-vars> (phần cuối trang chỉ đọc qua
  bản tóm tắt)
- Use the Agent SDK with your Claude plan, trung tâm hỗ trợ Claude:
  <https://support.claude.com/en/articles/15036540-use-the-agent-sdk-with-your-claude-plan>
- Trang giá của Claude: <https://claude.com/pricing>
- Migrating Revit to .NET 10, trợ giúp Autodesk:
  <https://help.autodesk.com/cloudhelp/2027/ENU/Revit-WhatsNew/files/GUID-8D7A4715-EAF8-4BD1-BE78-061F900D0BCE.htm>
  (chỉ đọc qua kết quả tìm kiếm)
- Revit Public MCP Server, trợ giúp Autodesk:
  <https://help.autodesk.com/cloudhelp/ENU/ADSKMCP-RevitMcp/files/ADSKMCP_RevitMcp_revit_mcp_server_html.html> (chỉ đọc
  qua kết quả tìm kiếm)
- Gói ModelContextProtocol trên NuGet: <https://www.nuget.org/packages/ModelContextProtocol> (chỉ đọc qua kết quả tìm
  kiếm)
