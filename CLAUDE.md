# AIchatREVIT — quy tắc làm việc cho mọi thread

Áp dụng từ 08/12/2026 cho mọi thread của dự án. AIchatREVIT (tên cũ ClaudeREVIT, đổi 09/12/2026) là một dự án riêng
biệt, không liên quan tới repo nào khác.

## Dự án

Repo `Tieudao-dot/ClaudeREVIT` (tên repo trên GitHub chưa đổi): add-in AIchatREVIT cho Autodesk Revit, đưa khung chat
vào trong Revit và dùng Claude Code đã đăng nhập trên máy để vẽ, chỉnh mô hình theo yêu cầu bằng lời.

- Add-in C# chạy trong Revit: khung chat WPF (dockable pane) + MCP server nhúng (HTTP trên `127.0.0.1`) cung cấp các
  lệnh Revit API. Khung chat trông như một bảng có sẵn của Revit, theo giao diện sáng / tối của Revit.
- Skill vẽ: người dùng thêm skill có sẵn hoặc tự tạo skill (bài hướng dẫn vẽ có tên, file `SKILL.md`) để Claude vẽ
  theo. Add-in tự giữ thư mục skill của mình. Skill chia ba nhãn: `Default` (đi theo bộ cài), `You` (của người
  dùng), `Admin` (chủ dự án gán theo máy); mở được bằng Word, PDF hoặc Markdown.
- Claude Code (`claude.exe`) chạy nền cho mỗi tin nhắn; add-in đọc luồng JSON từ stdout. Chỉ Claude Code nói chuyện với
  Anthropic.
- Bộ cài Inno Setup: một file `AIchatREVIT-Setup.exe`, cài theo từng người dùng, không cần quyền admin.

Đọc trước: kế hoạch phát triển tại <https://claude.ai/artifact/WTZur2iA1WtvLDUrLkV8wh> (6 giai đoạn, bản v0.1), và bản rà soát kèm cách triển khai tại `docs/ke-hoach-trien-khai.md` (giai đoạn 0 đến 7, ba
nền build; chỗ nào khác kế hoạch gốc thì theo bản rà soát). Thread
không mở được link thì báo luồng chính để nhận nội dung trong tin giao việc.

Cấu trúc dự kiến theo kế hoạch (repo còn trống lúc soạn file này, cập nhật khi có mã):

```
src/ClaudeREVIT.Addin/   điểm vào add-in, ribbon, đăng ký khung chat
src/ClaudeREVIT.Chat/    giao diện WPF và view model của khung chat
src/ClaudeREVIT.Agent/   chạy claude.exe, đọc luồng JSON, quản lý phiên
src/ClaudeREVIT.Mcp/     MCP server HTTP nhúng, danh mục lệnh
src/ClaudeREVIT.Tools/   các lệnh Revit API
installer/               script Inno Setup
tests/                   kiểm thử phần không phụ thuộc Revit
docs/                    tài liệu, bàn giao (`docs/ban-giao/`), checklist thử tay
```

## Điểm chủ dự án đã chốt

- **08/12/2026, đời Revit:** hỗ trợ cả hai nhóm, Revit 2024 trở về trước (nền .NET Framework 4.8) và Revit 2025 trở
  lên (Revit 2025, 2026 trên .NET 8; Revit 2027 trên .NET 10, kiểm theo tài liệu Autodesk 08/12/2026). Một bộ mã, một file cài; bên trong file cài có bản add-in biên dịch riêng cho từng nền. Bộ cài tự dò
  các đời Revit trên máy, hiện danh sách đã tích sẵn và chép đúng bản vào từng đời; khách không phải tự chọn bản.
- **08/12/2026, các đời được hỗ trợ:** Revit 2024 đến 2027 (4 đời). Không hỗ trợ Revit 2023 trở về trước.
- **08/12/2026, máy thử:** chủ dự án có máy Windows cài Revit để thử tay sau mỗi giai đoạn.
- **08/12/2026, file thư viện Revit khi build:** dùng gói cộng đồng `Nice3point.Revit.Api.*` trên NuGet. Gói do bên
  thứ ba đăng, không phải Autodesk; giấy phép MIT chỉ cho phần đóng gói, trang gói không nói gì về quyền phát lại file
  của Autodesk. Chỉ tham chiếu lúc build; không commit và không đóng gói các file này.
- **08/12/2026, repo riêng tư:** chuyển repo sang riêng tư trước lần đẩy đầu tiên. Chủ dự án tự đổi trong Settings của
  repo.
- **08/12/2026, tài khoản GitHub:** mọi thao tác với repo (đẩy mã, commit, chạy và xem CI) dùng tài khoản
  `Tieudao-dot`. Không mời tài khoản khác vào repo.
- **08/12/2026, xem kết quả CI:** tạm bỏ qua việc đăng nhập `gh` bằng `Tieudao-dot`, nên thread không tự xem được
  CI. CI tự chạy khi đẩy nhánh; chủ dự án mở trang Actions của repo xem rồi báo kết quả. Thread đẩy xong thì báo "đã
  đẩy, chờ chủ dự án xem CI" kèm tên nhánh và commit, không báo "CI xanh" khi chưa có lời chủ dự án, và không dùng tài
  khoản `gh` khác để xem thay.
- **08/12/2026, dự án riêng biệt:** không đụng, không học theo repo nào khác (xem mục "Dự án riêng biệt").
- **08/12/2026, cách triển khai:** mỗi giai đoạn một thread riêng; xong giai đoạn nào thì sub-thread dùng agent riêng
  test lại giai đoạn đó; xong hết một lượt kế hoạch thì test tổng thể và sửa một lượt. Thread triển khai và thread test
  dùng Opus 5.5 mức high; chỉ luồng chính dùng Fable (xem mục "Triển khai theo giai đoạn"). Từ 10/12/2026 đổi
  sang Sonnet mức medium cho mọi thread (xem điểm "10/12/2026, model mặc định").
- **08/12/2026, Skill vẽ:** chủ dự án dặn "thêm tính năng cho plugin là có thể thêm / tạo Skill vẽ". Chủ dự án đã
  xác nhận cách hiểu sau (trả lời "Đúng rồi" cùng ngày; chi tiết ở mục 2.5 của `docs/ke-hoach-trien-khai.md`): skill vẽ là một bài
  hướng dẫn có tên, viết bằng lời, dặn Claude cách vẽ một loại việc; lưu thành thư mục có file `SKILL.md`. Người dùng
  thêm skill từ file hoặc thư mục có sẵn, hoặc tự tạo ngay trong khung chat; Claude tự chọn skill hợp yêu cầu, người
  dùng cũng gọi đích danh được. Làm ở giai đoạn 5.
- **08/12/2026, giao diện khung chat:** chủ dự án dặn khung chat "phải tương thích phù hợp với style của Revit". Khung
  chat phải trông như một bảng có sẵn của Revit (lấy Properties và Project Browser làm chuẩn so sánh) và theo giao diện
  sáng / tối của Revit. Làm ở giai đoạn 1; chỉ chủ dự án kiểm được bằng mắt trên Revit thật.
- **08/12/2026, triển khai hết kế hoạch:** chủ dự án dặn "triển khai hết plan đi". Chuỗi giai đoạn 0 → 7 và test tổng
  thể chạy liền, không dừng giữa chừng để hỏi:
  - con số khách sẽ gặp: dùng số đề xuất, để ở một chỗ dễ đổi, ghi vào bảng "Con số chờ chủ dự án duyệt" trong bàn
    giao; chủ dự án duyệt một lần ở báo cáo cuối chuỗi;
  - điểm còn chờ chốt mà giai đoạn cần: chọn cách rẻ, an toàn, đổi lại được và ghi vào "Quyết định tự chọn";
  - thử tay trên Revit và kết quả CI không chặn giai đoạn kế tiếp: thread viết checklist, ghi rõ "chưa thử trên Revit
    thật" / "chờ chủ dự án xem CI"; luồng chính gom lại cho chủ dự án;
  - vẫn phải hỏi trước: merge hay đẩy `main`, phát hành, đổi repo sang công khai, mua hay dùng chứng thư ký số, gửi
    bất cứ gì ra ngoài.
- **09/12/2026, chạy bằng agent con:** app desktop từ chối cho luồng chính tự mở thread mới ở các lượt không bắt đầu
  từ tin nhắn của chủ dự án. Luồng chính hỏi, chủ dự án chọn "Dùng agent con": từ bước test giai đoạn 0 trở đi, mỗi
  giai đoạn và mỗi bước test chạy bằng một agent con mới của luồng chính (Opus 5.5, mức high, worktree và nhánh riêng),
  không mở thread riêng ở thanh bên. Các chỗ ghi "thread triển khai", "sub-thread test", "thread test tổng thể" trong
  file này từ đây hiểu là agent con đó; mọi quy tắc khác giữ nguyên. Chủ dự án đổi lại lúc nào cũng được.
- **09/12/2026, quản lý thiết bị:** chủ dự án dặn mở thread mới nghiên cứu "file sheet quản lý thiết bị" cho plugin
  Revit, làm tương tự bản mẫu chủ dự án đưa (bản mô tả hệ thống quản lý thiết bị của một plugin khác của chủ dự án:
  Google Sheet và Apps Script làm máy chủ kích hoạt, trạng thái từng máy, thời hạn dùng, thông báo, đẩy skill). Bước
  này là nghiên cứu và lập kế hoạch; chưa viết mã, chưa đưa vào chuỗi giai đoạn, chờ chủ dự án duyệt kế hoạch. Kết quả
  nằm ở `docs/quan-ly-thiet-bi/` trên nhánh `rvt/quan-ly-thiet-bi`.
- **09/12/2026, quản lý thiết bị làm sau cả chuỗi:** thread nghiên cứu báo xong (commit `9cb5ae8`). Luồng chính hỏi
  làm lúc nào, chủ dự án chọn "Sau cả chuỗi": chuỗi giai đoạn 0 → 7 và test tổng thể giữ nguyên, không chèn giai đoạn,
  không thêm việc cho các giai đoạn đang có. Quản lý thiết bị làm sau khi test tổng thể xong; khi đó sửa lại bộ cài và
  màn hình lần chạy đầu. Bản v0.1 không có khóa thiết bị. 17 điểm cần chốt và 24 con số trong
  `docs/quan-ly-thiet-bi/ke-hoach.md` chưa được duyệt, và lời dặn "triển khai hết plan" không gồm phần này: luồng chính
  hỏi chủ dự án các điểm và con số đó trước khi mở bước quản lý thiết bị. (Đã duyệt cùng ngày, xem điểm kế tiếp.)
- **09/12/2026, duyệt quản lý thiết bị theo đề xuất:** luồng chính hỏi cách xử lý 17 điểm và 24 con số, chủ dự án chọn
  "Làm theo đề xuất", cùng lời dặn "triển khai hoàn thành hết plan đi. khi nào xong gửi báo cáo tổng quan cho tớ". Từ
  đây:
  - 17 điểm Đ1–Đ17 ở mục 7 của `docs/quan-ly-thiet-bi/ke-hoach.md` chốt theo phương án đề xuất, **trừ Đ4**: thứ tự vẫn
    là "Sau cả chuỗi" chủ dự án đã chọn trước (câu hỏi luồng chính đưa ra ghi rõ "làm sau chuỗi"); phần máy chủ không
    làm song song.
  - 24 con số ở mục 6 dùng cột "Đề xuất"; vẫn để ở một chỗ dễ đổi trong mã.
  - Phạm vi lần này là **mức 1** (Đ3 làm dần): phần A máy chủ Apps Script và Sheet, B phần trong add-in, C phần trong bộ
    cài, E hướng dẫn chủ dự án dựng Sheet. Mức 2 (phần D skill đẩy từ Sheet, email tuần, thống kê, bản thử theo máy,
    hỏi Claude về bản mới) làm ở bản sau. (Phần D đã đưa lên bản này cùng ngày, xem điểm "nhãn skill và cách mở
    file".)
  - Quản lý thiết bị thành một phần của "hết plan": báo cáo tổng quan viết sau khi phần này xong và test xong. Cách
    chạy ở mục "Chạy chuỗi trên cloud", quy tắc riêng ở mục "Quản lý thiết bị".
- **09/12/2026, chạy song song:** chủ dự án dặn "giai đoạn nào không liên quan đến nhau có thể chạy song song thì tách
  thành các thread riêng để chạy song song đi cho tớ". Luồng chính xét phụ thuộc và chia ba luồng chạy cùng lúc trên
  cloud (cách làm ở mục "Chạy song song trên cloud"):
  - giai đoạn 6 (bộ cài) kèm test: phiên cloud riêng, làm ngay (chỉ cần bản build, không cần giai đoạn 3–5);
  - quản lý thiết bị phần A (máy chủ Apps Script và Sheet) và E (hướng dẫn chủ dự án): phiên cloud riêng, làm ngay
    (không đụng mã add-in). Phần B, C vẫn làm sau test tổng thể như đã chốt;
  - chuỗi cloud: giai đoạn 3; rồi giai đoạn 4 và 5 chạy cùng lúc bằng hai agent con; rồi gộp với bộ cài; giai đoạn 7,
    test tổng thể, quản lý thiết bị phần B, C, báo cáo tổng quan.
  Không tách thêm được: giai đoạn 4 và 5 đều cần MCP server và 13 lệnh của giai đoạn 3; giai đoạn 7 và test tổng thể cần
  mọi phần; phần B, C của quản lý thiết bị sửa vào khung chat, màn hình lần chạy đầu và bộ cài.
- **09/12/2026, nhãn skill và cách mở file:** chủ dự án dặn "về skill tớ muốn chia các label: Default, You, Admin.
  Default là các skill thêm từ bạn đầu. You là các skill user tự tạo mới hoặc thêm vào. Admin là các skill admin thêm
  cho từng user theo device. Skill có label "Default" và "Admin" thì user có thể sửa và lưu lại sẽ tạo file skill mới
  với label "You". File skill có thể chọn cách mở file bằng word, pdf hoặc file markdown. nghiên cứu và lên plan ý này
  cho tớ". Luồng chính cho agent con tra cứu, gửi kế hoạch; chủ dự án chọn "Làm theo đề xuất". Từ đây (chi tiết ở mục
  2.7 và phần "Bổ sung 09/12/2026" của giai đoạn 5 trong `docs/ke-hoach-trien-khai.md`):
  - ba nhãn hiện nguyên chữ `Default`, `You`, `Admin`, thay cho tên Đi kèm / Của tôi / Chủ plugin trong
    `docs/quan-ly-thiet-bi/`; thư mục `skills-admin\` thay cho `skills-chu-plugin\`;
  - sửa skill `Default` hoặc `Admin` rồi lưu thì tạo skill `You` mới; bản gốc giữ nguyên và tự tắt, bật lại được;
  - mỗi skill có "Mở bằng" Word, PDF, Markdown. File gốc là `SKILL.md`; Word sửa được và chuyển ngược về Markdown,
    người dùng xem lại rồi mới ghi; PDF chỉ để xem. Thêm skill từ `.docx` có làm, từ PDF chưa làm;
  - chuyển đổi Markdown ↔ `.docx` tự viết, không thêm thư viện; PDF in qua máy in "Microsoft Print to PDF" của Windows,
    dự phòng PDFsharp-MigraDoc 6.2.4 (giấy phép MIT; các bản từ 6.5.0 là AGPL, không dùng);
  - phần D của quản lý thiết bị (skill `Admin` gán theo máy) đưa từ mức 2 lên bản này: hai bước cuối chuỗi, sau phần
    B, C (mục "Chạy chuỗi trên cloud");
  - các phần còn lại làm trong giai đoạn 5.
- **09/12/2026, tên dự án AIchatREVIT:** chủ dự án dặn "Đổi tên dự án thành AIchatREVIT". Từ đây tên sản phẩm là
  AIchatREVIT (viết đúng kiểu chữ này) ở mọi chỗ khách thấy và trong mã: tab ribbon, tiêu đề khung chat, tên solution,
  project, namespace, assembly, file `.addin`, thư mục dữ liệu, tên MCP server (`aichatrevit`), tên `Transaction`, tên
  file cài, tên artifact CI, tài liệu. Giữ nguyên: chữ "Claude", "Claude Code" khi nói về sản phẩm của Anthropic mà
  add-in dùng; AddInId của add-in; tên repo trên GitHub và link remote (đổi tên repo là việc của chủ dự án); tên nhánh
  `rvt/…`; tên thư mục làm việc trên máy; lịch sử commit và các bản bàn giao đã viết. Việc đổi tên trong mã làm ở một
  bước riêng (xem "Triển khai theo giai đoạn"). Tài liệu ở nhánh `rvt/quan-ly-thiet-bi` đổi tên khi làm phần đó.
- **09/12/2026, tự quyết việc phân vân đến 8 giờ sáng:** chủ dự án dặn "Cho phép tự chạy các tác vụ phân vân không cần
  hỏi tớ cho đến 8h sáng ngày 9/10". Luồng chính hiểu mốc là 8:00 ngày 09/12/2026 (lời dặn gửi đêm 08 rạng 09/12; ngày
  9/10 đã qua) và đã báo lại cách hiểu này. Tới mốc đó: việc phân vân thì luồng chính và agent con tự chọn cách rẻ, an
  toàn, đổi lại được, ghi vào "Quyết định tự chọn", không dừng để hỏi. Sau mốc đó: quay lại cách hỏi thường lệ. Lúc nào
  cũng phải hỏi trước: merge hay đẩy `main`, phát hành, đổi repo sang công khai, mua hay dùng chứng thư ký số, gửi bất
  cứ gì ra ngoài, xóa dữ liệu.
- **09/12/2026, báo cáo tổng quan:** chủ dự án dặn "Sau khi hoàn thiện hết các phần công việc thì báo cáo lại tớ tổng
  quan dự án". Xong chuỗi giai đoạn và test tổng thể, luồng chính báo cáo tổng quan dự án: đã làm gì, cấu trúc, cách
  cài và dùng, kết quả test, phần chưa kiểm được, các con số chờ duyệt, quyết định tự chọn, việc còn lại.
- **09/12/2026, code trên cloud:** chủ dự án dặn "code trên cloud cho tớ đi nhé. triển khai cho đến hết plan hiện tại
  đi". Từ đây phần còn lại của chuỗi (đổi tên trong mã, test giai đoạn 1, giai đoạn 2 → 7 kèm từng bước test, test tổng
  thể, báo cáo tổng quan) chạy trong một phiên cloud làm luồng điều phối chuỗi, để không phụ thuộc máy Mac thức hay
  ngủ. Luồng chính trên máy Mac không mở thêm agent con cho các bước này nữa, để không làm trùng; chỉ để agent giai
  đoạn 1 đang chạy làm nốt và đẩy nhánh. "Hết plan hiện tại" luồng chính hiểu là tới hết test tổng thể và báo cáo tổng
  quan; quản lý thiết bị vẫn làm sau và vẫn chờ chủ dự án duyệt. Cách làm ở mục "Chạy chuỗi trên cloud".
- **09/12/2026, dọn file dự án trên máy Mac:** sau khi mọi nhánh đã lên GitHub và chuỗi chạy trên cloud, chủ dự án dặn
  "dọn dẹp file dự án ở local". Bản clone repo, các worktree trong `wt/` và bản sao file mẫu quản lý thiết bị trên máy
  Mac đã chuyển vào Thùng rác (bản gốc file mẫu vẫn ở chỗ chủ dự án giữ). Từ đây luồng chính không giữ bản clone trên
  máy: cần đọc tiến độ hay sửa quy tắc thì lấy tạm từ GitHub rồi xóa. Các chỗ trong file này nói về worktree và thư
  mục trên máy Mac chỉ còn đúng nếu sau này làm lại trên máy Mac. Cùng ngày chủ dự án dặn gỡ luôn .NET SDK và kho gói
  NuGet trên máy Mac: đã gỡ; muốn build lại trên máy Mac thì phải cài lại .NET SDK.
- **09/12/2026, thư mục của luồng chính tên `Agent-to-revit`:** chủ dự án dặn đổi tên "chỗ lưu dự án" hiện trong app
  thành `Agent-to-revit`. Luồng chính đã chuyển phiên làm việc vào thư mục `Documents/Agent-to-revit` trên máy Mac. Thư
  mục này chỉ để app hiện tên và giữ file của phiên; không chứa mã nguồn, không tạo bản clone repo ở đó. Đây chỉ là
  tên thư mục: tên sản phẩm vẫn là AIchatREVIT, repo trên GitHub vẫn tên `ClaudeREVIT`.
- **09/12/2026, một luồng chính, mọi việc đi qua luồng chính:** chủ dự án dặn "thêm quy tắc làm việc là việc nào yêu
  cầu tác vụ gì sẽ chuyển lời đến thread chính để chuyển context về task đó cho thread phù hợp làm việc. Cấp quyền cho
  thread chính có thể gọi, giao việc hoặc mở thread mới", và chọn "luồng chính trên máy Mac và luồng chính trên cloud
  gộp làm 1". Từ đây:
  - chỉ có **một luồng chính**: phiên cloud "AIchatREVIT" (`session_01D56HmEwrwTe7Jd9SEzLsum`; trước tên "AIchatREVIT: chạy hết kế hoạch trên cloud").
    Phiên này vừa làm việc của luồng chính (mục "Vai trò luồng chính…") vừa điều phối chuỗi (mục "Chạy chuỗi trên
    cloud"); nó không tự viết mã, build hay test. Luồng chính cũ trên máy Mac (`local_fd322b33…`) thôi điều phối: chủ dự
    án mở lại thì nó chỉ đọc, và chuyển yêu cầu sang phiên cloud này (nhắn được thì nhắn, không thì nhờ chủ dự án dán
    vào đây);
  - mọi yêu cầu việc của chủ dự án, kể cả gõ ở thread khác, đều chuyển về luồng chính. Luồng chính chọn thread hợp phạm
    vi, gửi tin `[Giao việc từ luồng chính]` kèm đủ bối cảnh (mẫu ở mục "Vai trò luồng chính…"), hoặc mở thread / agent
    con mới nếu chưa có thread hợp. Thread khác nhận yêu cầu thẳng từ chủ dự án thì báo về luồng chính trước khi làm,
    trừ câu hỏi chỉ cần đọc;
  - luồng chính **được quyền** gọi, nhắn, giao việc cho mọi thread của dự án và mở thread mới (agent con, phiên cloud
    bằng `create_session`) mà không phải hỏi lại từng lần; ghi thread mới vào danh bạ. Việc phải hỏi trước vẫn giữ
    nguyên (merge hay đẩy `main`, PR, tag, phát hành, công khai repo, chứng thư ký số, gửi ra ngoài, xóa dữ liệu);
  - giới hạn kỹ thuật: phiên cloud không nhắn được thread chạy trên app desktop máy Mac (id `local_…`). Thread Mac
    cần nhận việc thì luồng chính báo chủ dự án chuyển lời, hoặc mở thread cloud thay thế. File quyền
    (`.claude/settings.json`) vẫn do chủ dự án tự sửa.
- **09/12/2026, luồng chính tên "AIchatREVIT", QnA ngang hàng:** chủ dự án dặn ở thread Mac "gộp thread đang chat và
  AIchatREVIT: chạy hết kế hoạch trên cloud làm 1 lấy tên là thread này. QnA cho ra ngoài làm sub-thread bằng cấp với
  các sub-thread khác", rồi xác nhận lại ở phiên cloud. Từ đây luồng chính duy nhất là phiên cloud tên **"AIchatREVIT"**
  (`session_01D56HmEwrwTe7Jd9SEzLsum`, đã đổi tên). Thread "AIchatREVIT" trên Mac đã gộp vào luồng chính và lưu trữ,
  không mở lại để giao việc; năm thread cũ trên Mac (QnA, Lưu trữ bộ cài, Bảo mật thiết bị phiên bản skill, Nghiên cứu
  quản lý thiết bị, GĐ0 Nền móng) đã lưu trữ, lịch tự kiểm trên Mac đã xóa. QnA là sub-thread ngang hàng thread bộ cài
  và thread quản lý thiết bị (tách ra cùng cấp trong thanh bên là việc chủ dự án bấm trong app). Chủ dự án tự giữ: đổi
  tên repo GitHub, dọn Thùng rác trên Mac.
- **09/12/2026, chỉ làm việc trên cloud:** chủ dự án dặn "Đẩy hết các thread ở máy Mac lên cloud đi. Nếu thread nào
  trùng nội dung thì chỉ giữ 1. Từ giờ chỉ làm việc trên cloud, dọn bỏ thread ở trong máy mac đi". Từ đây mọi thread
  của dự án chạy trên cloud (danh bạ cuối file); không mở thread mới trên app desktop máy Mac. Luồng chính trên Mac gộp
  vào luồng chính cloud; QnA mở lại trên cloud; "Lưu trữ bộ cài" gộp vào phiên bộ cài (`gd6-bo-cai`), hai file danh
  sách và hướng dẫn cài chuyển vào `docs/bo-cai/` trên nhánh `rvt/luu-tru-bo-cai`; "Bảo mật, thiết bị, phiên bản,
  skill" gộp vào phiên máy chủ quản lý thiết bị (`qltb-may-chu`). Lưu trữ hay xóa các thread trên Mac là việc của chủ
  dự án trong app (cloud không với tới được).
- **09/12/2026, đợt nâng cấp 2: thêm chức năng, không mở rộng phạm vi:** luồng chính hỏi nhóm nào cho đợt nâng cấp 2
  (làm sau đợt nâng cấp đang chạy và quản lý thiết bị). Chủ dự án trả lời: "thêm chức năng cho add-in đi. không phát
  triển rộng phạm vi làm việc của add-in nữa". Hai nhóm được chọn:
  - nhóm 1, sửa hàng loạt và xuất bản: đổi thông số hàng loạt, tự đánh số, xuất Excel, in sheet ra PDF / DWG, xuất IFC;
  - nhóm 2, vẽ thêm kiến trúc: tường kính, mái kiểu khác, cầu thang kiểu khác, đường phân phòng, đặt family có sẵn.

  Không làm: cơ điện (MEP), quản lý thiết bị mức 2, phát hành, giao diện tiếng Anh, lĩnh vực mới nào khác. Trước mọi
  tính năng của đợt 2 là vòng sửa lỗi theo kết quả chủ dự án thử tay trên Revit thật. Kế hoạch chi tiết do agent con viết
  ở `docs/nang-cap-2/ke-hoach.md` (nhánh `rvt/nang-cap-2-ke-hoach`). Cùng ngày chủ dự án dặn "triển khai luôn đi rồi
  sau đó test lại. ổn thỏa thì mới viết báo cáo tổng thể gửi lại tớ": không chờ duyệt kế hoạch, triển khai ngay khi kế
  hoạch viết xong (luồng chính kiểm và gửi chủ dự án xem song song). Cách làm như "triển khai hết kế hoạch":
  - con số dùng cột "Đề xuất" vào bảng "Con số chờ chủ dự án duyệt";
  - điểm cần chốt làm theo phương án đề xuất, ghi vào "Quyết định tự chọn";
  - đợt nâng cấp 2 không bỏ qua cách chạy của đợt 1: chỗ cắm, tối đa 3 agent viết cùng lúc, mỗi đợt có agent test khác,
    gộp, test cuối đợt;
  - đợt 2 bắt đầu sớm nhất khi không chồng file với đợt 1 và quản lý thiết bị đang chạy, theo thứ tự trong kế hoạch;
  - vòng sửa theo thử tay (V0) không chặn: chủ dự án gửi lỗi lúc nào thì làm lúc đó.
- **09/12/2026, xong một lượt mọi kế hoạch thì test lại toàn bộ, rồi báo cáo tổng quan chi tiết:** chủ dự án dặn "làm
  xong hết 1 lượt các plan thì test lại cho tớ. sau đó tổng hợp lại và gửi tớ báo cáo tổng quan chi tiết về add-in:
  tính năng, dùng cho công việc gì, ...". Luồng chính hiểu như sau.
  - **"Một lượt các plan"** gồm các kế hoạch đã duyệt:
    - chuỗi giai đoạn 0 → 7 và test tổng thể (đã xong);
    - quản lý thiết bị tới bước 17c;
    - đợt nâng cấp 1 tới bước NT;
    - đợt nâng cấp 2 tới bước test cuối đợt. Chủ dự án dặn thêm cùng ngày: "triển khai luôn đi rồi sau đó test lại.
      ổn thỏa thì mới viết báo cáo tổng thể".
  - **Bước test toàn bộ** `rvt/test-toan-bo`: chạy sau khi cả 17c, NT và bước test cuối đợt nâng cấp 2 xong. Tách từ
    commit cuối đã gộp đủ cả ba phần: quản lý thiết bị, đợt 1, đợt 2. Làm bằng agent mới, chưa viết hay test phần nào. Việc gồm:
    - rà chỗ giao nhau giữa quản lý thiết bị, skill `Admin`, các lệnh mới, xem trước và lịch sử;
    - chạy mọi kịch bản nghiệm thu, build bốn đời, chạy toàn bộ test, đọc CI, kiểm bộ cài;
    - sửa một lượt, chạy lại đủ test. Lỗi còn lại ghi vào báo cáo.
  - **Báo cáo tổng quan** (bước 18, `docs/bao-cao-tong-quan.md`): viết sau bước test toàn bộ, không viết sớm hơn.
    Điều kiện "ổn thỏa": CI xanh trên commit cuối, toàn bộ test đạt, bộ cài đạt, không còn lỗi mức cao. Còn lỗi mức cao
    sau lượt sửa thì làm thêm một lượt sửa và test, rồi mới viết báo cáo; lỗi mức thấp còn lại ghi vào báo cáo.
    Ngoài các mục ở điểm "Kết thúc" của mục "Chạy chuỗi trên cloud", báo cáo có thêm:
    - danh sách đầy đủ tính năng và lệnh, mỗi cái nói bằng lời thường: làm được gì, dùng cho công việc gì;
    - ví dụ câu gõ trong khung chat và kết quả nhận được;
    - giới hạn và an toàn: cái gì hỏi lại, cái gì không làm;
    - quản lý thiết bị và skill dùng thế nào;
    - so sánh với cách làm tay trong Revit.

    Viết cho người không biết code. Luồng chính kiểm lại rồi gửi chủ dự án bằng file.
- **09/12/2026, bộ cài thử gửi vào thread bộ cài:** luồng chính hỏi có muốn gộp tạm hai làn để có bộ cài thử sớm, chủ
  dự án chọn "Chờ bản đầy đủ" và dặn "cứ để hoàn thiện gửi tớ báo cáo tổng quan và bộ cài thử đi. Nhớ gửi bộ cài kèm
  cách cài vào đúng thread nhé". Từ đây:
  - không dựng bộ cài gộp tạm; bộ cài thử chỉ gửi một lần, khi bước test toàn bộ xong (bản cuối, đi cùng báo cáo tổng
    quan). Chủ dự án dặn thêm cùng ngày "Bỏ qua mốc 1 đi. Chỉ gửi ở mốc 2 thôi": không gửi bản lúc bước NT xong;
  - "đúng thread" là phiên bộ cài `gd6-bo-cai` (`session_01D56HmEyb8JRc1bDRZUsws2`), đang giữ thread "Lưu trữ bộ cài":
    luồng chính gửi tin cho phiên đó (nhánh, commit, lần chạy CI, tên artifact, số test, những gì có trong bản, việc
    cần thử tay); phiên đó thêm dòng vào `docs/bo-cai/DANH-SACH-BO-CAI.md`, cập nhật `HUONG-DAN-CAI-DAT.md` trên nhánh
    `rvt/luu-tru-bo-cai` và báo chủ dự án ở thread đó;
  - luồng chính kiểm lại link và artifact trước khi gửi; báo chủ dự án một dòng ở thread chính là đã gửi.
- **08/12/2026, tự làm tiếp khi hết hạn mức:** thread nào dừng vì hết hạn mức token thì khi có lại hạn mức, luồng
  chính cho làm tiếp từ đúng chỗ dừng, không hỏi lại. Luồng chính đặt lịch tự kiểm định kỳ cho việc này.
- **09/12/2026, gần chạm hạn mức thì tạm ngưng, có lại thì chạy tiếp:** chủ dự án dặn "khi gần chạm ngưỡng giới hạn
  token thì tạm ngưng và tiếp tục chạy tiếp công việc đang dở khi token được refresh lại". Từ đây:
  - **Dấu hiệu gần chạm:** Claude Code báo sắp hết hạn mức (thông báo về hạn mức sử dụng, phần trăm còn lại thấp).
    Không đo được chính xác số token còn lại; thread không tự đoán. Bị cắt đột ngột mà không có báo trước thì làm theo
    điểm "tự làm tiếp khi hết hạn mức" ở trên.
  - **Agent con và sub-thread khi thấy dấu hiệu:** làm xong bước nhỏ đang dở rồi dừng ở chỗ an toàn, không bắt đầu
    việc lớn mới (build bốn đời, chờ CI, lượt sửa mới):
    - commit phần đang làm, tiêu đề mở đầu `Tạm dừng:`, rồi đẩy lên nhánh của mình. CI của commit tạm dừng không tính
      vào 3 lượt sửa theo CI;
    - ghi mục "Tiến độ" trong bàn giao của bước: đã xong gì, đang dở gì, bước kế tiếp, lệnh cần chạy lại;
    - báo luồng chính một dòng mở đầu `TẠM DỪNG HẠN MỨC`, kèm nhánh, commit và giờ hạn mức mở lại nếu thấy.
  - **Luồng chính khi thấy dấu hiệu:**
    - không mở agent hay bước mới;
    - ghi tình hình vào `docs/ban-giao/chuoi-cloud.md` và bản ghi nhớ điều phối;
    - đặt lịch tự đánh thức vài phút sau giờ hạn mức mở lại (không biết giờ thì kiểm lại mỗi 30 phút);
    - báo chủ dự án một dòng.
  - **Khi hạn mức mở lại:**
    - luồng chính cho từng agent đã dừng làm tiếp đúng chỗ dở: nhắn lại chính agent đó, không mở agent mới làm trùng;
      agent không còn thì mở agent mới cho đúng bước đó, dặn đọc mục "Tiến độ" và commit `Tạm dừng:` cuối;
    - sau đó mới mở các bước kế tiếp. Không hỏi lại chủ dự án;
    - xoá lịch tự đánh thức đã dùng xong.
- **08/12/2026, tài khoản:** khung chat có nút Đăng nhập và Đăng xuất. Chỉ tài khoản Claude trả phí mới dùng được (chủ
  dự án nêu Pro / Max / Ultra; trang giá của Claude có đủ ba gói này và ghi gói Free không dùng được Claude
  Code, kiểm 08/12/2026).

- **10/12/2026, model mặc định Sonnet, mức medium:** chủ dự án dặn "thay đổi quy tắc toàn bộ. Dùng model Sonnet và mức
  độ suy nghĩ dùng medium cho trạng thái mặc định của toàn bộ thread". Từ đây model mặc định của mọi thread, sub-thread,
  agent con và agent phụ là Sonnet (công cụ Agent: `model: "sonnet"`, `effort: "medium"`; `create_session`: `model:
  "sonnet"`, `effort: "medium"`), kể cả luồng chính. Thay cho các chỗ ghi Opus 5.5 mức high và Fable trong file này
  (các dòng ghi model trong danh bạ và bàn giao cũ là lịch sử, giữ nguyên). Agent đã mở trước lời dặn này chạy nốt bằng
  model cũ. Phiên đang chạy không tự đổi được model của chính nó: chủ dự án đổi trong app (chọn model của phiên).
  Muốn dùng model hay mức khác cho một việc cụ thể thì chủ dự án dặn riêng. Ngày 11/12/2026 chủ dự án tự đổi phiên
  luồng chính sang Fable bằng lệnh `/model`; các thread và agent khác vẫn Sonnet mức medium.
- **01/01/2027, phiên con mở mới dùng Opus, mức high:** chủ dự án gửi từ một chat khác (bấm Allow), nguyên văn: "Quy tắc mới
  cho dự án: phiên con mở mới dùng model Opus, mức suy nghĩ high, thay cho quy tắc về model và mức suy nghĩ đang có." Từ đây mọi
  thread (phiên con) luồng chính mở mới đặt `create_session`: `model: "opus"`, `effort: "high"`; mở xong kiểm lại bằng
  `get_session`, sai thì sửa trước khi giao việc. Thay cho điểm "10/12/2026, model mặc định Sonnet, mức medium" ở trên.
  Cách hiểu của luồng chính (chưa phải lời chủ dự án): agent con và agent phụ do các phiên đó gọi ra cũng dùng Opus mức high
  (công cụ Agent: `model: "opus"`, `effort: "high"`), vì quy tắc cũ bị thay gồm cả agent; vẫn không dùng Fable cho thread
  con và agent. Phiên đã mở trước ngày này giữ model đang có; muốn đổi thì chủ dự án đổi trong app.
- **11/12/2026, nâng cấp bộ lệnh vẽ:** chủ dự án dặn "nâng cấp tối đa cho tool vẽ", "bổ sung thêm nâng cấp cải thiện
  chính vào tool vẽ 3D", rồi sau khi đọc bản tổng hợp dặn "triển khai 1 thread mới làm nhiệm vụ nâng cấp tool theo plan
  đó". Kế hoạch là `docs/cai-thien/ke-hoach-lenh-ve.md` kèm phụ lục `docs/cai-thien/lenh-ve-chi-tiet.md` trên nhánh
  `rvt/cai-thien-ke-hoach` (commit `2ef4b9e`): từ 50 lên khoảng 95 lệnh, bốn đợt, phần 3D đi trước. Chủ dự án chưa trả
  lời riêng chín câu Q1 đến Q9 và bảng số của kế hoạch: thread dùng phương án và số "Đề xuất", để một chỗ dễ đổi, ghi
  vào bảng "Con số chờ chủ dự án duyệt" và "Quyết định tự chọn"; lệnh gộp bước `run_steps` kéo lên đợt 1 (luồng chính
  đề xuất). Việc phải hỏi trước (merge hay đẩy `main`, phát hành, công khai repo, chứng thư, gửi gì ra ngoài) giữ
  nguyên. Kế hoạch cải thiện chung `docs/cai-thien/ke-hoach.md` (lời dặn Claude, khung chat, chặng cài đặt) chưa được
  dặn triển khai.
- **11/12/2026, ba thread phụ là sub-thread của luồng chính:** chủ dự án dặn "chuyển các thread QnA, Lưu trữ bộ cài,
  Quản lý thiết bị vào làm sub-thread của main-thread AIchatREVIT". Từ đây ba phiên `session_01D56HmEgcQt8BhJ6diUR2gv`
  (QnA), `session_01D56HmEyb8JRc1bDRZUsws2` (Lưu trữ bộ cài), `session_01D56HmJFmYg9z9QMjSMstzU` (Quản lý thiết bị) có
  thread cha là luồng chính `session_01D56HmEwrwTe7Jd9SEzLsum`: nhận việc từ luồng chính, báo kết quả và chuyển điểm
  cần chốt về luồng chính; chủ dự án nhắn thẳng trong thread đó thì thread vẫn trả lời. Luồng chính đã nhắn cả ba. Vị
  trí hiển thị ở thanh bên của app: luồng chính không có công cụ đổi thread cha của phiên đã tạo (hai phiên Lưu trữ bộ
  cài và Quản lý thiết bị do app desktop tạo), nên chỉ đổi được về cách làm việc.
  Cùng ngày chủ dự án dặn "mở 3 thread mới lồng dưới thread chính đi rồi chuyển nội dung sang. Tên giữ như tên tớ đã
  đổi. Sau đó xong thì xóa các thread cũ đi": luồng chính nhận bàn giao từ hai thread cũ rồi mở "AIchatREVIT: Lưu trữ bộ
  cài" (`session_01D56HmGiCiKvqsZKRgp8DRA`) và "AIchatREVIT: Quản lý thiết bị" (`session_01D56HmH8ziLaw6HwAJ9z4gW`); QnA
  vốn do luồng chính tạo nên giữ nguyên. Hai thread cũ (`…Eyb8JRc1bDRZUsws2`, `…JFmYg9z9QMjSMstzU`) được lưu trữ sau khi
  thread mới báo sẵn sàng; từ đây mọi chỗ trong file này nhắc hai id cũ hiểu là hai id mới.
  Sau đó chủ dự án dặn "lồng sub-thread QnA vào thread này": mở lại "AIchatREVIT: QnA"
  (`session_01D56HmGRj2LqYHYVgHY4sB4`) theo cùng cách, thay cho `…EgcQt8BhJ6diUR2gv`.
- **11/12/2026, nút Hoàn tác và thông báo trong khung chat:** sau bản khảo sát `docs/cai-thien/hoan-tac-khao-sat.md`
  (nhánh `rvt/lv1-ht-ks`, `df5b200`), chủ dự án chốt: nút Hoàn tác gọi lệnh Undo / Redo của chính Revit; bấm một lần lùi
  hết cả việc; phần khách tự sửa (nguyên văn) "không lùi phần sửa tay của khách. Nếu khách muốn thì hiện checkbox tick
  chọn vào mới sửa cả phần của khách"; và (nguyên văn) "tất cả các thông báo từ add-in phải thực hiện trong khung chat.
  không hiển thị ra ngoài. nếu khách chat gì thì phải yêu cầu khách hoàn thành xác nhận trước rồi mới thực hiện tác vụ
  khác". Phạm vi chủ dự án chọn: "Tất cả những gì chuyển được", gồm cả hộp xác nhận lệnh xoá / sửa nhiều / xuất file và
  hộp hỏi xem ảnh view (trước đây là hộp thoại của Revit); được giữ ngoài khung chat: hộp chọn / lưu file của Windows và
  thông báo khi khung chat chưa mở được. Xác nhận vẫn do mã add-in hỏi và chờ người dùng bấm; Claude và skill không tự
  bấm được; khung chat đóng thì không tự đồng ý. Chưa trả lời, đang dùng đề xuất: lượt sau báo Claude là đã hoàn tác;
  chờ 20 giây mỗi bước, tối đa 60 bước.
- **11/12/2026, cửa sổ soạn skill và cửa sổ Giới thiệu:** sau bước LV1-TB, luồng chính hỏi, chủ dự án chọn: cửa sổ
  soạn skill "Giữ cửa sổ riêng" (ngoại lệ thứ ba được ở ngoài khung chat, cùng hộp chọn / lưu file của Windows và thông
  báo khi khung chat chưa mở được); cửa sổ Giới thiệu "Bỏ cửa sổ, nút mở Cài đặt": nút Giới thiệu trên ribbon mở khung
  chat ở mục Cài đặt > Kiểm tra hệ thống, mục này có đủ số phiên bản add-in và nút Chép; khung chat không mở được thì
  dùng thông báo dự phòng, không dựng lại cửa sổ. Làm trong bước gộp đợt 1.
- **11/12/2026, CI ngừng vì thanh toán GitHub:** GitHub Actions không nhận job ("recent account payments have failed or
  your spending limit needs to be increased"). Luồng chính hỏi, chủ dự án chọn: "Tạm chạy local, chủ dự án xem Billing
  sau" và "Chỉ chạy CI ở nhánh test và bước gộp". Từ đây: thread test trên máy cloud (build bốn đời, test net10.0, biên
  dịch ba nền) và báo "ĐẠT phần local, chờ CI"; không bấm re-run lặp, không lách. `ci.yml` chỉ tự chạy khi đẩy nhánh
  test (`rvt/…-test`) và nhánh gộp; không bỏ test nào. Khi Billing xong, luồng chính cho chạy lại CI trên tip các nhánh
  test và gộp còn thiếu kết quả.
- **11/12/2026, duyệt cuối đợt 1 lệnh vẽ** (hỏi bằng nút bấm, 8 câu, chủ dự án chọn cả 8 phương án đề xuất; nhánh cuối
  `rvt/lv1-gop-test` @ `4ecd157`): cầu thang tự thêm lan can (mặc định BẬT); `run_steps` quá 8 phút thì huỷ và hoàn
  tác cả nhóm; hộp cắt hai góc ngược thì báo lỗi; thẻ thông báo giữ tới khi bấm Đóng; lời màn hình lần chạy đầu đổi
  "Revit hiện hộp hỏi lại" thành "khung chat hiện thẻ hỏi lại" (tăng `PrivacyVersion`); các con số mục 5 của
  `docs/ban-giao/lv1-gop.md` dùng số đề xuất (300 phần tử mỗi kế hoạch, thẻ hết giờ 210 giây, chống bấm đúp 0,5 giây,
  tạo thừa 0, 60 phòng, trần = cao tầng − 500 không dưới 2 600, 4 góc mỗi lần chụp, tường 220 / 110 mm, 2–40 bước,
  8 phút, 630 giây, hoàn tác 20 giây mỗi bước, tối đa 60 bước). Hai công tắc (Hoàn tác, nạp lệnh khi cần) vẫn mặc định
  TẮT tới khi chủ dự án thử đạt.
- **11/12/2026, build trên tài khoản `truongbk`** (chủ dự án dặn, vì CI của `Tieudao-dot` bị chặn do thanh toán): chủ dự
  án tạo repo riêng tư `truongbk/AIchatREVIT-build`, cho phiên luồng chính đẩy nhánh lên đó để chạy CI và lấy bộ cài.
  Repo đó **chỉ để build**: không làm việc, không sửa mã ở đó; mã gốc vẫn ở `Tieudao-dot/ClaudeREVIT`. Repo đó phải giữ
  riêng tư. Lần đầu: run `48778603591` (commit `5ba3461` = mã `ff1cc5a` + 1 dấu cách README + 1 dòng ghi chú `ci.yml`)
  xanh ở lần chạy 2; lần 1 hỏng test chập chờn `DeviceServiceTests.TwoRevitSessions_ShareOneStateFile` (net48), cần sửa.
- **11/12/2026, bộ cài thử chỉ một bản** (chủ dự án dặn): "bộ cài thử" từ nay chỉ là bản KHÔNG có quản lý thiết bị
  (`AIchatREVIT-Setup-<bản>-thu.exe`). Gửi chủ dự án và thread Lưu trữ bộ cài chỉ bản này kèm thông tin; không chia
  hai bản nữa. Bản có quản lý thiết bị CI vẫn build để test, không phát.
- **14–15/12/2026, CI máy riêng và đợt UX 2** (chủ dự án chốt): CI chạy ở repo build `truongbk/AIchatREVIT-build`, chọn
  máy bằng biến repo `CI_RUNNER` (máy Windows riêng của chủ dự án, hướng dẫn `docs/huong-dan-may-ci-rieng.md`); sáu ý cải
  thiện CI đã làm (`rvt/ci-cai-thien-test` @ `1129b8a`, bước nặng dời sang lần chốt). Đợt UX 2: làm 14 ý của
  `docs/cai-thien/de-xuat-ux.md` (mục 8 ghi chốt), bỏ U5, U7, U17, U18; con số dùng cột đề xuất; ba đợt A, B, C theo "Quy trình gọn"
  (`rvt/ux2-a`, `-b`, `-c`, rồi `rvt/ux2-gop-test`).
- **15/12/2026, đợt UX 2 xong với 13 ý:** `rvt/ux2-gop-test` @ `75888bb`, CI chốt xanh ở repo build (lần chạy `49504617582`,
  4202/4202 trên ba nền), bộ cài thử đã gửi chủ dự án; chưa chạy trên Revit thật và Claude Code thật. U8 để lại, làm sau
  khi chủ dự án thử trên Revit thật. Chủ dự án chốt trong lúc làm (nút bấm): chỉ giữ dòng "Đã dùng skill"; cỡ chữ áp mọi
  cửa sổ; "Cuộc trò chuyện mới" khi đang chạy thì chuột và phím tắt đều hỏi lại; Esc khi Cài đặt / Trợ giúp mở chỉ đóng
  cửa sổ; giữ nút "Hoàn tác việc này" kèm hướng dẫn Ctrl+Z; thêm nút "Mẫu câu" ở thanh trên; bấm Dừng vẫn hiện thẻ "Đã
  tạo"; file lịch sử mỗi dự án 8 MB; đổi tên cuộc trò chuyện tối đa 60 ký tự (cho trùng tên, ký tự lạ gộp một dòng, tên
  trống giữ tên cũ, lịch sử tắt hoặc file chưa lưu thì nút mờ); lượt xem trước xong thì tin chờ không tự gửi; đồng ý các
  chỗ đổi nội dung test cũ. Lời văn mới còn chờ duyệt (bảng trong `docs/ban-giao/ux2-*.md`). Chi tiết ở
  `docs/ban-giao/ux2-a.md`, `ux2-b.md`, `ux2-c.md`, `ux2-gop-test.md`, checklist `docs/checklist-ux2.md`.
- **15/12/2026, có vấn đề thì báo ngay, không tự quyết cách xử lý:** chủ dự án dặn "có vấn đề gì báo cáo luôn cho tớ
  khi xảy ra. không được tự quyết cách xử lý nữa". Từ đây, với mọi thread và agent con: gặp vấn đề (lỗi build, test hay
  CI đỏ, bị chặn, kết quả khác dự kiến, việc phát sinh ngoài phạm vi, điểm phân vân về cách làm) thì dừng phần bị ảnh
  hưởng và báo ngay lên luồng chính; luồng chính báo chủ dự án ngay lúc đó, kèm các cách xử lý và cách đề xuất, rồi chờ
  chủ dự án chọn. Không tự chọn cách xử lý rồi báo sau; không gom vấn đề đến cuối đợt mới báo. Phần việc không bị ảnh
  hưởng vẫn làm tiếp. Lời dặn này thay cho cách "chọn cách rẻ, an toàn, đổi lại được rồi ghi vào Quyết định tự chọn" ở
  các điểm trước (phần "với mọi thread", danh sách ví dụ vấn đề và "phần không bị ảnh hưởng vẫn làm tiếp" là cách hiểu
  của luồng chính).
- **15/12/2026, trợ lý tên AIchatREVIT, bỏ màn hình đồng ý dữ liệu:** chủ dự án dặn "đổi các phần nhắc đến Claude sang tên
  của add-in là AIchatREVIT cho tớ. xác định tên của cậu là vậy. Không nhắc gì đến Claude. Ví dụ: Claude đang thực hiện...
  -> AIchatREVIT". Luồng chính xác nhận lại bằng nút bấm, chủ dự án chốt:
  - đổi trên toàn bộ add-in: mọi chữ khách thấy đang ghi "Claude" với nghĩa trợ lý đang làm việc thành "AIchatREVIT" (cả
    câu cũ lẫn câu mới của UX 2, nhãn người nói trong file xuất);
  - giữ chữ "Claude" ở các chỗ về tài khoản: cài Claude Code, đăng nhập, đăng xuất, gói cước, hạn mức;
  - trợ lý tự xưng là AIchatREVIT khi trả lời; bị hỏi thẳng có phải Claude không thì không chối, không nói điều sai;
  - màn hình lần chạy đầu (chủ dự án tự gõ): "Bỏ lời giới thiệu đó kèm nút đồng ý đi. Thay vào đó là giới thiệu về add-in
    kèm thông tin của tớ, version hiện tại của add-in"; mục "Dữ liệu và quyền riêng tư" để khách tự xem: "Bỏ hẳn, không nói
    ở đâu" (luồng chính đã nêu rủi ro về dữ liệu cá nhân và điều khoản của Anthropic; việc hỏi người hiểu luật và hỏi
    Anthropic trước khi phát hành vẫn là việc của chủ dự án);
  - màn hình giới thiệu hiện lần đầu mở khung chat, xem lại được trong Cài đặt; trường nào trống thì không hiện. Thông
    tin chủ dự án đưa: tên "Mr. Truong", số "0344644415"; câu giới thiệu công dụng do luồng chính soạn, chờ duyệt cùng lời
    văn.
  Điểm này thay cho phần "giữ nguyên chữ Claude, Claude Code" của điểm đổi tên 09/12/2026 ở chỗ khách thấy (tên trong mã,
  tên lệnh, mô tả lệnh tiếng Anh cho Claude đọc giữ nguyên) và thay cho màn hình lần chạy đầu của giai đoạn 4. Trang báo
  dữ liệu trong bộ cài bản có quản lý thiết bị (Đ7, Đ17) chưa được hỏi: giữ nguyên tới khi chủ dự án quyết.
- **15/12/2026, số phiên bản và bộ cài báo phiên bản:** chủ dự án dặn "check lại các tạo và gửi bộ cài. Tớ muốn link cậu gửi
  tớ click vào là sẽ tự động download bộ cài luôn. Thêm nữa phải báo cáo version của bộ cài ở giai đoạn chạy setup bộ cài
  cho tớ". Chốt cùng ngày:
  - cách đánh số (chủ dự án tự gõ): "tên phiên bản: 2 số cuối năm. tháng. phiên bản trong tháng. Ví dụ năm 2026 tháng 12 bản
    số 10 sẽ là 26.12.10". Sang tháng mới số thứ tự về 1; tháng không thêm số 0 đằng trước (27.1.1). Hai bộ cài thử đã gửi
    trong tháng 12/2026 (11/12 và UX 2, file mang số 0.0.1) tính là 26.12.1 và 26.12.2; bộ cài kế tiếp là 26.12.3. Số vẫn
    chỉ ghi ở `<Version>` của `Directory.Build.props`; mỗi bộ cài gửi chủ dự án tăng một số;
  - khi chạy bộ cài: số phiên bản hiện ở tiêu đề cửa sổ ("Cài đặt AIchatREVIT 26.12.3"), trang chào ("Phiên bản …, build
    ngày …"; máy đang có bản cũ thì thêm "đang cài: …, sẽ nâng lên …") và trang hoàn tất ("Đã cài AIchatREVIT …");
  - link tải: chủ dự án chọn link tải thẳng file `.exe` qua Releases của repo build riêng tư, tức cho phép tag và release
    trên `truongbk/AIchatREVIT-build` cho bản thử. Phiên cloud của luồng chính bị GitHub từ chối tạo release (thử
    15/12/2026); cách làm đang chờ chủ dự án chọn;
  - câu giới thiệu trên màn hình giới thiệu (chủ dự án chọn): "Trợ lý AI giúp bạn dựng và chỉnh mô hình Revit bằng lời nói
    tự nhiên."
- **15/12/2026, chốt thêm về tên trợ lý** (chủ dự án, nút bấm; ngoặc kép là tự gõ):
  - câu báo lỗi đang ghi "Claude Code" như người đang làm việc đổi thành "AIchatREVIT"; câu khuyên cài lại, cập nhật vẫn
    ghi "Claude Code";
  - câu về dịch vụ: "không spam quá nhiều cụm từ AI. Thay vào đó dùng các cụm từ như add-in, máy chủ, mô hình không đi kèm
    đích danh" (vd "Máy chủ đang quá tải", "Theo mặc định");
  - thẻ hỏi xem ảnh view giữ, lời đổi thành "AIchatREVIT muốn xem ảnh của view «…» để phân tích. Cho phép gửi ảnh này?"
    (chủ dự án: "cách dùng văn như vậy dẫn đến user nghĩ thông tin dự án và chat của họ bị lộ ra ngoài"); không viết điều
    sai về nơi ảnh đi;
  - trợ lý bị hỏi thẳng có phải Claude không thì chỉ nói tên AIchatREVIT, không xác nhận, không chối;
  - đồng ý hệ quả của việc bỏ màn hình đồng ý: bỏ chặn gửi khi chưa đồng ý, thẻ "Bắt đầu" còn 2 bước, đổi nội dung các
    test lần chạy đầu;
  - màn hình giới thiệu gộp với lời chào: liên hệ mặc định ghi sẵn, Sheet có điền thì dùng của Sheet (đã thay cùng ngày:
    liên hệ chỉ ghi sẵn, gỡ hẳn khỏi Sheet, xem các chốt lượt ba đến lượt bảy bên dưới);
  - bộ cài: câu "AIchatREVIT chạy Claude Code…" đổi thành "Để dùng AIchatREVIT, máy cần cài Claude Code và đăng nhập tài
    khoản Claude trả phí."; checklist cũ để vậy;
  - **hướng mới cho bản chính thức có quản lý thiết bị** (chủ dự án tự gõ, CHƯA làm, việc riêng, phải khảo sát và hỏi lại
    trước): "thông tin thiết bị sẽ gửi về khi khách tải và chạy setup file. Khi file chạy setup lần đầu sẽ gửi thông tin
    khách kèm gửi email về key để mở quá file cài đặt sau đó tớ sẽ gửi key cài đó cho khách nhập vào mới bắt đầu chạy cài
    đặt được. Bản thử sẽ không có phần này, chỉ bản chính thức sau này liên kết với app script mới có". Hướng này khác Đ7,
    Đ17 (kích hoạt và nhập key trong khung chat);
  - link tải: phiên cloud bị cấm tạo release; luồng chính không dựng bước CI để làm thay việc bị cấm. Dùng link artifact
    (`.zip`) của lần chạy CI, hoặc chủ dự án tự tạo release.
- **15/12/2026, chốt lượt ba về tên trợ lý** (chủ dự án, nút bấm; ngoặc kép là tự gõ), sau báo cáo `rvt/ten-tro-ly` @
  `aff7f53`:
  - cách xưng: "chỉ xưng tên lần đầu. Sau đó đổi cách xưng thành Tớ / Mình"; chủ dự án chọn từ "mình", gọi khách là
    "bạn". Áp dụng cả chữ của add-in và câu trả lời của trợ lý (thêm lời dặn vào `RevitRules.Text`);
  - liên hệ: "bỏ phần đó ở sheet đi. sau này chỉ xuất hiện ở màn hình giới thiệu. Không cần sửa đổi hay cập nhật nên
    không giữ ở sheet". Liên hệ chỉ ghi sẵn ở `AddinInfo`; câu "Đã có bản mới … Liên hệ …" cũng dùng liên hệ ghi sẵn.
    Phạm vi sửa ở phần quản lý thiết bị (add-in, máy chủ, tài liệu) chờ thread báo rồi hỏi chủ dự án;
  - thẻ hỏi ảnh: bỏ dòng chữ nhỏ bên dưới, chỉ còn câu hỏi và ba nút;
  - hai test khoá lời văn màn hình đồng ý cũ: chấp nhận xoá; câu bước 2 của `installer/HuongDan.txt`: giữ câu mới;
  - mục Giới thiệu trong Cài đặt luôn hiện;
  - bản có quản lý thiết bị: tạm giữ bước báo dữ liệu trong khung chat, quyết lại khi làm hướng mới; bỏ câu "Nội dung
    chat vẫn chỉ đi tới Anthropic qua Claude Code như đã nói ở bước trước.";
  - chữ rê chuột trên ribbon đổi thành "Để dùng AIchatREVIT, máy cần cài Claude Code và đăng nhập tài khoản Claude trả
    phí."; dòng chế độ thử đổi "(chưa nối Claude)" thành "(chưa nối bên trả lời thật)";
  - số phiên bản: test đỏ `ProjectNameTests` sửa bằng viết lại câu; thiếu ngày build thì dừng báo lỗi; cài lại cùng bản
    không hiện dòng "Đang cài…".
- **15/12/2026, chốt lượt bốn về tên trợ lý** (chủ dự án, nút bấm), sau báo cáo `rvt/ten-tro-ly` @ `dffc1ca`:
  - liên hệ ở Sheet: gỡ hẳn khỏi máy chủ, add-in và tài liệu, làm luôn trong đợt này trước bản thử 26.12.3 (quy trình
    đầy đủ vì chạm quản lý thiết bị; chủ dự án phải dán lại mã Apps Script). Thẻ chặn khi hết hạn dùng liên hệ ghi sẵn;
  - "lần đầu xưng tên" tính theo từng câu / từng dòng: tiêu đề thẻ không tính, dòng đầu thẻ xác nhận giữ "AIchatREVIT
    muốn …"; Trợ giúp và dòng trạng thái giữ tên; ô "Tắt hẳn…" của thẻ hỏi ảnh giữ tên; nút mở thư mục xuất đổi câu hai
    thành "Mình chỉ xuất file vào …"; bốn câu cùng thẻ xác nhận đổi sang "mình": giữ;
  - lời bước dữ liệu thiết bị: tăng số bản lời 1 → 2, sửa "cửa sổ Giới thiệu" thành "mục Giới thiệu trong Cài đặt";
  - lời dặn trợ lý xưng "mình", gọi "bạn" khi trả lời tiếng Việt: duyệt; chưa thử với Claude Code thật.
- **15/12/2026, chốt lượt năm về gỡ liên hệ khỏi Sheet** (chủ dự án, nút bấm; ngoặc kép là tự gõ): xoá 3 test chỉ kiểm phần
  bị gỡ, sửa 17, thêm test lệch phiên bản; hai ô cũ "Tên liên hệ", "Zalo / số điện thoại" trong Sheet đang có: mã tự xoá
  khi chạy "Kiểm tra máy chủ" (chỉ đúng hai ô đó); chữ rê chuột nút gửi yêu cầu kích hoạt đổi thành "mục Giới thiệu trong
  Cài đặt"; thẻ "Phiên bản mới": "bỏ chữ để nhận file cài đổi thành để được hỗ trợ".
- **15/12/2026, chốt lượt sáu về gỡ liên hệ khỏi Sheet** (chủ dự án, nút bấm), sau `rvt/ten-tro-ly` @ `5b8579e`: hai ô cũ
  trong Sheet thì mã xoá hẳn dòng (không để dòng trống); câu thẻ lời chào đổi thành "… để được hỗ trợ."; chấp nhận số
  test sửa thực tế (xoá vẫn đúng 3); hướng dẫn dựng Sheet đổi "cửa sổ Giới thiệu" thành "mục Giới thiệu trong Cài đặt".
- **15/12/2026, chốt lượt bảy về gỡ liên hệ khỏi Sheet** (chủ dự án, nút bấm), sau `rvt/ten-tro-ly` @ `d8a8a5b`: dòng ô liên
  hệ cũ có công thức thì vẫn xoá (khác đề xuất của thread); lời dòng báo ở "Kiểm tra máy chủ" dùng như đề xuất.
- **15/12/2026, chốt sau lượt test độc lập "Tên trợ lý"** (chủ dự án, nút bấm), `rvt/ten-tro-ly-test` @ `a9fe645`: bỏ hẳn câu
  "AIchatREVIT chạy Claude Code đã cài trên máy này; …" ở tin đầu cuộc trò chuyện; sửa ba test sinh cảnh báo biên dịch;
  sửa chú thích và tài liệu cũ cho khớp; thêm test canh lời bước dữ liệu thiết bị (đổi lời mà quên tăng số bản thì đỏ).
- **15/12/2026, xong đợt "Tên trợ lý", bản thử 26.12.3** (chủ dự án, nút bấm): bỏ câu trên thì tin đầu chỉ còn dấu chấm,
  chủ dự án chọn "Bỏ luôn tin đầu": cuộc trò chuyện với Claude Code không còn tin đầu, không còn chữ rê chuột ở dòng trạng
  thái (chế độ thử không nối bên trả lời vẫn giữ tin đầu). Commit gộp `d6dafd3` ghi tác giả "Claude" thay vì `Tieudao-dot`:
  chủ dự án chọn "Để nguyên, ghi nhận", không viết lại lịch sử; từ đây thread đặt danh tính git trước mọi commit, kể cả
  commit gộp. Tip cuối `rvt/ten-tro-ly-test` @ `69168e8`; CI trên repo build xanh (lần chạy `49536709917`: 4238 bài × 3
  nền, máy chủ 164 bài, thử cài thật đạt); bộ cài thử `AIchatREVIT-Setup-26.12.3-thu.exe` đã gửi chủ dự án. Còn chờ chủ
  dự án: thử tay trên Revit thật (`docs/checklist-ten-tro-ly.md`), duyệt bảng câu chữ
  (`docs/ban-giao/ten-tro-ly-loi-van.md`), dán `MayChu.js` mới vào Apps Script.
- **15/12/2026, link bộ cài chỉ để ở thread Lưu trữ** (chủ dự án tự gõ): "quy tắc là link kèm hướng dẫn tải về phải để
  trong sub-thread Lưu trữ. Tại sao lại đẩy ra thread chính". Từ đây link tải bộ cài, file cài và hướng dẫn tải về chỉ
  nằm trong thread Lưu trữ bộ cài; luồng chính chuyển thông tin sang đó, ở thread chính chỉ báo "đã có bản mới, xem thread
  Lưu trữ" kèm kết quả kiểm, không dán link, không gửi file cài.
- **15/12/2026, cách hiểu và giữ lời dặn** (chủ dự án dặn bổ sung sau khi luồng chính gửi link và file cài ra thread chính;
  nguyên nhân là luồng chính hiểu "gửi vào thread Lưu trữ" thành "gửi thêm", không ghi lời dặn thành quy tắc, rồi làm
  theo danh sách việc tự ghi mà không đối chiếu lời dặn gốc):
  - lời dặn "gửi / để X ở thread Y" nghĩa là X chỉ nằm ở Y, không gửi thêm ở nơi khác. Chưa rõ phạm vi thì hỏi chủ dự án
    bằng câu hỏi có lựa chọn trước khi gửi, không tự chọn cách hiểu rộng hơn;
  - lời dặn nào sẽ lặp lại ở các lần sau (nơi gửi, cách gửi, cách đặt tên, cách báo cáo) thì ghi vào file này ngay lần đầu
    nhận, kèm nguyên văn và ngày; không chỉ làm theo từng lần rồi dựa vào trí nhớ;
  - trước khi gửi kết quả cho chủ dự án hay chuyển sang thread khác, đối chiếu lại lời dặn gốc và file này. Danh sách việc
    tự ghi và bản tóm tắt cuộc trò chuyện chỉ để nhắc việc, không thay cho lời dặn gốc;
  - lời dặn sau không tự nới lời dặn trước. Thấy hai lời dặn có vẻ khác nhau thì hỏi chủ dự án, không suy diễn;
  - phát hiện mình đã làm sai một lời dặn thì báo ngay, nói rõ sai ở đâu và từ lần nào.
- **15/12/2026, hai repo công khai là chủ ý** (chủ dự án, nút bấm): chủ dự án tự đổi `Tieudao-dot/ClaudeREVIT` và repo
  build `truongbk/AIchatREVIT-build` sang công khai; luồng chính kiểm thấy và hỏi lại, chủ dự án chọn "Cả hai công khai,
  chủ ý". Từ đây quy tắc "repo phải ở chế độ riêng tư, thấy công khai thì dừng, báo" và điều kiện "repo build phải riêng
  tư" không còn áp dụng; các thread đẩy nhánh như thường. Vì ai cũng đọc được repo, các quy tắc ở mục "Bí mật và dữ
  liệu" càng phải giữ chặt: không khóa, không bí mật, không email chủ dự án, không file Autodesk, không `.rvt` trong
  commit, tài liệu hay nhật ký CI. Tạo tag, Release vẫn phải hỏi trước.
- **15/12/2026, quy trình đăng bản dùng thử** (chủ dự án dán bản mô tả quy trình của một plugin khác của mình và hỏi "áp
  dụng cách tạo bản dùng thử theo quy trình này được không"; chỉ dùng đúng bản mô tả đó làm mẫu, không mở repo kia). Chốt
  bằng nút bấm:
  - đăng ở repo build `truongbk/AIchatREVIT-build` ("Repo build AIchatREVIT-build");
  - CI đăng khi gộp vào một nhánh riêng tên `ban-thu`, không phải `main` ("Khi gộp vào nhánh riêng");
  - tên file có số phiên bản, ví dụ `AIchatREVIT-Setup-26.12.3-thu.exe` ("Có số phiên bản"); bản đăng là bản thử không
    quản lý thiết bị;
  - bản đầu tiên giữ số 26.12.3 ("Giữ 26.12.3");
  - cách chạy: thread nâng số phiên bản và chuẩn bị nhánh; chủ dự án đồng ý thì tự bấm Merge vào `ban-thu` trên GitHub; CI
    build bốn đời, chạy toàn bộ test, đóng gói, tính SHA-256; thấy số phiên bản chưa từng đăng thì đăng Pre-release tên có
    chữ "(bản thử)", thẻ `v<số phiên bản>`; phần mô tả ghi link tải, dung lượng, SHA-256. Link dạng
    `https://github.com/truongbk/AIchatREVIT-build/releases/download/v<số>/AIchatREVIT-Setup-<số>-thu.exe`;
  - luồng chính và thread không tự gộp vào `ban-thu`, không tự tạo thẻ hay Release: việc đăng do cú bấm Merge của chủ dự án
    kích. Link và hướng dẫn tải chỉ nằm ở thread Lưu trữ.
- **16/12/2026, chốt chi tiết quy trình đăng bản dùng thử** (chủ dự án, nút bấm), sau báo cáo phần 1 `rvt/dang-ban-thu` @
  `0799cc3`:
  - nhánh `ban-thu` do chủ dự án tự tạo trên web GitHub; lúc tạo CI build và đăng luôn 26.12.3 ("Đăng luôn 26.12.3");
  - mỗi bản mới chủ dự án tự đẩy thẳng vào `ban-thu`, không qua yêu cầu gộp, không khoá nhánh ("Cậu đẩy thẳng"; đây
    không phải phương án luồng chính đề xuất);
  - lần đăng nào cũng chạy đủ test và các bước nặng kể cả thử cài thật, thiếu bước nào thì không đăng ("Chạy đủ, có thử
    cài thật"); máy CI riêng muốn đăng thì phải bật cho phép thử cài;
  - quên nâng số phiên bản: CI vẫn xanh, đầu trang kết quả ghi nổi bật "số này đã đăng, không đăng lại" ("Xanh, kèm ghi
    chú nổi bật");
  - "Duyệt cả 6" điểm kỹ thuật: thêm job đăng vào `ci.yml` sẵn có (không build hai lần); đăng bằng `gh` với
    `GITHUB_TOKEN` của lần chạy, không dùng action bên thứ ba; `contents: write` chỉ ở job đăng; đăng nháp trước, kiểm đủ
    file rồi mới công bố; chỉ đăng đúng file `AIchatREVIT-Setup-<số>-thu.exe`; mô tả ghi câu báo trước Windows cảnh báo
    vì chưa ký số.
- **16/12/2026, chốt thêm về đăng bản dùng thử** (chủ dự án, nút bấm), sau `rvt/dang-ban-thu` @ `c27ba92`: web GitHub
  không có nút "đẩy thẳng" vào nhánh, nên mỗi bản mới chủ dự án xoá nhánh `ban-thu` rồi tạo lại từ nhánh nguồn ("Xoá
  nhánh rồi tạo lại"; thay cho "Cậu đẩy thẳng" ở mục trên). Ba bước phụ vốn được phép hỏng (thử cổng 127.0.0.1, thử PDF,
  chụp ảnh giao diện) phải được chạy, nhưng hỏng thì vẫn đăng kèm cảnh báo ở trang kết quả ("Vẫn đăng, kèm cảnh báo");
  build, test và thử cài thật vẫn bắt buộc đạt.
- **16/12/2026, tạm dừng việc đăng bản dùng thử** (chủ dự án tự gõ): "Tạm thời dừng việc tạo nhánh để build bản thử cho
  tớ". Luồng chính hiểu là dừng toàn bộ việc dựng quy trình đăng bản thử qua nhánh `ban-thu` (nhánh `rvt/dang-ban-thu`, tip
  đã kiểm `c27ba92`); thread dừng, giữ nguyên phần đã làm, không ai tạo nhánh `ban-thu`, không đẩy gì lên repo build cho
  việc này. Làm tiếp khi chủ dự án dặn. Các chốt ở hai mục 16/12 phía trên giữ nguyên để dùng lại.
- **22/12/2026, UX / UI khung chat đợt 3** (chủ dự án): dặn "lên plan cải thiện UX, UI cho khung chat cho tớ"; rồi "bổ
  sung thêm cho tớ ý làm gọn thanh phía trên khung chat và phía dưới phần suggest làm gọn lại chỉ để trong 1 dòng thôi";
  rồi "giao đến 1 sub-thread mới làm gói 1 và gói 2 cho tớ". Kế hoạch ở `docs/cai-thien/ke-hoach-ux3.md` (bản khảo sát
  kèm file, dòng mã: `ke-hoach-ux3-khao-sat.md`). Chốt bằng nút bấm:
  - ý 1 bảng trong câu trả lời: tối đa "30 hàng, 8 cột", phần còn lại lấy bằng nút Chép;
  - ý 2 nút Chép luôn thấy, "Chép mã" cho khối mã; "Đã chép" hiện 2 giây;
  - ý 3 "Một lúc một bảng": mở bảng mới thì bảng đang mở tự đóng, giữ chữ đang gõ dở; vùng thẻ phía trên tối đa 40 %
    chiều cao khung chat, vượt thì cuộn;
  - ý 4 nút "↓ Có tin mới";
  - ý 5 đồng hồ thời gian đã chạy ở dòng trạng thái: "Hiện ngay từ đầu" (không phải từ giây thứ 10 như đề xuất);
  - ý 6 nhãn tin trả lời: "Trợ lý" (không phải "AIchatREVIT" như đề xuất); file xuất cuộc trò chuyện đổi sang "Trợ lý"
    cho khớp. Dòng trạng thái và bảng Trợ giúp giữ như chốt 15/12;
  - ý 7 thêm ảnh chụp giao diện (các thẻ UX 2, ý mới, cỡ 240 px, nhiều thẻ mở);
  - ý 8 thanh nút phía trên một dòng: luôn thấy "Cuộc mới, Cài đặt, ?"; Skill vẽ, Lịch sử, Mẫu câu vào "Thêm ▾";
  - ý 16 phần gợi ý phía trên ô nhập đúng một dòng; câu không vừa thì "Nút +N mở danh sách";
  - ý 9 khối "Bắt đầu nhanh" ở màn hình trống: "Có, bỏ chỗ trùng", 5 câu gợi ý;
  - ý 10 thẻ cần quyết nổi hơn: "Không đổi", KHÔNG làm;
  - ý 11 giờ trên từng tin; ý 12 tin của khách dài hơn 12 dòng thì gập, có "Xem thêm" ("Duyệt cả ba" con số: 2 giây, 5
    câu, 12 dòng);
  - Gói 3 (ý 13, 14, 15) chưa làm.
  Không ý nào đụng cổng an toàn, hoàn tác, bộ cài, quản lý thiết bị nên đi quy trình gọn. Câu chữ mới chờ duyệt trong
  bảng lời văn của bàn giao.
- **22/12/2026, chốt thêm UX 3** (chủ dự án, nút bấm), sau khi thread UX 3 báo ý 9 và ý 16 chồng nhau (câu gợi ý hiện chỉ
  hiện khi cuộc trò chuyện trống): "Trống: khối; sau đó: 1 dòng" — cuộc trò chuyện trống thì hiện khối "Bắt đầu nhanh",
  sau khi đã chat thì phía trên ô nhập có một dòng gợi ý kèm "+N" (gợi ý hiện cả sau tin đầu là hành vi mới). "Phần
  suggest" là "Chỉ khối Gợi ý câu lệnh" (bỏ tiêu đề và dòng nhắc; các thanh khác giữ nguyên). Số câu gợi ý "Giữ 6 như
  hiện nay": số 5 ở mục trên do luồng chính ghi sai là "số đang dùng", nay thay bằng 6.
- **22/12/2026, chốt sau đợt A của UX 3** (chủ dự án, nút bấm), `rvt/ux3` @ `a997b41`: agent đẩy mã khi còn 1 test đỏ rồi
  sửa xong mới báo: "Giữ bản sửa, nhắc thread" (test đỏ thì không đẩy; báo trước rồi mới sửa). "Duyệt cả 4" chi tiết bảng:
  ô rộng tối đa 240, dài hơn xuống dòng trong ô; "30 hàng" không tính hàng tiêu đề; hàng thừa ô dồn chữ vào ô cuối, bảng
  lệch hiện nguyên chữ; nút Chép lúc chưa rê chuột mờ 55 %. Lỗi tự cuộn có sẵn (thẻ hiện phía dưới làm thôi tự cuộn):
  "Sửa luôn". Lời văn đợt A: "Duyệt" ("Chép mã", "Chép đoạn mã này.", "Đã chép", "↓ Có tin mới", "Xuống cuối cuộc trò
  chuyện.", "Còn N hàng, bấm Chép để lấy cả bảng." cùng hai biến thể cột, đồng hồ "· 0:42").
- **22/12/2026, chốt sau đợt B của UX 3** (chủ dự án, nút bấm): test cũ đòi thanh nút xuống dòng khi hẹp: "Đổi thành canh
  'một dòng'" (giữ test, đổi nội dung và tên); một test khác chỉ đổi tên. Nút "Cuộc trò chuyện mới": "Đổi luôn thành 'Cuộc
  mới'" (khác đề xuất chờ xem ảnh). Mục Skill vẽ: "Tính chung vào 40%". Trợ giúp ghi "(bấm Thêm ▾ rồi Skill vẽ, hoặc gõ /
  rồi chọn skill)". "Duyệt": nút thanh trên đệm hai bên 6, bỏ bề rộng tối thiểu. "Duyệt cả ba": khối "Bắt đầu nhanh" ẩn
  khi ô nhập có chữ; Cài đặt và Lịch sử ngoài luật "một lúc một bảng"; Esc đóng "Thêm ▾", Lịch sử, "+N" trước, không dừng
  việc đang chạy. Lời văn đợt B "Duyệt": "Thêm ▾" ("Mở Skill vẽ, Lịch sử, Mẫu câu."), "Bắt đầu nhanh", "Xem trợ giúp",
  "Xem các câu ở khối “Bắt đầu nhanh”", "+N" ("Xem cả danh sách gợi ý (còn N câu chưa hiện)."), "Điền câu này vào ô nhập
  (chưa gửi).". Dòng gợi ý sau khi đã chat theo quy tắc sẵn có trong mã, không có nút tắt riêng (đã báo, chủ dự án chưa có
  ý khác).
- **22/12/2026, chốt sau đợt C của UX 3** (chủ dự án, nút bấm), `rvt/ux3` @ `ba3d00a`: chữ "Cuộc mới": "Chỉ sửa câu gọi
  tên nút" (câu báo cuộc trò chuyện quá dài đổi thành 'Bấm "Cuộc mới"…' kèm bài test đòi chữ cũ, sửa một dòng README; các
  chỗ khác nhắc "cuộc trò chuyện mới" giữ nguyên). Bài test chập chờn của UX 2 (tin xếp hàng chờ gửi): "Sửa cách bài test
  lấy lượt", không đổi điều được kiểm. Ảnh giao diện trên CI (50 cảnh): "Để nguyên", không sửa `ci.yml`. "Duyệt cả": giờ
  trên tin "14:32", khác ngày "21/12/2026 14:32"; "Xem thêm" / "Thu gọn"; tin Hệ thống cũng có giờ; giờ của câu trả lời là
  lúc bắt đầu lượt; file xuất không ghi giờ; mở lại khung chat thì tin dài gập lại.
- **22/12/2026, chốt sau test độc lập của UX 3** (chủ dự án, nút bấm), `rvt/ux3-test` @ `6aa542d`: lỗi khối "Bắt đầu
  nhanh" tự nhảy về đầu khi khách đang cuộn xem: "Chỉ cuộn về đầu lúc vừa hiện"; lỗi nút "↓ Có tin mới" khi cuộc trò chuyện
  trống: "Ẩn nút khi khối đang hiện". Ghi nhận: lần đẩy `rvt/ux3-test` này CI trên repo gốc `Tieudao-dot/ClaudeREVIT` đã
  nhận chạy trở lại (lần chạy `50977705045`).
- **22/12/2026, chốt sau khi xem ảnh CI của UX 3** (chủ dự án, nút bấm; CI `50977705045` trên `6aa542d` xanh đủ bước):
  tin dài gập bị cắt chân chữ dòng cuối: "Sửa: đo dòng thật" (cắt đúng 12 dòng); hai thanh cuộn khi mở Trợ giúp trong
  khung thấp: "Chỉ giữ thanh của vùng 40%" (nút Đóng cuộn theo nội dung); ô chọn tầng nền trắng ở giao diện tối (có từ UX
  2): "Làm luôn"; bấm "Cuộc mới" khi khối "Bắt đầu nhanh" đã cuộn xuống: "Giữ nguyên chỗ".
- **22/12/2026, UX 3, lỗi hiếm của nút "↓ Có tin mới"** (nút còn hiện dù đang ở cuối, sau khi khối "Bắt đầu nhanh" ẩn đi
  trong khung rất thấp): chủ dự án chọn "Sửa luôn".
- **22/12/2026, UX 3, ô chọn tầng** (chủ dự án, nút bấm): kiểu ô chọn theo theme, mũi tên tam giác nhỏ: "Duyệt, xem ảnh
  sau"; Esc khi danh sách tầng đang xổ lúc đang chạy việc: "Esc đóng danh sách trước", không dừng việc.
- **22/12/2026, UX 3, rãnh thanh cuộn của danh sách tầng** (luôn hiện dù chỉ vài tầng): chủ dự án chọn "Sửa luôn".
- **22/12/2026, UX 3, CI đỏ vì test thiết bị chập chờn** (chủ dự án, nút bấm): CI `50982430946` trên `rvt/ux3-test` @
  `1b7f473` đỏ đúng một test của quản lý thiết bị, trên một nền (`DeviceServiceTests.SlowWriter_DoesNotStarveTheOtherSession_
  NoWriteIsLost`, mong 20 dòng được 19); UX 3 không sửa phần đó. Chốt "Giao thread Quản lý thiết bị soi": thread đó điều
  tra, chưa sửa, báo nguyên nhân và phương án; UX 3 không đụng. Vùng thẻ phải cuộn không có đường ngăn với tin nhắn: "Thêm
  đường kẻ mảnh".
- **22/12/2026, ba test cũ chập chờn** (thread Thêm thư mục dự án báo, không thuộc việc của thread đó):
  `SettingsTests.OpeningTheSettings_AsksClaudeCodeForTheModelList_OncePerLogin`,
  `DispatcherTests.StillRunningAfterFinishTimeout_ReportsUnknownOutcome`,
  `McpServerTests.SlowClient_IsDisconnected_AfterReceiveTimeout`. Chủ dự án chọn "Gom lại, soi sau UX 3": khi UX 3 chốt xong,
  luồng chính giao một việc riêng điều tra (chỉ đọc và chạy lặp), báo nguyên nhân rồi chủ dự án quyết sửa. Cảnh báo biên
  dịch của bộ test tăng 120 → 123 ở UX 3: luồng chính áp dụng chốt 15/12 (viết lại câu test, không đổi điều được kiểm), đã
  báo chủ dự án.
- **22/12/2026, UX 3, CI cuối đỏ hai test cũ** (chủ dự án, nút bấm): CI `50986567417` trên `rvt/ux3-test` @ `7ddd32c` đỏ
  `TextBatcherTests.TimerFlushes_WithoutMoreInput` và `LvGopChatTests.ClearHistory_WithoutAPromptSurface_DeletesNothing`.
  Bài sau lộ nguy cơ có từ trước UX 3 (đọc từ mã, chưa chứng minh): add-in đọc file lịch sử trò chuyện một lần, hụt thì coi
  là hỏng và lần lưu sau ghi đè lịch sử cũ. Chốt "Sửa đủ, trong UX 3": thử lại khi đọc hụt, vẫn hụt thì giữ bản file cũ
  thay vì ghi đè; thời gian thử lại, tên file giữ lại và câu chữ phải trình chủ dự án duyệt trước khi viết. CI: "Nới hạn
  chờ bài test đó" (chỉ bài hẹn giờ, không đổi điều được kiểm; không đổi `build.ps1`).
- **22/12/2026, sửa lỗi mất lịch sử trò chuyện** (chủ dự án, nút bấm; làm trong UX 3, ngoài kế hoạch UX 3 ban đầu). Thread
  UX 3 chứng minh bằng test, lỗi có từ trước UX 3: mở dự án lúc file lịch sử đang bị giữ hoặc hỏng thì chat tiếp ghi đè
  lịch sử cũ, đóng Revit thì xoá hẳn; tắt "Lưu lịch sử" rồi mở lại và bật lại cũng xoá lịch sử cũ. Chốt:
  - "Duyệt cả cách làm và 4 số": đọc hụt thì thử lại 5 lần cách nhau 50 ms; vẫn bận thì không ghi, không xoá, thử lại khi
    đổi dự án, sau mỗi lượt, lúc đóng; đọc lại được thì gộp cuộc cũ vào danh sách cuộc trò chuyện. File hỏng thật (đọc trọn
    được mà nội dung sai, rỗng hoặc quá 16 MB) thì giữ 1 bản mỗi dự án, đuôi `.hong`, cùng thư mục lịch sử, tự xoá sau 30
    ngày; hai nút xoá lịch sử xoá cả bản này. Ba test cũ đổi điều mong đợi theo hành vi mới;
  - "Duyệt cả 6 câu": "Mình chưa mở được lịch sử của file này. Lịch sử cũ vẫn còn, mình sẽ thử lại. Tới lúc đó tin mới chưa
    được lưu."; "Mình mở được lịch sử cũ rồi. Bạn xem trong danh sách các cuộc trò chuyện nhé."; "Lịch sử cũ của file này bị
    hỏng nên mình không hiện được. Mình giữ một bản trên máy bạn 30 ngày."; "Mình chưa lưu được cuộc trò chuyện này, sẽ thử
    lại sau. Bạn vẫn chat bình thường."; "Mình chưa xoá hết được lịch sử vì có file đang bận. Bạn thử lại sau nhé."; "Thư
    mục lịch sử là lối tắt nên mình không đọc và không lưu vào đó.";
  - "Sửa cả hai": lỗi tắt rồi bật lại "Lưu lịch sử", và lưu dự án thành tên khác đè lên file từng có lịch sử;
  - "Có, sửa bài test" `ClearHistory_WithoutAPromptSurface_DeletesNothing` (chờ lượt trả lời xong, không đổi điều được
    kiểm). Hạn chờ `TimerFlushes_WithoutMoreInput` đã nới 5 → 30 giây.
- **22/12/2026, test thiết bị chập chờn `SlowWriter_…`** (chủ dự án, nút bấm, sau báo cáo điều tra của thread Quản lý thiết
  bị): add-in chờ khoá file trạng thái tối đa 3 giây (`DeviceLimits.StateLockWait`), hết hạn thì bỏ lượt ghi im lặng, hậu
  quả nhẹ (một thông báo có thể hiện lại); test chỉ chờ 0,7 giây. Chốt "Chỉ sửa bài test", không sửa add-in. Làm trên nhánh
  `rvt/qltb-test-on-dinh` (tách từ `69168e8`), gộp vào khi ra bản.
- **22/12/2026, lịch sử trò chuyện, câu chữ phát sinh** (chủ dự án, nút bấm): danh sách cuộc trò chuyện khi file bận:
  "Mình chưa mở được lịch sử của file này nên chưa lưu được. Mình sẽ thử lại."; công tắc "Lưu lịch sử" không ghi nhớ được:
  "Mình chưa ghi nhớ được lựa chọn này. Bạn thử lại sau nhé."; khi gộp cuộc cũ (tắt rồi bật lại, lưu đè): "Có, dùng câu đã
  duyệt" ("Mình mở được lịch sử cũ rồi…"). Giới hạn còn lại, đã báo chủ dự án: file bận suốt tới lúc đóng Revit thì phần
  chat mới của phiên đó mất (lịch sử cũ còn); hai cửa sổ Revit cùng mở một file thì bên lưu sau thắng; chép file dự án khác
  đè cùng đường dẫn (không qua Save As) thì vẫn bỏ lịch sử cũ.
- **22/12/2026, test thiết bị chập chờn thứ hai `UnreadableFileForAMoment_IsNotTreatedAsEmpty`** (chạy lặp 225 lần trên
  cloud không đỏ, nguyên nhân chưa chứng minh): chủ dự án chọn "Sửa bài test này luôn", cùng nhánh `rvt/qltb-test-on-dinh`,
  không sửa add-in.
- **22/12/2026, tự quyết câu hỏi không nghiêm trọng, báo cáo khi xong hết** (chủ dự án, nguyên văn): "khi nào xong hết các
  task thì báo cáo lại tớ nhé. Nếu có câu hỏi nào không quá nghiêm trọng thì tự quyết. Vấn đề quan trọng thì thông báo để tớ
  lựa chọn quyết định". Lời dặn này thay phần "không được tự quyết cách xử lý" của ngày 15/12 cho các việc đang chạy (UX 3
  kèm sửa lịch sử trò chuyện, sửa test thiết bị, thư mục dự án phần luồng chính điều phối). Cách hiểu của luồng chính (đã
  báo chủ dự án):
  - tự quyết, ghi vào "Quyết định tự chọn" để chủ dự án xem ở báo cáo cuối: câu chữ nhỏ, lỗi hình thức nhẹ, cách hiểu chi
    tiết, sửa bài test không đổi điều được kiểm, thứ tự và cách chia việc, con số nhỏ về hình thức; luôn chọn cách rẻ, an
    toàn, đổi lại được;
  - vẫn hỏi chủ dự án: việc có thể làm mất dữ liệu của khách; đụng cổng an toàn, hoàn tác, bộ cài, quản lý thiết bị (mã
    add-in), CI phát hành; bỏ, tắt hay đổi điều được kiểm của test; thêm thư viện ngoài; đổi hành vi lớn khách thấy; con số
    khách gặp làm đổi kết quả; CI đỏ mà không rõ nguyên nhân; và mọi việc luôn phải hỏi (merge `main`, PR, tag, phát hành,
    gửi ra ngoài, xoá dữ liệu, bản thử mới cho khách);
  - không báo từng bước; báo một lần khi xong hết, hoặc ngay khi có vấn đề quan trọng.
- **22/12/2026, lịch sử trò chuyện, test độc lập lượt đầu không đạt** (chủ dự án, nút bấm): còn bốn đường mất lịch sử
  (file dự án A bận rồi sang dự án B và đóng Revit; hai ca lưu dự án đè tên lên nhau; lưu đè lên dự án đủ 20 cuộc): "Sửa cả
  bốn". File hỏng một phần và file rỗng đè bản `.hong`: "Có, sửa cả hai". Cài lùi bản add-in cũ gặp lịch sử do bản mới hơn
  ghi: "Không đụng file, hiện câu mới": "Lịch sử của file này do bản AIchatREVIT mới hơn lưu nên mình chưa mở được. Lịch sử
  cũ vẫn còn, tin mới chưa được lưu." Luồng chính dặn thêm: nếu lượt test độc lập kế tiếp vẫn tìm ra đường mất dữ liệu mới
  thì dừng, báo chủ dự án, xét tách phần lịch sử thành việc riêng theo quy trình đầy đủ.
- **22/12/2026, lịch sử trò chuyện, test độc lập lượt hai không đạt** (chủ dự án, nút bấm): lỗi có từ trước UX 3, thẻ hỏi xoá
  lịch sử mở ở dự án A, khách chuyển sang dự án B rồi bấm Xoá thì xoá nhầm lịch sử của B: "Sửa ngay, duyệt câu", câu mới
  "Bạn đã chuyển sang file khác nên mình chưa xoá gì." Hai ca hiếm khi lưu đè dự án (gộp vượt 20 cuộc thì cắt cuộc cũ; file
  bận cùng lịch sử của dự án cũ khác) và ba điểm nhẹ ("Xoá toàn bộ" báo đã xoá khi thư mục là lối tắt; bản `.hong` còn giữ
  nội dung cuộc đã xoá tới 30 ngày; lưu file gần 8 MB mất khoảng 0,2 giây trên luồng giao diện): "Tách việc riêng, làm kỹ",
  không sửa trong UX 3, ghi vào "giới hạn đã biết"; việc riêng theo quy trình đầy đủ, mở sau khi UX 3 chốt.
- **22/12/2026, CI chỉ tự chạy với nhánh tên `rvt/**-test` (và `rvt/lv1-gop*`)**, và không chạy khi đẩy một commit đã có
  sẵn lên nhánh mới: nhánh nào cần CI thì đặt tên kết thúc bằng `-test` ngay từ đầu.
- **22/12/2026, "Lịch sử trò chuyện, việc riêng"** (kế hoạch `docs/cai-thien/ke-hoach-lich-su.md`, nhánh `rvt/lich-su`; quy
  trình đầy đủ; thread UX 3 làm). Chủ dự án chốt bằng nút bấm: đang tắt "Lưu lịch sử" mà xoá một cuộc: "Xoá thật trên máy";
  hai cửa sổ Revit, xoá ở cửa sổ này thì cửa sổ kia ghi lại: "Sửa hai nút xoá lớn trước" (xoá từng cuộc chờ đợt 3); bản
  Claude Code tự giữ khoảng 30 ngày: "'Xoá toàn bộ' dọn luôn" (gọi lệnh dọn chính thức của Claude Code, chỉ cho thư mục làm
  việc riêng của add-in; dọn không được thì báo chưa xoá hết; chưa chạy thử, chủ dự án thử trên máy thật); lưu đè lên dự án
  đủ 20 cuộc: "Giữ hết, bỏ dần có báo"; phạm vi: "Cả ba đợt" (1 riêng tư, 2 mất dữ liệu và điểm nhẹ, 3 đổi cách lưu); câu
  chữ đợt 1: "Duyệt cả bốn" ("Mình chưa xoá được vì lịch sử đang bận. Bạn thử lại sau nhé."; "Thư mục lịch sử là lối tắt nên
  mình chưa xoá được. Bạn mở thư mục đó để xoá nhé."; "Nếu bạn từng lưu file này thành tên khác, lịch sử dưới tên cũ vẫn
  còn."; "Khung chat đã đổi sang cuộc khác nên mình chưa xoá gì. Bạn bấm xoá lại nhé." thay câu duyệt buổi sáng); xoá một
  cuộc: "Xoá luôn bản giữ lại" (`.hong`). Trên máy build không chạy lệnh dọn, chỉ `--help`; test bằng Claude giả.
- **22/12/2026, bản thử 26.12.4 cho UX 3** (chủ dự án, nguyên văn): "Ra bản thử đi". Bản thử gồm UX 3 kèm các bản sửa lịch sử
  đã có trên `rvt/ux3-test`; chưa gồm việc riêng về lịch sử và tính năng thư mục dự án. Cần một lần CI đầy đủ (thử cài thật);
  link và hướng dẫn tải chỉ để ở thread Lưu trữ bộ cài; không tag, không Release.
- **22/12/2026, câu báo khi "Xoá toàn bộ" chưa dọn được bản Claude Code giữ** (chủ dự án: "Duyệt cả hai"): "Mình đã xoá lịch
  sử trong khung chat, nhưng một bản ghi trên máy vẫn còn. Bạn thử lại sau nhé."; Claude Code quá cũ: "Mình đã xoá lịch sử
  trong khung chat, nhưng một bản ghi trên máy vẫn còn. Bạn cập nhật Claude Code rồi xoá lại nhé."
- **22/12/2026, lịch sử trò chuyện, thứ tự đợt** (chủ dự án gõ trong thread UX 3, theo lời thread thuật lại, nguyên văn): "Đợt
  1 và 2 trước". Lời này đến sau nút bấm "Cả ba đợt": làm xong đợt 1 và đợt 2, hỏi lại chủ dự án trước khi bắt đầu đợt 3;
  đợt 3 vẫn nằm trong kế hoạch.
- **22/12/2026, CI tự nêu bài test treo** (chủ dự án: "Thêm, hạn 5 phút"): thêm `--blame-hang-timeout 5m` vào dòng `dotnet
  test` của `build.ps1`, sau khi một lần CI treo trên net48 và bị cắt ở 60 phút mà log không nêu tên bài treo. Quy trình đầy
  đủ; không tắt bài test nào.
- **22/12/2026, câu báo danh sách cuộc trò chuyện đầy** (chủ dự án gõ trong thread UX 3, theo lời thread đó: "Duyệt câu mới"):
  "Danh sách đã đầy nên mình bỏ cuộc trò chuyện cũ nhất để nhường chỗ cho cuộc mới." thay câu cũ "Mỗi file giữ tối đa 20
  cuộc trò chuyện: cuộc cũ nhất trong danh sách đã bị bỏ để nhường chỗ." (`ChatTexts.ConversationFull`).
- **22/12/2026, thread Feedback** (chủ dự án dặn, nguyên văn: "mở 1 sub-thread feedback để lên plan feedback của tớ khi nào
  báo sửa thì sửa cho tớ"): thread riêng nhận feedback của chủ dự án, ghi nguyên văn, đánh số F1, F2… và lên plan sửa vào
  `docs/feedback/ke-hoach-feedback.md` trên nhánh `rvt/feedback`. Không sửa mã khi chủ dự án chưa báo sửa mục đó; khi sửa thì
  nhánh `rvt/fb-<việc>` kèm nhánh `-test`, báo luồng chính trước để tránh trùng việc.
- **22/12/2026, feedback F1: thẻ hỏi và thông báo mở cửa sổ riêng** (chủ dự án gõ trong thread Feedback, theo lời thread đó,
  nguyên văn: "popup thông báo và lên plan mở ra ngoài, không đẩy vào trong khung nội dung chat làm mất ô nhập nội dung
  chat"; bấm chọn "Cửa sổ riêng"): thẻ kế hoạch, "Sẽ làm", hỏi xoá, thông báo mở ở cửa sổ riêng, không chèn vào khung chat.
  Đổi chốt 11/12/2026 (mọi thông báo trong khung chat) cho các thẻ đó. Mới lên plan, CHƯA sửa: chờ chủ dự án báo sửa. Đụng
  thẻ xác nhận của cổng an toàn nên khi sửa theo quy trình đầy đủ.
- **22/12/2026, feedback F3: báo khi dừng chờ, tự đề xuất thì làm một mạch** (chủ dự án gõ trong thread Feedback, theo lời
  thread đó, nguyên văn: "khi ngắt giữa chừng do có câu hỏi cần tớ xác nhận phải có thông báo. Nếu yêu cầu tự đề xuất lựa chọn
  thì làm 1 mạch đến khi xong và gửi báo cáo dạng popup lại các nội dung bạn tự đề xuất"). Chốt bằng nút: nói về add-in; add-in
  dừng chờ khách thì cửa sổ nổi kèm tiếng và nháy taskbar; chế độ tự chọn chỉ tự chọn cách vẽ, thẻ xác nhận của cổng an toàn vẫn
  hỏi; xong thì báo cáo ở cửa sổ riêng các điểm đã tự chọn. Mở rộng F1 (đổi chốt 11/12/2026). Mới lên plan, CHƯA sửa.
- **22/12/2026, feedback F5 "mở lại file thì mất chat"** (chủ dự án gặp trên Revit 2024 thật, bản 26.12.4: file mới từ mẫu,
  chat, lưu lần đầu khi Revit còn mở, tắt Revit, mở lại thì khung chat trống hẳn). Dựng lại trên Revit giả thì lịch sử còn
  đủ; nguyên nhân chưa chắc, nghi nhất là mã nhận dạng file (`CreationGUID`) khác giữa lúc lưu và lúc mở lại. Chủ dự án chọn
  (nút bấm): "Làm cả bốn" và "Chỉ giữ, không hiện". Làm thành một việc riêng sau đợt 2 lịch sử, quy trình đầy đủ: (S2) mã
  file lệch thì giữ một bản lịch sử cũ trước khi ghi đè, không hiện ra, cùng luật với bản giữ đã có (1 bản mỗi dự án, 30
  ngày, hai nút xoá xoá luôn); (S3) đọc lại danh tính file mỗi lần mở / đóng / đổi view; (S4) lúc Revit sắp đóng chỉ ghi, vẫn
  nghe sự kiện lưu tới khi add-in tắt hẳn; (S5) nhật ký chẩn đoán không chứa tên file, đường dẫn, nội dung chat. Việc "lần
  lưu đầu chưa ghi mã nhận dạng" (S1) chờ phép thử của chủ dự án trên Revit thật, chưa làm.
- **22/12/2026, triển khai feedback** (chủ dự án gõ trong thread Feedback, theo lời thread đó, nguyên văn: "triển khai làm các
  feed back đi cho tớ"): thread Feedback làm F1, F2, F3, F4, F6 (F5 do thread lịch sử làm). Xuất phát từ `rvt/ux3-test` @
  `d7c5a45` cộng `rvt/on-dinh-3-test` @ `ff8e986`; thứ tự F1+F3 → F4 → F2 (ảnh, Word) → F6 → F2 PDF; mỗi cụm một cặp nhánh
  `rvt/fb-<việc>` và `-test`. Cổng an toàn chỉ đổi chỗ hiện thẻ, không đổi luật; chế độ tự chọn không tự trả lời thẻ của cổng
  an toàn. Câu chữ, con số khách thấy vẫn phải duyệt trước. Gộp với lịch sử đợt 2 và thư mục dự án ở một bước gộp sau.
- **22/12/2026, chặn `@đường-dẫn` trong lời gửi** (chủ dự án: "Chặn ngay, làm trước"): theo tài liệu Claude Code (đọc
  22/12/2026), `@path` trong lời gửi đưa nội dung file vào hội thoại mà không gọi công cụ, nên `--tools ""` không chặn; add-in
  tới bản 26.12.4 chưa chặn. Add-in đặt `CLAUDE_CODE_DISABLE_FILE_MENTIONS=1` (Claude Code 2.1.299 trở lên) cho mọi lần chạy
  `claude`, kèm test; làm thành việc riêng trước các feedback khác (thread Feedback, nhánh `rvt/fb-chan-file-mention`), quy
  trình đầy đủ. Cách xử lý với bản Claude Code cũ hơn: chưa chốt, thread nêu phương án rồi hỏi chủ dự án. Chưa ai chạy thử
  thật.
- **22/12/2026, tự quyết qua đêm tới 7 giờ sáng 23/12** (chủ dự án dặn, nguyên văn: "tự quyết định và làm đến khi xong đi nhé.
  7h sáng mai báo cáo tớ"). Luồng chính hiểu (đã báo lại): tới 7:00 ngày 23/12/2026 giờ Việt Nam, luồng chính và các thread
  tự chọn mọi điểm phân vân theo cách rẻ, an toàn, đổi lại được, không dừng để hỏi; câu chữ và con số khách thấy dùng bản đề
  xuất, để một chỗ dễ đổi, ghi bảng "Con số / câu chữ chờ chủ dự án duyệt"; mọi lựa chọn ghi "Quyết định tự chọn". 7:00 báo
  cáo một lần; sau đó quay lại cách hỏi thường lệ. Vẫn KHÔNG làm khi chưa có lời chủ dự án: merge hay đẩy `main`, PR, tag,
  phát hành, đưa bản cài mới cho khách, gửi gì ra ngoài, xoá dữ liệu hay nhánh, chứng thư ký số, thêm thư viện ngoài, nới
  bất kỳ giới hạn nào ở mục "Quy tắc kỹ thuật khi làm với Revit", bỏ / tắt test. Gặp các việc đó thì dừng phần ấy, làm phần
  khác, ghi vào báo cáo.
- **23/12/2026, chốt sau báo cáo 7:00 (bấm nút):** hết thời gian tự quyết qua đêm, quay lại cách hỏi thường lệ. Chủ dự
  án chọn: (1) file lịch sử hỏng "Không đè" bản giữ còn đọc được (file hỏng mới không được cất giữ); (2) số bản giữ
  "Giữ 1, chờ thử Revit"; (3) "Duyệt" ba bài test canh đã nới hẹp cho đính kèm F2 (`UxAttackTests`, `LvTbStaticTests`,
  `Nc6KiemLaiAnhTests`; bảng trước / sau ở `docs/ban-giao/gop-23-12-test.md`); (4) "Ra bản 26.12.5" từ bản gộp
  `rvt/tmda-gop-23-12-test` (thư mục dự án + lịch sử và F5 + Feedback + chặn `@đường-dẫn` + vá file Word), sau khi làm
  xong (1). Link và hướng dẫn tải chỉ ở thread Lưu trữ bộ cài; không tag, release, `main`.
- **23/12/2026, chốt tiếp sau báo cáo 7:00 (bấm nút):** (5) thẻ câu hỏi của trợ lý: "Thêm nhãn" cố định do add-in ghi
  (chữ đề xuất "Câu hỏi của AIchatREVIT", chờ duyệt), thẻ xin phép thật không có dòng đó; (6) khe tráo file ở thư viện
  family và xuất file: "Sửa trước khi ra bản" (chỉ siết: mở rồi kiểm vị trí thật của file đang mở); (7) tự nén: "Có,
  bật cho khung chat" kể cả khi máy khách đã tắt, chỉ trong phiên của add-in, bài test "chỉ một khoá cài đặt" đổi thành
  "đúng các khoá được phép"; (8) thẻ "chưa nối máy chủ quản lý thiết bị" trên bản thử: "Giữ". Bản 26.12.5 chờ (5), (6),
  (7) và việc "không đè" xong mới ra.
- **23/12/2026, chốt nốt sau báo cáo 7:00 (bấm nút):** (9) cài lùi bản cũ khi có hơn 20 cuộc trò chuyện: "Giữ, ghi
  giới hạn" (không đổi định dạng file; hướng dẫn ghi "không cài lùi bản cũ nếu có hơn 20 cuộc"); (10) bài test chập
  chờn: "Biện pháp chung + bài canh" (một file trong `tests/` mở sẵn luồng nền cho cả bộ test, kèm các bài cố ý làm
  nghẽn để vẫn bắt lỗi nghẽn thật của add-in; không đụng `src/`); (11) nút "gửi yêu cầu kích hoạt" bấm trúng lúc đang
  hỏi máy chủ: "Sửa, sau bản 26.12.5"; (12) bản sửa bài test PDF bị chặn đẩy: "Cho đẩy cách thường" (commit mới, không
  amend, không force; còn bị chặn thì dừng hẳn).
- **23/12/2026, hai chốt thêm (bấm nút):** duyệt câu khi file lịch sử hỏng không được cất giữ: "Lịch sử cũ của file
  này bị hỏng nên mình không hiện được. Trên máy bạn vẫn còn một bản cũ hơn."; việc đóng khe tráo file ở nạp family và
  xuất PDF / DWG / IFC / Excel (add-in giữ file, thư mục trong lúc Revit mở, ghi): "Vẫn đưa vào 26.12.5" dù chưa thử
  được Revit có chịu file đang bị giữ không; chủ dự án thử nạp family và xuất file trên Revit thật trước khi đưa khách.
- **23/12/2026, khe tráo file tách khỏi 26.12.5:** chủ dự án dặn "tách khe tráo file ra, không vào 26.12.5" (thay chốt
  "Vẫn đưa vào 26.12.5" cùng ngày). Việc đóng khe vẫn làm và test trên nhánh `rvt/tmda-gop-khe-trao`, không gộp vào bản
  26.12.5; chờ chủ dự án thử nạp family và xuất file trên Revit thật rồi mới vào bản sau. Bản 26.12.5 = bản gộp
  `8c7d63b` + "không đè bản giữ" + nhãn thẻ câu hỏi và bật tự nén; ghi khe tráo file vào "giới hạn đã biết".
- **23/12/2026, cổng MCP còn mở sau khi tắt (Revit 2024):** thread Quản lý thiết bị báo bài `Stop_ClosesThePort` đỏ nhiều
  khả năng là lỗi add-in trên net48: socket nghe bị tiến trình con thừa hưởng (từ mã nguồn và tài liệu Microsoft, chưa
  thử Windows thật). Chủ dự án chọn "Sửa ngay, vào bản sau (Recommended)": sửa trên nhánh `rvt/mcp-dong-cong`, viết bài
  test chứng minh cơ chế trước khi sửa, không nới bài test cũ; bản 26.12.5 không chờ, ghi vào "giới hạn đã biết".
- **23/12/2026, nhãn thẻ câu hỏi:** theo thread UX 3 báo lại, chủ dự án duyệt trong thread đó (nguyên văn "Duyệt dòng chữ
  này") dòng "Câu hỏi của AIchatREVIT" trên cửa sổ câu hỏi. Bản 26.12.5 đã dùng đúng chữ này.
- **23/12/2026, bốn yêu cầu của chủ dự án (gửi từ một chat khác của chủ dự án, có bấm Allow):** nguyên văn:
  "1. Tập trung, và khi có cập nhật thì làm và thử với Revit 2024 trước. 2. Rút ngắn CI, áp vào quy tắc chạy của nhánh
  main cho các bước tiếp theo: mỗi lần đẩy code chỉ build một đời Revit và chạy test nhanh; build đủ bốn đời, thử cài,
  xuất PDF và chụp ảnh giao diện để lúc merge hoặc chạy đêm; hủy lần chạy cũ khi có lần mới; giữ bộ nhớ đệm cho các gói;
  tách riêng test chập chờn. Hôm 14/12 thread QnA đã chuyển sáu ý CI tương tự sang đây, kiểm xem ý nào đã làm. 3. Tự nén:
  chính plugin tự nén phiên làm việc khi số token chạm ngưỡng, không phụ thuộc cài đặt Claude Code của khách (cách hiện
  tại dùng --settings có thể bị DISABLE_COMPACT chặn). 4. Mở việc mới để cải thiện giao diện khung chat; tớ thấy nhiều
  vấn đề hiển thị, sẽ nói cụ thể sau. Chỉ đề xuất ra version mới khi tớ yêu cầu. Báo cáo mở đầu bằng kết luận." Từ đây:
  - mọi thread làm và test nền của Revit 2024 (net48) trước; checklist thử tay viết cho Revit 2024 trước;
  - luồng chính và các thread không tự đề xuất ra bản mới; chỉ làm bản khi chủ dự án yêu cầu;
  - mọi báo cáo, tin cập nhật mở đầu bằng kết luận;
  - CI rút ngắn giao thread Quản lý thiết bị (đang giữ việc ổn định test); "tách riêng test chập chờn" nghĩa là chạy ở
    bước riêng, vẫn chạy và vẫn hiện đỏ, không tắt, không bỏ;
  - tự nén trong add-in giao thread Feedback: khảo sát và phương án trước, ngưỡng token là con số chờ chủ dự án duyệt;
  - việc giao diện khung chat chờ chủ dự án nêu cụ thể.
- **23/12/2026, rút ngắn CI (chủ dự án chốt bằng nút bấm):** "Khi gộp + bấm tay (Recommended)": lần đẩy thường chỉ build
  Revit 2024 và chạy test nền net48; lần chạy đủ (bốn đời, ba nền, thử cài, PDF, ảnh giao diện, bộ cài, 8 bài
  `HistoryRandomTests` chậm) chạy trên nhánh `*-gop*` và khi gọi tay `workflow_dispatch` full; không làm chạy đêm, không
  đổi nhánh mặc định. Bắt buộc một lần chạy đủ xanh trước khi giao bản. "Đồng ý (Recommended)": 3 bài chập chờn gắn
  `Category=Flaky`, chạy bước riêng, vẫn làm đỏ CI, không tắt; thêm bài vào nhóm phải hỏi chủ dự án; hai bài đóng cổng
  MCP không vào nhóm. "Cho sửa (Recommended)" 4 bài test canh file CI theo quy tắc mới. Làm trên `rvt/ci-rut-ngan`.
- **23/12/2026, tự nén do add-in làm (chủ dự án chốt bằng nút bấm):** "Hai nấc, đo trước (Recommended)": nấc 1 add-in chỉ
  đếm và ghi số token, chủ dự án thử trên Revit 2024; đạt mới làm nấc 2 (nhờ tóm tắt ở một lượt không công cụ rồi mở
  phiên mới mang bản tóm tắt; tóm tắt hỏng thì ghép các tin gần nhất). "Duyệt số đề xuất (Recommended)": nén khi đạt
  150.000 token và không quá 70% cửa sổ; bản tóm tắt tối đa 12.000 ký tự; dự phòng 10 tin, mỗi tin tối đa 1.000 ký tự;
  chờ tóm tắt 120 giây. "Duyệt cả ba câu (Recommended)": "AIchatREVIT đang tóm tắt phần trò chuyện cũ…"; "Cuộc trò chuyện
  đã dài nên mình vừa tóm tắt phần cũ để chat tiếp. Mình có thể quên vài chi tiết, bạn nhắc lại nếu cần nhé."; "Cuộc trò
  chuyện đã dài quá nên mình chỉ mang theo được mấy tin gần nhất. Bạn nhắc lại kích thước, tầng, loại nếu cần nhé."
  Phương án ở `docs/feedback/tu-nen-addin-phuong-an.md`, nhánh `rvt/fb-tu-nen-addin`.
- **23/12/2026, hoàn thành việc dang dở rồi ra bản 26.12.6:** chủ dự án dặn qua cuộc gọi (chuyển thành chữ, gửi từ một
  chat khác có bấm Allow): hoàn thành các việc đang dang dở của AIchatREVIT; xong thì ra một version mới kèm bản cài thử
  cho chủ dự án; đảm bảo không còn lỗi tiềm ẩn; hỏi chủ dự án ở những điểm cần quyết. Khe tráo file: chủ dự án chọn
  "Đưa vào, cậu thử trước (Recommended)" (thay chốt tách ra buổi sáng): vào bản 26.12.6, chủ dự án thử nạp family và
  xuất file trên Revit 2024 trước khi đưa khách. Bản 26.12.6 = bản 26.12.5 + khe tráo file + sửa cổng MCP trên Revit
  2024 + CI rút ngắn + sửa nút kích hoạt và hai lỗi cùng kiểu + nấc 1 đếm token và dòng ước tính USD + hai lỗi nhỏ lịch
  sử. Thread UX 3 gộp; bắt buộc một lần chạy đủ xanh; ghi chú bản không viết "không còn lỗi", phải có mục "chưa kiểm
  được".
- **23/12/2026, xoá một cuộc trò chuyện và bản giữ (chủ dự án chốt bằng nút bấm):** "Chỉ gỡ cuộc đó (Recommended)": xoá
  một cuộc thì chỉ gỡ đúng cuộc đó khỏi bản giữ (`.hong`), các cuộc khác giữ nguyên; bản giữ đọc không trọn, không gỡ
  riêng được thì xoá cả bản giữ. Thay chốt 22/12 "Xoá luôn bản giữ lại" cho nút xoá một cuộc (bản 26.12.5 còn xoá cả bản
  giữ, có thể mất các cuộc cũ đang giữ để cứu); hai nút xoá lớn giữ như cũ. Hai chỗ khe tráo file còn lại (ảnh chụp
  view, kho skill): "Để đợt sau (Recommended)", bản 26.12.6 không sửa, ghi vào giới hạn đã biết.
- **23/12/2026, dòng "ước tính … USD" (chủ dự án chốt bằng nút bấm):** theo tài liệu và CHANGELOG của Claude Code (chưa thử
  thật), từ bản 2.1.277 con số của lượt nối tiếp là tiền cả cuộc. "Chỉ hiện khi chắc (Recommended)": chỉ hiện số tiền khi
  add-in chắc đó là tiền của riêng lượt; các lượt khác bỏ phần tiền, không đổi lời văn. Vào bản 26.12.6.
- **23/12/2026, câu "Độ dài cuộc trò chuyện" (chủ dự án duyệt bằng nút bấm "Duyệt hai câu"):** trong mục kiểm tra hệ
  thống: "Độ dài cuộc trò chuyện: chưa đo (bạn gửi một tin rồi mở lại mục này)." và "Độ dài cuộc trò chuyện: N token
  (cửa sổ M), đo lúc HH:mm."
- **23/12/2026, bản sửa cổng MCP hết 3 lượt CI (chủ dự án chọn bằng nút bấm "Gộp luôn, kiểm ở lần chạy đủ"):**
  `rvt/mcp-dong-cong-test` @ `9834cb2` đỏ cả ba lượt, mỗi lượt một bài khác nhau không thuộc phần sửa (các bài cổng xanh
  ba nền). Không chạy thêm cho nhánh này: chuyển thẳng sang nhánh khe tráo file và bản gộp 26.12.6; lần chạy đủ của bản
  gộp kiểm lại. Lựa chọn này chỉ cho nhánh này, không nới quy tắc tối đa 3 lượt.
- **23/12/2026, ba điểm cho bản 26.12.6 (chủ dự án chọn bằng nút bấm):**
  - "Giữ cuộc không chắc": xoá một cuộc mà trong bản giữ có cuộc gần giống, plugin không chắc là cùng cuộc, thì giữ lại
    cuộc đó; không xoá cả bản giữ.
  - "Nới hạn riêng bài này": bài test `M4HardeningTests.RoomSeparation_200Lines_…` được chờ lâu hơn 20 giây (chỉ sửa
    test, vẫn kiểm 200 đường, 201 phần tử, một bước hoàn tác; ghi thời gian chạy vào log). Không áp cho bài khác.
  - "Cho sửa trong 26.12.6": `ApprovalBroker.Ask` kiểm lại "đã Dừng chưa" ngay sau khi đưa thẻ lên; đã Dừng thì gỡ thẻ
    và trả "Không". Chỉ làm cổng chặt hơn; có test chèn trễ và agent khác rà.
- **24/12/2026, kế hoạch vẽ shop** (chủ dự án gửi từ cuộc chat khác kèm Allow, rồi bấm chọn ở luồng chính): bản đầy
  đủ là Claude Doc <https://claude.ai/artifact/QHYk7FoYrgVxDTLiycd5QL>, tab "Kế hoạch tổng hợp"; bản chép dạng chữ ở
  `docs/ve-shop/ke-hoach-goc.txt` trên nhánh `rvt/quy-tac-lam-viec` (chép 24/12/2026, bản Doc đổi thì theo bản Doc).
  Nguyên văn yêu cầu: "1. Mở một thread mới trong dự án này để làm kế hoạch. 2. Làm và build trên một nhánh khác, không
  động vào main. 3. Nhánh phải khớp source code của dự án, để build được bản thử từ nhánh này." Chủ dự án bấm "Mở
  thread (Recommended)": sub-thread "AIchatREVIT: Vẽ shop", nhánh `rvt/ve-shop` (và `rvt/ve-shop-…` cho từng việc),
  tách từ bản thử 26.12.6 (`rvt/ban-26-12-6-gop-test` @ `85fb5bf`). Thứ tự: A1, A2, A3 song song; A4 sau A3; A5 sau A1;
  A6 sau A5; A7 sau A1; A8 sau A6; A9 sau A4; B1 sau A7, A8; B2. Ba phần đề xuất chủ dự án bấm cho làm cả ba: "Sổ trình
  duyệt, Tự kiểm trước khi trình, Đọc góp ý trên PDF". Thư viện ACadSharp (giấy phép MIT) để đọc DWG: tin gửi ghi chủ
  dự án đã duyệt ngày 24/12/2026; thư viện nào khác vẫn phải hỏi. Giới hạn, nguyên văn: "Chưa làm lệnh riêng của kết
  cấu, kiến trúc, cơ điện, hạ tầng. Không đổi file danh sách dự án chung; dự án cũ vẫn mở được. Lệnh đang có cho kết
  quả như trước. Số liệu và câu chữ người dùng thấy phải được duyệt. Không phát hành khi chưa có lời chủ dự án." Mã đọc
  DWG viết mới, không dùng mã của dự án khác (mục "Dự án riêng biệt").
- **24/12/2026, bảy quy tắc CI** (chủ dự án gửi từ cuộc chat khác kèm Allow; lý do, nguyên văn: "CI đang tốn quá nhiều
  thời gian"). Áp dụng cho mọi thread, gồm cả "AIchatREVIT: Vẽ shop". Nguyên văn bảy mục: "1. Gom việc: test trên máy
  cloud trước, xong cả nhóm việc mới đẩy lên nhánh test, vì đẩy lên đó là CI tự chạy. 2. Lần chạy thường: chỉ build
  Revit 2024 và test nền của bản đó. 3. Chạy đầy đủ: chỉ khi gộp bản hoặc ra bản thử. 4. Sửa test đỏ chập chờn từ nguyên
  nhân gốc, để khỏi phải chạy lại CI. 5. Lưu cache gói NuGet để khỏi tải lại mỗi lần. 6. Bỏ qua CI khi chỉ sửa tài liệu.
  7. Chia test ra chạy song song." Ưu tiên: mục 5 và mục 3. Luồng chính đối chiếu `ci.yml` của bản 26.12.6
  (`rvt/ban-26-12-6-gop-test` @ `85fb5bf`) cùng ngày:
  - **Mục 1 (mới, áp dụng ngay cho mọi thread):** làm và test trên máy cloud; nhánh làm việc không mang đuôi `-test` /
    `-gop` nên đẩy lên không chạy CI; chỉ đẩy nhánh `-test` khi cả nhóm việc đã xong và test trên máy cloud đã xanh. Không
    đẩy nhánh `-test` từng commit lẻ. Mở rộng "Quy trình gọn" 15/12/2026 cho mọi loại việc; trình tự thread làm và
    sub-thread test giữ nguyên.
  - **Mục 2 (đã có từ 23/12):** lần đẩy thường chỉ build Revit 2024, test net48 (trừ `HistoryRandomTests`), đo được khoảng
    6 phút rưỡi đến 7 phút.
  - **Mục 3 (đã có phần chính):** lần chạy đủ chạy ở nhánh `rvt/**-gop*` và khi gọi tay `full`. Còn hai chỗ tự bật thêm do
    luồng chính tự chọn 23/12: đổi `.github/**`, `build.ps1`, `build/**` thì tự chạy đủ; đổi `installer/**` thì thêm build
    bốn đời và thử cài. Chủ dự án bấm 24/12 "Giữ cả hai (Recommended)": giữ nguyên hai chỗ này.
  - **Mục 4 (mới, áp dụng ngay):** test đỏ chập chờn thì tìm và sửa nguyên nhân gốc (trong test hoặc trong mã), không
    đẩy lại để thử vận may; vẫn không "chạy lại" lần CI (bài học 15/12), không tắt hay bỏ test, thêm bài vào nhóm
    `Category=Flaky` vẫn phải hỏi chủ dự án; chưa tìm ra gốc thì báo rõ là suy đoán.
  - **Mục 5 (đã có):** bước "Bộ nhớ đệm gói NuGet" (`actions/cache@v4`, `~/.nuget/packages`) trên máy GitHub; máy riêng tự
    giữ thư mục đó. Không cần làm thêm.
  - **Mục 6 (đã có):** `paths-ignore` cho `docs/**`, `**/*.md`; chỉ sửa `server/apps-script/**` thì chỉ chạy test Node.
  - **Mục 7 (chưa làm, ngược với cách sửa 23/12):** từ `56357a3` lần chạy đủ chạy ba nền lần lượt (net48 → net8.0 →
    net10.0) trong `build.ps1`, vì ba nền chạy cùng lúc trên một máy CI làm máy đứng và test đỏ oan; lần đủ hiện 25 phút
    (đo một lần). Chia song song trở lại trên cùng một máy thì ngược với cách sửa đó. Chủ dự án bấm 24/12 "Tách ba máy CI
    (Recommended)": ở lần chạy đủ, mỗi nền .NET chạy test trên một máy CI riêng, cùng lúc; không chạy song song ba nền
    trên một máy. Cho sửa file CI và các bài test canh CI theo cách mới; làm xong phải đo lại thời gian. Giao thread
    Quản lý thiết bị (đang giữ việc CI). Đã làm 24/12: `rvt/ci-ba-may-gop-test` @ `2284e20`, lần đủ xanh 15 phút 04 (trước
    25 phút); kèm chốt do luồng chính tự chọn: file cài tên bản đủ chỉ xuất hiện khi mọi job test xanh. Giới hạn đã biết:
    một lần đỏ sau lần xanh của cùng commit không xoá bản tên đầy đủ cũ, nên chỉ lấy file từ lần chạy xanh.
- **24/12/2026, vẽ shop bắt đầu** (chủ dự án nói trực tiếp trong thread "AIchatREVIT: Vẽ shop"; thread báo lại, luồng chính
  thấy đúng câu này trong tin người dùng của thread đó). Nguyên văn: "oke. triển khai làm hết cho đến khi xong dự án đi.
  có vấn đề gì thì tự nghiên cứu và quyết định cho đến khi xong toàn bộ task. thực hiện việc code xong hết rồi mới làm
  các bước chạy CI". Theo thread báo, chủ dự án "oke" kế hoạch 5 đợt, đổi một chỗ: B2 lên trước A5. Thứ tự: đợt 1 A1,
  A2, A3; đợt 2 B2 rồi A5, A4 song song; đợt 3 A6, A7, A9; đợt 4 A8; đợt 5 B1; cuối: gộp, test tổng, rồi mới CI. Nhánh
  `rvt/ve-shop` và `rvt/ve-shop-<việc>`, không đuôi `-test` tới bước cuối. Lời dặn tự quyết này chỉ cho thread Vẽ shop
  và việc vẽ shop; việc luôn phải hỏi (main, PR, tag, phát hành, xoá dữ liệu, thư viện ngoài khác) vẫn phải hỏi.
- **24/12/2026, lỗi lệnh vẽ có thể ghi nhầm sang file Revit khác** (thread Vẽ shop báo, có từ trước, gồm cả bản 26.12.6;
  luồng chính chưa tự kiểm): khách đổi sang file Revit khác lúc lệnh ghi của lõi còn chờ thì lệnh có thể vẽ vào file
  kia. Chủ dự án trả lời câu hỏi của luồng chính, nguyên văn: "sửa trong nhánh vẽ shop và gửi feedback lỗi đó về QnA lưu
  lại vấn đề ở đó để tớ nghiên cứu". Thread Vẽ shop sửa trong `rvt/ve-shop` (chốt chặn cho mọi lệnh ghi của lõi, agent
  khác test); thread "AIchatREVIT: QnA" (mở lại 24/12 sau khi đã lưu trữ sáng cùng ngày) giữ mô tả vấn đề để chủ dự án
  nghiên cứu. Câu báo khách thấy khi bị chặn chờ duyệt.
- **24/12/2026, vẽ shop xong phần mã, bản thử 26.12.7** (thread Vẽ shop báo, luồng chính kiểm bằng `gh api`): cả 11 việc
  (A1–A9, B1, B2) và chốt đổi file ở `rvt/ve-shop-gop-test` @ `8d720a2` (`rvt/ve-shop` @ `116bcd4` = bản đó + tài liệu),
  đã gộp CI ba máy. Lần chạy đủ `51535943696` xanh cả 5 job: net48 6 069 + 3, net8.0 6 069 + 3, net10.0 6 070 + 3 bài;
  thử cài, PDF, ảnh, thử ký đạt. Lần trước đó (`51532738748` @ `a80976d`) đỏ hai ca của một bài net48 (so chuỗi theo ngôn
  ngữ máy), sửa gốc ở `8d720a2`. Số 26.12.7 do thread tự đặt để phân biệt bản, chủ dự án chưa duyệt; không tag, không
  release, không đụng `main`. Thêm thư viện ACadSharp 3.8.67 (đã duyệt) trong chương trình phụ `src/AIchatREVIT.CadReader`.
  Ba commit `02042b0`, `de9693f`, `62dc6c4` có dòng thừa `Claude-Session` (không viết lại lịch sử). Chưa chạy trên Revit
  thật; skill `ve-shop` chưa vào bộ cài. Điểm chờ chủ dự án duyệt: `docs/ve-shop/cho-duyet.md` trên `rvt/ve-shop`. Bộ cài
  thử chuyển thread Lưu trữ bộ cài.
- **24/12/2026, thẻ hỏi khi đổi file trước lúc trợ lý gọi lệnh** (chủ dự án chốt trong thread Vẽ shop, thread báo nguyên văn
  "Thêm thẻ hỏi"): khách gửi tin ở file A rồi đổi sang file B trước khi trợ lý gọi lệnh thì add-in hiện thẻ hỏi "ghi vào
  file này?" trước khi ghi. Làm trên `rvt/ve-shop-hoi-file` (tách từ `rvt/ve-shop` @ `116bcd4`), agent khác test, gộp vào
  `rvt/ve-shop`. Bản thử 26.12.7 đã ra (thread Lưu trữ, dòng 18, `rvt/luu-tru-bo-cai` @ `c01cb79`) không đổi; ra bản mới
  hay không thì hỏi chủ dự án. Cùng ngày chủ dự án bấm ở luồng chính: "Đồng ý 34.000 (Recommended)" (trần độ dài danh
  sách lệnh của gói shop là 34.000 ký tự; phần lõi 110.000, tổng khi file thuộc dự án 145.000 giữ nguyên) và "Giữ
  (Recommended)" (vẫn gửi ở mọi file câu dặn trợ lý "bảo người dùng tạo hoặc chọn dự án ở nút Dự án"). Các con số và
  câu chữ khác trong `docs/ve-shop/cho-duyet.md` chưa được duyệt từng mục: giữ như cột "Đang dùng". Thẻ hỏi đã làm xong
  (`rvt/ve-shop` @ `2238344`, mã `0a218bb`; CI lần thường `51549146082` xanh trên `rvt/ve-shop-the-hoi-test`, chưa có lần
  chạy đủ; kèm sửa gốc `ExportHold` trong `Files/PathPin.cs` vì bài `PathPinTests.Excel_…` đỏ ở lần `51546497973`). Chủ dự
  án bấm "Duyệt (Recommended)" lời thẻ: "Bạn đã đổi sang file «B» sau khi gửi tin." / "Lúc gửi tin bạn đang ở file «A»." /
  "Ghi vào file này không?", nút "Ghi vào file này", "Không". Và bấm "Chưa ra, thử 26.12.7 trước (Recommended)": chưa ra
  bản thử mới; thẻ hỏi và các sửa sau khi chủ dự án thử 26.12.7 gom vào một bản thử sau, khi chủ dự án yêu cầu.
- **24/12/2026, hai chốt cho lỗi dùng thử S9 và S10** (thread Dùng thử báo: chủ dự án bấm nút "Duyệt S9 và S10" trong
  thread đó, sau khi được nêu cả phương án nhẹ hơn):
  - S9, `create_rooms` tự động gặp vùng kín diện tích 0: giữ các phòng hợp lệ, bỏ riêng phòng diện tích 0, báo số vùng
    bị bỏ (thay cho huỷ cả lệnh);
  - S10, `create_stairs` với `railings:false`: add-in tự gỡ lan can Revit vừa tự dựng cho chính cầu thang đó, trong cùng
    lệnh và cùng một bước Ctrl+Z, không hiện thẻ hỏi. Đây là ngoại lệ có chủ ý của luật "xoá luôn hỏi", chỉ áp dụng cho
    lan can do chính lệnh vừa sinh ra; không mở rộng sang phần tử nào khác. Test canh đường xoá (`SafetyBypassTests`)
    sửa theo đúng phạm vi này, kèm lý do, không nới chung.
  Làm ở thread "Sửa lỗi dùng thử" (`rvt/fb-dung-thu`).
- **24/12/2026, lỗi dùng thử S5, thẻ hỏi tự thành "Không"** (thread Sửa lỗi dùng thử điều tra, chưa chắc gốc; nghi khung
  chat đóng hoặc chưa kịp hiện lúc lệnh cần hỏi; không thấy đường nào tự đồng ý). Chủ dự án bấm ở luồng chính "Ghi đúng
  lý do (Recommended)": vẫn không ghi gì vào mô hình, luật an toàn giữ nguyên; nhật ký ghi rõ lý do (khung chat chưa
  hiện / khách bấm Không / hết giờ…); trợ lý được báo "thẻ chưa hỏi được, khách không từ chối" và được thử lại đúng một
  lần, lần thử lại vẫn qua thẻ hỏi đầy đủ. Chưa làm: chờ khung chat hiện rồi mới kết luận, thẻ ở cửa sổ riêng không cần
  khung chat, tự đưa lại thẻ. Tìm được gốc ở lần thử sau thì hỏi chủ dự án trước khi sửa tiếp.
- **24/12/2026, hai thread sửa trùng 12 lỗi dùng thử** (thread Dùng thử không nhận được lựa chọn của chủ dự án vì luồng
  chính không nhắn được vào thread gắn máy chủ dự án, nên đã tự sửa trên `rvt/fb-dung-thu-12-loi` và gọi CI chạy tay
  `51620676851`). Luồng chính báo, chủ dự án dặn nguyên văn: "Thread chính tự đưa ra quyết định hợp lý với tình trạng hiện
  tại đi". Quyết định tự chọn của luồng chính:
  - thread "Sửa lỗi dùng thử" là thread chính; nhánh chính thức duy nhất là `rvt/fb-dung-thu` (CI trên
    `rvt/fb-dung-thu-test`). Lý do: thread này tự chạy, luồng chính nhắn và kiểm được, và có phần S5 theo cách chủ dự án
    đã chọn;
  - `rvt/fb-dung-thu-12-loi` và `-12-loi-test` giữ nguyên làm tham khảo, không xoá, không gộp nguyên nhánh; thread chính
    đối chiếu đầy đủ và lấy phần tốt hơn, ghi nguồn;
  - thread Dùng thử chỉ giữ việc thử lại trên Revit thật theo `docs/dung-thu/can-thu-lai.md` của nhánh chính thức;
    không sửa mã, không đẩy thêm nhánh, không gọi thêm CI cho 12 lỗi này. Cài bản lên máy chủ dự án vẫn phải hỏi chủ dự
    án.
  Bài học ghi lại: thread gắn máy chủ dự án không nhận được tin của luồng chính, nên không giao việc sửa mã ở thread đó;
  việc sửa mã luôn mở ở thread cloud riêng do luồng chính mở.
- **24/12/2026, sửa 12 lỗi dùng thử xong phần mã** (luồng chính đã kiểm): `rvt/fb-dung-thu` @ `c3fb499`, mã cuối
  `c489f53` (= `rvt/fb-dung-thu-test`), tách từ `rvt/ve-shop` @ `cc9d1a9`. CI lần thường `51637726460` xanh (Revit 2024,
  net48 6290 + 3 bài); lần trước `51635196140` đỏ một bài (danh sách lệnh lõi 110.016 / 110.000 ký tự), sửa bằng rút gọn
  hai câu mô tả, không nới trần. Chưa có lần chạy đủ, chưa đổi số phiên bản, chưa ra bản thử, chưa chạy trên Revit thật.
  10 lỗi sửa trên Revit giả; S1 (`create_roof`) mới là cách sửa thử; S5 mới ghi đúng lý do. Hai chỗ xoá không thẻ hỏi
  mới, đúng phạm vi đã chốt (S9 phòng diện tích 0, S10 lan can do chính lệnh sinh ra), có trong danh sách của
  `SafetyBypassTests`. Lưu ý cho thread sau: danh sách lệnh lõi chỉ còn dư 51 ký tự trên net48; thêm lệnh thì phải rút
  gọn chỗ khác. Danh sách thử lại trên Revit thật: `docs/dung-thu/can-thu-lai.md`; câu chữ chờ duyệt:
  `docs/dung-thu/cho-duyet.md`. Chủ dự án bấm ở luồng chính: "Duyệt (Recommended)" ba chỗ chữ tiếng Việt A1–A3 trong nhật ký và
  gói báo lỗi (12 câu tiếng Anh cho trợ lý giữ như đề xuất); và "Sửa, gộp vào bản thử sau (Recommended)" cho việc thay
  đường dẫn thư mục mã nguồn của máy build trong `.dll` / `.pdb` bằng tên chung (PathMap): thread Sửa lỗi dùng thử làm
  trên `rvt/fb-dung-thu`, có bài test canh, không chạy CI riêng; kiểm ở lần chạy đủ của bản thử kế.
- **25/12/2026, thử lại 12 lỗi trên Revit 2024 thật và gốc của S5** (thread Dùng thử báo, bản build `c489f53`): S1, S2,
  S3, S4, S6, S7, S8, S9, S10, S11 đạt; nút "Không" trên thẻ đạt; S12 chưa kiểm được (chưa gặp lỗi lạ); chưa kiểm "mỗi
  lệnh một bước Ctrl+Z" và S5 khi khung chat đóng. Gốc S5 đã chứng minh trên máy thật: thẻ hỏi lấy cửa sổ chủ bằng
  `Process.GetCurrentProcess().MainWindowHandle`; lúc thẻ trước vừa đóng Windows hiện một cửa sổ bóng đổ tạm (`SysShadow`)
  và thuộc tính đó trả về nó thay vì Revit; bóng đổ bị huỷ thì thẻ bị huỷ theo, lệnh thành "Không" (5/21 thẻ). Thread
  Dùng thử báo chủ dự án bấm ở đó "Cho sửa (Recommended)": chỉ đổi nơi thẻ gắn vào (dùng handle cửa sổ chính do Revit
  đưa), luật cổng an toàn giữ nguyên, không đường nào tự đồng ý. Giao thread Sửa lỗi dùng thử làm trên `rvt/fb-dung-thu`,
  kèm bài test tĩnh cấm `Process…MainWindowHandle` trong `src/`. Quy tắc từ đây: cửa sổ, hộp thoại của add-in lấy cửa sổ
  chủ từ Revit, không từ `Process`.
- **25/12/2026, bản thử 26.12.8** (chủ dự án tự gõ ở luồng chính, nguyên văn): "build bộ cài mới với các update cập nhật
  mới đi". Luồng chính kiểm: mọi nhánh mã khác đã nằm trong `rvt/fb-dung-thu`. Giao thread Sửa lỗi dùng thử: nhánh
  `rvt/ban-26-12-8-gop-test` tách từ tip `rvt/fb-dung-thu` (vẽ shop 26.12.7, thẻ hỏi đổi file, 12 lỗi dùng thử, S5 gốc,
  N1, bỏ đường dẫn máy build), một lần chạy đủ, bộ cài thử không quản lý thiết bị. Quyết định tự chọn: số 26.12.8 (số kế
  tiếp theo cách đặt tên của chủ dự án). Lúc giao: S5 gốc, N1, thẻ hỏi đổi file, vẽ shop chưa thử trên Revit thật.
  Không tag, không Release. Link và hướng dẫn tải chỉ để ở thread Lưu trữ bộ cài.
- **25/12/2026, bản thử 26.12.8 đã build** (thread Sửa lỗi dùng thử báo, luồng chính kiểm bằng `gh api`):
  `rvt/ban-26-12-8-gop-test` @ `5121076` (= `rvt/fb-dung-thu` @ `fdf3eaa` + đổi số phiên bản và tài liệu); lần chạy đủ
  `51709418778` xanh ngay lượt đầu, 5 job đạt (net48 6316 + 3, net8.0 6318 + 3, net10.0 6319 + 3, thử cài thật). Bộ cài
  thử `AIchatREVIT-Setup-26.12.8-thu.exe` ở artifact `AIchatREVIT-SetupThu-5121076…` (id `17818458651`, hết hạn
  08/01/2027); chuyển thread Lưu trữ bộ cài ghi. Tài liệu `docs/ban-giao/ban-26-12-8.md` trên `rvt/fb-dung-thu` @
  `d81b6f8`. Chưa thử trên Revit thật: sửa gốc thẻ hỏi (S5), N1, thẻ hỏi đổi file, vẽ shop, S12; Revit 2025–2027. Chưa ai
  mở được file tải từ cloud. Bản nên dùng cho khách vẫn là 26.12.6 cho tới khi chủ dự án nói khác.
- **25/12/2026, ô tick "Tự động" trong khung chat** (chủ dự án tự gõ ở luồng chính, nguyên văn): "thêm check box tự động để
  khi giao task, tick chọn vào là Ai agent tự động chạy không hỏi lại tớ vấn đề gì, tự nghiên cứu đưa ra phương án xử lý
  phù hợp nhất. Sau khi xong task thì báo cáo lại tớ kết quả là được. Nghiên cứu triển khai và giao cho sub-thread phù
  hợp". Luồng chính hiểu: ô tick trong khung chat của add-in; khi tick, trợ lý không dừng hỏi lại bằng `ask_user`, tự chọn
  và ghi bằng `record_choice`, cuối lượt báo kết quả kèm danh sách đã tự chọn. Mở thread mới "Chế độ tự động" (nhánh
  `rvt/tu-dong`, tách từ `rvt/fb-dung-thu` @ `d81b6f8`): viết kế hoạch `docs/tu-dong/ke-hoach.md` rồi làm phần không đụng
  cổng an toàn. Thẻ xác nhận an toàn (xoá, quá ngưỡng phần tử, xuất nhiều, đọc file dự án, gửi ảnh, đổi file) CHƯA đụng:
  nới cổng an toàn là việc phải hỏi, luồng chính hỏi chủ dự án bằng nút bấm. Quyết định tự chọn: mở thread mới thay vì
  giao thread Sửa lỗi dùng thử (thread đó đang chờ kết quả thử lượt 2).
- **25/12/2026, ô "Tự động" tự đồng ý mọi thẻ an toàn** (chủ dự án, nút bấm). Câu hỏi: "Khi tick "Tự động" trong khung
  chat, các thẻ xác nhận an toàn của add-in (xoá phần tử, sửa quá 50 phần tử một lần, xuất nhiều bản vẽ, đọc file trong
  thư mục dự án) xử lý thế nào?". Trả lời: "Tự đồng ý hết" (lựa chọn ghi rõ: không hiện thẻ nào, kể cả xoá; trợ lý hiểu
  nhầm thì có thể xoá hoặc sửa sai cả mô hình, chỉ còn Ctrl+Z; phải bỏ luật "xoá luôn hỏi" đã chốt từ đầu). Lựa chọn đề
  xuất của luồng chính là "Vẫn hỏi thẻ an toàn". Từ đây: lượt gửi có tick "Tự động" thì add-in tự đồng ý các thẻ xoá,
  quá ngưỡng, cộng dồn, dữ liệu dự án, việc không hoàn tác, xuất nhiều, đọc file dự án, gửi ảnh; không tick thì như cũ.
  Chỉ khung chat bật được công tắc, theo từng lượt; trợ lý, skill, tham số lệnh, MCP không bật được. Giữ nguyên: từ chối
  ghi, "Revit đang bận", một lệnh một bước Ctrl+Z, không chạy mã tuỳ ý. Nhật ký ghi mã riêng cho lần tự đồng ý; báo cáo
  cuối lượt liệt kê. Được sửa hẹp các bài canh cổng an toàn cho đúng công tắc này, kèm bài canh mới. Quyết định tự chọn
  của luồng chính: thẻ đổi file sau lúc gửi tin không nằm trong câu hỏi, nên ở lượt tự động add-in không hỏi và cũng
  không ghi sang file khác (từ chối, báo lý do); chủ dự án đổi được.
- **25/12/2026, ô "Tự động" xong phần mã** (thread Chế độ tự động báo, luồng chính kiểm bằng `gh api`): `rvt/tu-dong` @
  `3e29660` (= `rvt/tu-dong-test` @ `a63be5c` + tài liệu), tách từ `rvt/fb-dung-thu` @ `d81b6f8`; CI thường `51723903551`
  xanh ngay lượt đầu (Revit 2024, net48 6352 + 3). Bốn commit đúng quy tắc, không tắt test, không thêm thư viện. Công tắc
  theo lượt ở `Tools.Core/AutoTurn.cs`, chỉ `AutoChatBackend` bật; tự đồng ý ở đúng một chỗ `ApprovalBroker.Ask`, mã nhật
  ký `AutoApproved…`; `ask_user` ở lượt tự động trả ngay lời "tự quyết"; thẻ đổi file ở lượt tự động thì từ chối ghi. Bài
  test cũ sửa đúng hai bài (đếm chỗ bắt đầu lượt 5 → 6; thêm hai cờ bool của lượt), `SafetyBypassTests`, `Gd4AttackTests`
  không sửa. Mô tả lệnh và `RevitRules.Text` không đổi (không chạm trần 110.000). Quyết định tự chọn: luồng chính cho
  add-in tự gửi "làm tiếp" tối đa 1 lần mỗi tin khi trợ lý kết thúc bằng câu hỏi; thread chọn ô tick luôn tắt khi mở
  Revit. Chưa thử trên Revit thật và Claude Code thật; chưa có lần chạy đủ; chưa đổi số phiên bản, chưa ra bản thử. Chờ
  chủ dự án: việc không Ctrl+Z được, đóng khung chat giữa lượt, nhớ ô tick, câu chữ và ba con số
  (`docs/tu-dong/cho-duyet.md`).
- **25/12/2026, bốn điểm của ô "Tự động" đã chốt** (chủ dự án, nút bấm): (1) hai việc Ctrl+Z không lùi được (phát hành
  lần sửa, ghi sổ trình duyệt): "Giữ tự đồng ý hết" (đề xuất của luồng chính là hỏi riêng hai việc này); (2) đóng khung
  chat giữa lượt tự động: "Vẫn làm tiếp (Recommended)"; (3) nhớ ô tick: "Luôn tắt khi mở Revit (Recommended)"; (4) câu
  chữ và ba con số (tự gửi "làm tiếp" 1 lần mỗi tin; danh sách tự đồng ý tối đa 30 việc; tối đa 10 tên file mỗi lần
  đọc): "Duyệt (Recommended)". Cả bốn khớp mã ở `rvt/tu-dong` @ `3e29660`, không đổi mã. Còn mở: thẻ đổi file ở lượt tự
  động (đang từ chối ghi, luồng chính tự chọn). Chưa gộp, chưa ra bản thử: chờ lời chủ dự án.
- **25/12/2026, bản thử 26.12.9 có ô "Tự động"** (chủ dự án, nút bấm trả lời câu "Ra bản thử mới có ô "Tự động" (26.12.9)
  luôn không?"): "Ra bản thử 26.12.9". Giao thread Chế độ tự động: nhánh `rvt/ban-26-12-9-gop-test` tách từ `rvt/tu-dong` @
  `e916a00` (= bản 26.12.8 + ô "Tự động"), một lần chạy đủ, bộ cài thử không quản lý thiết bị. Không tag, không Release.
  Link và hướng dẫn tải chỉ để ở thread Lưu trữ bộ cài.
- **25/12/2026, bản thử 26.12.9 đã build** (thread Chế độ tự động báo, luồng chính kiểm bằng `gh api`):
  `rvt/ban-26-12-9-gop-test` @ `ea65746` (= `rvt/tu-dong` @ `e916a00` + số phiên bản, một dòng chú thích, checklist trong
  `build.ps1`, tài liệu); lần chạy đủ `51732503519` xanh ngay lượt đầu, 5 job đạt (net48 6361 + 3, net8.0 6363 + 3,
  net10.0 6364 + 3, thử cài thật). Bộ cài thử `AIchatREVIT-Setup-26.12.9-thu.exe` ở artifact
  `AIchatREVIT-SetupThu-ea65746…` (id `17828472024`, hết hạn 08/01/2027); chuyển thread Lưu trữ bộ cài ghi. Tài liệu
  `docs/ban-giao/ban-26-12-9.md`, `docs/checklist-tu-dong.md` trên `rvt/tu-dong` @ `a6fecef`. Chưa thử trên Revit thật:
  ô "Tự động" với trợ lý thật, cùng các mục chưa thử của 26.12.8. Chưa ai mở được file tải và ảnh giao diện từ cloud.
  Nhánh tích hợp mới nhất từ đây là `rvt/tu-dong`; bản nên dùng cho khách vẫn là 26.12.6.
- **26/12/2026, hướng dẫn dựng Apps Script và trang bật tắt "Thư mục dự án" theo từng máy** (chủ dự án tự gõ ở luồng
  chính, nguyên văn): "hướng dẫn tớ chi tiết các bước tạo app script như dự án ClaudeCAD. Phần tính năng liên quan đến thư
  mục dự án tạo page riêng có thể bật tắt để cấp quyền sử dụng tính năng đó cho từng thiết bị". Luồng chính hiểu: (1) gửi
  chủ dự án bản hướng dẫn dựng Sheet và Apps Script (lấy từ `docs/quan-ly-thiet-bi/huong-dan-chu-du-an.md` trên
  `rvt/tu-dong` @ `a6fecef`; đã gửi cùng ngày); không mở dự án ClaudeCAD (mục "Dự án riêng biệt"), máy chủ này viết mới
  theo bản mô tả chủ dự án đưa 09/12/2026; (2) thêm một trang riêng trên Sheet để bật / tắt tính năng thư mục dự án cho
  từng máy; add-in bản có quản lý thiết bị chỉ cho dùng khi phong bì có chữ ký của đúng mã máy cho phép. Việc (2) giao
  sub-thread mới "Quyền tính năng theo máy" (danh bạ), nhánh `rvt/quyen-tinh-nang` tách từ `rvt/tu-dong` @ `a6fecef`,
  làm kế hoạch trước, chưa viết mã. Quyết định tự chọn của luồng chính: mở thread mới thay vì dùng thread Quản lý thiết
  bị cũ (phiên đó đã dùng khoảng 670 nghìn token ngữ cảnh). Chủ dự án chốt cùng ngày (nút bấm): câu "Trên trang bật tắt
  "Thư mục dự án" của Sheet, một máy mới (cậu chưa tick gì) thì mặc định thế nào? Chỉ áp dụng cho bản có quản lý thiết
  bị; bản thử vẫn dùng được như hiện nay." → "Mặc định tắt (Recommended)"; câu "Khi một máy KHÔNG được cấp quyền thư mục
  dự án, khách thấy gì trong khung chat? (Dự án và quy tắc khách đã tạo không bị xoá; cấp lại là dùng tiếp.)" → "Ẩn hẳn
  nút thư mục" (luồng chính đề xuất "Vẫn hiện nút, báo chưa cấp").
- **26/12/2026, quyền "Thư mục dự án" theo máy: kế hoạch xong và ba điểm chốt thêm** (thread Quyền tính năng báo, luồng
  chính kiểm bằng `gh api`): `rvt/quyen-tinh-nang` @ `a5a39db`, chỉ thêm `docs/quyen-tinh-nang/ke-hoach.md` và
  `cho-duyet.md`, chưa viết mã. Chủ dự án chốt (nút bấm, trừ câu 3 tự gõ):
  - câu "…máy bị tắt quyền "Thư mục dự án" thì vẽ shop xử lý thế nào? (Nút đính kèm ảnh / Word ở ô nhập không bị khoá vì
    không dùng thư mục dự án.)" → "Khoá theo luôn (Recommended)";
  - câu "Một khách đã tạo dự án và quy tắc dự án, sau đó máy bị tắt quyền. Khi khách mở file Revit thuộc dự án đó và nhờ
    vẽ, add-in làm gì?" → "Không áp dụng, không báo gì" (luồng chính đề xuất "Không áp dụng, báo một dòng");
  - câu về việc điền link máy chủ làm máy build không ra được bản thử (đuôi `-thu`): chủ dự án tự gõ, nguyên văn: "có
    nhánh thử riêng và xuất bản phiên bản mới sẽ vào nhánh chính. bản thử chỉ mình tớ dùng để test còn nhánh chính sẽ kết
    nối với app script và thông báo đến client khi ra version mới theo cách dự an ClaudeCAD đang làm". Luồng chính hiểu:
    bản thử build từ nhánh thử, không nối máy chủ, chỉ chủ dự án dùng; bản chính thức build từ nhánh chính (`main`), nối
    Apps Script, báo khách khi có bản mới. Luồng chính không mở dự án ClaudeCAD. Chủ dự án xác nhận cùng ngày (nút bấm):
    câu "Tớ hiểu lời cậu về hai nhánh như sau, đúng không? Bản thử: build từ nhánh thử, không nối máy chủ, chỉ cậu cài để
    test. Bản chính thức cho khách: chỉ build từ nhánh chính (main), nối Apps Script của cậu, máy khách phải được cậu
    duyệt trên Sheet. Tớ chỉ gộp mã vào main khi cậu nói "phát hành" cho từng bản." → "Đúng, làm vậy (Recommended)"; câu
    về báo bản mới "theo cách dự án ClaudeCAD đang làm" → "Dùng cách đang có (Recommended)" (giữ cách AIchatREVIT đã làm
    theo bản mô tả 09/12/2026: chủ dự án gõ số bản mới vào Sheet, máy đã duyệt thấy thẻ "Có phiên bản X"; không mở
    ClaudeCAD). Gộp hay đẩy `main` vẫn phải có lời "phát hành" của chủ dự án cho từng bản; phần sửa build / CI cho mô
    hình hai nhánh mới ở mức kế hoạch (`docs/quyen-tinh-nang/nhanh-thu-nhanh-chinh.md`), chưa viết mã.
  Quyết định tự chọn của luồng chính: không khoá nút đính kèm file; tên trang Sheet "Tính năng", cột "Thư mục dự án";
  dòng trong mục Giới thiệu chỉ hiện khi máy đã được cấp (khớp "ẩn hẳn"); add-in mới gặp máy chủ chưa cập nhật thì coi là
  chưa cấp; quyền chốt theo lượt chat.
- **26/12/2026, quyền "Thư mục dự án" theo máy: mã xong, câu chữ và cách làm hai nhánh** (thread Quyền tính năng báo,
  luồng chính kiểm bằng `gh api`): `rvt/quyen-tinh-nang` @ `3558fe0` (6 commit của thread, tác giả và dòng ghi công
  đúng, 44 file, không thêm Skip / Ignore / thư viện; máy chủ thêm `TinhNang.js`, bản 1.1.0; add-in thêm
  `ProjectPermissionTests`; sửa 3 test Node cũ để thêm trang / trường mới vào danh sách mong đợi). Chưa có CI, chưa chạy
  trên Revit thật, chưa chạy trên Google thật. Chủ dự án trả lời cùng ngày:
  - ba câu khách thấy ("Thư mục dự án: đã cấp"; hai câu "Tự động" bản rút cho máy chưa được cấp, nguyên văn ở mục 2 của
    `docs/quyen-tinh-nang/cho-duyet.md`) → "Duyệt (Recommended)";
  - câu hỏi cất link máy chủ ở đâu (lần hỏi đầu viết khó hiểu), chủ dự án tự gõ, nguyên văn: "khi client cài add-in sẽ
    gửi thông báo đến email của tớ gồm tên thiết bị, các thông tin về thời gian, yêu cầu kèm mã key để tớ gửi mã đến cho
    client nhập vào". Luồng chính hiểu đây là mô tả luồng kích hoạt chủ dự án muốn; cách đang có đã làm phần lớn (email
    "Có máy mới xin kích hoạt" kèm tên máy, mã máy và key; khách nhập key trong khung chat), khác một điểm: email gửi khi
    khách bấm "Gửi yêu cầu kích hoạt", không phải ngay lúc cài. Hỏi lại bằng lời dễ hiểu: "…Địa chỉ đó để ở đâu?…" →
    "Cất kín trên GitHub (Recommended)" (GitHub Secrets do chủ dự án tự đặt; lựa chọn có ghi phải sửa phần đóng bộ cài
    và vài bài kiểm tự động đang canh phần đó);
  - kiểu kích hoạt cho bản chính thức đầu tiên → "Dùng kiểu đang có trước (Recommended)" (hướng nhập key lúc chạy bộ cài
    làm ở bản sau);
  - repo công khai hay riêng tư → "Quyết sau": giữ nguyên hiện trạng, luồng chính hỏi lại trước lần phát hành chính
    thức đầu tiên.
  Quyết định tự chọn của luồng chính: bản chính thức đầu chưa có nút "Tải về" (khớp "Dùng cách đang có"); phần mã cho mô
  hình hai nhánh làm sau khi chặng 2 qua test, trên nhánh riêng, cùng thread. Nhánh `main` chưa tồn tại trên GitHub
  (kiểm bằng `gh api` 26/12); tạo `main` là một phần của lần "phát hành" đầu, phải có lời chủ dự án.
- **26/12/2026, quyền "Thư mục dự án" theo máy đạt test; mô hình hai nhánh xong phần mã** (thread Quyền tính năng báo,
  luồng chính kiểm bằng `gh api`):
  - phần khoá: `rvt/quyen-tinh-nang` @ `325b290`; test độc lập bằng agent khác, sửa hai lỗi (ô tick cũ còn sót làm máy
    đăng ký sau được cấp nhầm quyền; máy bị khoá vẫn thấy tên lệnh đã ẩn ở dòng trạng thái). CI mức thường `51961146879`
    @ `5cbb1f3` xanh lượt đầu; luồng chính đọc nhật ký: Node 183/183, net48 6381 + 3. Hai điểm nhẹ chưa sửa, ghi trong
    bàn giao: cấp lại quyền rồi chat tiếp cuộc cũ thì trợ lý có thể vẫn nói máy không có chức năng; phiên Revit khác đổi
    quyền thì nút cập nhật chậm tới lượt kế;
  - hai nhánh: `rvt/hai-nhanh` @ `a938157` (tách từ `325b290`), chưa test độc lập, chưa có CI. Mã trong repo giữ ba ô
    trống ở `DeviceServerSettings.cs`; link web app và khoá công khai chỉ vào bản chính thức lúc build, từ hai GitHub
    Secrets `AICHAT_WEBAPP_URL`, `AICHAT_PUBLIC_KEY` của repo `Tieudao-dot/ClaudeREVIT`, chỉ ở bước "Build bản chính thức"
    của `ci.yml` (chỉ chạy khi nhánh là `main`); `build.ps1 -Official` dừng khi thiếu hay sai, chỉ in dấu vân tay khoá.
    Nhánh `rvt/…` ra bản chưa nối máy chủ như trước. Các test canh CI / bộ cài đã sửa theo luật mới, không bài nào bị
    tắt (bảng ở `docs/ban-giao/hai-nhanh.md`). Không ai tạo `main`, tag hay bản phát hành. Lưu ý cho lần phát hành:
    `main` phải nhận một commit mới thì CI mới chạy; lần đẩy chỉ sửa tài liệu không chạy CI.
  Từ đây thread không điền link hay khoá vào mã nguồn; chủ dự án tự đặt hai Secrets trong Settings của repo. Quyết định
  tự chọn của luồng chính: dùng Secrets cấp repo, chưa làm GitHub Environment giới hạn theo nhánh `main` (lý do: link
  vẫn nằm trong file cài chính thức nên lợi thêm ít, mà chủ dự án phải làm thêm bước trong Settings); xem lại cùng lúc
  với câu "repo công khai hay riêng tư". Một lần chạy đủ duy nhất ở cuối chặng hai nhánh, phủ cả phần khoá.
- **26/12/2026, quyền "Thư mục dự án" theo máy và mô hình hai nhánh: lần chạy đủ xanh** (thread Quyền tính năng báo,
  luồng chính kiểm bằng `gh api`): `rvt/hai-nhanh` @ `29eb76b` (mã đã chạy đủ ở `29b8677`, trên `rvt/hai-nhanh-test`).
  Lần chạy đủ `51972274707` (lần đẩy, lượt 1, không chạy lại): 5 job đạt, không bước nào đỏ; luồng chính đọc nhật ký:
  Node 183/183, net48 6419 + 3, net8.0 6421 + 3, net10.0 6422 + 3; không có link máy chủ trong nhật ký; bước "Build bản
  chính thức (chỉ main)" bị bỏ qua đúng như thiết kế. Bản chính thức trên `main` sẽ mang tên artifact riêng
  `AIchatREVIT-ChinhThuc-<commit>` (luồng chính tự chọn, để không đưa nhầm bản chưa nối cho khách); artifact
  `AIchatREVIT-Setup-<commit>` của nhánh `rvt/…` là bản chưa nối máy chủ, không đưa khách. **Nhánh tích hợp mới nhất từ
  đây là `rvt/hai-nhanh`.** Chưa kiểm được: đường riêng của `main` (Secrets, bước build chính thức) chỉ chạy ở lần đẩy
  `main` đầu tiên; chưa chạy trên Revit thật; chưa chạy trên Google thật. Chưa ra số phiên bản mới, chưa gửi bộ cài
  nào vào thread Lưu trữ (chủ dự án chưa yêu cầu). Đã gửi chủ dự án bản hướng dẫn thứ hai (mục 8 đặt hai Secrets, mục
  10.5 trang Tính năng, mục 13.6 thứ tự cập nhật: máy chủ trước, add-in sau).
- **28/12/2026, chủ dự án đã dựng máy chủ quản lý thiết bị** (thread Quyền tính năng báo; chủ dự án làm việc trực tiếp
  trong thread đó): ảnh "Kiểm tra máy chủ" bản `1.1.0` toàn ĐẠT, chỉ một dòng CHÚ Ý về `latest.json` (chưa có repo phát
  hành, đúng như hiện trạng); chủ dự án báo `ping` đạt và đã đặt hai Secrets. Thread chỉ thấy ảnh bước kiểm tra; luồng
  chính và thread đều **không kiểm được** `ping` và Secrets (phiên cloud không đọc được Secrets). Thread thêm
  `docs/quan-ly-thiet-bi/lam-tung-buoc.md` trên `rvt/hai-nhanh` @ `a2017cd` (chỉ tài liệu; luồng chính kiểm: một commit
  đúng tác giả, một file, không có link máy chủ, khoá hay email). Chưa có `main`, chưa có bản chính thức; chủ dự án
  chưa nói "phát hành". Trước lần phát hành đầu vẫn phải hỏi lại: repo công khai hay riêng tư.
- **28/12/2026, chủ dự án cho phát hành bản chính thức đầu tiên 26.12.10** (gõ ở luồng chính, nguyên văn): "như bây giờ
  có thể phát hành version và trả về thiết bị sử dụng add-in rồi chứ". Luồng chính trả lời: về kỹ thuật được, nhưng bản
  chính thức chưa từng build và chưa chạy trên Revit thật (ô "Tự động", khoá "Thư mục dự án", luồng kích hoạt, hai
  Secrets); khuyên cậu cài thử trước. Rồi hỏi hai câu bấm:
  - "Phát hành bản chính thức đầu tiên (26.12.10, có nối máy chủ quản lý thiết bị của cậu) theo cách nào? Bản này chưa
    từng chạy trên Revit thật." → chủ dự án chọn **"Phát hành và gửi khách luôn"** (luồng chính đề xuất "Phát hành, tớ
    cài thử trước"; lựa chọn đã ghi rõ: lỗi kích hoạt hay lỗi ô Tự động nếu có thì khách gặp trước).
  - "Repo … đang công khai … Lần phát hành này để công khai hay chuyển riêng tư?" → **"Giữ công khai lần này
    (Recommended)"**.
  Từ đây: được tạo nhánh `main` và đẩy **đúng bản 26.12.10** lên đó (một commit gọn). Lời cho phép này chỉ cho bản
  26.12.10; bản sau phải có lời "phát hành" mới. Vẫn chưa được: tag, Release trên GitHub, repo phát hành công khai, chứng
  thư ký số. Link và hướng dẫn tải chỉ để ở thread Lưu trữ bộ cài.
  Quyết định tự chọn của luồng chính (28/12): số phiên bản 26.12.10 theo quy ước "YY.M.n"; trước khi tạo `main`, thread
  Quyền tính năng dựng `rvt/ban-26-12-10-gop-test` từ `rvt/hai-nhanh` (chỉ nâng số phiên bản và tài liệu) và phải có một
  lần chạy đủ xanh; luồng chính tạo `main` là một commit gốc mang đúng cây file của commit đã xanh đó; đọc dấu vân tay
  khoá công khai trong nhật ký build của `main` báo cậu so trước khi gửi khách.
- **28/12/2026, nhánh `main` đã được tạo cho bản chính thức 26.12.10** (luồng chính làm, theo lời "Phát hành và gửi
  khách luôn" của chủ dự án cùng ngày): `main` @ `64ce262` là một commit gốc, cây file đúng bằng commit `afd5f9f` của
  `rvt/ban-26-12-10-gop-test` (luồng chính so: không khác byte nào). Trước đó: lần chạy đủ `52278170461` @ `cc626a1`
  xanh; trên cloud một bài test của ô "Tự động" đỏ một lần, thread Chế độ tự động tìm ra gốc là **bài test** (bên trả lời
  giả đọc `Hold` ba lần; `InlineUiDispatcher` chạy việc giao diện ngay trên luồng nền), mã sản phẩm đúng (mô phỏng cách
  xếp hàng của khung chat thật 34.015 lần không lỗi; chưa phải WPF / Revit thật). Luồng chính tự chọn đưa bản vá hai file
  test (`rvt/tu-dong-test-on-dinh` @ `afd5f9f`, không đụng `src/`, không bỏ kiểm tra nào, thêm hai) vào bản 26.12.10;
  thread Quyền tính năng rà và chạy đủ lại: `52282766443` @ `afd5f9f` xanh lượt 1 (luồng chính đọc nhật ký: Node 183,
  net48 6419 + 3, net8.0 6421 + 3, net10.0 6422 + 3, không có link máy chủ). Việc để sau phát hành: soát các bài test
  khác dùng `InlineUiDispatcher`; `RunToIdleAsync` chưa có hạn riêng. **Từ đây `main` tồn tại: mọi lần đẩy `main` là một
  lần phát hành và phải có lời "phát hành" của chủ dự án cho đúng bản đó.**
- **28/12/2026, bản chính thức 26.12.10 đã build xong trên `main`** (luồng chính kiểm bằng `gh api`, tự đọc nhật ký):
  lần chạy `52285675958` @ `64ce262` (lần đẩy, lượt 1) 5 job đạt; Node 183/183, net48 6419 + 3, net8.0 6421 + 3,
  net10.0 6422 + 3. Bước "Build bản chính thức (chỉ main)" chạy thật lần đầu và đạt: cả bốn đời Revit in `connected,
  public key fingerprint 8A13-B222-9250-20C9`; hai Secrets chỉ hiện `***`, nhật ký không có link máy chủ. Bộ cài chính
  thức được thử cài / cài đè / gỡ / cài lại trên máy ảo Windows của CI (không có Revit): đạt. File đưa khách: artifact
  `AIchatREVIT-ChinhThuc-64ce262…` (id `18045474230`, 4.455.145 byte, hết hạn 11/01/2027), bên trong
  `AIchatREVIT-Setup-26.12.10.exe`; chưa ký số. Không tag, không Release. Đã giao thread Lưu trữ ghi dòng 23 và để link,
  hướng dẫn ở đó. **Bản đưa khách từ đây là 26.12.10** (chủ dự án chọn gửi khách luôn). Chưa kiểm: chủ dự án so dấu vân
  tay với số ghi lúc tạo khoá; chạy trên Revit thật; kích hoạt với máy chủ Google thật; Revit 2025–2027.
- **28/12/2026, chủ dự án yêu cầu đổi chỗ nhập key sang bộ cài** (gõ ở luồng chính sau khi 26.12.10 build xong, nguyên
  văn): "update lại phần nhập key. khi client vừa tải bộ cài về và bắt đầu chạy cài đặt cần xin key để chạy cài đặt lần
  đầu. Khi client bắt đầu chạy sẽ gửi thông tin về email tớ kèm key, tớ gửi key qua client nhập vào ô cần nhập key cài đặt
  mới tiếp tục chạy setup được để cài". Trùng hướng đã dặn 15/12/2026 và 26/12/2026 (khi đó chọn "Dùng kiểu đang có
  trước" cho bản chính thức đầu). Chỉ áp dụng bản chính thức nối máy chủ; bản thử không có phần này (lời 15/12). Đây là
  thay đổi bộ cài, máy chủ và quản lý thiết bị: làm theo trình tự kế hoạch → chủ dự án duyệt điểm chính, câu chữ, con số
  → viết mã → test độc lập → CI; **không ra bản mới khi chủ dự án chưa nói "phát hành"**.
- **28/12/2026, ba điểm chủ dự án chốt cho việc nhập key ở bộ cài** (bấm chọn):
  - "Khách nhập đúng key ở bộ cài và cài xong. Khi mở Revit, khách dùng được ngay hay còn phải chờ cậu duyệt thêm một lần
    trên Sheet?" → **"Vẫn chờ duyệt trên Sheet"** (luồng chính đề xuất "Dùng được ngay"). Key ở bộ cài chỉ để cài được;
    máy vẫn ở Chờ duyệt tới khi chủ dự án đổi Active.
  - "… Trong lúc chờ bản mới có ô key ở bộ cài, cậu có gửi 26.12.10 cho khách không?" → **"Vẫn gửi 26.12.10"** (luồng
    chính đề xuất chờ bản mới). Lựa chọn ghi: máy đã kích hoạt ở 26.12.10 thì cài bản sau không bị hỏi key lại.
  - "… Bộ cài có thêm ô để khách ghi tên và số điện thoại (hoặc Zalo) không?" → **"Không thêm ô"** (luồng chính đề xuất
    có, bắt buộc).
  Luồng chính tự chọn (đã báo chủ dự án trong cùng tin): chỉ hỏi key ở lần cài đầu trên mỗi máy, cài đè không hỏi lại; bộ
  cài vẫn hiện trang báo dữ liệu và ô "Tôi đồng ý" trước khi gửi thông tin máy; lớp kiểm tra máy trong add-in giữ
  nguyên; mở thread mới "Key lúc cài đặt" thay vì dùng tiếp thread Quyền tính năng. Chặng 1 chỉ khảo sát và viết kế
  hoạch; còn phải gỡ: nút "Nhập key" trong khung chat hiện kích hoạt máy luôn, trái lựa chọn thứ nhất nếu dùng chung key.
- **28/12/2026, kế hoạch key lúc cài đặt được duyệt** (`rvt/key-cai-dat` @ `e012fcb`, `docs/key-cai-dat/ke-hoach.md`,
  `cho-duyet.md`; luồng chính đã đọc cả hai). Chủ dự án bấm chọn:
  - nút "Nhập key" trong khung chat ở bản mới → **"Ẩn nút ở bản mới (Recommended)"**;
  - câu chữ khách thấy ở trang nhập key của bộ cài (bảng (b) của `cho-duyet.md`) → **"Duyệt (Recommended)"**;
  - con số (bảng (c): key cài đặt dạng `CD-` + 16 ký tự, không hết hạn, gắn một máy; nhập sai tối đa 10 lần mỗi máy mỗi
    giờ; chờ máy chủ 15 giây; email 1 thư mỗi máy mỗi 30 phút, 10 mỗi giờ, 40 mỗi ngày; mã ngoại tuyến tối đa 30 ngày) →
    **"Duyệt (Recommended)"**.
  Luồng chính tự chọn: máy không mạng lúc cài thì ô key nhận cả mã ngoại tuyến `AICR1.…` (C2); cài im lặng lần đầu phải
  kèm `/KEYCAI=…` (C3); việc chủ dự án có cài thử trước khi gửi khách (C4) hỏi lúc phát hành; lần chạy đủ để dành cho lúc
  chuẩn bị phát hành (kèm nâng số phiên bản), không chạy trước. Thiết kế: key cài đặt khác loại key kích hoạt, chỉ cho
  cài, máy vẫn "Chờ duyệt"; chương trình phụ `src/AIchatREVIT.SetupKey` (net48) kèm bộ cài chính thức; máy chủ lên
  `1.2.0` và **phải cập nhật trước khi phát bộ cài mới**; bản thử và nhánh `rvt/…` không có bước này.
- **28/12/2026, key lúc cài đặt: mã xong, test độc lập đạt, lần chạy đủ xanh** (thread Key lúc cài đặt báo; luồng chính
  kiểm bằng `gh api`, tự đọc nhật ký): `rvt/key-cai-dat` @ `00fc0c9` (mã đã chạy CI ở `fb3b921` = `rvt/key-cai-dat-test`;
  sau đó chỉ thêm tài liệu). Lần chạy đủ `52305188515` (lần đẩy, lượt 1) 5 job đạt: Node 206/206, net48 6496 + 3, net8.0
  6498 + 3, net10.0 6499 + 3; thử cài đạt cả mục 10 (bộ cài có bước key, chương trình phụ giả) và mục 11 (chương trình phụ
  thật, bản chưa nối); nhật ký không có link máy chủ. Gồm: máy chủ `1.2.0` (`xinCaiDat`, `keyCaiDat`, cột "Nhập key cài
  lúc", menu "Gửi lại key cài đặt"), `src/AIchatREVIT.Device/SetupKey.cs`, `src/AIchatREVIT.SetupKey/` (net48), trang key
  trong `installer/AIchatREVIT.iss` (`#ifdef NeedKey`, chỉ khi `build.ps1 -Official`), ẩn nút "Nhập key" trong khung
  chat. Test độc lập sửa một lỗi (trang key mất số liên hệ). Bài canh đã sửa, không bài nào tắt hay bỏ:
  `InstallerTests.Setup_InstallsPerUser_WithoutAdminRights` (trước cấm `Exec` / `SaveString`, nay đúng một lần mỗi thứ,
  chỉ trong khối `NeedKey`), `InstallerTests.Files_CopyEachRevitFolder…`, `DeviceChatTests.PendingMachine…` (không còn
  nút "Nhập key"), và 5 bài Node sửa phần mong đợi (cột, ô, số bản, nhãn email). Chữ chỉ chủ dự án thấy (nhãn key trong
  email, ô và thông báo của menu gửi lại key, tên sự kiện nhật ký): luồng chính tự duyệt. **Chưa kiểm được:** bước
  `-Official` trên GitHub với bước key (chỉ `main`); máy chủ Google thật (chủ dự án chưa dán 1.2.0); chương trình phụ nối
  máy chủ thật trên Windows; trang key bằng mắt ở 125 / 150 %; phần mềm diệt virus; Revit thật. **Giới hạn đã biết:**
  cài bản `-thu` rồi cài bản chính thức được coi là cài đè, không hỏi key; key truyền bằng `/KEYCAI=` nằm trong log bộ cài;
  máy chỉ có giấy chứng nhận cài rồi bị Disabled vẫn gỡ và cài lại được (add-in vẫn khoá). **Chưa ra bản, chưa đụng
  `main`:** chờ chủ dự án nói "phát hành"; khi đó cập nhật máy chủ 1.2.0 TRƯỚC (hướng dẫn mục 13.7), nâng số phiên bản,
  một lần chạy đủ, hỏi C4 (cài thử trước khi gửi khách) và câu "cửa sổ Giới thiệu" ở trang dữ liệu của bộ cài (câu cũ,
  nên đổi thành "mục Giới thiệu trong Cài đặt"). Nhánh tích hợp mới nhất từ đây là `rvt/key-cai-dat`.
- **29/12/2026, câu "Giới thiệu" ở trang dữ liệu của bộ cài đã đổi** (thread Key lúc cài đặt báo: chủ dự án bấm "Đổi câu
  Giới thiệu" ngay trong thread đó; luồng chính không thấy được lần bấm, chỉ kiểm được mã): `rvt/key-cai-dat` @ `4b895ff`,
  hai bản trang dữ liệu trong `installer/Vietnamese.isl` đổi "cửa sổ Giới thiệu" thành "mục Giới thiệu trong Cài đặt",
  thêm một bài canh trong `InstallerTests.cs`, không sửa bài cũ. CI thường `52445518339` (lần đẩy, lượt 1) xanh; luồng
  chính đọc nhật ký: Node 206/206, net48 6489 + 3, thử cài đạt cả mục 10 và 11. Lần chạy đủ gần nhất vẫn ở `fb3b921`;
  lần chạy đủ kế tiếp làm lúc chuẩn bị phát hành. Vẫn chờ chủ dự án nói "phát hành"; còn hỏi C4 lúc đó.
- **29/12/2026, chủ dự án cho phát hành bản có key lúc cài đặt** (bấm nút ở luồng chính, nguyên văn): "Phát hành bản
  mới", trả lời câu "Cậu có muốn phát hành bản chính thức mới có bước nhập key lúc cài đặt không?". Lời này chỉ cho bản
  đó: số **26.12.11** (luồng chính đặt theo quy ước "YY.M.n"), từ `rvt/key-cai-dat` @ `4b895ff`. Trình tự (luồng chính tự
  chọn, như lần 26.12.10): thread Key lúc cài đặt dựng `rvt/ban-26-12-11-gop-test` (chỉ nâng số phiên bản và tài liệu),
  một lần chạy đủ xanh; luồng chính đẩy `main` một commit mới nối tiếp `64ce262`, cây file đúng bằng commit đã xanh; đọc
  nhật ký build `main` (dấu vân tay khoá phải là `8A13-B222-9250-20C9`, không lộ link); link và hướng dẫn chỉ để ở thread
  Lưu trữ. Không tag, không Release. **Chủ dự án phải cập nhật máy chủ lên 1.2.0 trước khi gửi bộ cài mới cho khách**
  (hướng dẫn mục 13.7); đã gửi hướng dẫn cùng lúc.
- **29/12/2026, hai lựa chọn của chủ dự án cho bản 26.12.11** (bấm nút, nguyên văn): câu "Khi bản build xong, cậu muốn
  làm thế nào?" → **"Gửi khách luôn"** (luồng chính đề xuất "Tớ cài thử trước"; đã nêu: bước xin key chưa chạy lần nào
  với máy chủ thật, lỗi thì khách mới không cài được cho tới khi có bản sửa, vẫn gửi được 26.12.10); câu về repo công
  khai → **"Giữ công khai lần này (Recommended)"**, chỉ cho bản 26.12.11. **Luồng chính phát hiện cùng ngày** (đọc
  `ci.yml`, `test-installer.ps1` ở `4b895ff`): trên `main` bước thử cài chạy trên bộ cài chính thức, nay có bước key và
  chương trình phụ đã nối máy chủ thật, nên sẽ đỏ hoặc gọi máy chủ thật. Tự chọn: sửa trước khi đẩy `main`, với ràng buộc
  máy build không bao giờ gọi máy chủ quản lý thật và không bỏ bài thử cài nào; giao thread Key lúc cài đặt.
- **29/12/2026, bản 26.12.11: lần chạy đủ đầu đỏ, lộ lỗi đua luồng có sẵn ở mã khoá máy; chủ dự án cho sửa luôn.**
  `rvt/ban-26-12-11-gop-test` @ `0312361`, lần chạy đủ `52451968991` (lượt 1) đỏ một bài trên net48:
  `DeviceServiceTests.ClockTurnedBack_Locks_UntilTheServerTimeIsSeenAgain` (mong `ClockBehind`, ra `Active`); job build và
  thử cài, Node 206, net8.0, net10.0 đạt (luồng chính tự đọc nhật ký). Gốc (thread Key lúc cài đặt tìm, luồng chính đọc
  mã thấy khớp): `DeviceService.SafeUpdate` ghi file rồi mới `ApplyState`, không chung khoá, nên lượt hỏi nền có thể áp bản
  cũ đè bản mới trong bộ nhớ; file trên đĩa không mất mốc (ghi trong khoá file). Có cả ở 26.12.10. Ảnh hưởng: thẻ trạng
  thái và quyền "Thư mục dự án" có thể hiện cũ tới lần đọc kế; trên lý thuyết một lượt chat lọt ở máy đáng bị khoá (đọc
  từ mã, chưa dựng). Thread dựng lại được 1 lần / 18.000 lượt dưới tải, chắc chắn khi ép luồng nền trả muộn; việc CI đỏ
  đúng đường này là suy luận. Chủ dự án chọn (bấm nút, nguyên văn): **"Sửa lỗi luôn trong 26.12.11 (Recommended)"**
  (lựa chọn kia: "Ra bản trước, sửa lỗi sau"). Giao thread: sửa đúng gốc, không giữ `_gate` lúc đọc ghi đĩa, bài canh đỏ
  trước xanh sau, bài cũ giữ nguyên, agent khác test lại, đẩy một lần (lượt 2/3). `main` chưa đẩy.
- **29/12/2026, bản 26.12.11: lần chạy đủ thứ hai đỏ ở hai bài thẻ đổi file (lỗi ở bộ giả lập của bài test).**
  `rvt/ban-26-12-11-gop-test` @ `e5f895b` (sửa `DeviceService.cs` +55 −9, bài canh mới `DeviceStaleApplyTests.cs`), lần
  chạy đủ `52490037054` (lượt 1) đỏ trên net48 6508/6510: `FileAtSendTests.Refused_ThenBackToA_WritesAWithoutACard` và
  `Accepted_TheTurnTreatsBAsRight_CAsksAgain_AAndBDoNot_AndTheNextMessageForgets` (lệnh đáng chạy bị từ chối "người dùng
  đã đổi file"); bài đồng hồ của thiết bị đạt; net8.0, net10.0, Node 206, build và thử cài đạt (luồng chính tự đọc nhật
  ký). Gốc (thread tìm, luồng chính đọc mã thấy khớp): rig có `_main.OnRaise = () => _dispatcher.Drain(_viewing!)`, vòng
  Drain của lệnh trước còn chạy khi bài test đã đổi `_viewing`, nên vớt lệnh mới bằng tài liệu cũ; hướng sai là từ chối,
  không ghi nhầm file; mã và test phần này không đổi từ 24/12. Thread dựng lại được bằng cách chèn chờ 150 ms. Phần "máy
  khách không gặp" mới chỉ đọc từ mã, chưa thử Revit thật. **Quyết định tự chọn:** chỉ sửa bộ giả lập của bài test
  (không đụng `src/`, không đổi assert, không thêm chờ hay thử lại), agent khác kiểm, đẩy lượt 3/3; lượt này đỏ thì dừng,
  hỏi chủ dự án. `main` chưa đẩy.
- **30/12/2026, bản 26.12.11: lần chạy đủ thứ ba đỏ, hết 3 lượt; chủ dự án cho sửa gốc rồi build lại.**
  `rvt/ban-26-12-11-gop-test` @ `92c2032` (chỉ sửa rig test đổi file), lần chạy đủ `52574290041` (lượt 1) đỏ hai bài khác:
  net10.0 6512/6513 `ProjectReplaceRaceReviewTests.LinkCheck_AFileRenamedUnderneath_IsNotReportedAsALink` (mong 0, ra 1);
  net48 6509/6510 `M2AttackTests.Seconds_CountOnlyTheExport_NotTheTimeTheUserSpendsOnTheQuestion` (khoảng 0–1,5, ra 1,9).
  net8.0, Node 206, build và thử cài đạt; hai nhóm bài đỏ ở hai lần trước lần này đạt (luồng chính tự đọc nhật ký). Ba
  lần đỏ ở ba chỗ khác nhau, đều là bài nhạy thời gian trên máy CI Windows. Luồng chính dừng và hỏi; chủ dự án chọn (bấm
  nút, nguyên văn): **"Sửa gốc rồi build lại (Recommended)"** (hai lựa chọn kia: "Build lại, không sửa gì", "Hoãn bản
  26.12.11"). Giao thread Key lúc cài đặt: tìm gốc hai bài (gốc ở `src/` thì dừng, báo trước), rà các bài nhạy thời gian
  cùng kiểu và chỉ sửa bài có căn cứ, không bỏ / tắt / bớt assert / thêm thử lại, agent khác kiểm, một lần chạy đủ mới.
  Luồng chính tự đặt: bước ổn định này tối đa 3 lượt mới, đỏ nữa thì hỏi lại. `main` chưa đẩy, vẫn `64ce262`.
- **30/12/2026, lỗi báo nhầm "không an toàn" khi đọc file thư mục dự án: chủ dự án chọn để nguyên.** Gốc của bài đỏ
  `ProjectReplaceRaceReviewTests.LinkCheck_AFileRenamedUnderneath_IsNotReportedAsALink` (thread Key lúc cài đặt tìm, luồng
  chính đọc mã thấy khớp): `SafePaths.IsLink` (`src/AIchatREVIT.Tools.Core/Files/SafePaths.cs`) ném lỗi khi file bị đổi
  tên giữa `File.Exists` và `File.GetAttributes`, `PassesThroughLink` coi là có lối tắt (siết có chủ ý);
  `FolderAccess.ReadSteadily` thử 20 lần rồi ném lỗi của lần cuối, nên lần cuối trúng khe thì thành `Unsafe`. Hướng sai:
  từ chối oan, sai lý do; không thấy đường lọt lối tắt. Mức chứng minh: dựng lại bằng ép thời điểm trên Linux, chưa dựng
  ngẫu nhiên, chưa thử Windows. Chủ dự án chọn (bấm nút, nguyên văn): **"Để nguyên, không sửa"** (luồng chính đề xuất
  "Sửa trong 26.12.11": chỉ báo `Unsafe` khi 3 lần thử cuối liên tiếp thấy lối tắt). Hệ quả: không sửa `src/`, không sửa
  bài test đó; **lỗi đã biết, để ngỏ**; bài này có thể đỏ ngẫu nhiên ở lần chạy đủ và trên `main`, khi đó không sửa,
  không tạo lần chạy mới, hỏi chủ dự án. Bài `M2AttackTests.Seconds_…` và việc rà bài nhạy thời gian vẫn làm, chỉ trong
  `tests/`.
- **30/12/2026, chủ dự án báo máy chủ đã lên 1.2.0** (thread Key lúc cài đặt chuyển lại; chủ dự án gõ trong thread đó,
  nguyên văn): "tớ xong bước 5 rồi" (bước 5 của bản hướng dẫn thread đó gửi = mở `?action=ping` thấy
  `"banMayChu":"1.2.0"`, `"ready":true` và menu có "Gửi lại key cài đặt"). Không thread nào tự kiểm được (không có link
  web app, đúng thiết kế): đây là lời chủ dự án. Điều kiện "máy chủ 1.2.0 trước, bộ cài sau" coi như đã đạt cho bản
  26.12.11.
- **30/12/2026, lần chạy đủ kế tiếp của 26.12.11: có vấn đề thì báo chủ dự án ngay** (chủ dự án gõ ở luồng chính,
  nguyên văn): "chạy lần này có vấn đề gì thì báo cáo lại tớ để xử lý luôn". Thread không tự sửa, không tự chọn cách xử
  lý, không tạo lần chạy mới; luồng chính tự đọc nhật ký rồi báo chủ dự án kèm các lựa chọn.
- **30/12/2026, phát hành bản chính thức 26.12.11 (key lúc cài đặt):** theo lời chủ dự án "Phát hành bản mới" (29/12/2026, chỉ
  cho đúng bản này). Lần chạy đủ `52718191558` trên `rvt/ban-26-12-11-gop-test` tại `df861b8` xanh ngay lượt 1 (Node 206; net48
  6510 + 3; net8.0 6512 + 3; net10.0 6513 + 3). Luồng chính đẩy `main` = `d4b96f1`: một commit mới trên `64ce262`, cây file đúng
  bằng `df861b8`. Lần chạy `main` `52721426490` xanh lượt 1, luồng chính tự đọc nhật ký: bước "Build bản chính thức (chỉ main)"
  đạt; bốn đời Revit in dấu vân tay `8A13-B222-9250-20C9`; nhật ký không lộ link máy chủ; bộ cài chính thức cài im lặng không có
  `/KEYCAI` thì dừng mã 7 và không ghi gì; kịch bản cài, cài đè, gỡ chạy trên bản đóng lại không có bước key; test như lần chạy đủ.
  File cài CHƯA KÝ SỐ. Artifact `AIchatREVIT-ChinhThuc-d4b96f1…` (hết hạn 13/01/2027). Không tạo tag, không tạo Release. Link tải
  và hướng dẫn chỉ nằm ở thread Lưu trữ bộ cài. Chưa kiểm được: xin key / nhập key với máy chủ Google thật, Revit thật, máy có
  phần mềm diệt virus. Lỗi đã biết để ngỏ theo lựa chọn của chủ dự án: báo nhầm "không an toàn" khi đọc file thư mục dự án.
  Mọi lần đẩy `main` sau này vẫn phải có lời "phát hành" của chủ dự án cho đúng bản đó.
- **22/12/2026, tính năng thư mục dự án** (chủ dự án trao đổi và chốt trực tiếp trong thread "Thêm thư mục dự án"; luồng
  chính chỉ ghi lại theo báo cáo của thread, chi tiết và nguyên văn ở `docs/thu-muc-du-an/ke-hoach.md` trên nhánh
  `rvt/thu-muc-du-an`): nút thư mục trong khung chat, mỗi dự án gắn một thư mục trên máy; add-in tự đọc file và hỏi khách
  mỗi lần đọc, trợ lý vẫn chạy với công cụ có sẵn bị tắt; "quy tắc dự án" lưu hai bản; đợt 1 đọc văn bản và bảng. PDF có
  chữ đọc bằng thư viện PdfPig 0.1.16 (Apache-2.0, thư viện ngoài đầu tiên) chạy trong chương trình phụ `.exe` riêng đi
  kèm bộ cài, vì bản này có lỗ hổng đã công bố. Bốn việc TM1–TM4 làm lần lượt theo quy trình đầy đủ. Việc này và UX 3
  cùng sửa khung chat từ `69168e8`: cần bước gộp trước khi ra bản thử.
- **15/12/2026, không "chạy lại" lần CI đang giữ file còn dùng** (bài học): luồng chính gọi chạy lại lần CI của bản
  26.12.3, GitHub xoá ngay file tải về của lần đó, lần chạy lại kẹt hàng chờ nên link tải chết. Từ đây muốn build lại thì
  tạo lần chạy mới, không chạy lại lần cũ; trước khi đề xuất thao tác với CI phải nêu rõ nó có làm mất thứ đang có không.
- **15/12/2026, nút "Gửi ngay" (chen tin vào việc đang chạy):** khi trả lời câu hỏi về tin đang chờ của đợt UX 2, chủ dự
  án tự gõ: "Cho phép khách nhấn gửi, nếu bấm gửi ngay thêm ngay dưới tin nhắn đó thì chèn tác vụ đó vào thực hiện luôn
  và thực hiện tác vụ đó xong mới quay lại chạy tiếp tác vụ đang chạy bị xem vào trước đó". Sau khảo sát (sub-thread UX 2,
  chỉ đọc), chủ dự án chốt bằng nút bấm cùng ngày:
  - xong tin chen thì add-in tự làm tiếp việc cũ, không hỏi khách;
  - lúc chen mà Revit đang chạy dở một lệnh: chờ lệnh đó xong, tối đa 30 giây, quá hạn thì huỷ như nút Dừng;
  - phần việc cũ đã xong trước khi chen: giữ lại, add-in đưa Claude danh sách lệnh đã xong và dặn chỉ làm phần thiếu;
  - ngưỡng hỏi lại 50 phần tử: cộng dồn cả việc cũ, tin chen và phần làm tiếp;
  - nút Hoàn tác: lùi từng tin riêng;
  - làm thành việc riêng sau khi UX 2 chốt, nhánh riêng, theo trình tự đầy đủ (thread làm, sub-thread test riêng), vì
    chạm cổng an toàn và hoàn tác; không gộp vào UX 2.
  Cách làm theo khảo sát: dừng lượt đang chạy, chạy tin chen trong cùng phiên, rồi add-in gửi câu "làm tiếp". Còn chờ
  chủ dự án duyệt: số "chen tối đa 1 lần mỗi việc" và lời văn (nút, hai dòng trạng thái, câu gửi Claude). Phải thử với
  Claude Code thật trên máy chủ dự án trước khi tin cậy. Trong lúc chưa làm: tin chờ khi Dừng, lỗi hoặc quá 10 phút
  trả chữ về ô nhập (như mã đợt B).
- **11/12/2026, chủ dự án trả lời các câu hỏi của kế hoạch lệnh vẽ** (hỏi bằng nút bấm, 8 câu; thay cho "dùng Đề
  xuất" ở điểm trên với các câu này):
  - Điện nước, điều hoà: để bản sau.
  - Hộp hỏi khi dựng cả tầng / cả nhà: hiện danh sách kế hoạch, khách đồng ý một lần cho phần tạo mới; xoá và sửa cái có
    sẵn vẫn hỏi như cũ.
  - Khung tên, family (chủ dự án tự gõ): "Add-in đưa đề xuất, nếu có file mẫu client đã chia sẻ thì dùng của client chia
    sẻ, sau đó đưa ra plan và hiển thị chi tiết để client confirm sau đó đồng ý mới triển khai". Luồng chính hiểu: có
    file mẫu của khách thì ưu tiên dùng, không có thì add-in đề xuất (tự tạo loại, thư viện Revit trên máy); cả hai
    trường hợp Claude trình kế hoạch chi tiết, khách đồng ý rồi mới làm.
  - Mặt đứng (chủ dự án tự gõ): "chưa rõ thì đưa phương án confirm với client họ xác nhận đồng ý rồi mới làm". Luồng
    chính hiểu: không tự rơi sang cách dự phòng; khi cách chuẩn không chắc hoặc lỗi thì hỏi khách chọn rồi mới làm.
  - Hoàn tác (chủ dự án tự gõ): "hoàn tác trong khung chat chỉ thực hiện với việc vừa làm xong task. Client nhấn hoàn
    tác sẽ quay lại trạng thái trước khi làm task đó. Sau đó khung chat hiển thị xác nhận trở lại hiện trạng trước khi
    hoàn tác, có button "đồng ý" và "hủy hoàn tác". Nếu nhấn "hủy hoàn tác" thì sau đó button "hoàn tác" vẫn thực hiện
    được. Nhấn "đồng ý" thì trở lại hiện trạng cũ và disable button "hoàn tác"". Đây là yêu cầu mới (nút Hoàn tác trong
    khung chat cho việc vừa xong). Revit API không có lệnh hoàn tác cho add-in gọi: thread làm phải khảo sát cách làm
    được và báo trước khi viết mã.
  - Khối hình tự do: làm, thử thêm tạo family, không ổn thì bỏ phần family.
  - Tường đầu hồi bám mái: làm cả bốn đời (2024, 2025 đúng hình nhưng không tự đổi khi sửa mái).
  - Con số mặc định (chủ dự án tự gõ): "các con số ấy mặc định trên plan. khác nhắn thay đổi thì nhận thông tin rồi list
    lại các thông tin mới theo thay đổi của khác rồi khách xác nhận mới update ngược lại plan". Luồng chính hiểu: các số
    đề xuất là mặc định và hiện trong kế hoạch Claude trình khách; khách nhắn đổi thì Claude liệt kê lại phần đổi, khách
    xác nhận rồi mới cập nhật kế hoạch và làm.
- **11/12/2026, thread làm và sub-thread test tách riêng:** cùng lời dặn trên, chủ dự án dặn "Tạo thêm 1 sub-thread với
  agent riêng biệt để test lại các task đã làm. Sau khi sub-thread làm task xong báo cáo lại với thread chính chuyển việc
  test lại task cho sub-thread làm đúng nhiệm vụ. Thêm quy tắc này vào để làm việc cho dự án". Từ đây việc triển khai
  chạy theo vòng: thread làm xong một task thì báo luồng chính; luồng chính chuyển việc test task đó cho sub-thread test;
  sub-thread test báo lại luồng chính; luồng chính chuyển kết quả cho thread làm. Cách làm ở mục "Triển khai theo giai
  đoạn". Với việc này chủ dự án muốn thread riêng (phiên cloud), thay cho cách "Dùng agent con" chọn ngày 09/12/2026.

## Điểm còn chờ chủ dự án chốt

Thread gặp việc phụ thuộc các điểm này thì dừng phần đó, báo luồng chính; không tự chốt.

- Revit 2025 và 2026 có thể chuyển sang .NET 10 qua bản cập nhật của Autodesk (chưa đọc toàn văn thông báo): thử lại
  hai đời này khi chúng cập nhật.
- Dùng riêng hay phát hành cho người khác. Luồng chính đang hiểu là phát hành (vì có yêu cầu về gói tài khoản); chủ dự
  án chưa xác nhận rõ.
- Tên khi phát hành công khai: chủ dự án đặt tên AIchatREVIT ngày 09/12/2026, không còn chữ "Claude". Tên vẫn có chữ
  "REVIT" là nhãn hiệu của Autodesk: xem lại trước khi phát hành công khai. Tên repo trên GitHub còn là `ClaudeREVIT`;
  đổi tên repo là việc của chủ dự án (Settings của repo).
- Đăng xuất: dùng chung phiên đăng nhập với Claude Code trên máy (đăng xuất trong Revit là đăng xuất cả máy) hay add-in
  giữ phiên riêng (khách đăng nhập thêm một lần). Hỏi khi tới giai đoạn 2.
- Skill vẽ: cách hiểu chung đã được xác nhận 08/12/2026. Giao diện kiểu Revit: chi tiết ở mục 2.5 của
  `docs/ke-hoach-trien-khai.md` do luồng chính diễn giải, chờ chủ dự án xem trên Revit thật. Còn mở: danh sách skill mẫu, giới hạn số skill và độ dài skill, có làm skill đi kèm từng
  file dự án Revit không (đề xuất: chưa làm ở bản này). Nhãn skill và mở bằng Word, PDF (dặn 09/12/2026): chờ chủ dự
  án thử trên Windows thật, có và không có Word.
- Tài khoản công ty (Team, Enterprise) và tài khoản trả theo lượng dùng (API key): cho dùng hay chặn.
- Chính sách của Anthropic với sản phẩm chạy Claude Code (điều kiện và hệ quả ở mục 2.2 của
  `docs/ke-hoach-trien-khai.md`): có chặn đăng nhập bằng API key không; đồng ý Điều khoản thương mại và hỏi Anthropic
  trước khi phát hành rộng.
- Máy Windows của chủ dự án đang cài những đời Revit nào (để biết thử tay được nền nào).
- Các con số trong kế hoạch mà khách sẽ gặp (ngưỡng 50 phần tử phải xác nhận, chờ 60 giây thì báo "Revit đang bận"…):
  coi là số đề xuất, phải được duyệt theo quy tắc "Con số" bên dưới trước khi đưa vào code.
- Quản lý thiết bị: các việc chỉ chủ dự án làm được (mục 4 của `docs/quan-ly-thiet-bi/ke-hoach.md`), hỏi Anthropic
  trước khi bán theo thời hạn, hỏi người hiểu luật về dữ liệu cá nhân trước khi phát hành rộng.
- Tên nhánh làm việc `rvt/<việc>`: luồng chính tự chọn 08/12/2026, đổi được.

## Dự án riêng biệt (bắt buộc, chủ dự án chốt 08/12/2026)

- AIchatREVIT chỉ làm một việc: tích hợp Claude vào Autodesk Revit. Dự án không liên quan tới bất kỳ repo hay phần mềm
  nào khác của chủ dự án.
- Không đụng vào các repo đó: không đọc, không chép, không sửa, không push.
- Không học theo các repo đó: không lấy mã, cấu trúc, cách làm hay tài liệu của chúng làm mẫu. Mã và tài liệu của
  AIchatREVIT viết mới theo kế hoạch phát triển của chính dự án này.
- Không nhắn tin hay đánh thức thread của dự án khác. Chỉ dùng danh bạ ở cuối file này.
- Không dùng máy chủ, secret hay tài nguyên nào của dự án khác.
- Một trường hợp chủ dự án cho dùng làm mẫu (09/12/2026): bản mô tả hệ thống quản lý thiết bị do chính chủ dự án đưa.
  Chỉ dùng đúng file đó làm mẫu về chức năng. Vẫn không mở, không chép mã của repo khác; phần quản lý thiết bị của
  AIchatREVIT viết mới, có Sheet, máy chủ và khóa riêng. Không commit file mẫu vào repo này.

## Giao tiếp với chủ dự án

- Trả lời tiếng Việt, gọi người dùng là "cậu", xưng "tớ". Ngắn gọn, đi thẳng vào kết quả; nội dung dài
  (báo cáo, hướng dẫn) viết thành file.
- Việc cần xác nhận: hỏi bằng AskUserQuestion có lựa chọn, tách khỏi phần báo trạng thái.
- **Nhiều ý cần xác nhận thì hỏi cả danh sách bằng nút bấm (chủ dự án dặn 11/12/2026):** không gửi danh sách câu hỏi
  dạng chữ để cậu gõ trả lời. Mỗi ý là một câu AskUserQuestion kèm các phương án (phương án đề xuất đứng đầu, ghi rõ hệ
  quả); xếp hết danh sách thành chuỗi câu đánh số "Câu N/tổng" (công cụ nhận tối đa 4 câu mỗi lần gọi thì gọi nối tiếp),
  cậu bấm chọn xong câu này thì sang câu kế, tới câu cuối mới gửi về. Luồng chính nhận đủ câu trả lời rồi mới xử lý một
  lượt: ghi chốt vào file này, chuyển xuống thread. Câu trả lời cậu tự gõ (không bấm phương án) thì ghi nguyên văn và
  nêu cách hiểu khi báo lại.
- **Kiểm kỹ câu hỏi trước khi gửi cậu quyết định:**
  - nói bằng ngôn ngữ thông thường, ít thuật ngữ kỹ thuật. Thuật ngữ nào buộc phải dùng thì giải thích ngắn bằng ví dụ
    thực tế: cậu hoặc khách sẽ thấy gì, phải làm gì;
  - nêu rõ vì sao phải quyết, và mỗi lựa chọn dẫn tới kết quả gì, tốn gì;
  - câu hỏi đọc riêng vẫn hiểu; các lựa chọn rõ ràng, không chồng chéo; ghi lựa chọn đề xuất kèm lý do;
  - đọc lại một lượt như người không biết code trước khi gửi. Cậu còn hỏi lại "là sao" nghĩa là câu hỏi chưa đạt:
    giải thích lại đơn giản hơn rồi mới hỏi tiếp;
  - sub-thread nêu điểm cần chốt cũng theo quy tắc này; luồng chính viết lại cho dễ hiểu trước khi hỏi cậu.
- **Con số phải được cậu xác nhận trước khi làm:**
  - mọi con số do thread chọn mà khách sẽ gặp hoặc làm đổi kết quả khách nhận được (chiều cao tường và bề dày sàn mặc
    định, bước lưới trục, khoảng cách, góc, ngưỡng phải xác nhận, giới hạn số phần tử, thời gian chờ khách nhìn thấy,
    giá…) phải hỏi cậu xác nhận **trước** khi đưa vào code hay tài liệu cho khách; không tự chốt rồi báo sau;
  - sub-thread gom các số định dùng thành một danh sách (số nào, dùng ở đâu, khách sẽ thấy gì, vì sao đề xuất số đó) và
    gửi luồng chính càng sớm càng tốt; trong lúc chờ thì làm tiếp phần không phụ thuộc số đó;
  - luồng chính hỏi cậu bằng AskUserQuestion, mỗi nhóm số một câu, có số đề xuất kèm lý do; chuyển câu trả lời xuống
    thread; số đã xác nhận ghi vào kế hoạch / bàn giao kèm ngày;
  - còn số chưa được xác nhận thì thread chưa báo "xong" phần đó;
  - không phải hỏi: số kỹ thuật bên trong mà khách không thấy và không làm đổi kết quả (dung sai tính toán, số trong
    test). Các số này ghi trong bàn giao;
  - **khi cậu đã dặn "cứ triển khai, không hỏi lại" cho một chuỗi việc:** không dừng chuỗi để hỏi. Thread dùng số đề
    xuất, để mọi số ở một chỗ dễ đổi, và lập bảng "Con số chờ chủ dự án duyệt" trong bàn giao; luồng chính gom các bảng,
    đưa cậu duyệt một lần ở báo cáo cuối chuỗi, trước khi báo "hoàn thành". Điểm cần chọn khác thì chọn cách rẻ, an
    toàn, đổi lại được và ghi vào "Quyết định tự chọn" để cậu xem lại. Việc khó đảo ngược hoặc hướng ra ngoài (merge
    `main`, phát hành…) vẫn phải hỏi. Chuỗi nào được dặn như vậy thì ghi vào file này kèm ngày: chuỗi giai đoạn
    0 → 7 và test tổng thể, dặn 08/12/2026;
  - tin giao việc và prompt mở thread mới ghi sẵn quy tắc này.
- **Tác vụ đang chạy hiện ở thanh bên phải (task list):**
  - luồng chính giữ trên thanh bên phải của thread chính mỗi việc đang chạy là 1 task: tên thread / giai đoạn + việc
    (vd "Giai đoạn 1 › Test"), dòng trạng thái là bước hiện tại;
  - cập nhật task mỗi khi nhận tin cập nhật / báo cáo; xong thì đánh dấu xong; việc đã lên lịch để "chờ"; việc chờ chủ
    dự án (thử tay trên Revit…) là task riêng;
  - sub-thread cũng hiện tác vụ của mình ở thanh bên phải của thread đó, kể cả tác vụ chạy nền (chờ CI).
- **Hướng dẫn cho cậu tự làm phải chi tiết từng bước, kèm link (cậu dặn 30/12/2026, nguyên văn, gõ trong thread Key lúc
  cài đặt sau khi nhận bản hướng dẫn cập nhật máy chủ chỉ có một link):** "hướng dẫn chi tiết các bước kèm đường link đi.
  update quy tắc này vào cách làm việc". Áp dụng cho mọi thread:
  - mỗi bước ghi rõ mở gì, bấm nút nào (đúng chữ trên màn hình), gõ gì, và thấy gì là xong;
  - bước nào mở một trang web thì kèm link bấm được tới đúng trang đó. Trang riêng của cậu mà thread không biết địa chỉ
    (Sheet, dự án Apps Script, trang Settings…) thì đưa link tới trang danh sách chứa nó và nói tìm tên gì trong đó;
  - không viết "làm lại bước N của tài liệu kia" mà không chép lại các bước; hướng dẫn đọc riêng vẫn làm được;
  - vẫn giữ các chốt cũ: link tải bộ cài chỉ để ở thread Lưu trữ (15/12/2026); link web app của máy chủ, khoá và bí mật
    không ghi vào chat hay repo.
- Push noti khi xong một việc hoặc phải dừng chờ cậu quyết; không push cho từng bước nhỏ.
- **File báo cáo, tổng quan mở xem được ngay (chủ dự án dặn 11/12/2026):** file báo cáo, tổng quan, kế hoạch gửi cậu
  phải bấm vào là mở xem trực tiếp (preview) trong app, không bắt cậu tải về rồi mở bằng phần mềm khác:
  - gửi bằng công cụ gửi file của phiên ở chế độ hiện ngay (`SendUserFile` với `display: "render"`); không dùng chế độ
    chỉ đính kèm cho loại file này;
  - bản gốc vẫn là Markdown trong repo. Bản gửi cậu là một file HTML tự chứa dựng từ đúng nội dung đó: một file, chữ dễ
    đọc trên điện thoại, bảng rộng cuộn ngang được, theo giao diện sáng / tối, không tải gì từ mạng; đặt trong thư mục
    làm việc hoặc scratchpad của phiên, không commit bản HTML;
  - thread không có công cụ gửi file thì ghi đường dẫn đầy đủ của file ở chỗ app mở được, để cậu bấm vào xem;
  - file không phải để đọc (bộ cài, file nén, mã nguồn) vẫn gửi dạng đính kèm.
- **Kiểm tra trước khi báo hoàn thành:**
  - mỗi giai đoạn có thread triển khai và một sub-thread test dùng agent riêng; cuối một lượt kế hoạch có test tổng
    thể và sửa một lượt (xem mục "Triển khai theo giai đoạn");
  - thread chỉ báo "xong" sau khi chạy lại đủ test sau lần sửa cuối (và CI xanh, khi dự án đã có CI); báo cáo ghi rõ đã
    kiểm gì và phần nào chưa kiểm được (vd chưa chạy trên Revit thật, chưa thử trên nhóm Revit cũ);
  - luồng chính tự kiểm lại trước khi báo cậu: kết quả test trên đúng commit, nhánh đã push, file bộ cài tải được; rồi
    mới báo "hoàn thành" kèm danh sách mục cậu thử tay.

## Token và thời gian

- Trước việc nặng (đọc nhiều file lớn, nhiều tác vụ con, chờ CI nhiều lần, xem nhiều ảnh): báo 1 dòng việc đó
  tốn ở đâu + cách nhẹ hơn, chờ cậu duyệt.
- Xong việc: ghi ngắn thời gian thực tế và phần tốn nhất. Không thấy số token chính xác thì nói rõ.
- Chỉ 1 tác vụ chờ CI một lúc (chạy nền); không poll tay, không chạy trùng; không xem ảnh chụp trừ khi cần.

## Triển khai theo giai đoạn (chủ dự án chốt 08/12/2026)

- **Mỗi giai đoạn một thread riêng.** Kế hoạch chia thành các giai đoạn (bản hiện tại: 0 nền móng, 1 khung add-in và khung chat,
  2 kết nối Claude Code, 3 MCP server và bộ lệnh vẽ, 4 an toàn và hoàn tác, 5 Skill vẽ, 6 bộ cài, 7 kiểm thử; giai đoạn
  5 thêm ngày 08/12/2026 nên bộ cài và kiểm thử lùi một số). Mỗi giai đoạn làm ở
  một thread triển khai riêng, trên nhánh riêng; không làm hai giai đoạn trong một thread.
- **Xong giai đoạn nào, test lại giai đoạn đó bằng sub-thread dùng agent riêng.** Sub-thread test là một agent mới,
  chưa viết phần nào của giai đoạn đó; nhánh tách từ commit cuối của thread triển khai. Nó rà mã, chạy và bổ sung test,
  đối chiếu "Điều kiện xong" của giai đoạn trong kế hoạch, sửa lỗi tìm được rồi chạy lại đủ test. Thread triển khai
  không tự test thay cho bước này.
- Thread test do luồng chính mở ngay khi thread triển khai báo xong, và báo thẳng về luồng chính (trong app desktop
  chỉ luồng chính mở nối tiếp được các thread). Thread triển khai và thread test không tự mở thread khác.
- Từ 09/12/2026 các bước chạy bằng agent con của luồng chính thay cho thread riêng (chủ dự án chọn, xem "Điểm chủ dự án
  đã chốt"). Agent con xong thì báo thẳng về luồng chính; luồng chính kiểm nhánh và commit rồi mở agent của bước kế.
- **Bước đổi tên (thêm 09/12/2026):** chạy ngay sau khi giai đoạn 1 báo xong, trước bước test giai đoạn 1, bằng một
  agent con riêng trên nhánh `rvt/doi-ten`, thư mục `wt/doi-ten`, tách từ commit cuối của giai đoạn 1. Bước test giai
  đoạn 1 tách từ commit cuối của bước đổi tên và kiểm luôn việc đổi tên (không còn tên cũ ngoài các chỗ được giữ).
- **Mỗi thread một thư mục làm việc riêng** (git worktree) đặt cạnh thư mục repo, trong `wt/<tên-thread>`, trên nhánh
  của chính nó. Không đổi nhánh và không sửa file trong thư mục repo chính: đó là chỗ của luồng chính.
- **Quy tắc và kế hoạch đổi giữa chừng:** luồng chính sửa `CLAUDE.md` và `docs/ke-hoach-trien-khai.md` trên nhánh
  `rvt/quy-tac-lam-viec`. Mỗi lần mở thread mới, luồng chính gộp nhánh này vào nhánh của thread trước khi giao việc, để
  thread luôn làm theo bản mới nhất. Thread đang chạy mà bị ảnh hưởng thì luồng chính nhắn riêng.
- **Giai đoạn sau chỉ bắt đầu khi sub-thread test của giai đoạn trước báo xong**, và xuất phát từ commit cuối của bước
  test đó.
- **Xong hết một lượt kế hoạch thì test tổng thể và sửa một lượt.** Luồng chính mở một thread mới (agent chưa viết hay
  test giai đoạn nào) test lại toàn bộ: các kịch bản nghiệm thu trong kế hoạch, chỗ giao nhau giữa các giai đoạn, build
  đủ ba nền. Thread này ghi danh sách lỗi, sửa một lượt, rồi chạy lại đủ test. Lỗi còn lại sau lượt sửa ghi rõ trong
  báo cáo để cậu quyết có làm thêm lượt nữa không. Luồng chính chỉ báo "hoàn thành" lượt kế hoạch sau bước này.
- Giai đoạn 7 của kế hoạch (kiểm thử nghiệm thu) vẫn là một giai đoạn có thread riêng; bước test tổng thể làm sau cùng,
  bằng agent khác.
- Kế hoạch đổi hoặc có kế hoạch mới thì lặp lại đúng trình tự này.
- **Quy trình gọn (chủ dự án chốt 15/12/2026, để bớt thời gian CI và bớt lượt test):** áp dụng cho đợt việc chủ yếu
  sửa giao diện, khung chat, tài liệu, CI (ví dụ đợt UX 2). Đợt đụng lệnh vẽ, cổng an toàn, hoàn tác, quản lý thiết bị,
  bộ cài vẫn theo trình tự đầy đủ ở trên (test từng đợt bằng agent riêng). Quy trình gọn:
  1. Các đợt con làm **nối tiếp nhau, không chờ CI**. Mỗi đợt một agent triển khai trên nhánh riêng; trong lúc làm chỉ
     chạy test của phần vừa sửa và build một đời Revit; cuối đợt chạy đủ `dotnet test` một lần trên máy cloud (net10) rồi
     đẩy nhánh. Không đẩy lên repo build giữa chừng.
  2. **Một agent test độc lập ở cuối** (chưa viết phần nào của đợt) soát toàn bộ thay đổi của mọi đợt con, tập trung chỗ
     dễ hỏng thật, sửa lỗi tìm được, build đủ bốn đời, chạy lại đủ test.
  3. **Một lần CI chốt** trên Windows (chạy tay `full`, hoặc nhánh `rvt/*-gop*`): ba nền, thử cài, ảnh giao diện, PDF, ra
     bộ cài thử. Đỏ thì sửa đúng chỗ rồi chạy lại (vẫn tối đa 3 lượt sửa theo CI).
  4. Luồng chính kiểm commit, file đổi, không test nào bị tắt; gửi bộ cài thử, báo cáo, checklist thử tay.
  Cái giá đã chấp nhận: lỗi chỉ lộ trên Windows / net48 lộ muộn ở lần chốt. Vẫn giữ: không bỏ hay tắt test; agent test
  khác agent viết; con số và lời văn khách gặp vẫn phải được duyệt.
- **Chạy song song:** chỉ khi cậu đồng ý cho đúng cặp giai đoạn đó. Kế hoạch ghi giai đoạn 6 (bộ cài) có thể làm song
  song sau giai đoạn 1; về kỹ thuật được, vẫn phải hỏi cậu. Hai thread song song sửa file dùng chung càng ít càng tốt;
  xong thì thread kế tiếp gộp hai nhánh, gỡ chỗ chồng nhau, test xanh rồi mới làm việc của mình. Ngày 09/12/2026 chủ dự
  án cho phép các giai đoạn không phụ thuộc nhau chạy song song: cách chia ở mục "Chạy song song trên cloud".
- **Model cho từng loại thread:**
  - từ 01/01/2027 (chủ dự án dặn): phiên con mở mới dùng **Opus, mức suy luận (effort) high**, thay cho dòng Sonnet mức
    medium ngay dưới (xem điểm "01/01/2027, phiên con mở mới dùng Opus, mức high");
  - từ 10/12/2026 (chủ dự án dặn): mặc định **Sonnet, mức suy luận (effort) medium** cho mọi thread: luồng chính,
    thread triển khai, sub-thread test, thread test tổng thể, thread trao đổi và agent phụ do các thread đó gọi ra.
    Trước đó: luồng chính dùng Fable, các thread khác dùng Opus 5.5 mức high. Không dùng Fable;
  - thread nào mở thread khác thì đặt đúng model và mức này lúc mở; mở xong kiểm lại, sai thì sửa trước khi giao việc.
    Tin giao việc và prompt mở thread ghi sẵn dòng này;
  - thread thấy mình đang chạy sai model hoặc sai mức thì dừng, báo luồng chính, không làm tiếp.
- **Thread làm và sub-thread test, chuyển việc qua luồng chính (chủ dự án dặn 11/12/2026):** áp dụng cho mọi việc
  triển khai từ đây.
  - Mỗi việc triển khai có một **thread làm** và một **sub-thread test** dùng agent riêng, chưa viết phần được test.
    Mỗi thread làm đúng nhiệm vụ của mình: thread làm không tự test thay cho bước test; sub-thread test không viết tính
    năng mới (chỉ thêm test và sửa lỗi tìm được); luồng chính không viết mã.
  - **Thread làm xong một task** (đã đẩy nhánh, CI đã có kết quả, đã viết bàn giao) thì báo luồng chính, mở đầu
    `[Báo cáo từ thread <tên>] Task <mã> xong`: nhánh, commit, đã làm gì, "điều kiện xong" theo kế hoạch, cách chạy test,
    phần chưa kiểm được. Thread làm không nhắn thẳng sub-thread test.
  - **Luồng chính** kiểm nhánh và commit rồi chuyển việc cho sub-thread test bằng tin `[Giao việc từ luồng chính] Test
    task <mã>` (nhánh, commit, bàn giao, điều kiện xong).
  - **Sub-thread test** làm trên nhánh `<nhánh của task>-test` tách từ commit cuối của task: rà mã, chạy và bổ sung
    test, thử phá, cấy lỗi, đối chiếu điều kiện xong, sửa lỗi tìm được, chạy lại đủ test, build bốn đời, chờ CI. Xong
    thì báo luồng chính, mở đầu `[Báo cáo từ thread <tên>] Test task <mã>: ĐẠT` hoặc `KHÔNG ĐẠT`: nhánh, commit, lỗi
    tìm / sửa / còn lại, phần chưa kiểm được. Sub-thread test không nhắn thẳng thread làm.
  - **Luồng chính** chuyển kết quả test cho thread làm. Task kế tiếp phụ thuộc task đó thì xuất phát từ commit cuối
    của bước test. Lỗi sub-thread test để lại thì thread làm sửa, báo lại, và task được test lại theo đúng vòng này.
  - Thread làm được làm tiếp task khác trong lúc chờ test khi hai task không chạm cùng file; chạm thì chờ.
  - Một task chỉ tính là xong khi sub-thread test báo ĐẠT. Cuối mỗi đợt vẫn có bước gộp và test tổng thể.
  - Trên cloud, thread làm và sub-thread test là hai phiên riêng do luồng chính mở; mỗi phiên chỉ điều phối, giao từng
    task cho agent con mới (model và mức theo dòng "Model cho từng loại thread"), mỗi agent một bản clone riêng.

## Chạy chuỗi trên cloud (chủ dự án dặn 09/12/2026)

- **Phiên cloud là luồng điều phối chuỗi.** Nó đọc file này và `docs/ke-hoach-trien-khai.md`, không tự viết mã, build
  hay test. Mỗi bước (đổi tên, từng giai đoạn, từng bước test, test tổng thể) giao cho một agent con mới bằng công cụ
  Agent, model `sonnet`, effort `medium` (từ 10/12/2026; trước đó `opus` mức `high`); agent test luôn là agent chưa viết phần được test. Các bước chạy nối
  tiếp, trừ chỗ mục "Chạy song song trên cloud" cho phép. Không agent nào dùng Fable.
- **Không hỏi được chủ dự án:** làm theo cách "triển khai hết kế hoạch" (con số đề xuất vào bảng "Con số chờ chủ dự án
  duyệt", điểm phân vân vào "Quyết định tự chọn"). Việc phải hỏi trước (merge hay đẩy `main`, PR, tag, phát hành, đổi
  repo sang công khai, chứng thư ký số, gửi gì ra ngoài) thì không làm, ghi vào báo cáo.
- **Nhánh:** mỗi bước một nhánh `rvt/<việc>` tách từ commit cuối của bước trước; gộp `origin/rvt/quy-tac-lam-viec` vào
  nhánh đó trước khi giao việc; xong thì đẩy. Nếu môi trường cloud chỉ cho đẩy nhánh của chính phiên: không tìm cách
  lách; làm mọi bước nối tiếp trên nhánh đó, mỗi bước kết thúc bằng một commit bàn giao có hash ghi trong bảng tiến
  độ, và thêm mẫu nhánh đó vào `on.push.branches` của CI để CI vẫn chạy.
- **Thư mục làm việc:** trên cloud chỉ có một bản clone và các bước chạy nối tiếp, nên không cần worktree; quy tắc
  "mỗi thread một thư mục làm việc riêng" chỉ áp dụng trên máy Mac. Hai agent con chạy cùng lúc trong một phiên thì
  mỗi agent một bản clone riêng (ví dụ `/home/user/aichat-gd4`, `/home/user/aichat-gd5`), không dùng chung thư mục.
- **Môi trường:** máy cloud là Linux, không phải máy Mac ở mục "Build và test". Chưa có .NET SDK thì cài đúng bản
  trong `global.json` từ nguồn chính thức của Microsoft; build đủ bốn đời Revit với `-p:EnableWindowsTargeting=true`.
  Không cài được SDK hoặc không tải được gói NuGet vì mạng bị chặn thì dừng chuỗi, báo rõ lý do (tin cuối mở đầu
  `CHUOI DỪNG`); không viết mã mà không build được.
- **Danh tính commit:** đặt `git config --local user.name` và `user.email` theo tác giả của commit cuối trên
  `origin/rvt/gd0-test` (tên `Tieudao-dot`, email noreply của GitHub). Không lấy theo commit đầu tiên của repo.
- **CI:** phiên có sẵn công cụ đọc được kết quả Actions của repo thì đọc và ghi vào bàn giao, tối đa 3 lượt sửa theo
  CI cho mỗi bước; không đọc được thì ghi "chờ chủ dự án xem CI". Không đăng nhập thêm tài khoản nào.
- **Tiến độ:** luồng điều phối giữ `docs/ban-giao/chuoi-cloud.md` (bước, nhánh, commit, kết quả build và test, việc
  còn lại) và cập nhật, đẩy sau mỗi bước. Bị ngắt thì đọc lại file này rồi làm tiếp từ đúng bước dở. Agent con dừng
  giữa chừng thì mở agent mới cho đúng bước đó, dặn đọc mục "Tiến độ" trong bàn giao của bước.
- **Quản lý thiết bị mức 1 (thêm 09/12/2026, chủ dự án duyệt):** sau bước test tổng thể và sửa một lượt, trước báo cáo
  tổng quan, chuỗi làm thêm hai bước, thêm vào bảng tiến độ:
  - **Triển khai** trên nhánh `rvt/qltb-muc-1`, tách từ commit cuối của test tổng thể. Từ 09/12/2026 phần A và E do
    luồng máy chủ làm song song (mục "Chạy song song trên cloud"): gộp nhánh `rvt/qltb-may-chu-test` của luồng đó vào
    trước, rồi làm phần B, C; không lấy lại tài liệu từ `rvt/quan-ly-thiet-bi`. Làm theo các chốt
    ở điểm "09/12/2026, duyệt quản lý thiết bị theo đề xuất" và mục "Quản lý thiết bị" bên dưới; sửa các chỗ đã làm ở
    giai đoạn trước theo bảng "Phần phải sửa ở các giai đoạn đang có" (mục 3 của bản kế hoạch, phần mức 1); nối test
    của máy chủ vào CI.
  - **Test** bằng agent khác trên nhánh `rvt/qltb-test`: ngoài phần quản lý thiết bị, chạy lại toàn bộ test và build
    bốn đời để chắc phần mới không làm hỏng phần cũ.
- **Quản lý thiết bị phần D, skill `Admin` (thêm 09/12/2026, chủ dự án duyệt):** sau bước test quản lý thiết bị
  (`rvt/qltb-test`), trước báo cáo tổng quan, chuỗi làm thêm hai bước, thêm vào bảng tiến độ:
  - **Triển khai** trên nhánh `rvt/qltb-skill-admin`, tách từ commit cuối của `rvt/qltb-test`. Viết phần gói skill vào
    `docs/quan-ly-thiet-bi/giao-thuc.md` trước (trường `may.skill`), rồi làm máy chủ (trang "Skill", "Gán skill", gói
    skill trong phong bì có chữ ký; `server/apps-script/`) và add-in (nhận gói, kiểm, ghi vào `skills-admin\`, thẻ
    "Admin vừa thêm skill", ẩn / xóa theo Sheet) theo mục 7 của `spec.md` và phần D của `ke-hoach.md`, dùng tên nhãn và
    tên thư mục mới ở mục "Quản lý thiết bị" bên dưới. Hai phần không chung file nên giao được cho hai agent con chạy
    cùng lúc, mỗi agent một bản clone. Cập nhật hướng dẫn chủ dự án dựng Sheet cho hai trang mới.
  - **Test** bằng agent khác trên nhánh `rvt/qltb-skill-admin-test`: các test tự động ở phần D của `ke-hoach.md`, chạy
    lại toàn bộ test và build bốn đời.
- **Kết thúc:** sau bước test phần D của quản lý thiết bị (từ 09/12/2026: sau bước test toàn bộ `rvt/test-toan-bo`,
  xem điểm "xong một lượt mọi kế hoạch" ở mục "Điểm chủ dự án đã chốt"), viết `docs/bao-cao-tong-quan.md` (đã làm gì, cấu trúc,
  cách cài và dùng, kết quả test từng bước, phần chưa kiểm được, gom mọi bảng "Con số chờ chủ dự án duyệt" và "Quyết định tự chọn",
  checklist thử tay, việc chỉ chủ dự án làm được, việc còn lại), rồi báo tin cuối mở đầu `CHUOI XONG`.
- **Luồng chính trên máy Mac (cũ):** từ 09/12/2026 phiên cloud này là luồng chính duy nhất (xem "Điểm chủ dự án đã
  chốt"). Thread trên Mac chủ dự án mở lại chỉ đọc tiến độ (`git fetch`, `docs/ban-giao/chuoi-cloud.md`), không mở agent
  con làm trùng bước của cloud.

## Chạy song song trên cloud (chủ dự án dặn 09/12/2026)

Ba luồng chạy cùng lúc, mỗi luồng một phiên cloud. Mọi quy tắc của mục "Chạy chuỗi trên cloud" áp dụng cho cả ba
(phiên chỉ điều phối; agent con Sonnet effort medium từ 10/12/2026; agent test khác agent viết; danh tính commit; tối đa 3 lượt sửa
theo CI; không hỏi được chủ dự án; không đụng `main`, PR, tag, phát hành; môi trường và cách cài .NET SDK ghi ở
`docs/ban-giao/chuoi-cloud.md`).

| Luồng | Phiên | Việc | Nhánh |
| --- | --- | --- | --- |
| Chuỗi | `chuoi-cloud` | GĐ3 → test; GĐ4 và GĐ5 cùng lúc, mỗi cái kèm test; gộp; GĐ7 → test; test tổng thể; quản lý thiết bị B, C → test; phần D (skill `Admin`) → test; báo cáo tổng quan | như bảng tiến độ, thêm `rvt/gop-gd4-gd5-gd6`, `rvt/qltb-skill-admin`, `rvt/qltb-skill-admin-test` |
| Bộ cài | `gd6-bo-cai` | GĐ6 → test GĐ6 | `rvt/gd6-bo-cai`, `rvt/gd6-test` |
| Máy chủ quản lý thiết bị | `qltb-may-chu` | Quản lý thiết bị phần A, E → test | `rvt/qltb-may-chu`, `rvt/qltb-may-chu-test` |

- **Luồng chuỗi:**
  - bỏ giai đoạn 6 và test giai đoạn 6 khỏi việc của mình (ghi "chuyển sang luồng bộ cài" trong bảng tiến độ);
  - sau test giai đoạn 3, giao giai đoạn 4 và giai đoạn 5 cho hai agent con chạy cùng lúc, mỗi agent một bản clone
    riêng, hai nhánh cùng tách từ commit cuối của test giai đoạn 3; mỗi giai đoạn xong thì test bằng agent khác. Phần
    "skill không vượt giới hạn giai đoạn 4" chưa kiểm được ở test giai đoạn 5 thì để bước gộp kiểm;
  - giai đoạn 5 làm cả phần "Bổ sung 09/12/2026" trong kế hoạch (ba nhãn skill, mở bằng Word, PDF, Markdown); tin
    giao việc cho agent giai đoạn 5 và agent test giai đoạn 5 ghi rõ điều này. Giai đoạn 5 đã bắt đầu trước khi có
    phần bổ sung thì agent đang làm đọc lại kế hoạch và làm tiếp cho đủ, không mở giai đoạn mới;
  - **bước gộp** (nhánh `rvt/gop-gd4-gd5-gd6`, agent mới): chờ đủ `rvt/gd4-test`, `rvt/gd5-test` và `rvt/gd6-test`
    báo xong (luồng bộ cài xong khi `docs/ban-giao/gd6-test.md` trên GitHub ghi xong; chưa xong thì kiểm lại mỗi 15
    phút; quá 6 giờ thì ghi vào bảng tiến độ và dừng với `CHUOI DỪNG`). Gộp ba nhánh, gỡ chỗ chồng nhau, build bốn đời,
    chạy toàn bộ test, đọc CI. Kiểm chỗ giao nhau: skill mẫu giai đoạn 5 có trong bộ cài, nằm ở thư mục `skills\`
    cạnh file add-in (nhãn `Default`), cài đè và gỡ cài đặt không đụng skill `You` và `Admin`; skill không nới được giới
    hạn giai đoạn 4; màn hình lần chạy đầu và mục Skill vẽ cùng nằm đúng trong khung chat. Xong mới tới giai đoạn 7;
  - bước quản lý thiết bị B, C gộp `rvt/qltb-may-chu-test` trước (luồng máy chủ chưa xong thì chờ như trên).
- **Luồng bộ cài:** hai nhánh tách từ `origin/rvt/gd2-test` lúc bắt đầu, gộp `origin/rvt/quy-tac-lam-viec`, ghi hash
  vào bàn giao. Làm giai đoạn 6 theo `docs/ke-hoach-trien-khai.md`. Bộ cài đóng gói mọi thứ build ra trong
  `out/Revit<đời>/`, không gắn cứng tên file của giai đoạn chưa làm; skill mẫu của giai đoạn 5 đi theo đường đó, bước
  gộp kiểm lại. Không có chứng thư thì không ký, ghi vào bàn giao. Sửa `src/` càng ít càng tốt.
- **Luồng máy chủ quản lý thiết bị:** hai nhánh tách từ `origin/rvt/gd2-test` lúc bắt đầu, gộp quy tắc như trên. Lấy
  tài liệu bằng `git checkout origin/rvt/quan-ly-thiet-bi -- docs/quan-ly-thiet-bi docs/ban-giao/qltb-nghien-cuu.md`
  (không merge cả nhánh đó: nó tách từ bản quy tắc cũ), đổi tên ClaudeREVIT sang AIchatREVIT trong các file đó cho test
  chặn tên cũ đạt. Làm phần A (`server/apps-script/`) và E (hướng dẫn chủ dự án dựng Sheet) mức 1 theo mục "Quản lý
  thiết bị". Ghi rõ định dạng dữ liệu ký số và cách tính mã máy trong `docs/quan-ly-thiet-bi/` để phần B làm theo. Không
  sửa `src/`, thư mục bộ cài, `.github/workflows/`; test của máy chủ chạy trên máy cloud, cách chạy ghi trong bàn giao
  (bước B, C nối vào CI).
- **File dùng chung:** `README.md`, `docs/tong-quan.md`, khối "Cấu trúc thư mục" của file này: luồng nào chỉ thêm dòng
  của mình, không viết lại đoạn của luồng khác. Luồng bộ cài và luồng máy chủ không sửa `docs/ban-giao/chuoi-cloud.md`;
  tiến độ của họ nằm trong bàn giao từng bước (`docs/ban-giao/gd6.md`, `gd6-test.md`, `qltb-may-chu.md`,
  `qltb-may-chu-test.md`).
- **Kết thúc luồng bộ cài và luồng máy chủ:** đẩy nhánh test cuối, tin cuối mở đầu `NHANH XONG` (hoặc `NHANH DỪNG` kèm
  lý do).
- **Luồng chính:** đọc tiến độ cả ba luồng trên GitHub; báo cáo tổng quan cuối cùng do luồng chuỗi viết, gom cả ba.

## Quản lý thiết bị (chủ dự án duyệt 09/12/2026)

Áp dụng cho mọi thread làm phần quản lý thiết bị. Chi tiết chức năng ở `docs/quan-ly-thiet-bi/spec.md` và `ke-hoach.md`.

- **Thành phần:** máy chủ quản lý thiết bị là Google Sheet và Apps Script của chủ dự án, riêng cho AIchatREVIT, không
  dùng chung với sản phẩm khác (Đ1). Tên Sheet "AIchatREVIT — Quản lý thiết bị". Mã máy chủ nằm ở `server/apps-script/`;
  mã phía add-in ở project mới `src/AIchatREVIT.Device/` (cập nhật khối "Cấu trúc thư mục" khi tạo).
- **Bí mật:** khóa riêng RSA và chuỗi bí mật của key chỉ nằm trong Script Properties của Apps Script và bản sao ngoại
  tuyến của chủ dự án; không vào repo, chat, nhật ký, bàn giao. Thread không sinh, không đọc khóa riêng thật; chỉ viết
  sẵn lệnh để chủ dự án tự chạy. Khóa thử trong test sinh lúc chạy, không lưu. Mã add-in để chỗ điền khóa công khai và
  link web app; chưa có giá trị thật thì add-in coi như chưa nối máy chủ và báo rõ, không chặn khách oan.
- **Kỹ thuật:** add-in chỉ tin dữ liệu có chữ ký số đúng; không gửi gì về tài khoản Claude lên máy chủ quản lý, chỉ số
  phiên bản Claude Code (Đ6); hỏi máy chủ không được chặn luồng khởi động của Revit; chữ từ máy chủ (tin nhắn, thông
  báo) không đưa vào lời gửi Claude; link tải do add-in tự ghép, không lấy nguyên văn từ máy chủ.
- **Hành vi đã chốt:** một máy là một máy tính, đời Revit ghi cột riêng (Đ5); có key (Đ8); máy bị khóa giữa lượt thì
  cho lượt đang chạy xong rồi mới khóa (Đ10); máy mới chưa đặt hạn dùng vĩnh viễn (Đ12); máy bị khóa vẫn Đăng xuất
  Claude được (Đ16); gửi yêu cầu kích hoạt và nhập key trong khung chat, bộ cài chỉ có trang báo dữ liệu kèm ô "Tôi
  đồng ý" và báo gỡ cài đặt (Đ7, Đ17); tên tài khoản Windows ghi nguyên văn và báo rõ cho khách (Đ7); skill do chủ dự án
  đẩy xuống phải để khách xem rồi mới bật (Đ9; phần D).
- **Skill `Admin` (phần D, đưa lên bản này 09/12/2026):** tên nhãn là `Default` / `You` / `Admin` (thay Đi kèm / Của
  tôi / Chủ plugin trong `spec.md` và `ke-hoach.md`); thư mục `%AppData%\AIchatREVIT\skills-admin\` (thay
  `skills-chu-plugin\`), chỉ add-in ghi. Gói skill đi trong phong bì có chữ ký, chỉ chứa `SKILL.md` dạng chữ; add-in
  chỉ nạp skill `Admin` khớp gói có chữ ký của đúng mã máy, file lạ trong thư mục đó thì bỏ qua. Chữ ký chỉ chứng minh
  nguồn, không cho thêm quyền. Nội dung skill `Admin` là chữ từ máy chủ duy nhất được đưa tới Claude, và chỉ sau khi
  khách đã xem và bật (Đ9); tin nhắn và thông báo vẫn không bao giờ đưa vào lời gửi Claude. Giới hạn dùng cột "Đề
  xuất": 20 skill mỗi máy, 40.000 ký tự mỗi skill, cả gói khoảng 400 KB.
- **Tải bản cài:** chưa có repo phát hành công khai thì không hiện nút Tải về, chỉ báo có bản mới; chủ dự án tự gửi
  file (Đ2). Repo phát hành tạo sau khi chốt tên (Đ15), do chủ dự án làm.
- **Không làm thay chủ dự án:** tài khoản Google, tạo Sheet, tạo và dán khóa, triển khai web app, repo phát hành, token
  GitHub, hỏi Anthropic về bán theo thời hạn (Đ14), hỏi người hiểu luật về dữ liệu cá nhân (Đ7). Các việc này vào báo
  cáo tổng quan, mục việc của chủ dự án.

## Vai trò luồng chính và giao việc cho sub-thread

- **Một luồng chính (09/12/2026):** phiên cloud `session_01D56HmEwrwTe7Jd9SEzLsum`. Mọi yêu cầu việc chuyển về đây;
  luồng chính chuyển việc kèm bối cảnh cho thread hợp phạm vi hoặc mở thread mới, có quyền gọi, giao việc, mở thread
  không phải hỏi lại (chi tiết ở "Điểm chủ dự án đã chốt").
- **Luồng chính chỉ làm 3 việc:**
  1. nắm tổng quan dự án (giữ file này, tài liệu tổng quan trong `docs/` và danh bạ thread đúng);
  2. trao đổi với chủ dự án: báo trạng thái, hỏi các điểm cần chốt;
  3. điều phối: giao việc cho sub-thread, theo dõi, tổng hợp báo cáo.
- Luồng chính **không tự viết code, sửa bộ cài, CI hay chạy build / test**. Việc nào như vậy thì giao cho sub-thread
  đúng phạm vi. Chưa có sub-thread nhận thì hỏi cậu mở thread mới, không tự làm thay.
- **Công cụ nhắn tin giữa các thread** tùy nơi thread chạy: phiên cloud dùng `mcp__claude-code-remote__send_message` /
  `create_session` / `get_session`; phiên trong app desktop dùng `SendMessage` tới session id,
  `mcp__ccd_session__start_session` và `mcp__ccd_session_mgmt__get_session`. Thread không có công cụ nào thì báo cậu.
- **Giao việc:** một tin `[Giao việc từ luồng chính] Chủ dự án yêu cầu: …`, đủ để sub-thread làm mà không phải hỏi
  lại:
  - việc cần làm và kết quả mong muốn ("xong" nghĩa là gì, theo "Điều kiện xong" của giai đoạn trong kế hoạch);
  - các điểm cậu đã chốt (kèm ngày), điểm còn chờ chốt;
  - nhánh, commit xuất phát, file liên quan, tài liệu bàn giao trong `docs/ban-giao/`;
  - giới hạn: chi phí, số lượt CI, việc phải hỏi cậu trước;
  - mức gấp;
  - các quy tắc của file này mà thread cần (thread đang chạy đọc bản `CLAUDE.md` trên nhánh của nó, có thể là bản cũ).
- **Cây thread:** theo mục "Triển khai theo giai đoạn": luồng chính → thread triển khai của từng giai đoạn → sub-thread
  test của giai đoạn đó; cuối lượt kế hoạch là thread test tổng thể do luồng chính mở. Thread con nhận đủ context theo
  mẫu giao việc ở trên.
- **Sub-thread:**
  - chỉ làm đúng tác vụ được giao, trên nhánh riêng của mình;
  - gặp việc ngoài phạm vi thì báo về thread cha 1–2 dòng, không làm thay thread khác; chỉ mở thread con khi được giao;
  - việc khó đảo ngược hoặc hướng ra ngoài (merge `main`, phát hành, đổi khóa, xóa dữ liệu, gửi gì ra ngoài) thì
    báo về thread cha để chuyển lên luồng chính hỏi cậu trước;
  - xong mốc lớn hoặc phải dừng chờ quyết: báo 3–6 dòng về thread cha, mở đầu `[Báo cáo từ thread <tên>]`:
    việc đã xong, nhánh + commit, test / CI, việc chờ cậu, thời gian. Một lần mỗi mốc.
- Điểm cần cậu chốt phát sinh ở sub-thread: báo ngược lên tới luồng chính, luồng chính hỏi cậu bằng
  AskUserQuestion rồi chuyển câu trả lời xuống lại.
- **Cập nhật tình hình về luồng chính:** để cậu xem tình hình mọi thread ở một chỗ là thread chính.
  - Mọi sub-thread, kể cả thread con, gửi tin ngắn về luồng chính, mở đầu `[Cập nhật từ thread <tên>]`, 1–3 dòng: vừa
    xong gì, nhánh + commit, việc tiếp theo, chi phí tới lúc đó (nếu xem được).
  - Gửi ở các mốc: nhận việc và bắt đầu; viết / sửa xong, đã push; có kết quả test / CI; mở thread con (kèm session
    id); xong việc. Bị chặn, gặp lỗi lớn hoặc phải chờ quyết thì gửi ngay.
  - Không gửi cho từng bước nhỏ: ngoài lúc bị chặn, hai tin cách nhau ít nhất khoảng 30 phút.
  - Luồng chính: mỗi tin cập nhật thì ghi 1–3 dòng tình hình trong thread chính, không push noti. Xong mỗi giai đoạn
    thì cập nhật bảng tiến độ trong tài liệu tổng quan.
- Mở thread triển khai cho một giai đoạn: khi cậu đồng ý bắt đầu giai đoạn đó (08/12/2026: cậu đã đồng ý cho cả
  chuỗi giai đoạn 0 → 7 và test tổng thể). Sub-thread test của giai đoạn và thread
  test tổng thể: mở theo mục "Triển khai theo giai đoạn", không phải hỏi lại. Đóng / lưu trữ thread: hỏi cậu. Thread mới
  ghi vào danh bạ ở cuối file kèm model; thread con ghi kèm thread cha.
- **Quyền chạy lệnh** nằm trong `.claude/settings.json` (`permissions.allow`), do **chủ dự án tự thêm**: thread không
  được tự sửa file quyền. Nhánh mới phải tách từ nhánh đã có file đó thì thread mới dùng được quyền.
- **Cách chạy lệnh git để ít bị từ chối:** `git add`, `git commit -m "…" -m "…"`, `git push -u origin <nhánh>` là ba
  lần gọi riêng, dạng đơn giản; không gộp với tạo nhánh hay ghi file, không dùng heredoc hay `$(…)`; file tạo bằng công
  cụ Write. Bị từ chối thì không thử lại, báo luồng chính ngay. Thread mới bị chặn commit / push thì giao việc đó cho
  thread đã lưu được, không để hai thread làm trùng.

## Git và phát hành

- Mỗi thread làm trên nhánh riêng `rvt/<việc>` (vd `rvt/gd1-khung-chat`, `rvt/gd1-test`). Không merge / push vào
  `main`, không tạo PR, không tạo tag hay bản phát hành, không chạy CI ở chế độ phát hành khi cậu chưa đồng ý rõ ràng.
- Không bỏ / tắt test để test hay CI xanh. Luôn cập nhật `README.md` và tài liệu trong `docs/` cùng với thay đổi.
- Không đưa tên hay ID model vào commit, PR, code. Dòng ghi công trong commit: `Co-Authored-By: Claude
  <noreply@anthropic.com>` (không kèm tên model). Tên model chỉ được ghi ở mục "Triển khai theo giai đoạn" của file
  này và trong tin giao việc.
- Gộp vào `main` khi cậu đồng ý phát hành: một commit gọn (squash); lịch sử chi tiết xem ở các nhánh làm việc. Không
  viết lại lịch sử các nhánh làm việc.
- **Repo phải ở chế độ riêng tư** (chốt 08/12/2026). Không đẩy gì lên khi repo còn công khai: thread thấy repo công
  khai thì dừng, báo luồng chính. Đổi repo sang công khai là việc của chủ dự án.

## Bí mật và dữ liệu

- Không bao giờ commit chứng thư ký số (`*.pfx`, `*.pem`), mật khẩu của nó, hay file cấu hình đã điền khóa.
- Không đưa key, SECRET, khóa riêng, email chủ dự án vào commit, chat, prompt, tin chuyển việc hay báo cáo.
- Không mở / in file chứa khóa; dùng lệnh kín.
- Không commit file của Autodesk (`RevitAPI.dll`, `RevitAPIUI.dll`, family, template có bản quyền) và không đóng gói
  file của Claude Code vào bộ cài: đó là phần mềm của bên khác.
- Không commit, không gửi đi đâu file `.rvt` hay dữ liệu dự án thật của khách. Thử trên dự án mới tạo từ template mặc
  định hoặc file mẫu tự dựng.
- Nhật ký của add-in không ghi thông tin đăng nhập. Add-in không giữ tài khoản, mật khẩu hay token của Claude.

## Quy tắc kỹ thuật khi làm với Revit

Các giới hạn dưới đây cài trong mã add-in, không dựa vào việc Claude tự giác tuân theo. Đổi điểm nào thì hỏi cậu trước.

- **Luồng chính của Revit:** Revit API chỉ được gọi trên luồng chính. Lệnh đến từ MCP server (luồng nền) phải vào hàng
  đợi và chạy qua `ExternalEvent`; không gọi Revit API từ luồng nền, kể cả lệnh đọc.
- **Transaction và hoàn tác:** mỗi lệnh ghi là một `Transaction` tên `AIchatREVIT: <tên lệnh>`, tức một bước Ctrl+Z.
  Lệnh vẽ nhận danh sách (nhiều tường, nhiều trục một lần) để một yêu cầu không tạo hàng chục bước hoàn tác. Lỗi giữa
  chừng thì rollback, không để mô hình dở dang.
- **Đơn vị:** lệnh nhận chiều dài bằng milimét, đổi sang đơn vị nội bộ của Revit bằng `UnitUtils.ConvertToInternalUnits`;
  không tự nhân chia hệ số trong code. Mô tả lệnh ghi rõ đơn vị; lệnh trả về kích thước thực đã tạo để Claude tự kiểm.
- **Không treo Revit:** cảnh báo của Revit xử lý bằng `IFailuresPreprocessor`, không để hộp thoại chặn luồng; nội dung
  cảnh báo gửi về cho Claude. Lệnh chờ quá hạn (Revit đang mở hộp thoại, người dùng đang trong lệnh khác) thì trả lỗi
  "Revit đang bận", không chờ vô hạn.
- **Xác nhận trước khi phá:** lệnh xóa và lệnh sửa nhiều phần tử một lần hiện xác nhận (từ 11/12/2026: thẻ trong khung
  chat thay cho hộp thoại của Revit, xem "Điểm chủ dự án đã chốt"); người dùng từ
  chối thì lệnh trả lỗi về cho Claude và mô hình không đổi.
  Ngoại lệ duy nhất (chủ dự án chốt 25/12/2026): lượt gửi có tick ô "Tự động" trong khung chat thì add-in tự đồng ý thay
  người dùng, không hiện hộp; chỉ khung chat bật được, theo từng lượt, mặc định tắt.
- **Từ chối ghi và nêu lý do** khi tài liệu chỉ đọc, đang ở family editor, hoặc phần tử trong tài liệu workshared đang
  do người khác giữ. Không có tài liệu nào mở thì lệnh trả lỗi rõ, không ném exception ra Revit.
- **Không có lệnh chạy mã tùy ý** (C#, Python, macro) trong Revit.
- **MCP server:** chỉ nghe trên `127.0.0.1`, cổng trống chọn ngẫu nhiên, đòi mã Bearer sinh mới mỗi phiên Revit, tắt khi
  Revit đóng.
- **Chạy Claude Code:** tắt công cụ có sẵn (`--tools ""`), chỉ nạp MCP server của AIchatREVIT (`--mcp-config` +
  `--strict-mcp-config`), chỉ cho phép `mcp__aichatrevit__*`, `--permission-mode dontAsk`, không dùng `--bare`. Thư mục
  làm việc là thư mục trống riêng trong `%LocalAppData%\AIchatREVIT\`, không trỏ vào thư mục dự án của người dùng. Đăng
  nhập / đăng xuất chỉ gọi lệnh của chính Claude Code; add-in không tự dựng màn hình đăng nhập.
- **Claude Code thay đổi theo bản cập nhật:** trước khi viết phần gọi `claude`, kiểm lại cờ và định dạng JSON trong tài
  liệu Claude Code hiện hành, không viết theo trí nhớ; bỏ qua trường JSON không nhận ra; ghi phiên bản đã thử vào bàn
  giao.
- **Ba nền, một bộ mã:** mã phải build được cho .NET Framework 4.8 (Revit 2024), .NET 8 (Revit 2025,
  2026) và .NET 10 (Revit 2027). Không dùng thứ chỉ có ở một nền trong phần mã chung; chỗ Revit API khác nhau giữa các
  đời gom về một nơi, không rải `#if` khắp code. Thay đổi nào cũng build đủ ba nền trước khi báo xong.
- **Thư viện ngoài:** giữ ở mức tối thiểu vì dễ xung đột với assembly Revit hoặc add-in khác đã nạp. Thêm thư viện mới
  thì ghi lý do trong bàn giao.
- **Tách phần test được:** các project Agent, Mcp và phần lõi của Tools không tham chiếu WPF hay Revit UI, để unit test
  chạy không cần mở Revit.
- **Lệnh cho Claude đọc:** mỗi lệnh có JSON Schema đầu vào rõ ràng và mô tả ngắn bằng tiếng Anh. Lỗi trả về là văn bản
  cụ thể, kèm gợi ý sửa (vd liệt kê các loại tường có sẵn) để Claude tự gọi lại. Chữ trên giao diện cho khách là tiếng
  Việt.
- **Giao diện theo kiểu Revit:** khung chat và mọi cửa sổ của add-in phải trông như bảng có sẵn của Revit, theo giao
  diện sáng / tối của Revit và đổi theo ngay khi người dùng đổi. Màu, phông, cỡ chữ, khoảng cách gom về một chỗ (file
  theme); không viết cứng rải rác trong giao diện. Không dùng màu hay kiểu dáng thương hiệu riêng. Trước khi làm, tra
  hướng dẫn giao diện cho add-in của Autodesk và API đọc giao diện sáng / tối, ghi nguồn vào bàn giao.
- **Skill vẽ chỉ là chữ:** add-in không chạy script hay file thực thi nào đi kèm skill. Skill không nới được giới hạn
  nào ở mục này (xác nhận trước khi xóa, ngưỡng số phần tử, từ chối ghi…), vì các giới hạn đó nằm trong mã. Skill thêm
  từ ngoài vào thì người dùng được xem nội dung trước khi bật. Skill của add-in để ở thư mục riêng của add-in, không
  đọc, không ghi vào thư mục skill riêng của Claude Code trên máy khách.
- **Nhãn skill (chủ dự án dặn 09/12/2026):** nhãn `Default`, `You`, `Admin` tính theo nơi lưu, không theo chữ trong
  file. Thao tác của người dùng không bao giờ ghi đè hay xóa skill `Default` và `Admin`: sửa rồi lưu luôn tạo skill
  `You` mới. File Word đưa vào chỉ lấy phần chữ: không chạy macro, không mở liên kết hay nội dung nhúng, tắt DTD khi
  đọc XML, giới hạn kích thước trước và sau giải nén. Bản Word và PDF của skill chỉ là bản chuyển đổi; Claude chỉ đọc
  `SKILL.md`.
- **Thử trên Revit thật:** chỉ làm được trên Windows có Revit. Thread không có Revit phải ghi rõ "chưa chạy trên Revit
  thật" trong báo cáo, và viết checklist thử tay cho cậu vào `docs/checklist-gd<N>.md` (bấm gì, gõ gì, phải thấy gì).

## Build và test

Repo chưa có mã; các lệnh dưới là dự kiến, thread dựng solution cập nhật lại mục này.

- Add-in: build từng nền riêng, xóa `obj` / `bin` giữa các lần: `dotnet build src/ClaudeREVIT.Addin -f net48 -c
  Release`, rồi `-f net8.0-windows`, rồi `-f net10.0-windows` (trên máy không phải Windows thêm `-p:EnableWindowsTargeting=true`).
- Test phần không phụ thuộc Revit: `dotnet test tests/ClaudeREVIT.Tests`.
- Bộ cài: `build.ps1` build Release cho từng đời Revit rồi gọi `ISCC.exe`; chỉ chạy được trên Windows.
- CI: `.github/workflows/ci.yml` (rút ngắn 23/12/2026, `docs/ban-giao/ci-rut-ngan.md`; bảy quy tắc CI 24/12/2026 ở "Điểm
  chủ dự án đã chốt"), tự chạy khi đẩy nhánh `rvt/**-test` và nhánh gộp (`rvt/**-gop*`), bỏ qua lần đẩy chỉ sửa `docs/**`,
  `*.md`. **Lần đẩy thường:** test Node, build Revit 2024, test net48 (trừ `HistoryRandomTests`), khoảng 6 phút rưỡi đến 7
  phút; `installer/**` đổi thì thêm build bốn đời, đóng gói, thử cài. **Lần chạy đủ** (nhánh gộp, `workflow_dispatch` với
  `full`, hoặc đổi `.github/**`, `build.ps1`, `build/**`; lần đẩy đầu của nhánh mới vẫn mức thường): ở bản 26.12.6 bốn đời, ba nền chạy
  lần lượt net48 → net8.0 → net10.0 trên một máy, 25 phút (đo một lần). Từ nhánh `rvt/ci-ba-may-gop-test` @ `2284e20`
  (24/12/2026, chưa gộp vào nhánh khác ngoài nhánh vẽ shop ở bước gộp cuối): job `build` (bốn đời, bộ cài, thử cài, PDF,
  ảnh giao diện, thử ký, không chạy test .NET), rồi job `test` matrix net48 / net8.0 / net10.0, mỗi nền một máy riêng,
  cùng lúc (`build.ps1 -TestOnly -TestFrameworks <nền>`), toàn bộ test; không bao giờ chạy hai nền cùng lúc trên một máy
  (`CiScopeTests` canh). Job `build` lưu file dưới hậu tố `-chua-qua-test`; job `publish` chỉ khi mọi job trên xanh mới
  lưu lại dưới tên đầy đủ. Chỉ giao artifact tên đầy đủ của một lần chạy mà cả lần chạy xanh. Đo hai lần: 15 phút 43
  (`51507804526`) và 15 phút 04 (`51514441236`; build 5 phút 08, net10 7 phút 02, net8 7 phút 13, net48 9 phút 19,
  publish 27 giây). Bắt
  buộc một lần chạy đủ xanh trước khi giao bản. Lần đủ của nhánh gộp hay gọi tay không bị lần đẩy sau huỷ; lần đủ tự bật
  vì đổi file đường ống vẫn bị huỷ được (giới hạn đã biết). Artifact của lần không đủ mang hậu tố `-chi-2024-chua-du`;
  thread Lưu trữ chỉ nhận artifact của lần chạy đủ. Test `Category=Flaky` (đúng ba bài, thêm phải hỏi chủ dự án) chạy
  lượt riêng, vẫn làm đỏ CI; lượt test không chạy bài nào là lỗi. Có bộ nhớ đệm NuGet. Không "chạy lại" lần CI cũ: muốn
  build lại thì tạo lần chạy mới. Không có chế độ phát hành. Bản thử 26.12.6 (`rvt/ban-26-12-6-gop-test`, bộ cài từ
  `1122204`, lần chạy đủ `51294530112`) đã ra 23/12/2026.
- Máy Mac của chủ dự án (08/12/2026): có git, Node, Python và .NET SDK 10.0.403 (cài bằng Homebrew, chỉ có runtime
  .NET 10); không chạy được Revit, Visual Studio, Inno Setup. Khi chạy `dotnet` đặt `DOTNET_CLI_TELEMETRY_OPTOUT=1`;
  phần mềm khác cần tìm .NET thì đặt `DOTNET_ROOT=/opt/homebrew/opt/dotnet/libexec`. Máy này build được những nền nào
  thì chưa thử; giai đoạn 0 thử và ghi lại. Đẩy code qua remote `git@github.com-Tieudao:Tieudao-dot/ClaudeREVIT.git`; `gh` trên máy này chưa đăng
  nhập `Tieudao-dot`, nên chưa chạy hay xem được CI. Khi đã đăng nhập, gọi `gh` cho repo này bằng tài khoản đó mà
  không đổi tài khoản đang dùng của máy: đặt `GH_TOKEN` từ `gh auth token --user Tieudao-dot` cho riêng lệnh đó, không
  in token ra.
- Danh tính commit của repo là `Tieudao-dot` với email noreply của GitHub, đặt trong cấu hình git của repo
  (`git config --local`). Bản clone mới phải đặt lại trước khi commit; không dùng danh tính khác.

## Danh bạ thread (cập nhật khi thêm thread)

| Thread | Session id | Phạm vi |
| --- | --- | --- |
| Luồng chính "AIchatREVIT" (từ 09/12/2026) | `session_01D56HmEwrwTe7Jd9SEzLsum` (phiên cloud tên "AIchatREVIT", trước là `chuoi-cloud`) | Luồng chính duy nhất, gộp luồng chính trên Mac và luồng điều phối chuỗi theo lời chủ dự án 09/12/2026: tổng quan, trao đổi với chủ dự án, nhận mọi yêu cầu việc và chuyển cho thread hợp, mở thread / agent con mới, điều phối chuỗi. Không tự làm việc kỹ thuật |
| Luồng chính cũ trên Mac (đã gộp, lưu trữ) | `local_fd322b33-e484-43d3-95e4-d51e59f25ac7` (app desktop, máy Mac của chủ dự án) | Luồng chính 08–09/12/2026 (model Fable; clone repo, soạn file quy tắc này). Đã gộp vào luồng chính "AIchatREVIT" trên cloud và lưu trữ 09/12/2026; không mở lại để giao việc |
| GĐ0 triển khai (`gd0-nen-mong`) | `local_f1597862-f73b-4c2b-8cf6-a87cdce83d8d` | Giai đoạn 0, nền móng. Nhánh `rvt/gd0-nen-mong`, thư mục `wt/gd0`, tách từ `734dec0`. Model: Opus 5.5, mức high. Mở 08/12/2026. Báo xong 08/12/2026 tại commit `a1b538e` (Mac build bốn đời đạt, test 15/15; chưa xem CI, chưa thử trên Revit thật) |
| GĐ0 test | agent con của luồng chính (app từ chối mở thread mới ở lượt đó) | Test giai đoạn 0. Nhánh `rvt/gd0-test`, thư mục `wt/gd0-test`, tách từ `a1b538e`, đã gộp quy tắc `021105d`. Model: Opus 5.5, mức high. Mở 08/12/2026. Báo xong 09/12/2026 tại commit `5813fd2` (tìm 9 lỗi, sửa 7; Mac build bốn đời đạt, test 24/24; chưa xem CI, chưa thử trên Revit thật) |
| GĐ1 triển khai | agent con của luồng chính | Giai đoạn 1, khung add-in và khung chat kiểu Revit. Nhánh `rvt/gd1-khung-chat`, thư mục `wt/gd1`, tách từ `5813fd2`, đã gộp quy tắc `6517bd0`. Model: Opus 5.5, mức high. Mở 09/12/2026. Bị ngắt 00:29 ngày 09/12/2026 ngay sau commit mã `3e1c446` (chưa đẩy, chưa có bàn giao); luồng chính cho làm tiếp lúc 06:15 cùng ngày. Báo xong 09/12/2026 tại commit `c8d6296`, đã đẩy (Mac build bốn đời đạt, test 134/134; chưa xem CI, chưa thử trên Revit thật) |
| Nghiên cứu quản lý thiết bị (`qltb-nghien-cuu`) | `local_e1dd8ae8-18bf-4705-8447-822a07fd3e67` | Thread riêng do chủ dự án dặn mở 09/12/2026. Chỉ nghiên cứu và viết tài liệu vào `docs/quan-ly-thiet-bi/`, không viết mã. Nhánh `rvt/quan-ly-thiet-bi`, thư mục `wt/qltb`, tách từ `ccd223a`. Model: Opus 5.5, mức high. Báo xong 09/12/2026 tại commit `9cb5ae8`: `spec.md`, `ke-hoach.md` (17 điểm cần chốt, 24 con số chờ duyệt), bàn giao `docs/ban-giao/qltb-nghien-cuu.md`. Chủ dự án chọn 09/12/2026: làm sau cả chuỗi giai đoạn; điểm cần chốt và con số còn chờ duyệt |
| Chuỗi trên cloud (`chuoi-cloud`) | `session_01D56HmEwrwTe7Jd9SEzLsum`; từ 09/12/2026 kiêm luồng chính (dòng đầu bảng) | Điều phối phần còn lại của chuỗi trên cloud theo mục "Chạy chuỗi trên cloud": đổi tên (`rvt/doi-ten`), test giai đoạn 1, giai đoạn 2 → 7 kèm test, test tổng thể, báo cáo tổng quan. Xuất phát từ `rvt/gd1-khung-chat` tại `c8d6296`. Mỗi bước một agent con Opus 5.5, mức high. Tiến độ ở `docs/ban-giao/chuoi-cloud.md` |
| Bộ cài song song (`gd6-bo-cai`) | `session_01D56HmEyb8JRc1bDRZUsws2` (phiên cloud) | Giai đoạn 6 và test giai đoạn 6, chạy song song với chuỗi theo lời dặn 09/12/2026. Nhánh `rvt/gd6-bo-cai`, `rvt/gd6-test`, tách từ `rvt/gd2-test`. Phiên chỉ điều phối; agent con Opus 5.5, mức high |
| Máy chủ quản lý thiết bị (`qltb-may-chu`) | `session_01D56HmJFmYg9z9QMjSMstzU` (phiên cloud) | Quản lý thiết bị phần A (máy chủ Apps Script và Sheet) và E (hướng dẫn chủ dự án) mức 1, kèm test. Nhánh `rvt/qltb-may-chu`, `rvt/qltb-may-chu-test`, tách từ `rvt/gd2-test`. Phiên chỉ điều phối; agent con Opus 5.5, mức high |
| QnA (`qna`) | `session_01D56HmEgcQt8BhJ6diUR2gv` (phiên cloud "AIchatREVIT: QnA", mở 09/12/2026 thay thread `local_b8177223…` trên Mac) | Hỏi đáp mọi thứ về dự án. Chỉ đọc repo, không commit, không sửa quy tắc, kế hoạch hay mã; yêu cầu việc thì chuyển luồng chính bằng tin `[Chuyển luồng chính từ thread QnA]`. Sub-thread ngang hàng thread bộ cài và thread quản lý thiết bị (cha: luồng chính). Model: Opus 5.5, mức high |
| Lưu trữ bộ cài (`luu-tru-bo-cai`) | gộp vào `session_01D56HmEyb8JRc1bDRZUsws2` (phiên bộ cài `gd6-bo-cai`) từ 09/12/2026; thread `local_81a5ac81…` trên Mac bỏ | Giữ danh sách các bản bộ cài kèm link lần chạy CI và các bước cài plugin vào Revit, ở `docs/bo-cai/DANH-SACH-BO-CAI.md`, `HUONG-DAN-CAI-DAT.md` trên nhánh `rvt/luu-tru-bo-cai` (chỉ tài liệu, không gộp vào nhánh khác). Không tải bộ cài, không tạo release hay tag khi chủ dự án chưa yêu cầu rõ. Thread cha: luồng chính |
| Bảo mật, thiết bị, phiên bản, skill (`bao-mat-thiet-bi`) | gộp vào `session_01D56HmJFmYg9z9QMjSMstzU` (phiên `qltb-may-chu`) từ 09/12/2026; thread `local_6677ff97…` trên Mac bỏ | Bàn về quản lý thiết bị, bảo mật, cách ra phiên bản, skill ba nhãn và skill `Admin` gán theo máy; nhận hướng dẫn dựng Sheet / Apps Script khi bước 16 xong. Chỉ đọc repo; điều chủ dự án chốt thì gửi khối "Chốt để luồng chính ghi" về luồng chính. Không tạo, đọc hay in khóa riêng, bí mật thật. Thread cha: luồng chính |

| Cải thiện UX add-in | `session_01D56HmJ7UUKzGTib1JBXwbM` (phiên cloud, mở 10/12/2026, tên cũ "Cài đặt và đăng nhập (chờ lệnh)") | Nút Cài đặt (tài khoản, model, mức suy nghĩ, các công tắc), tự cài Claude Code, đăng nhập qua trình duyệt, kiểm gói Pro / Max / Ultra. Đã soạn kế hoạch; chưa viết mã. Không chạy song song với đợt nâng cấp 2; chỉ triển khai khi chủ dự án đồng ý rõ. Nhánh sau này `rvt/cai-dat-dang-nhap`. Cha: luồng chính. Model khi mở: Opus mức high; từ 10/12/2026 mặc định Sonnet mức medium |
| Nâng cấp lệnh vẽ (`lenh-ve`) | `session_01D56HmHFsTSibJucxC53tYc` (phiên cloud, luồng chính mở 11/12/2026) | Thread làm của việc nâng cấp bộ lệnh vẽ theo `docs/cai-thien/ke-hoach-lenh-ve.md` (bốn đợt, 3D đi trước). Xuất phát từ `rvt/cai-thien-ke-hoach` tại `2ef4b9e`. Nhánh `rvt/lv<đợt>-<việc>`. Phiên chỉ điều phối, mỗi task một agent con mới; xong task thì báo luồng chính, không tự test thay. Cha: luồng chính. Model: Sonnet mức medium |
| Test nâng cấp lệnh vẽ (`lenh-ve-test`) | `session_01D56HmHiZpUXNZbwV2EeVEY` (phiên cloud, luồng chính mở 11/12/2026) | Sub-thread test của việc nâng cấp bộ lệnh vẽ: nhận từng task từ luồng chính, test trên nhánh `<nhánh của task>-test`, báo ĐẠT / KHÔNG ĐẠT về luồng chính. Không viết tính năng mới. Phiên chỉ điều phối, mỗi task một agent con mới. Cha: luồng chính. Model: Sonnet mức medium |
| Thêm thư mục dự án (`thu-muc-du-an`) | `session_01D56HmGJgbq7doyuc1aHakU` (phiên cloud, luồng chính mở 22/12/2026) | Sub-thread do chủ dự án dặn mở 22/12/2026: "tớ muốn phát triển thêm tính năng Thêm thư mục cho file dự án từ local. Tớ sẽ trao đổi rõ hơn ở trong thread đó". Chủ dự án trao đổi trực tiếp trong thread; thread làm rõ yêu cầu, viết kế hoạch cho chủ dự án duyệt rồi mới viết mã. Thread cha: luồng chính. Model: Sonnet, mức medium |
| UX 3, khung chat (`ux3`) | `session_01D56HmFm3qNPqs9kyZq6gJA` (phiên cloud, luồng chính mở 22/12/2026) | Sub-thread do chủ dự án dặn mở 22/12/2026: "giao đến 1 sub-thread mới làm gói 1 và gói 2 cho tớ". Làm Gói 1 và Gói 2 của `docs/cai-thien/ke-hoach-ux3.md` (trừ ý 10) theo quy trình gọn. Nhánh `rvt/ux3`, `rvt/ux3-test`, tách từ `rvt/ten-tro-ly-test` @ `69168e8`. Thread cha: luồng chính. Model: Sonnet, mức medium |
| Feedback (`feedback`) | `session_01D56HmHtCW1Qr21RW6D8cWU` (phiên cloud) | Thread do chủ dự án dặn mở 22/12/2026: nhận feedback, lên plan ở `docs/feedback/ke-hoach-feedback.md` (nhánh `rvt/feedback`), chỉ sửa khi chủ dự án báo sửa. Thread cha: luồng chính. Model: Sonnet, mức medium |
| Vẽ shop (`ve-shop`) | `session_01D56HmJ8E7Up1wLBuRaaDM7` (phiên cloud, luồng chính mở 24/12/2026) | Sub-thread do chủ dự án dặn mở 24/12/2026 ("tạm thời mở thread và đẩy plan vào cho tớ. chưa làm vội nhé": chỉ giữ kế hoạch, chờ chủ dự án bảo mới làm). Khi được bảo: làm lõi vẽ shop theo `docs/ve-shop/ke-hoach-goc.txt` (A1–A9, B1, B2). Nhánh `rvt/ve-shop`, tách từ `rvt/ban-26-12-6-gop-test` @ `85fb5bf`. Thread cha: luồng chính. Model: Sonnet, mức medium |
| Dùng thử qua Remote Control (`dung-thu`) | `session_01D56HmEU6LZSWfVcneqeKQj` (phiên cloud, luồng chính mở 24/12/2026) | Sub-thread do chủ dự án dặn mở 24/12/2026, nguyên văn: "mở 1 sub-thread tớ giao việc dùng thử bằng remote control nhé". Chủ dự án tự giao việc dùng thử add-in trên máy Windows có Revit qua Remote Control; thread không tự kết nối máy, không cài, không sửa mã, không commit; link tải vẫn chỉ ở thread Lưu trữ bộ cài; lỗi tìm được báo luồng chính. Thread cha: luồng chính. Model: Sonnet, mức medium. 24/12/2026 thread báo chủ dự án giao việc trong thread, nguyên văn: "check lại source code lên plan selftest từ source code sau đó phát triển ra các case user. Test lại bằng các file dự án trong folder được thêm vào rồi list ra feedback các bug để list về thread này. sau đó mở 1 sub-thread fix bug các feedback tìm ra. Thông báo lại tớ các feedback list ra được". Thread đã nối máy Windows của chủ dự án (Revit 2024, add-in 26.12.6). Từ lúc thread nối máy, luồng chính không gửi tin vào thread này được (hệ thống từ chối, không lách): điều cần dặn thì chủ dự án tự dán vào thread; thread vẫn gửi tin về luồng chính được |
| Sửa lỗi dùng thử (`fb-dung-thu`) | `session_01D56HmFKtzsWmE7i6jE3KW5` (phiên cloud, luồng chính mở lại 24/12/2026; thread Dùng thử báo chủ dự án bấm "Nhờ luồng chính mở lại". Thread đầu `session_01D56HmFqoasy4gKcjoLSBws` do thread Dùng thử mở bị kẹt hỏi phép từng bước, đã lưu trữ, chưa commit gì. Cùng lúc thread Dùng thử báo chủ dự án gõ ở đó "oke. bắt đầu fix các lỗi còn lại cho tớ ở thread này. quy tắc làm việc như quy tắc dùng cho cả dự án nhé"; luồng chính hỏi lại vì hai thread trùng việc, chủ dự án bấm ở luồng chính "Thread Sửa lỗi riêng (Recommended)": thread này sửa, thread Dùng thử chỉ thử lại trên Revit thật) | Sửa 12 lỗi S1–S12 thread Dùng thử tìm ra khi selftest bản 26.12.6 trên Revit 2024 thật của chủ dự án (4 cao: `create_roof`, `create_type` sàn / trần có lớp, `copy_elements` sang tầng với tường có cửa, `create_room_layout` có sàn; 5 trung bình; 3 thấp). Nhánh `rvt/fb-dung-thu`, tách từ `rvt/ve-shop` @ `cc9d1a9`; danh sách lỗi ở `docs/dung-thu/selftest-26-12-6.md` trên nhánh đó. S5 (thẻ hỏi tự thành "Không") thuộc cổng an toàn: chỉ điều tra, chờ chủ dự án rồi mới sửa. Không ra bản thử, không đổi số phiên bản. Thread cha về kỹ thuật: thread Dùng thử; báo cáo về luồng chính. Model: Sonnet, mức medium |
| Chế độ tự động (`tu-dong`) | `session_01D56HmHRFWrt7ki85XhtmFD` (phiên cloud, luồng chính mở 25/12/2026) | Sub-thread do chủ dự án dặn 25/12/2026: ô tick "Tự động" trong khung chat. Nhánh `rvt/tu-dong`, `rvt/tu-dong-test`, tách từ `rvt/fb-dung-thu` @ `d81b6f8`. Kế hoạch `docs/tu-dong/ke-hoach.md`; không đụng cổng an toàn khi chưa có lời chủ dự án. Thread cha: luồng chính. Model: Sonnet, mức medium |
| Key lúc cài đặt (`key-cai-dat`) | `session_01D56HmHFi3WiiGqWpzmGBoR` (phiên cloud, luồng chính mở 28/12/2026) | Đổi chỗ nhập key sang bộ cài bản chính thức (chủ dự án dặn 28/12/2026). Nhánh `rvt/key-cai-dat`, tách từ `rvt/ban-26-12-10-gop-test` @ `afd5f9f`. Chặng 1 chỉ khảo sát và viết kế hoạch. Thread cha: luồng chính. Model: Sonnet, mức medium |
| Quyền tính năng theo máy (`quyen-tinh-nang`) | `session_01D56HmHkmXJLzLqeh6PP5gR` (phiên cloud, luồng chính mở 26/12/2026) | Sub-thread do chủ dự án dặn 26/12/2026: trang riêng trên Sheet quản lý thiết bị để bật / tắt tính năng thư mục dự án cho từng máy, và phần khoá tương ứng trong add-in. Nhánh `rvt/quyen-tinh-nang`, `rvt/quyen-tinh-nang-test`, tách từ `rvt/tu-dong` @ `a6fecef`. Thêm nhánh `rvt/hai-nhanh`, `rvt/hai-nhanh-test` (mô hình nhánh thử / nhánh chính). Xong 26/12/2026 tại `rvt/hai-nhanh` @ `29eb76b`, lần chạy đủ `51972274707` xanh. Thread cha: luồng chính. Model: Sonnet, mức medium |

Lỗi thuộc phần của thread đã đóng chuyển cho thread đang giữ nhánh tích hợp mới nhất; một thread khác rà lại. Thread
test luôn là agent mới, chưa viết phần được test.
