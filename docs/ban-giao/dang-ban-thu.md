# Bàn giao nháp: tự đăng bản dùng thử (Pre-release), phần 1

Nhánh `rvt/dang-ban-thu`, tách từ `rvt/ten-tro-ly-test` (69168e8), đã gộp `rvt/quy-tac-lam-viec` (9763f21).
Trạng thái: **nháp, chưa có workflow. Bước đăng Release chưa chạy thật.** Chưa đẩy gì lên repo build, chưa tạo thẻ hay Release.

## Đã làm

- `build/dang-ban-thu.js`: logic thuần, không gọi mạng, không thư viện ngoài (Node, CommonJS). Đọc số phiên bản từ
  `Directory.Build.props` (kiểm đúng dạng `YY.M.N`), quyết định đăng hay bỏ qua theo danh sách thẻ / Release đã có (nhận
  kiểu `v26.12.3`, `refs/tags/...`, đầu ra `git ls-remote`), soạn tên "AIchatREVIT <số> (bản thử)", thẻ `v<số>`, tên file,
  link tải, mô tả (link, dung lượng dạng `13,4 MB`, SHA-256). Chạy dòng lệnh được, ghi `GITHUB_OUTPUT`, mã thoát 2 khi đầu vào sai.
- `build/test/dang-ban-thu.test.js`: 11 test (`node --test "build/test/*.test.js"`), chạy được trên Linux.
  Chưa nối vào CI (xem điểm 1: nối cần sửa workflow, phần này không được sửa).
- `docs/huong-dan-dang-ban-thu.md`: hướng dẫn chủ dự án (bản nháp, chỗ phụ thuộc điểm chưa chốt ghi "[chờ chốt]").

## Điều đã đọc ở `ci.yml` (cơ sở cho các điểm bên dưới)

- Một job `build` ("Build và test (Windows)"), `runs-on: ${{ vars.CI_RUNNER || 'windows-latest' }}`, timeout 60 phút,
  `permissions: contents: read` toàn file, `concurrency` huỷ lần cũ cùng nhánh.
- Tự chạy khi push `rvt/**-test` và `rvt/lv1-gop*` (bỏ qua lần chỉ sửa `docs/**`, `*.md`); có `workflow_dispatch` (input `full`).
  Nhánh `ban-thu` hiện **không** nằm trong danh sách, nên CI hiện không chạy ở đó.
- Bản thử nằm ở `out/installer-thu/AIchatREVIT-Setup-<số>-thu.exe`
  (build.ps1 dòng 273-292), đã được lưu thành artifact `AIchatREVIT-SetupThu-<sha>` (14 ngày).
- `build/ci-scope.ps1` quyết định phạm vi: nhánh `rvt/*-gop*` hoặc `full=true` chạy đủ bước nặng; nhánh khác (như `ban-thu`) không
  khớp mẫu nào nên chỉ chạy mức thường, còn "không đoán được thì chạy hết". Mọi file dưới `build/` thuộc vùng "installer" (bước nặng).
  Thêm file `build/dang-ban-thu.js` làm lần chạy chạm vùng này.
- Test Node hiện chỉ có lệnh `node --test "server/apps-script/test/*.test.js"`; chưa có chỗ cho test ngoài thư mục đó.
- Chưa kiểm repo build có nhánh mặc định là gì (chưa đọc GitHub).

## Kiểm đã chạy

Xem mục "Kết quả kiểm" cuối file (điền sau khi chạy).

## ĐIỂM CẦN CHỦ DỰ ÁN CHỐT

**1. Workflow riêng hay sửa `ci.yml`, và job đăng có chạy lại build / test không.**
- (a) File mới `.github/workflows/dang-ban-thu.yml`, chạy khi push `ban-thu`, tự build + test lại rồi đăng. Hệ quả: `ci.yml` giữ
  nguyên, nhưng build + test chạy hai chỗ nếu nhánh đã chạy CI trước; mất khoảng thời gian một lần CI nữa. Dễ hiểu, rủi ro thấp.
- (b) Sửa `ci.yml`: thêm `ban-thu` vào danh sách nhánh, thêm bước đăng ở cuối job `build`, chỉ chạy khi nhánh là `ban-thu` và mọi bước
  trước đã xanh. Hệ quả: một chỗ build / test duy nhất, không chạy trùng; nhưng `ci.yml` đã dài (hơn 400 dòng) và quyền ghi phải
  xin cho cả job, hoặc tách job thứ hai.
- (c) Workflow riêng nhưng không build lại: chạy khi `ci.yml` xong (`workflow_run`) rồi tải artifact về đăng. Hệ quả: không chạy trùng,
  nhưng artifact chỉ giữ 14 ngày, `workflow_run` chỉ chạy được khi file nằm trên nhánh mặc định, khó hiểu hơn.
- Đề xuất: (b) với **hai job**: job `build` như cũ (quyền đọc), job `dang-ban-thu` phụ thuộc `build`, chỉ ở `ban-thu`, quyền ghi riêng,
  dùng artifact của chính lần chạy đó. Lý do: không chạy trùng, "test đỏ thì không đăng" thành điều kiện tự nhiên, quyền ghi chỉ ở
  job đăng. Nếu chủ dự án muốn `ci.yml` không bị đụng thì chọn (a).
- Kèm theo: nếu có sửa `ci.yml` thì thêm dòng chạy test của `build/test` vào bước Node hiện có.

**2. Cách tạo nhánh `ban-thu` và cách "gộp".**
- Tạo lần đầu: (a) chủ dự án tạo trên web từ nhánh có bản cần đăng (làm được bằng điện thoại, thấy rõ); (b) luồng chính đẩy nhánh lên repo
  build. Đề xuất (a): đúng lời dặn "chỉ chủ dự án bấm", luồng chính không đẩy vào `ban-thu`.
  Lưu ý: tạo nhánh bằng cách đẩy cũng là một lần push vào `ban-thu` và có thể kích đăng ngay; (a) cũng vậy nếu workflow bắt "push".
  Cách tránh: workflow chỉ đăng khi commit mới có thay đổi so với lần trước, hoặc tạo `ban-thu` từ commit đã có bản đăng tương đương, hoặc
  chốt rằng lần tạo đầu cũng đăng bản 26.12.3 (đây có thể chính là mong muốn).
- "Gộp": (a) Pull request rồi bấm Merge (có trang xem trước thay đổi, có thể thêm quy tắc bảo vệ nhánh); (b) chủ dự án đổi nhánh / đẩy
  thẳng (khó trên điện thoại). Đề xuất (a). Kiểu gộp: Merge commit hay Squash chưa chốt; đề xuất Merge commit (giữ lịch sử, số thẻ không đổi).
- Repo build chưa rõ có `main` hay không: nếu repo chưa có nhánh mặc định, PR cần có base là `ban-thu` đã tồn tại, nên bước tạo nhánh phải
  làm trước, và nhánh mặc định của repo (Settings > Branches) nên đặt là nhánh nào cho workflow (file workflow phải có trên nhánh mặc định
  để chạy tay được). Cần chủ dự án cho biết repo build hiện có những nhánh nào.
- Ai gộp được: nên bật quy tắc bảo vệ `ban-thu` (chỉ chủ dự án gộp); repo công khai nên không cho người ngoài tạo PR gộp vào đó.

**3. Cách kiểm thẻ đã có và cách đăng, không dùng API Release ghi lung tung.**
- Kiểm: (a) `git ls-remote --tags origin "v<số>"` (không cần API, đã có sẵn Git trên máy chạy); (b) `gh release view v<số>` (cần `GH_TOKEN`
  = GITHUB_TOKEN, đọc được cả Release nháp); (c) action bên thứ ba. Đề xuất: kiểm cả hai (a) và (b), coi là "đã có" nếu một trong hai thấy
  (thẻ có mà Release không có vẫn bỏ qua, tránh ghi đè thẻ). Không dùng (c).
- Đăng: (a) `gh release create v<số> <file> --prerelease --title ... --notes-file ... --target <sha>` bằng GITHUB_TOKEN của lần chạy
  (`gh` có sẵn trên máy GitHub; trên `CI_RUNNER` riêng phải có `gh`); (b) action bên thứ ba (ví dụ softprops/action-gh-release, ghim đúng
  commit). Hệ quả (b): thêm mã bên ngoài chạy với quyền ghi vào repo công khai; mỗi lần cập nhật phải kiểm lại. Đề xuất (a): không phụ thuộc
  bên thứ ba, ít bề mặt tấn công. Lưu ý lời dặn "không gọi API Release" là dành cho agent này; chính workflow khi chủ dự án bấm Merge là
  nơi tạo Release, nên cần chủ dự án xác nhận hiểu như vậy.
- Số thẻ tạo từ `--target` là commit đã build và test, không phải đầu nhánh lúc đăng, để thẻ khớp mã đã kiểm.
- Chống đua: hai lần gộp liên tiếp nên dùng `concurrency` riêng cho job đăng (không huỷ giữa chừng), để không đăng nửa vời.

**4. "Test đỏ thì không đăng" khi chạy trên `CI_RUNNER` riêng hay máy GitHub.**
- Điều kiện kỹ thuật: job đăng `needs: build` và chỉ chạy khi `success()`. Việc này đúng ở cả hai loại máy.
- Vấn đề: trên máy riêng, bước thử cài thật bị bỏ qua nếu `CI_ALLOW_INSTALL_TESTS` không phải `true` (ghi cảnh báo, không đỏ), và bước nặng
  chỉ chạy ở lần "chốt". Nghĩa là "xanh" có thể thiếu phần thử cài thật. Phương án: (a) chấp nhận (chạy đủ test .NET + Node, thiếu thử cài);
  (b) với `ban-thu` ép chạy đủ bước nặng (thêm `ban-thu` vào danh sách nhánh "chốt" của `ci-scope.ps1`; chậm hơn, và trên máy riêng cần
  `CI_ALLOW_INSTALL_TESTS=true`); (c) ép chạy trên máy GitHub (`windows-latest`) cho `ban-thu`. Đề xuất (b): bản đăng ra cho khách nên qua
  đúng lần chốt; nếu máy riêng chưa sẵn sàng thì (c).
- Máy riêng tắt hoặc chưa sẵn sàng: lần chạy kẹt hàng chờ, không đăng. Cần chủ dự án biết để không tưởng là lỗi.
- Quyền ghi và token: trên máy riêng, đăng Release dùng GITHUB_TOKEN của lần chạy; cần kiểm repo công khai không cho PR từ fork chạy trên
  máy riêng (nguy cơ chạy mã lạ). Đề xuất: giữ nhánh `ban-thu` chỉ kích bởi push, không bởi PR từ fork.

**5. (Thêm) Mã bên trong lần chạy tin được đến đâu: quyền và mọi thứ ghi.**
- `contents: write` chỉ ở job đăng, các job khác `contents: read`; không secret nào khác. Đề xuất đặt `permissions` rõ ràng cho từng job
  (không dựa vào mặc định của repo). Xem hướng dẫn mục Settings.

**6. (Thêm) Số phiên bản đã đăng mà sửa mã.**
- Nếu chủ dự án gộp bản có mã mới nhưng quên nâng số: workflow bỏ qua, không đăng; bản mới không ra. Phương án: (a) chỉ bỏ qua và ghi dòng log
  (đúng lời dặn); (b) làm lần chạy đỏ có chữ cảnh báo để dễ thấy (nhưng chủ dự án dặn "CI vẫn xanh"); (c) thêm chú thích nổi bật vào phần
  tóm tắt (step summary) của lần chạy. Đề xuất (c): giữ xanh, nhưng khó bỏ sót.

**7. (Thêm) Mô tả Release có đưa SHA-256 của file thật.**
- SHA-256 tính trên file đã build trong chính lần chạy; link tải chỉ đúng sau khi file được đính vào Release. Đề xuất: đăng Release ở trạng
  thái nháp trước, đính file, kiểm tên và dung lượng khớp, rồi mới bỏ nháp (tránh người tải thấy bản thiếu file). Nếu không muốn bước phụ, đăng thẳng.

**8. (Thêm) Tên artifact hiện có và file đăng.**
- CI đã lưu bản thử thành artifact (14 ngày); file đăng lên Release là cùng file đó, không build thêm lần nữa. Chủ dự án xác nhận chỉ đăng đúng file
  `out/installer-thu/AIchatREVIT-Setup-<số>-thu.exe` (không đăng bản có quản lý thiết bị, không đăng kèm `out/` khác).

**9. (Thêm) Repo build công khai: ai cũng tải được.**
- Bản thử chưa ký số (nếu chưa có chứng thư): Windows hiện cảnh báo "nhà phát hành không xác định". Nên ghi chú vào mô tả hoặc hướng dẫn cài.
  Việc hỏi Anthropic và người hiểu luật trước khi phát hành rộng vẫn là việc chủ dự án còn chờ; repo công khai đã được chốt là chủ ý (15/12/2026).

## Kết quả kiểm (15/12/2026, máy cloud Linux)

- `node --test "build/test/*.test.js"`: 11 / 11 đạt.
- `node --test "server/apps-script/test/*.test.js"`: 164 / 164 đạt.
- `dotnet test tests/AIchatREVIT.Tests -c Release` (net10.0): 4238 / 4238 đạt, không test nào bị tắt hay xoá.
- `dotnet build src/AIchatREVIT.Addin -c Release -p:RevitVersion=2027`: 0 lỗi, 0 cảnh báo.
- Chưa chạy: CI, workflow, bước đăng Release (chưa tồn tại), ba nền net48 / net8 trên Windows.
