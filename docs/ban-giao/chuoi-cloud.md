# Tiến độ chuỗi chạy trên cloud

File này do **luồng điều phối chuỗi trên cloud** giữ (chủ dự án dặn 09/12/2026: "code trên cloud cho tớ đi nhé. triển
khai cho đến hết plan hiện tại đi"). Agent con của từng bước không sửa file này; luồng điều phối cập nhật và đẩy sau
mỗi bước.

Luồng chính trên máy Mac muốn biết tình hình: `git fetch`, rồi đọc file này trên nhánh mới nhất trong bảng dưới.

Luồng điều phối bị ngắt hoặc bị nén ngữ cảnh: đọc lại file này, làm tiếp từ bước đầu tiên chưa có commit cuối.

## Bảng tiến độ

Giờ ghi theo UTC. "Build" là build add-in cho bốn đời Revit 2024, 2025, 2026, 2027 trên máy cloud (Linux). "Test" là
`dotnet test` trên máy cloud (chỉ chạy được nền net10.0; net48 và net8.0 chạy trên CI Windows).

| # | Bước | Nhánh | Xuất phát | Commit cuối | Build | Test | CI Windows | Ghi chú |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 1 | Đổi tên thành AIchatREVIT | `rvt/doi-ten` | `c8d6296` (gd1) + gộp quy tắc `4f2efdd` = `52bcd3f` | `b146b14` (mã: `a37afe1`) | 4 đời đạt, 0 cảnh báo | 141/141 (net10.0) | lần chạy `48187663408` trên `a37afe1`: build 4 đời đạt; net8.0 và net10.0 141/141; net48 138/141, trượt đúng 3 test đã biết | **Xong** 08/12 23:50 UTC. Bàn giao `docs/ban-giao/doi-ten.md`. Thêm 7 test chặn tên cũ (`ProjectNameTests`). Chưa chạy trên Revit thật |
| 2 | Test giai đoạn 1 | `rvt/gd1-test` | `18761e7` (tip `rvt/doi-ten`) + gộp quy tắc `641c678` = `be3b741` | `56cb18f` (mã: `3bca816`) | 4 đời đạt, 0 cảnh báo | 152/152 (net10.0) | **xanh**, lần chạy `48191117464` trên `3bca816`: net48, net8.0, net10.0 mỗi nền 152/152; kiểm `out/`, thử cổng 127.0.0.1, artifact đều đạt | **Xong** 09/12 00:05 UTC. Bàn giao `docs/ban-giao/gd1-test.md`. Tìm 12 lỗi, sửa 8, để lại 4 có lý do. Việc đổi tên đạt. Chưa chạy trên Revit thật |
| 3 | Giai đoạn 2: kết nối Claude Code | `rvt/gd2-claude-code` | `5e7c2e4` (tip `rvt/gd1-test`) + gộp quy tắc `c15b87f` = `b225eb4` | `46bb289` (mã: `efde4aa`) | 4 đời đạt, 0 cảnh báo | 369/369 (net10.0) | **xanh**, lần chạy `48200617670` trên `efde4aa`: net48, net8.0, net10.0 mỗi nền 369/369 | **Xong** 09/12 01:05 UTC. Bàn giao `docs/ban-giao/gd2.md`, checklist `docs/checklist-gd2.md`. Thêm project `AIchatREVIT.Json` (tự viết, không thư viện ngoài) và `tests/AIchatREVIT.FakeClaude`. **Chưa chạy với Claude Code thật, chưa chạy trên Revit thật** |
| 4 | Test giai đoạn 2 | `rvt/gd2-test` | `5586c37` (tip `rvt/gd2-claude-code`) | `bb6e002` (mã: `2951fc3`) | 4 đời đạt, 0 cảnh báo | 428/428 (net10.0) | **xanh**, lần chạy `48206909385` trên `2951fc3`: mỗi nền 428/428 (hai lần đỏ trước đó `48204849003`, `48205827165`: dùng 2 / 3 lượt sửa) | **Xong** 09/12 01:50 UTC. Bàn giao `docs/ban-giao/gd2-test.md`. Tìm 14 lỗi, sửa 11, để lại 3 có lý do. Bỏ cờ `--restricted` (làm mất cách đăng nhập khai trong file cài đặt), tắt hook bằng `--settings`. Chưa chạy với Claude Code thật, chưa chạy trên Revit thật |
| 5 | Giai đoạn 3: MCP server và 13 lệnh | `rvt/gd3-mcp` | tip `rvt/gd2-test` | đang làm | | | | |
| 6 | Test giai đoạn 3 | `rvt/gd3-test` | | | | | | |
| 7 | Giai đoạn 4: an toàn và hoàn tác | `rvt/gd4-an-toan` | | | | | | |
| 8 | Test giai đoạn 4 | `rvt/gd4-test` | | | | | | |
| 9 | Giai đoạn 5: Skill vẽ | `rvt/gd5-skill-ve` | | | | | | |
| 10 | Test giai đoạn 5 | `rvt/gd5-test` | | | | | | |
| 11 | Giai đoạn 6: bộ cài một file | `rvt/gd6-bo-cai` | | | | | | |
| 12 | Test giai đoạn 6 | `rvt/gd6-test` | | | | | | |
| 13 | Giai đoạn 7: kiểm thử nghiệm thu | `rvt/gd7-kiem-thu` | | | | | | |
| 14 | Test giai đoạn 7 | `rvt/gd7-test` | | | | | | |
| 15 | Test tổng thể và sửa một lượt | `rvt/test-tong` | | | | | | |
| 16 | Quản lý thiết bị mức 1 (phần A, B, C, E) | `rvt/qltb-muc-1` | | | | | | Thêm theo nhánh quy tắc `c15b87f`: chủ dự án duyệt 09/12/2026 "Làm theo đề xuất" |
| 17 | Test quản lý thiết bị | `rvt/qltb-test` | | | | | | Thêm theo nhánh quy tắc `c15b87f` |
| 18 | Báo cáo tổng quan `docs/bao-cao-tong-quan.md` | nhánh cuối | | | | | | |

**Phạm vi đổi ngày 09/12/2026:** lúc giao việc, phần "Quản lý thiết bị" không thuộc chuỗi (chờ chủ dự án duyệt). Nhánh
quy tắc tại `c15b87f` (09/12 06:43 giờ Việt Nam) ghi chủ dự án đã duyệt "Làm theo đề xuất" và dặn chuỗi làm thêm **mức
1** sau test tổng thể, trước báo cáo tổng quan (bước 16, 17 ở bảng trên; cách làm ở mục "Chạy chuỗi trên cloud" và
"Quản lý thiết bị" của `CLAUDE.md`). Luồng điều phối chỉ đọc được lời duyệt này qua file quy tắc, đã báo lại trong
phiên cloud.

## Tình trạng lúc bắt đầu (08/12/2026, khoảng 23:30 UTC)

- Repo `Tieudao-dot/ClaudeREVIT` đang **riêng tư** (kiểm bằng `gh api`, trường `private: true`).
- Nhánh đã có trước khi chuỗi chạy: `rvt/gd0-nen-mong`, `rvt/gd0-test` (`5813fd2`), `rvt/gd1-khung-chat` (`c8d6296`),
  `rvt/quan-ly-thiet-bi`, `rvt/quy-tac-lam-viec` (`4f2efdd`). Chuỗi không đẩy gì lên các nhánh này.
- **CI của giai đoạn 1 đang đỏ** (lần chạy `48185039918`, commit `d23a477`, nhánh `rvt/gd1-khung-chat`): build bốn đời
  đạt; test đạt 134/134 trên net8.0 và net10.0; trên **net48** hỏng 3 test của `ChatViewModelTests`
  (`NewConversation_ClearsMessages_StopsRunningTurn_AndResetsBackend`,
  `Stop_BeforeAnyText_RemovesEmptyAnswer_AndIsReadyAgain`, `Dispose_CancelsRunningTurn_AndDisablesCommands`), mỗi test
  chờ hết 10 giây rồi trượt ở hàm `Within`. Máy Mac và máy cloud không chạy được net48 nên trước đó chưa ai thấy. Giao
  cho bước test giai đoạn 1 tìm nguyên nhân và sửa.
- CI của giai đoạn 0 xanh: `rvt/gd0-nen-mong` (`19efc5b`), `rvt/gd0-test` (`df1b860`).

## Môi trường máy cloud

- Ubuntu 24.04, 4 nhân, 15 GB RAM. Chỉ có một bản clone tại `/home/user/ClaudeREVIT`; các bước chạy nối tiếp nên không
  dùng worktree.
- **.NET SDK 10.0.405** (runtime 10.0.16), bản do Microsoft build. Trang tải `dot.net` và
  `builds.dotnet.microsoft.com` bị mạng của môi trường chặn; kho gói chính thức `packages.microsoft.com` thì vào được.
  Kho đó chỉ có `dotnet-sdk-10.0` cho Debian 12, gói phụ thuộc của nó đòi thư viện bản Debian nên không cài bằng apt
  được trên Ubuntu 24.04. Cách đã làm: tải 9 gói `.deb` chính thức (`dotnet-sdk-10.0`, `dotnet-runtime-10.0`,
  `aspnetcore-runtime-10.0`, ba gói targeting / apphost pack, `dotnet-host`, `dotnet-hostfxr-10.0`,
  `netstandard-targeting-pack-2.1`) rồi giải nén bằng `dpkg -x` vào `/opt/dotnet-ms`, tạo lệnh
  `/usr/local/bin/dotnet`. `global.json` ghi `10.0.100` kèm `rollForward: latestMajor` nên bản này hợp lệ; nó cũng gần
  bản CI dùng (`10.0.x` mới nhất) và bản trên máy Mac (10.0.403).
- Chỉ có runtime .NET 10: test chạy thật trên net10.0; net48 và net8.0 chỉ kiểm biên dịch
  (`-p:AllTestFrameworks=true`), chạy thật trên CI.
- **PowerShell 7.7.1** (`pwsh`), gói chính thức của Microsoft cho Ubuntu 24.04: dùng để kiểm cú pháp `build.ps1` và
  các script `.ps1`. Phần chỉ chạy được trên Windows (Inno Setup, tài khoản Windows tạm) vẫn phải chờ CI.
- NuGet (`api.nuget.org`) tải được. Trang tài liệu Claude Code (`code.claude.com`) vào được bằng `curl`; trang trợ giúp
  Autodesk, Microsoft Learn, Inno Setup thì `curl` bị chặn (agent thử công cụ đọc web của mình, không được thì ghi
  "chưa tra được" vào bàn giao).
- Có sẵn `claude` 2.1.340 (Claude Code của chính phiên cloud): chỉ dùng để đọc `--version`, `--help` và định dạng đầu
  ra; không chạy lệnh đăng nhập / đăng xuất, không đổi cấu hình.
- Đọc được kết quả CI bằng `gh api` (công cụ có sẵn của phiên, phạm vi chỉ repo này). Không đăng nhập thêm tài khoản
  nào.
- Đẩy nhánh `rvt/<việc>` được (thử với `rvt/doi-ten`), nên mỗi bước một nhánh riêng như quy tắc.
- Danh tính commit: `Tieudao-dot` với email noreply của GitHub, lấy theo commit cuối của `origin/rvt/gd0-test`.

## Quyết định tự chọn của luồng điều phối

1. **Nguồn .NET SDK:** gói `.deb` chính thức trên `packages.microsoft.com` (bản Debian 12), giải nén tay, thay cho
   script `dotnet-install.sh` vì trang đó bị chặn. Không xin mở thêm mạng (việc đó cần chủ dự án bấm duyệt).
2. **Cài thêm PowerShell 7** để kiểm cú pháp script build và bộ cài ngay trên máy cloud.
3. **Đọc CI bằng `gh api` có sẵn của phiên** (đúng lời dặn 09/12/2026: "phiên có sẵn công cụ đọc được kết quả Actions
   của repo thì đọc"); mỗi bước tối đa 3 lượt sửa theo CI.
4. **Bước đổi tên không sửa 3 test hỏng trên net48:** lỗi có từ giai đoạn 1, thuộc việc của bước test giai đoạn 1. CI
   của bước đổi tên vì vậy có thể còn đỏ đúng ở 3 test đó.

## Nhật ký điều phối

- 08/12 23:27 UTC: giao bước 1 (đổi tên). 23:34: agent dừng lượt ngay sau khi đẩy `a37afe1`, chưa đọc CI và chưa gửi
  báo cáo; luồng điều phối cho chính agent đó làm nốt. 23:50: báo xong tại `b146b14`. Luồng điều phối đã kiểm: nhánh
  trên GitHub đúng `b146b14`, thư mục làm việc sạch, `b146b14` chỉ khác `a37afe1` ở file bàn giao, CI đúng như báo
  cáo, tên cũ chỉ còn ở các file trong danh sách cho phép. Từ bước 2, tin giao việc dặn rõ: không kết thúc lượt khi
  chưa gửi báo cáo cuối, chờ CI ngay trong lượt.
- 08/12 23:52 UTC: nhánh quy tắc có 4 commit mới (`fc62c60` … `641c678`: dọn file trên máy Mac, thư mục
  `Agent-to-revit`, danh bạ thêm phiên cloud). Chỉ là ghi chép, không đổi việc của chuỗi; gộp vào nhánh bước 2.
- 09/12 00:05 UTC: bước 2 (test giai đoạn 1) báo xong tại `56cb18f`. Luồng điều phối đã kiểm: nhánh trên GitHub đúng
  `56cb18f`, thư mục làm việc sạch, `56cb18f` chỉ khác commit mã `3bca816` ở tài liệu, CI `48191117464` xanh mọi bước.
  Nguyên nhân 3 test hỏng trên net48: lỗi của lớp giả trong test (thứ tự chạy các việc đăng ký khi huỷ), khung chat
  không sai. Lỗi thật đáng kể đã sửa: bấm Dừng rồi gửi ngay làm hai lượt trả lời chồng nhau; markdown chậm bình phương
  với dòng nhiều dấu `*` / `_` không đóng.
- 09/12 00:06 UTC: máy cloud có nhiều biến môi trường của phiên điều khiển từ xa, nên **không chạy `claude -p` hay
  `claude auth …` lồng trong phiên này** (có thể chen vào chính phiên điều phối, và `auth status` in ra email). Giai
  đoạn 2 chỉ được dùng `claude --version`, `claude --help`; định dạng JSON và các cờ lấy từ tài liệu Claude Code hiện
  hành; phần phải thử thật ghi vào checklist cho chủ dự án.
- 09/12 00:03 UTC: nhánh quy tắc lên `c15b87f` (duyệt quản lý thiết bị mức 1); gộp vào nhánh giai đoạn 2, thêm bước
  16, 17 vào bảng.
- 09/12 01:05 UTC: bước 3 (giai đoạn 2) báo xong tại `46bb289`. Luồng điều phối đã kiểm: nhánh trên GitHub đúng
  `46bb289`, thư mục làm việc sạch, `46bb289` chỉ khác commit mã `efde4aa` ở tài liệu, CI `48200617670` xanh mọi bước.
  Đối chiếu nhanh với `claude --help` bản 2.1.340: các cờ `--restricted`, `--disable-slash-commands`,
  `--strict-mcp-config`, `--allowedTools`, `--tools`, `--permission-mode`, `--include-partial-messages`, `--resume` đều
  có; **`--append-system-prompt-file` không hiện trong `--help`** (chỉ có `--append-system-prompt`): giao bước test giai
  đoạn 2 đối chiếu tài liệu và chọn cách chắc chắn hơn.
- 09/12 01:50 UTC: bước 4 (test giai đoạn 2) báo xong tại `bb6e002`. Luồng điều phối đã kiểm: nhánh trên GitHub đúng
  `bb6e002`, thư mục làm việc sạch, `bb6e002` chỉ khác commit mã `2951fc3` ở tài liệu, CI `48206909385` xanh mọi bước;
  trong `CLAUDE.md` chỉ mục "Build và test" bị sửa (4 dòng). Dòng lệnh mỗi lượt chat sau bước này:
  `claude.exe -p --output-format stream-json --verbose --include-partial-messages --tools "" --strict-mcp-config
  [--mcp-config <file>] --allowedTools mcp__aichatrevit__* --permission-mode dontAsk --settings {"disableAllHooks":true}
  --disable-slash-commands --append-system-prompt-file <file quy tắc> [--resume <id>]`.
- Lần đẩy đầu của một nhánh mới luôn kích CI dù chỉ sửa tài liệu (đã thấy ở `52bcd3f`). Để đỡ tốn phút CI, luồng
  điều phối chỉ tạo nhánh trên máy; agent con đẩy nhánh lần đầu cùng với commit mã.

## Việc còn lại sau chuỗi (ghi dần)

- Chủ dự án thử tay trên Revit thật theo `docs/checklist-gd<N>.md` của từng giai đoạn.
- Chủ dự án duyệt các bảng "Con số chờ chủ dự án duyệt" và "Quyết định tự chọn" (gom ở báo cáo tổng quan).
- Quản lý thiết bị: mức 1 làm trong chuỗi (bước 16, 17). Việc chỉ chủ dự án làm được (tài khoản Google, tạo Sheet, tạo
  và dán khóa, triển khai web app, repo phát hành) và mức 2 để sau.
