# Báo cáo đợt "Cải thiện UX add-in" (khép đợt)

Nhánh `rvt/ux-khep`, tách từ `rvt/ux-test` (`0e2e1c1`). Soạn 10/12/2026 bởi agent khép (chưa viết phần nào của đợt này).
**Chưa chạy trên Revit thật, chưa thử trên Windows thật.** Chi tiết kỹ thuật từng bước: `ux-may-chu.md`, `ux-agent.md`, `ux-giao-dien.md`, `ux-tien-do.md`, `ux-test.md` (cùng thư mục).

## 1. Đã làm gì (năm nhóm A đến E)

- **A. Cài đặt và đăng nhập trong khung chat.** Một nút **Cài đặt** thay hàng tài khoản ở đầu khung chat. Trong đó: tài khoản (Đăng nhập, Đăng xuất, tên gói), model, mức suy nghĩ, tuỳ chọn (công tắc lưu lịch sử). Máy chưa có Claude Code thì bấm Đăng nhập, add-in tự cài giúp rồi đăng nhập.
- **B. Kiểm tra hệ thống và gói báo lỗi.** Một nút kiểm sáu mục (Claude Code, tài khoản, kết nối MCP, Revit, dữ liệu, máy chủ quản lý thiết bị), mục nào lỗi có "cách sửa". Một nút xuất gói báo lỗi (.zip) để khách tự gửi cho người hỗ trợ.
- **C. Nhắc sắp hết hạn mức.** Khi Claude Code báo sắp hết hạn mức sử dụng, khung chat hiện một dòng nhắc.
- **D. Tiến độ và nút Dừng.** Lệnh từ 10 phần tử trở lên hiện "Đang làm 12/40" kèm nút **Dừng**; bấm Dừng thì lệnh đang chạy dừng ở điểm an toàn kế tiếp và được hoàn tác nguyên lệnh.
- **E. Lời chào, thẻ hết hạn, liên hệ, bản mới.** Mở file Revit chưa chat thì khung chat chào. Máy hết thời hạn dùng hoặc có bản mới thì có thẻ báo kèm cách liên hệ chủ dự án. Phần này cần chủ dự án điền thêm hai ô trên Sheet (mục 3).

## 2. Cách dùng từng phần mới (lời thường)

- **Cài đặt:** bấm nút "Cài đặt" ở đầu khung chat, bảng nhỏ mở ra; bấm ra ngoài thì đóng. Lựa chọn model và mức suy nghĩ được nhớ cho lần sau.
- **Đăng nhập lần đầu:** nếu thấy dòng nhắc "chưa đăng nhập", bấm Đăng nhập. Add-in chạy ẩn, trình duyệt mở ra để khách đăng nhập Claude. Nếu sau khoảng một phút chưa xong, một cửa sổ lệnh hiện ra kèm hướng dẫn dán mã. Chỉ tài khoản trả phí (Pro, Max...) dùng được; gói Free sẽ được báo rõ.
- **Cài ngầm:** máy chưa có Claude Code thì nút Đăng nhập kèm chữ "để AIchatREVIT cài giúp". Add-in tải trình cài chính thức của Anthropic, kiểm chữ ký số "Anthropic, PBC" rồi mới dùng. Lỗi thì hiện lệnh để khách tự chép và chạy.
- **Chọn model và mức suy nghĩ:** mặc định "Theo Claude Code" (không đổi gì). Muốn thì chọn model trong danh sách và mức Thấp, Vừa, Cao. Model không có trong gói thì báo và gợi ý đổi về mặc định.
- **Kiểm tra hệ thống và gói báo lỗi:** trong Cài đặt bấm "Kiểm tra" để xem sáu mục; bấm "Xuất gói báo lỗi" chọn chỗ lưu (mặc định Desktop). Gói chỉ có thời điểm, tên lệnh, kết quả, số phần tử, thời gian chạy; đã che đường dẫn, email, tên Windows, tên máy; **không tự gửi đi đâu**. Khách tự gửi file cho người hỗ trợ.
- **Nhắc hạn mức:** tự hiện một dòng khi Claude Code báo sắp hết; không cần làm gì.
- **Tiến độ và Dừng:** lệnh lớn hiện "Đang làm N/M"; bấm Dừng nếu cần, mô hình trở về như trước lệnh đó.
- **Lời chào:** mở file chưa chat thì có câu chào ngắn kèm liên hệ hỗ trợ; đóng thẻ thì không hiện lại trong phiên.
- **Báo hết hạn:** máy hết thời hạn thì khung chat báo kèm liên hệ; lượt đang chạy vẫn xong, lượt mới bị chặn.
- **Đăng xuất:** bấm Đăng xuất trong Cài đặt (có hộp hỏi); add-in xoá đăng nhập trên máy rồi mở trang Claude để khách bấm Đăng xuất trong trình duyệt nếu muốn đổi tài khoản. Máy hết hạn hay bị khoá vẫn Đăng xuất được.

## 3. Việc chủ dự án phải làm

1. Mở Sheet quản lý thiết bị, dán mã máy chủ mới (bản gộp `server/apps-script/mot-file/MayChu.js`), chạy **Kiểm tra máy chủ**: trang Tổng quan có thêm hai ô **Tên liên hệ** và **Zalo / số điện thoại**. Điền hai ô này (chữ này khách sẽ thấy, mỗi ô tối đa 60 ký tự).
2. Ô **Bản mới nhất** (đã có sẵn) điền dạng `x.y.z` (ví dụ `0.2.0`); đó là số để add-in nhắc "có bản mới".
3. Triển khai lại web app theo `docs/quan-ly-thiet-bi/huong-dan-chu-du-an.md` mục 10.2: chọn **Phiên bản mới** (không chọn "Triển khai mới", để giữ nguyên link).
4. Thử tay theo `docs/checklist-cai-dat.md` trên Windows có Revit (mục 6).
5. Duyệt các con số, lời văn và quyết định ở mục 4, 5; chốt chính sách Team / Enterprise / API key.

## 4. Con số chờ chủ dự án duyệt (gộp)

| Số | Dùng ở | Khách thấy gì | Đề xuất |
| --- | --- | --- | --- |
| Tên liên hệ tối đa 60 ký tự; Zalo / số điện thoại tối đa 60 ký tự | `CAU_HINH.lienHe` (máy chủ), `DeviceLimits` (add-in), hai chỗ phải bằng nhau | dòng liên hệ ở lời chào, thẻ hết hạn | đủ cho tên, chức danh, số kèm ghi chú ngắn |
| Đăng nhập ẩn chờ tối đa 5 phút (`LoginTimeout`) | `ClaudeCodeLimits.cs` | quá thì báo chưa xong, bấm lại được | 5 phút |
| Hỏi trạng thái đăng nhập mỗi 3 giây (`LoginPollInterval`) | như trên | đăng nhập xong thì sáng lên trong vài giây | 3 giây |
| Hiện cửa sổ lệnh sau 60 giây nếu chưa đăng nhập (`LoginWindowRevealAfter`) | như trên | cửa sổ có chỗ dán mã | 60 giây |
| Cài ngầm tối đa 10 phút (`InstallTimeout`) | như trên | quá thì báo lỗi kèm lệnh tự cài | 10 phút |
| Model và mức suy nghĩ mặc định "Theo Claude Code"; ba mức Thấp / Vừa / Cao (không có mức cực cao) | `ClaudeRunPreferences` | không thêm cờ nào nếu không chọn | như trên |
| Ngưỡng nhắc sắp hết hạn mức | do Claude Code báo, không đặt số | dòng nhắc sớm | không tự đặt |
| Bảng Cài đặt rộng 340 px, cao tối đa 480 px rồi cuộn | `RevitTheme.cs` | cỡ bảng | đủ chỗ mà không che hết bảng Revit |
| Hiện tiến độ và nút Dừng từ lệnh có 10 phần tử | `ToolLimits.ProgressMinElements` | "Đang làm N/M" | dưới 10 xong gần như tức thì |
| Gói báo lỗi: lấy 256 KB cuối nhật ký lệnh; tên `AIchatREVIT-bao-loi-<ngày>-<giờ>.zip` | `SupportBundleLimits` | gói nhỏ, không đè gói cũ | gửi qua mail / Zalo được |

Số kỹ thuật bên trong (khách không thấy): hỏi gói tài khoản tối đa 15 giây, tên model tối đa 64 ký tự, danh sách model tối đa 24 mục, kết quả kiểm chữ ký tối đa 8 KB.
Lời văn mới chờ duyệt: `ChatTexts.CaiDat.cs`, `ChatTexts.ChaoHoi.cs`, `ChatTexts.KiemTra.cs`, `AgentTexts.cs` (câu chào và câu hết hạn dùng đúng chữ chủ dự án dặn).

## 5. Quyết định tự chọn (gộp)

Chủ dự án đã chốt (10/12/2026): **Đăng xuất = xoá đăng nhập máy + mở trang Claude hướng dẫn đăng xuất trình duyệt; giữ Đăng xuất khi hết hạn.** **Chưa chốt:** tài khoản Team / Enterprise và API key vẫn cho dùng như trước (chỉ hiện tên gói hoặc "API (Console)"), không có luật riêng.

1. Không tự chặn Gửi khi đọc được gói Free, chỉ nhắc; Claude Code từ chối thì báo và mở Cài đặt (đọc gói qua giao thức chưa có trong tài liệu, đọc sai thì chặn oan người trả phí). Đổi lại bằng một điều kiện ở `CanSend`.
2. Thêm giao diện mới (`IAccountSetupService`, `IUsageWarningSink`) thay vì sửa giao diện cũ, để không hỏng test và ảnh giao diện.
3. Kiểm chữ ký bằng `Get-AuthenticodeSignature` của PowerShell thay vì P/Invoke; chỉ kiểm bản add-in tự cài, không kiểm bản khách tự cài. Phân tích chủ thể chứng thư tự viết, không thêm thư viện.
4. Thang `utilization` của hạn mức tài liệu không rõ: 0 đến 1 coi là tỉ lệ, lớn hơn 1 coi là phần trăm. Sai thang thì số % hiện sai, dòng nhắc vẫn đúng; có thể bỏ con số.
5. Đầu ra của đăng nhập ẩn đọc bỏ, không giữ, không ghi nhật ký. Sau đăng nhập xong, tắt tiến trình đăng nhập còn chạy.
6. Danh sách model dự phòng cố định (opus, sonnet, haiku, fable) khi chưa hỏi được Claude Code; câu giải thích sửa ở `ClaudeModelCatalog.Describe`.
7. Dùng lại ô "Bản mới nhất" của Sheet cho số bản mới, không thêm ô thứ ba. Nhớ liên hệ riêng ngoài phong bì đã ký (chỉ để hiện, làm sạch lại khi đọc, sửa file không mở khoá được gì).
8. Nút "Cài đặt" bằng chữ, chưa có biểu tượng bánh răng; dòng chọn dùng nút bật / tắt của theme, không dùng RadioButton của Windows.
9. Lời chào nhớ "đã đóng / đã chat" theo file trong phiên Revit, không ghi đĩa. Danh sách model hỏi khi mở bảng lần đầu, chạy nền.
10. Huỷ lệnh = rollback nguyên lệnh (không giữ phần đã làm), báo tiến độ trước rồi mới kiểm cờ huỷ; cờ huỷ không để dành (lệnh bị Dừng khi còn xếp hàng chờ Revit vẫn chạy khi tới lượt, hành vi cũ). 17 lệnh có vòng lặp theo phần tử báo tiến độ; lệnh dời, sao chép, xoay, lật, xoá, đổi loại hàng loạt và lệnh xuất file chưa.
11. Gói báo lỗi bỏ hẳn tham số và chi tiết lệnh (không chỉ che), vì tên khách hàng viết giữa chữ thường không che được. Đổi lại ở `SupportBundleLogFilter`.
12. File .xlsx xuất ra dùng giờ ghi cố định (như file Word), nên cùng nội dung cho cùng byte.
13. Sửa gốc hai test MCP chập chờn bằng cách tách khỏi hạn nhận quá ngắn (mục 7), không bỏ, không tắt, không nới điều được kiểm.

## 6. Thử tay (chi tiết `docs/checklist-cai-dat.md`, bản build `HUONG-DAN-THU-CAI-DAT.md`)

Các mục quan trọng (phần A đến I của checklist):
- **A. Máy chưa có Claude Code** (đổi tên tạm thư mục `claude`): bấm Đăng nhập, phải thấy tự cài rồi tự đăng nhập; lỗi thì có lệnh để chép.
- **B. Tài khoản Free, Pro / Max, đăng xuất rồi đổi tài khoản:** Free thấy dòng báo "gói không dùng được"; đăng xuất xong mở trang Claude và đăng nhập lại bằng tài khoản khác được.
- **C. Model và mức suy nghĩ:** chọn, gửi "xin chào", bảng nhớ lựa chọn; model không có trong gói thì báo rõ.
- **D. Lời chào ở file mới;** **E. Hết thời hạn dùng** (cần Sheet đã điền hai ô liên hệ): thẻ báo, lượt mới bị chặn, Đăng xuất vẫn bấm được.
- **F. Công tắc lịch sử, sáng / tối.**
- **G. Kiểm tra hệ thống và gói báo lỗi:** sáu mục, hộp lưu file, mở .zip kiểm bốn file và không có tên dự án, tên khách.
- **H. Nhắc hạn mức;** **I. Tiến độ và nút Dừng:** chạy lệnh lớn (từ 10 phần tử), bấm Dừng, kiểm mô hình trở về như trước lệnh đó.

## 7. Chưa kiểm được

- Windows và Revit thật: toàn bộ giao diện (bố cục bảng Cài đặt, Popup, chữ không bị cắt ở 240 px, màu mục Lỗi ở giao diện tối). Ảnh CI chụp có artifact `AIchatREVIT-ui-<commit>` (cảnh `13` đến `17`), chưa ai xem.
- Đăng nhập ẩn có thật sự tự mở trình duyệt khi không có cửa sổ hay không; khung hỏi gói tài khoản và danh sách model (khung `initialize` không có trong tài liệu, dùng cách SDK làm); thang phần trăm hạn mức; link đăng xuất trực tiếp (không có, chỉ mở trang chủ claude.ai).
- Chữ ký thật của `claude.exe` ("Anthropic, PBC" do `Get-AuthenticodeSignature` trả); cài ngầm bằng PowerShell thật; hộp lưu file; tạo .zip trên .NET Framework 4.8 và mở bằng Explorer.
- Bấm Dừng một lệnh thật trên Revit (rollback `Transaction` thật, thời gian dừng với lệnh lớn).
- Apps Script và Sheet thật (mã máy chủ mới chỉ thử bằng bản giả của dịch vụ Google).
- Test net48 và net8.0 chạy thật chỉ ở CI; trên máy cloud chỉ biên dịch.

## 8. Lỗi còn lại

Không còn lỗi mức cao. Mức thấp: lệnh bị Dừng khi còn xếp hàng vẫn chạy khi tới lượt (hành vi cũ). Thông tin hai test chập chờn ở mục 9.

## 9. Test chập chờn đã xử lý ở bước khép

Hai test MCP qua HTTP thật đỏ ở lượt CI đầu của bước test (`rvt/ux-test`, run `48534355392`), xanh khi chạy lại. Đọc log lượt đỏ:

- `McpServerTests.InvalidUtf8Body_Is400` nhận 0 thay vì 400 sau 2 giây. Gốc: server dùng chung của lớp test đặt hạn nhận 2 giây (để thử SlowClient). Máy CI Windows bận nên server chưa kịp đọc yêu cầu trong 2 giây, tự cắt kết nối, máy khách thấy 0. Sửa: test dựng server riêng với hạn nhận mặc định (15 giây); điều kiện kiểm (thân không phải UTF-8 thì 400) giữ nguyên.
- `McpServerHardeningTests.IdleConnections_AreCut_AndTheServerRecovers` nhận 200 thay vì 503 sau 7 giây. Gốc: hạn nhận 3 giây tính từ lúc nối; test chạy chậm quá 3 giây, hai kết nối im lặng bị cắt hợp lệ giữa lần dò thấy 503 và lần kiểm kế tiếp. Sửa: hạn nhận 8 giây, cửa sổ dò 6 giây; vẫn kiểm đủ việc cắt kết nối im lặng sau hạn và server phục vụ lại.

Cả hai sửa ở phía test (điều kiện hạn thử), không đổi mã máy chủ MCP, không bỏ hay tắt test. Lượt CI mới: cả hai xanh ở ba nền.

## 10. Rà cuối đợt và kết quả test

- Rà: `ProjectNameTests` đạt; 9 commit của đợt (`origin/rvt/m-test-tong..HEAD`) mỗi cái đúng một dòng cuối `Co-Authored-By: Claude <noreply@anthropic.com>`, không `Claude-Session`; không số điện thoại, email, key thật trong repo (chỉ giá trị giả như `0900000000`, `example.invalid`); tên model chỉ còn trong `CLAUDE.md` (quy tắc), tài liệu bàn giao và danh sách model trong tính năng chọn model của khách (`AccountPlan.cs`, `docs/checklist-cai-dat.md`).
- Cập nhật `README.md` (đoạn đợt UX), `docs/tong-quan.md` (dòng đợt UX), `CLAUDE.md` mục Build và test (bước 1a, 1b, test, khép).
- Máy cloud (SDK 10.0.405): `dotnet test` **3154 / 3154 đạt**; `-p:AllTestFrameworks=true` build ba nền đạt (6 cảnh báo xUnit1031 / xUnit2029 có từ trước, không phải của đợt này); Addin bốn đời (2024 đến 2027) 0 cảnh báo 0 lỗi; `UiSnapshot` ba nền 0 cảnh báo 0 lỗi; Node **146 / 146**.
- Kết quả của từng bước trước (xem file bàn giao riêng): 1a Node 146, test 2831; 1b test 2971 và CI xanh sau chạy lại; bước giao diện test 3039, CI `48525093902` xanh; bước tiến độ test 3076, CI `48529630585` xanh sau chạy lại (một test .xlsx chập chờn, đã sửa gốc ở bước test); bước test: 3154, CI `48534355392` xanh sau chạy lại (hai test MCP chập chờn, sửa ở bước khép này).

## 11. CI của nhánh cuối và bộ cài

- Lần chạy CI `48538576317` trên commit mã cuối `dca255b` (nhánh `rvt/ux-khep`): **thành công** ngay lượt đầu, không phải sửa theo CI, không chạy lại. Một job "Build và test (Windows)", mọi bước xanh: test máy chủ Node; build bốn đời Revit, chạy test (3154 mỗi nền cho net48, net8.0, net10.0), đóng gói bộ cài; thử mở cổng 127.0.0.1 bằng tài khoản thường; **thử cài, cài đè, gỡ, cài lại bộ cài** (`test-installer.ps1`, kể cả tài khoản thường); `installer/check-package.ps1` ("none forbidden", 747 file theo dõi); thử tạo PDF của Skill vẽ; chụp ảnh giao diện; thử bước ký bằng chứng thư tự ký (sinh lúc chạy).
- Hai test MCP vừa sửa đạt ở cả ba nền (`InvalidUtf8Body_Is400` 3 đến 6 ms, `IdleConnections_AreCut_AndTheServerRecovers` 8 giây).
- Artifact (kiểm tồn tại, không tải về): bộ cài **`AIchatREVIT-Setup-dca255b5ced2d3791c07f3c258e52ae9997af912`** (2,3 MB, chứa `AIchatREVIT-Setup-<phiên bản>.exe`, chưa ký số vì chưa có chứng thư); `AIchatREVIT-addin-dca255b…` (8,7 MB); `AIchatREVIT-pdf-probe-dca255b…` (0,6 MB); `AIchatREVIT-ui-dca255b…` (4,0 MB, ảnh giao diện).
- Commit sau chỉ sửa tài liệu (file này) nên CI không chạy lại theo cấu hình (`paths-ignore: docs/**, **/*.md`); CI áp dụng cho commit mã cuối là `48538576317`.
- Không tạo release, tag, PR, không đụng `main`.
