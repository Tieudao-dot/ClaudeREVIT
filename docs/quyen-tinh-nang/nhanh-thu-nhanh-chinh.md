# Kế hoạch: nhánh thử và nhánh chính (soạn 26/12/2026, chỉ đọc mã, chưa sửa gì)

## Kết luận

1. **Làm được mà hai nhánh không lệch mã nguồn.** Link máy chủ và khoá công khai không ghi vào file nào; chúng được đưa vào lúc máy build (CI) đóng gói, và chỉ khi build nhánh `main`.
2. **Hiện chưa có nhánh `main`.** Kho `Tieudao-dot/ClaudeREVIT` chỉ có các nhánh `rvt/…`; nhánh mặc định là `rvt/quy-tac-lam-viec`. `main` sẽ được tạo ở lần đầu cậu nói "phát hành".
3. **Báo bản mới bằng cách đang có đã sẵn mã**, nhưng chỉ chạy khi máy chủ (Sheet, web app) đang hoạt động và add-in đã nối. Hiện chưa bản nào nối.
4. **Kho đang công khai nên "bản thử chỉ mình tớ dùng" không được bảo đảm.** Ai cũng đọc được mã để tự build bản không cần duyệt, và nhiều khả năng tải được file cài CI đã lưu (mục 2).

Đã chốt (26/12/2026): bản thử build từ nhánh thử, không nối máy chủ, chỉ cậu cài để test. Bản chính thức cho khách chỉ build từ `main`, nối Apps Script, máy khách phải được duyệt trên Sheet. Chỉ gộp vào `main` khi cậu nói "phát hành" cho từng bản. Báo bản mới theo cách đang có: cậu gõ số bản vào Sheet, máy đã duyệt thấy thẻ "Có phiên bản X".

## 1. Một mã nguồn, hai loại bản

### Hiện trạng (đã đọc mã)

| Chỗ | Đang làm gì |
| --- | --- |
| `src/AIchatREVIT.Device/DeviceServerSettings.cs` dòng 29, 32, 35 | Link, khoá công khai, tên kho phát hành: cả ba để trống |
| `build.ps1` dòng 370–389 | Bản `-thu` và bản đầy đủ đóng gói **cùng một bộ file add-in**; chỉ khác ở bộ cài (`/DNoDevice=1`: không có trang "Tôi đồng ý", không báo đã gỡ) |
| `build.ps1` dòng 373–376 | Có cờ `-TrialInstaller` mà link hoặc khoá đã điền thì **dừng, báo lỗi** |
| `.github/workflows/ci.yml`, hai bước build có đóng bộ cài | **Luôn** truyền `-TrialInstaller` |

Hệ quả: làm theo hướng dẫn hiện nay (điền link vào file rồi đẩy lên) thì các bước CI đó sẽ đỏ.

"Bản đầy đủ" mà CI đang ra ở các nhánh `rvt/…` cũng **chưa nối máy chủ**, dù bộ cài có trang "Tôi đồng ý". Theo chốt trên, nó không phải bản cho khách.

### Ba cách

| Cách | Làm thế nào | Đánh giá |
| --- | --- | --- |
| A. Sửa file trên `main` | Điền thẳng vào `DeviceServerSettings.cs` chỉ ở `main` | Hai nhánh lệch nhau, gộp dễ mất hoặc lọt giá trị; link công khai. Không nên |
| B. Công tắc build | Giá trị nằm sẵn trong mã, cờ build quyết nối hay không | Không lệch, nhưng link vẫn công khai trong mã |
| **C. Đưa giá trị vào lúc build (đề xuất)** | Mã giữ ba ô trống. CI đặt biến môi trường khi build `main`; bước build ghi giá trị vào file add-in | Không lệch, không có link trong mã, nhánh thử không nối nhầm |

Phác thảo cách C (**chưa build thử**):

- `AIchatREVIT.Device.csproj`: có biến `AICHAT_WEBAPP_URL`, `AICHAT_PUBLIC_KEY` thì ghi thành "nhãn kèm trong DLL" (AssemblyMetadata).
- `DeviceServerConfig.Default`: có nhãn thì dùng, không thì dùng ô trống như cũ.
- `build.ps1`: (a) có `-TrialInstaller` mà biến đã đặt thì dừng; (b) thêm cờ cho `main`: thiếu biến thì dừng, để không ra bản chính thức "quên nối"; (c) kiểm DLL đã build và chỉ in dấu vân tay khoá.
- Mỗi lần CI ra **một** loại: `rvt/…` ra bản `-thu`; `main` ra bản chính thức.
- `main` luôn là bản chụp nguyên trạng một commit `rvt/…` đã test và cậu đã duyệt (một commit gộp gọn), không sửa trực tiếp trên `main`.

## 2. Kho công khai: cất link và khoá ở đâu

Hướng dẫn của cậu (`docs/quan-ly-thiet-bi/huong-dan-chu-du-an.md`, mục 7) ghi: "Link này không phải bí mật tuyệt đối (nằm trong add-in) nhưng đừng đăng công khai. Người lạ gọi vào link cũng không làm được gì ngoài thêm dòng "Chờ duyệt" (tối đa 30 máy mới mỗi giờ); máy chủ không bao giờ tự cho máy dùng." Mục 8 cùng file lại bảo ghi link vào mã rồi đẩy lên; với kho công khai làm vậy là **đăng công khai link**, nên mục 8 phải viết lại.

| Phương án | Ai thấy link | Ghi chú |
| --- | --- | --- |
| Ghi trong mã | Cả thế giới, còn mãi trong lịch sử git | Trái lời dặn trên |
| GitHub Actions **Variables** | Không có trong mã, nhưng **log CI có thể in giá trị** (chưa kiểm), mà log kho công khai người khác xem được | Không nên cho link |
| **GitHub Actions Secrets (đề xuất)** | Không có trong mã; GitHub che trong log (chưa kiểm) | Cậu tự đặt trong Settings |

Điều phải biết dù chọn cách nào:

- Link **nằm trong DLL**: ai có bộ cài chính thức đều lấy ra được. Secrets chỉ giữ nó khỏi mã và log.
- Khoá công khai không phải bí mật; để cùng Secrets chỉ cho gọn một chỗ. Khoá **riêng** không bao giờ đưa lên GitHub.
- Yêu cầu gộp từ bản sao kho của người lạ (fork) không đọc được Secrets (chưa kiểm). `ci.yml` hiện cũng không chạy cho yêu cầu gộp.
- Chỉ bước build của `main` được nhận giá trị; bước test và chụp ảnh giao diện thì không.
- Secrets phải đặt ở **đúng kho chạy CI cho `main`** (kho gốc hay `truongbk/AIchatREVIT-build`).
- **Phiên cloud không đọc được Secrets và bị chặn đường đặt Variables. Cậu tự làm.** Tớ chỉ đối chiếu được qua dấu vân tay in trong log.

**File CI lưu (artifact) trên kho công khai.** Theo hiểu biết của tớ, ai đăng nhập GitHub cũng tải được, giữ 14 ngày. **Chưa kiểm** (phiên này không mở được `docs.github.com`). Nếu đúng thì:

- bộ cài chính thức (và cả thư mục `out/`) người lạ tải được trước khi cậu gửi khách. Máy họ vẫn ở "Chờ duyệt" cho tới khi cậu duyệt, nhưng họ có link;
- **bản `-thu` không cần duyệt cũng tải được**, trái ý "chỉ cậu cài";
- cách chặn thật: để kho mã và kho build riêng tư (câu 3).

## 3. CI trên `main` và thông báo bản mới

### CI

Trên `main` chưa có gì vì `main` chưa tồn tại. `ci.yml` chỉ tự chạy với `rvt/**-test`, `rvt/lv1-gop*`, `rvt/**-gop*`. Nhánh mặc định hiện tại không có `ci.yml` nên nút "Run workflow" có thể không hiện (chưa kiểm).

| File | Sửa gì |
| --- | --- |
| `ci.yml` | Thêm `main` vào danh sách tự chạy; build `main` nhận hai Secrets và không truyền `-TrialInstaller`; bỏ qua các bước bản `-thu` (thử cài, lưu file, tải và đổi tên ở job `publish`) |
| `ci.yml`, `build/ci-scope.ps1` | `main` luôn chạy đủ (hiện lần đẩy đầu của `main` chỉ build Revit 2024, không có bộ cài) và không bị lần đẩy sau huỷ |
| `build.ps1`, `Device.csproj`, `DeviceServerSettings.cs` | Theo mục 1 |

Test canh sẽ đụng (sửa theo luật mới, không tắt bài nào; đổi điều được kiểm phải có lời cậu):

- `Chat/Undo/LvHtTestTests.TheWorkflowGlobs_…`: đòi đúng ba mẫu nhánh và `main` **không** chạy.
- `CiScopeTests`: chuỗi nhóm chạy/huỷ phải giống từng ký tự; `FullNames_AppearOnlyAfter…` không cho bước nào ở job `publish` có điều kiện; các bài về bước build và phạm vi chạy.
- `InstallerTests.Ci_SignsOnlyWithTheRepoSecret…`: danh sách dòng `secrets.` cố định, thêm Secrets là đỏ.
- `InstallerTests.TrialInstaller_BuildAndCi_…`: đòi các dòng bản `-thu` còn nguyên.
- `Device/DeviceFormatsTests.SettingsInTheRepo_…`, `DeviceOwnerSetupTests`: giữ được nếu ba ô trong mã vẫn trống; viết lại mục 8 của hướng dẫn thì kiểm lại.

Đợt này chạm quản lý thiết bị, bộ cài và CI nên theo **quy trình đầy đủ**, agent khác test.

### Thông báo bản mới (cách đã chốt): có gì, thiếu gì

| Thành phần | Trong mã | Còn thiếu để chạy thật |
| --- | --- | --- |
| Ô "Bản mới nhất" trên Sheet; dòng phiên bản ở lời chào | Có | Sheet và web app đang chạy, mã máy chủ mới nhất đã dán; bản chính thức đã nối |
| Thẻ "Có phiên bản X" (chỉ máy đã duyệt) | Có | Như trên; số bản gõ đúng dạng, vd `26.12.10`, và lớn hơn bản khách đang cài |
| Ô "Phiên bản tối thiểu", "Cập nhật lên bản" theo máy | Có | Như trên |
| `latest.json` (để máy chủ tự điền số bản) | `build.ps1` tạo; `PhienBan.js` đọc mỗi 6 giờ | **Không cần** khi cậu gõ tay. CI cũng chưa lưu riêng file này |
| Nút "Tải về" | Thẻ có hỗ trợ, nhưng `Addin/DeviceHost.cs` dòng 112 truyền `openLink: null` nên **không bao giờ hiện** | Phải viết thêm mã mở trình duyệt, điền `ReleaseRepository`, có nơi đặt file công khai |

Không có nút Tải về thì thẻ chỉ báo có bản mới kèm dòng liên hệ; cậu tự gửi file cài. Đó là thiết kế đang dùng và đủ cho bản đầu.

Nếu sau này muốn tải trực tiếp: file phải nằm ở Release của một kho công khai (ai cũng tải được; chặn người lạ dùng là việc của duyệt máy), đúng thẻ `v<số>`, tên `AIchatREVIT-Setup-<số>.exe`. **Tạo thẻ (tag) và Release luôn phải hỏi cậu.** Quy trình đăng bản thử qua nhánh `ban-thu` vẫn **tạm dừng** (16/12), kế hoạch này không mở lại.

Chưa có chữ ký số: khách cài sẽ gặp cảnh báo của Windows.

## 4. Việc chỉ cậu làm được

1. Kiểm máy chủ: Sheet và web app đã dựng, khoá đã tạo, mã `MayChu.js` mới nhất đã dán và triển khai "Phiên bản mới" (tớ không biết tới đâu rồi).
2. Đặt hai Secrets trong Settings của kho build: `AICHAT_WEBAPP_URL` (link web app), `AICHAT_PUBLIC_KEY` (khoá công khai). Tên là gợi ý.
3. Đổi kho công khai / riêng tư nếu chọn (câu 3).
4. Nói "phát hành" cho từng bản.
5. Thử bản chính thức trên máy Revit thật trước khi gửi khách: gửi yêu cầu, duyệt trên Sheet, đối chiếu dấu vân tay khoá, gỡ cài.
6. Gửi file cài cho khách; gõ "Bản mới nhất" trên Sheet; duyệt máy.
7. Trước khi đưa khách: hỏi Anthropic, hỏi người hiểu luật về dữ liệu cá nhân, xem lại chữ "REVIT" trong tên; quyết chứng thư ký số.

## 5. Câu cần cậu quyết

**Câu 1. Đưa link và khoá vào bản chính thức bằng cách nào?**
- a) Secrets, đưa vào lúc build: không lệch nhánh, không có trong mã; phải sửa vài test canh. **Đề xuất.**
- b) Ghi trong mã: ít việc hơn, link công khai vĩnh viễn.

**Câu 2. Bản chính thức đầu tiên duyệt máy kiểu nào?** Ngày 15/12 cậu nêu hướng mới (nhập key ngay khi chạy bộ cài), chưa làm.
- a) Cách đang có (gửi yêu cầu trong khung chat, cậu duyệt trên Sheet): ra được sớm. **Đề xuất**, hướng mới làm sau.
- b) Chờ làm xong hướng mới: phải khảo sát, hỏi lại, chậm hơn nhiều.

**Câu 3. Kho công khai hay riêng tư?** (15/12 cậu chốt cả hai công khai; hỏi lại vì hệ quả ở mục 2)
- a) Chuyển kho mã và kho build về riêng tư: bản thử thật sự của riêng cậu; kho riêng tư tính phút CI (trước đây CI từng ngừng vì thanh toán; máy CI riêng giảm được). Sau này muốn nút Tải về thì thêm một kho công khai chỉ chứa file cài. **Đề xuất.**
- b) Giữ công khai: không tốn thêm; chấp nhận người lạ đọc mã, tự build bản không cần duyệt, và có thể tải file CI.

**Câu 4. Bản chính thức đầu tiên có cần nút "Tải về"?**
- a) Chưa: chỉ báo có bản mới, cậu tự gửi file. Đúng cách đang có, không thêm việc. **Đề xuất.**
- b) Có: khách bấm là tải; phải viết thêm mã, có kho công khai chứa file và tạo Release mỗi lần.
