# Bàn giao: tự đăng bản dùng thử (Pre-release), phần 1 và phần 2

Nhánh `rvt/dang-ban-thu`. Phần 1 (logic đăng, test, hướng dẫn nháp) tách từ `rvt/ten-tro-ly-test`; phần 2 (workflow, test canh workflow, hướng dẫn, checklist)
làm 16/12/2026 sau khi chủ dự án chốt chi tiết (CLAUDE.md, mục "16/12/2026, chốt chi tiết quy trình đăng bản dùng thử").
Trạng thái: workflow đã viết và qua test tĩnh; **bước đăng Release chưa chạy thật lần nào**. Chưa đẩy gì lên repo build, chưa tạo thẻ, Release hay nhánh `ban-thu`,
chưa chạy CI trên GitHub. Một điểm còn chờ chủ dự án chọn: **điểm (b)**, cách đưa commit mới vào `ban-thu` (mục cuối).

## Đã làm

- `.github/workflows/ci.yml`:
  - `ban-thu` thêm vào nhánh kích (`on.push.branches`); `concurrency` của cả file không huỷ lần chạy ở `ban-thu` (`cancel-in-progress` theo biểu thức), các nhánh khác vẫn huỷ như cũ.
  - `permissions` ghi rõ từng job: cả file và job `build` là `contents: read`; **chỉ** job `dang-ban-thu` có `contents: write`. Hướng dẫn ghi Settings > Workflow permissions để "Read".
  - Job `build` thêm: id cho các bước (`scope`, `node-server`, `node-build`, `build`, `loopback`, `install-full`, `install-trial`, `upload-thu`, `pdf`, `ui`, `signtest`);
    bước Node mới chạy `node --test "build/test/*.test.js"`; bước cuối **"Chốt - đủ bước để đăng bản thử?"** (chỉ ở `ban-thu`) tính cờ `ready` và xuất thành output của job.
  - Job `dang-ban-thu` (`ubuntu-latest`, `needs: build`, `if` đòi đúng repo `truongbk/AIchatREVIT-build`, đúng nhánh `ban-thu`, build `success`, `ready == 'true'`),
    `concurrency: dang-ban-thu` không huỷ giữa chừng. Chỉ dùng `gh`, `git`, `node`, `jq` có sẵn trên máy GitHub, token là `github.token` của chính lần chạy;
    chỉ hai action của GitHub là `actions/checkout@v4` và `actions/download-artifact@v4`; không secret nào.
- `build/ci-scope.ps1`: nhánh `ban-thu` (đúng tên, phân biệt hoa thường) là "lần chốt": cả bốn vùng `dotnet`, `installer`, `ui`, `pdf` luôn bật.
- `build/dang-ban-thu.js`: thêm `url`, `size`, `sha256` vào đầu ra; mô tả Release có câu báo trước "chưa ký số, Windows cảnh báo nhà phát hành không xác định" (`UNSIGNED_WARNING`).
  Vẫn chỉ nhận đúng `AIchatREVIT-Setup-<số>-thu.exe` khớp số phiên bản trong `Directory.Build.props`.
- Test: `tests/AIchatREVIT.Tests/CiPublishTests.cs` (14 test canh workflow, ci-scope, hướng dẫn, checklist); thêm 1 test ci-scope chạy thật (cần PowerShell) trong `CiScopeTests.cs`;
  thêm 3 test Node (tổng 14).
- Tài liệu: `docs/huong-dan-dang-ban-thu.md` (viết lại, không còn "[chờ chốt]" trừ điểm (b)), `docs/checklist-dang-ban-thu.md` (nối vào `build.ps1`, thành `out/HUONG-DAN-THU-DANG-BAN-THU.md`).

## Cách chạy (tóm tắt)

1. Commit vào `ban-thu` kích CI. `ci-scope` bật mọi bước nặng. Job `build` chạy toàn bộ rồi bước "Chốt" ghi bảng kết quả vào trang tóm tắt và đặt `ready`.
2. **Bắt buộc phải `success` (không được bỏ qua):** chọn phạm vi, test Node máy chủ, test Node script đăng, build + toàn bộ test + đóng gói (`build.ps1 -RequireInstaller -TrialInstaller`),
   thử cài bộ cài đầy đủ, thử cài bản thử, thử bước ký, lưu file cài thử; bốn vùng của ci-scope phải bật.
   **Phải đã chạy (đỏ chỉ cảnh báo, không chặn):** thử cổng 127.0.0.1, thử PDF, chụp ảnh giao diện: ba bước này vốn là `continue-on-error` từ trước.
   Máy riêng chưa `CI_ALLOW_INSTALL_TESTS=true`: bước thử cài bị bỏ qua nên `ready=false`; lý do in ở trang tóm tắt và một `::warning`.
3. Job đăng: kiểm lại cờ; tải artifact `AIchatREVIT-SetupThu-<sha>` (đúng một file, đúng tên `-thu.exe`); lập danh sách thẻ đã có bằng `git ls-remote --tags` cộng `gh release view`
   (một trong hai thấy là "đã có"); `node build/dang-ban-thu.js` quyết định và soạn mô tả.
   - Đã có: bước "Số này đã đăng, không đăng lại" ghi `::warning` và mục lớn ở trang tóm tắt; job vẫn xanh; không đăng, không ghi đè.
   - Chưa có: `gh release create --draft --prerelease --target $GITHUB_SHA` (nháp, chưa file) > `gh release upload` (không `--clobber`) > kiểm đúng 1 file, đúng tên, đúng dung lượng,
     trạng thái `uploaded`, còn là nháp và Pre-release > `gh release edit --draft=false --prerelease --latest=false` > kiểm lại, kiểm thẻ trỏ đúng commit, thử link tải (cảnh báo nếu không 200).
   - Lỗi sau khi đã tạo nháp: bước dọn xoá bản nháp nếu còn là nháp (không đụng bản đã công bố); xoá không được thì ghi cách xoá tay. Lần đăng sau cũng tự xoá nháp sót (nháp có thẻ chưa tồn tại).
4. Trang tóm tắt luôn nói đã đăng, đã bỏ qua vì số cũ, hay không đăng vì lý do gì.

## Quyết định tự chọn (chủ dự án xem lại)

- Ba bước `continue-on-error` (thử cổng, thử PDF, chụp ảnh) chỉ cần "đã chạy", đỏ thì cảnh báo mà vẫn cho đăng. Lý do: nếu đòi `success`, một máy CI không có máy in PDF sẽ chặn đăng mãi. Đổi sang đòi `success` là chuyển vài dòng
  từ danh sách `$mustRun` sang `$mustPass` trong bước "Chốt". Đề xuất giữ.
- Job đăng chạy `ubuntu-latest` kể cả khi build chạy máy riêng (đã đủ gh, git, node, jq). Không thấy lý do phải chạy máy khác.
- Test cũ đổi có lý do (không bỏ, không tắt test nào): `LvHtTestTests.TheWorkflowGlobs_...` (thêm `ban-thu` vào danh sách nhánh), `CiScopeTests.NewerPush_...` (biểu thức huỷ), `InstallerTests` và
  `BuildLayoutTests` (cấm `gh release`, `release:`, `tags:` nay chỉ áp cho phần ngoài job `dang-ban-thu`).
- Trong ci.yml tránh các chữ mà test cũ cấm hay đếm: `pull_request`, `secrets.` (ngoài hai secret ký số), `tags:`, `release:` ngoài job đăng.

## Điều chưa kiểm được / rủi ro

- **Bước đăng Release chưa chạy thật.** Chưa thử trên GitHub: `gh release view` có thấy bản nháp theo thẻ hay không, `gh release upload` lên bản nháp, `gh release edit --latest=false`,
  mã trả về `release not found`, quyền `contents: write` ở cấp job khi Settings để "Read". Nếu một chỗ sai, job đăng đỏ trước bước công bố hoặc dừng ở bản nháp, không công bố nửa chừng.
- `ci-scope.ps1` không chạy được trên máy cloud (không có PowerShell): chỉ kiểm bằng test chữ; test chạy thật (`Scope_BanThu_...`) bỏ qua ở đây, chạy được trên CI Windows.
- Lần tạo nhánh `ban-thu` mới có kích CI không (bộ lọc `paths-ignore` của GitHub với nhánh mới): chưa chắc; hướng dẫn có cách dự phòng (Run workflow, chọn nhánh `ban-thu`).
  `ban-thu` đưa vào commit chỉ sửa tài liệu thì không kích (như mọi nhánh khác); bản mới luôn đổi `Directory.Build.props` nên kích.
- Xoá thẻ trên web (điện thoại): chưa thử, hướng dẫn ghi "chưa thử".
- Windows cảnh báo chưa ký số: có trong mô tả Release và hướng dẫn; ký số chưa làm.

## Kết quả kiểm (16/12/2026, máy cloud Linux)

- `dotnet test tests/AIchatREVIT.Tests -c Release` (net10.0): 4253 / 4253 đạt (trước đó 4238). Không test nào bị xoá hay tắt.
- Build bốn đời (`RevitVersion` 2024, 2025, 2026, 2027): 0 lỗi, 0 cảnh báo.
- Build test `-p:AllTestFrameworks=true`: 42 cảnh báo không trùng, bằng trước đó (42).
- `node --test "server/apps-script/test/*.test.js"`: 164 / 164. `node --test "build/test/*.test.js"`: 14 / 14.
- YAML của `ci.yml` đọc được bằng PyYAML (2 job: `build`, `dang-ban-thu`). Cấy lỗi thử: đặt `contents: write` vào job build thì `CiPublishTests` đỏ.
- Chưa chạy: CI, workflow, bước đăng Release, net48 / net8 trên Windows, `ci-scope.ps1`.

## Điểm (b): đưa commit mới vào `ban-thu` mà không qua Pull request (CHỜ CHỦ DỰ ÁN CHỌN)

Chủ dự án chốt "đưa commit mới của nhánh nguồn vào `ban-thu`, không qua Pull request, không khoá nhánh". Tra tài liệu GitHub không làm được (mạng cloud chặn docs.github.com), nên dưới đây là
theo hiểu biết, **chưa kiểm lại trên web thật**. Kết luận: trên web GitHub (kể cả điện thoại) **không có nút nào** để gộp / đẩy / đặt lại con trỏ nhánh `ban-thu` về commit của nhánh khác mà không qua
Pull request hoặc xoá-rồi-tạo-lại. Hướng dẫn mục này đang để "[chờ chốt: điểm (b)]", chưa viết cách nào.

| Cách | Làm thế nào | Có kích đăng không | Hệ quả |
| --- | --- | --- | --- |
| 1. Xoá `ban-thu` rồi tạo lại từ nhánh nguồn (đề xuất cho điện thoại) | Web: danh sách nhánh > xoá `ban-thu`; rồi chọn nhánh nguồn > "Create branch ban-thu" | Có: tạo nhánh là một lần đẩy, giống lần tạo đầu | Không thêm quyền ghi nào, không đổi workflow. Mất gì: chỉ con trỏ nhánh (`ban-thu` không có commit riêng). Hai thao tác mỗi bản. Nếu có quy tắc bảo vệ chặn xoá `ban-thu` thì phải bỏ quy tắc đó. Lúc nhánh vừa xoá mà một lần chạy đang đăng: lần chạy vẫn tiếp tục |
| 2. Đổi tên `ban-thu` cũ (Settings > Branches > rename) rồi tạo `ban-thu` mới từ nhánh nguồn | Web | Có (nhánh mới) | Như cách 1, nhưng nhánh cũ còn lại dưới tên khác (rác tích dần, phải dọn) |
| 3. Đẩy bằng dòng lệnh trên máy tính: `git push origin rvt/dang-ban-thu-test:ban-thu` | Máy Windows có git (hoặc Codespaces / github.dev trên trình duyệt) | Có | Đúng chữ "đẩy thẳng". Không đổi workflow. Khó làm trên điện thoại; Codespaces tốn hạn mức |
| 4. Thêm một workflow chạy tay (`workflow_dispatch`) có quyền ghi, bấm trên web để đẩy nguồn vào `ban-thu` | Web, điện thoại được: Actions > chạy workflow, chọn nhánh nguồn | Không tự kích: push bằng token của workflow không kích workflow khác; phải thêm bước tự gọi CI (quyền `actions: write`) | Thêm MỘT workflow nữa có `contents: write` (khác chốt "contents: write chỉ ở job đăng"); ai có quyền ghi repo chạy được; cần quyết fast-forward hay ghi đè. **Chưa làm, đợi chủ dự án chọn** |
| 5. Pull request rồi Merge | Web | Có (cú Merge là một lần đẩy vào `ban-thu`) | Dễ trên điện thoại, xem trước được thay đổi, nhưng trái chốt "không qua Pull request" |
| 6. Bỏ nhánh `ban-thu`, đăng bằng chạy tay (`workflow_dispatch`) trên nhánh nguồn | Web | Có, nhưng khác chốt | Quyền ghi phải mở cho workflow của mọi nhánh nguồn (mỗi nhánh tự khai quyền trong file của nó): bề mặt tấn công lớn hơn, trái chốt "chỉ ở nhánh `ban-thu`" |

Không có cách nào khác tìm được: nút "Sync fork" chỉ có ở fork (không fork repo vào chính tài khoản mình); nút "Update branch" chỉ có trong một Pull request; sửa file trực tiếp trên `ban-thu`
trên web chỉ thêm commit sửa tay, không đưa được mã mới của nhánh nguồn.

**Đề xuất:** cách 1 (xoá rồi tạo lại) cho điện thoại, vì khớp đúng cách đã chốt cho lần tạo đầu, không thêm quyền ghi nào, không đổi workflow; cách 3 khi ngồi máy tính. Cách 4 chỉ khi cậu muốn một nút
bấm duy nhất và chấp nhận thêm workflow có quyền ghi. Chọn xong, thread cập nhật mục "Mỗi bản mới" của `docs/huong-dan-dang-ban-thu.md` (và, nếu cách 4, viết workflow đó + test).
