# Tiến độ chuỗi chạy trên cloud

File này do **luồng điều phối chuỗi trên cloud** giữ (chủ dự án dặn 09/12/2026: "code trên cloud cho tớ đi nhé. triển
khai cho đến hết plan hiện tại đi"). Agent con của từng bước không sửa file này; luồng điều phối cập nhật và đẩy sau
mỗi bước.

Luồng chính trên máy Mac muốn biết tình hình: `git fetch`, rồi đọc file này trên nhánh mới nhất trong bảng dưới.
Trong lúc giai đoạn 4 và 5 chạy cùng lúc (bước 7 → 10), file này được cập nhật trên nhánh `rvt/gd3-test`; từ bước gộp
12b trở đi bản mới nhất lại nằm trên nhánh của bước mới nhất trong bảng (`rvt/gop-gd4-gd5-gd6` rồi các nhánh sau).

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
| 5 | Giai đoạn 3: MCP server và 13 lệnh | `rvt/gd3-mcp` | `0d62f14` (tip `rvt/gd2-test`) | `df783d8` (mã: `554b7f0`) | 4 đời đạt, 0 cảnh báo | 549/549 (net10.0) | **xanh**, lần chạy `48216333018` trên `554b7f0`: net48, net8.0, net10.0 mỗi nền 549/549; thử cổng 127.0.0.1 bằng tài khoản thường đạt | **Xong** 09/12 04:10 UTC (agent dừng 02:55 → 04:09 vì hết hạn mức, làm nốt sau đó). Bàn giao `docs/ban-giao/gd3.md`, checklist `docs/checklist-gd3.md`. Thêm project `AIchatREVIT.Tools.Core`. MCP server tự viết trên `TcpListener`, không thêm thư viện ngoài. **Chưa chạy trên Revit thật, chưa chạy với Claude Code thật** |
| 6 | Test giai đoạn 3 | `rvt/gd3-test` | `18dfcb7` (tip `rvt/gd3-mcp`) + gộp quy tắc `3db7d97` = `3f363ee` | `76ec088` (mã: `496cfd3`) | 4 đời đạt, 0 cảnh báo | 620/620 (net10.0) | **xanh**, lần chạy `48237172548` trên `496cfd3`: mỗi nền 620/620 (hai lần đỏ trước đó `48234924471`, `48236143987`: dùng đủ 3 / 3 lượt sửa) | **Xong** 09/12 05:46 UTC (chạy 94 phút). Bàn giao `docs/ban-giao/gd3-test.md`. Tìm 16 lỗi, sửa 9, để lại 7 mức thấp có lý do. Cố ý làm hỏng mã 32 cách, test bắt 31 (1 cách không đổi hành vi). Chưa chạy trên Revit thật, chưa chạy với Claude Code thật |
| 7 | Giai đoạn 4: an toàn và hoàn tác | `rvt/gd4-an-toan` | `76ec088` (commit cuối của bước 6) + gộp quy tắc `46ce925` = `4d3d160` | `0e2fbf0` (mã: `15e2c58`) | 4 đời đạt, 0 cảnh báo | 692/692 (net10.0) | **xanh**, lần chạy `48243058500` trên `15e2c58`: mỗi nền 692/692; không phải sửa lượt nào theo CI | **Xong** 09/12 06:25 UTC (chạy 35 phút), chạy cùng lúc với bước 9 trong bản clone riêng `/home/user/aichat-gd4`. Bàn giao `docs/ban-giao/gd4.md`, checklist `docs/checklist-gd4.md`. Một cổng an toàn chung cho mọi lệnh ghi, nhật ký lệnh, màn hình lần chạy đầu, MCP server tự dựng lại cổng nghe. Chưa chạy trên Revit thật |
| 8 | Test giai đoạn 4 | `rvt/gd4-test` | `0e2fbf0` (tip `rvt/gd4-an-toan`) | `5ea5202` (mã: `298dd9a`) | 4 đời đạt, 0 cảnh báo | 754/754 (net10.0) | **xanh**, lần chạy `48253614891` trên `298dd9a`: mỗi nền 754/754; một lần đỏ trước đó `48248824953` (dùng 2 / 3 lượt sửa) | **Xong** 09/12 07:45 UTC (chạy 76 phút). Bàn giao `docs/ban-giao/gd4-test.md`. Tìm 10 lỗi, sửa cả 10. Cố ý làm hỏng mã 20 cách, test bắt cả 20. Giới hạn đã biết: chia việc thành nhiều lần gọi dưới 50 phần tử thì không bị cộng dồn. Chưa chạy trên Revit thật |
| 9 | Giai đoạn 5: Skill vẽ, kèm phần bổ sung 09/12 (ba nhãn `Default` / `You` / `Admin`; mở bằng Word, PDF, Markdown) | `rvt/gd5-skill-ve` | `76ec088` (commit cuối của bước 6) + gộp quy tắc `46ce925` = `4d3d160` | `d492d8c` (mã: `e86edb4`) | 4 đời đạt, 0 cảnh báo | 749/749 (net10.0) | **xanh**, lần chạy `48246703547` trên `e86edb4`: mỗi nền 749/749; bước thăm dò PDF đạt trên cả ba nền (có máy in "Microsoft Print to PDF", file ra có chữ thật) | **Xong** 09/12 06:55 UTC (chạy 64 phút), chạy cùng lúc với bước 7 trong bản clone riêng `/home/user/aichat-gd5`. Bàn giao `docs/ban-giao/gd5.md`, checklist `docs/checklist-gd5.md`, hướng dẫn `docs/viet-skill-ve.md`. Thêm project `AIchatREVIT.Skills` và `tests/AIchatREVIT.PdfProbe`; không thêm thư viện ngoài. Chưa chạy trên Revit thật, chưa thử Word / PDF trên Windows thật |
| 10 | Test giai đoạn 5 | `rvt/gd5-test` | `d492d8c` (tip `rvt/gd5-skill-ve`) | `1fb89f3` (mã: `b9508b1`) | 4 đời đạt, 0 cảnh báo | 843/843 (net10.0) | **xanh**, lần chạy `48253318487` trên `b9508b1`: net8.0 và net10.0 843/843, net48 841/841 (2 test về lối tắt symlink cần hàm chỉ có từ .NET 6); một lần đỏ trước đó `48252542315` (dùng 2 / 3 lượt sửa); thăm dò PDF đạt cả ba nền | **Xong** 09/12 07:45 UTC (chạy 48 phút). Bàn giao `docs/ban-giao/gd5-test.md`. Tìm 16 lỗi, sửa 15. **Còn 1 lỗi chưa sửa:** tạo PDF chạy trên luồng giao diện, Revit có thể đứng tới 60 giây nếu máy in treo (giao bước gộp 12b sửa). Phần "skill không vượt giới hạn giai đoạn 4" để bước 12b kiểm. Chưa chạy trên Revit thật, chưa thử Word / PDF trên Windows thật |
| 11 | Giai đoạn 6: bộ cài một file | `rvt/gd6-bo-cai` | `origin/rvt/gd2-test` | — | — | — | — | **Chuyển sang luồng bộ cài** (phiên cloud `gd6-bo-cai`), theo nhánh quy tắc `3db7d97`. Tiến độ ở `docs/ban-giao/gd6.md` trên nhánh đó |
| 12 | Test giai đoạn 6 | `rvt/gd6-test` | `0a64c41` | `9868581` (mã: `49895cf`), theo bàn giao của luồng bộ cài | — | — | theo bàn giao của luồng bộ cài: xanh, lần chạy `48225540719` | **Luồng bộ cài làm, đã xong** (`docs/ban-giao/gd6-test.md` ghi "Trạng thái: xong", 09/12 04:11 UTC). Luồng điều phối chuỗi chưa tự kiểm lại; bước gộp 12b kiểm. Nhánh này mới gộp quy tắc tới `3db7d97`, chưa có phần nhãn skill của `46ce925` |
| 12b | Gộp giai đoạn 4, 5, 6 | `rvt/gop-gd4-gd5-gd6` | `5ea5202` (`rvt/gd4-test`) + bảng tiến độ của `rvt/gd3-test`; gộp thêm `1fb89f3` (`rvt/gd5-test`) và `9868581` (`rvt/gd6-test`) | xong | `0233c90` (mã `45d0043`) | bốn đời đạt | 1025/1025 (net48 1023) | CI xanh `48266789627` sau 1 lượt sửa; bộ cài 203 điểm ok, 0 FAIL; PDF probe `exit=0` ba nền. Tìm 7 lỗi, sửa 7 (gồm lỗi 16 PDF khỏi luồng giao diện). Sáu điểm giao nhau đạt, có test trong `tests/AIchatREVIT.Tests/Gop/`. Bàn giao `docs/ban-giao/gop-gd4-gd5-gd6.md` |
| 13 | Giai đoạn 7: kiểm thử nghiệm thu | `rvt/gd7-kiem-thu` | `81562c5` (tip `rvt/gop-gd4-gd5-gd6`) + quy tắc `c5b0e35` = `3bb9233` | xong | `9433246` (mã `ad97f94`) | bốn đời đạt | 1054/1054 (cả ba nền) | CI xanh `48273538502` sau 1 lượt sửa; bộ cài all checks passed; PDF probe exit 0 ba nền. 8 kịch bản gốc, 6 tình huống lỗi, kịch bản Skill vẽ tự động trong `tests/AIchatREVIT.Tests/NghiemThu/`. Tìm 8 lỗi, sửa 7. Checklist `docs/checklist-gd7.md`. Bàn giao `docs/ban-giao/gd7.md` |
| 13b | Ảnh giao diện (thêm theo lời chủ dự án 09/12 ~09:50 UTC) | `rvt/anh-giao-dien` | `81562c5` + quy tắc `c5b0e35` = `4acd137` | xong | `78e739e` (mã `2a69642`) | bốn đời đạt | — | CI xanh `48281872849`, 32 ảnh (sáng / tối, 100% / 150%). Ảnh lấy qua log CI (tải artifact bị proxy chặn), đã gửi chủ dự án xem. Tìm và sửa lỗi khoá thanh cuộn trùng khoá theme. Bàn giao `docs/ban-giao/anh-giao-dien.md`. Đã gộp vào bước 15 |
| 14 | Test giai đoạn 7 | `rvt/gd7-test` | `acf1edc` (tip `rvt/gd7-kiem-thu`) | xong | `93129d7` (mã `293c03a`) | bốn đời đạt | 1062/1062 (cả ba nền) | CI xanh `48277883435`; bộ cài all checks passed; PDF probe exit 0 ba nền. Cấy 16 lỗi, bộ test bắt 15 (lỗi còn lại không đổi hành vi). Tìm 8 lỗi, sửa 8 (4 lỗi về test, 3 lỗi mã, 1 lỗi tài liệu). Bàn giao `docs/ban-giao/gd7-test.md` |
| 15 | Test tổng thể và sửa một lượt | `rvt/test-tong` | `67203d7` (tip `rvt/gd7-test`) + gộp `rvt/anh-giao-dien` | xong | `0b2deef` (mã `d5d8791`) | bốn đời đạt | 1112/1112 (cả ba nền) | CI xanh `48284364637`; bộ cài all checks passed; PDF probe, thăm dò cổng, ảnh giao diện exit 0. Tìm 11 lỗi, sửa 11 (gồm 4 test chập chờn trên CI Windows, 2 trong đó là lỗi mã thật). Ba việc thêm theo lời chủ dự án 09/12 ~10:05 UTC: `list_elements`, ngưỡng cộng dồn 50 mỗi lượt chat, `move_elements` / `copy_elements` (nay 16 lệnh + 2 lệnh skill). Bàn giao `docs/ban-giao/test-tong.md` |
| 16 | Quản lý thiết bị mức 1, phần B và C (add-in, bộ cài) | `rvt/qltb-muc-1` | tip `rvt/test-tong` + gộp `rvt/qltb-may-chu-test` | xong | `1d7a570` (mã `adba357`) | bốn đời đạt | 1180/1180 (cả ba nền), Node 122/122 | CI xanh `48296861176` (ba lượt); bộ cài all checks passed. Hướng dẫn chủ dự án dựng Sheet: `docs/quan-ly-thiet-bi/huong-dan-chu-du-an.md`. Phần A, E do luồng máy chủ (phiên cloud `qltb-may-chu`) làm song song, nhánh `rvt/qltb-may-chu`, `rvt/qltb-may-chu-test`. Nối test của máy chủ vào CI ở bước này Chạy song song với làn lệnh của đợt nâng cấp (N0, lượt 1, lượt 2) |
| 17 | Test quản lý thiết bị | `rvt/qltb-test` | `1d7a570` + quy tắc | xong | `bb8f407` (mã `77823d5`) | bốn đời đạt | 1209/1209 (cả ba nền), Node 122/122 | CI xanh `48326105470` lượt đầu; bộ cài all checks passed. Tìm 4 lỗi, sửa 4 (đọc trả lời máy chủ không giới hạn cỡ / giờ; gửi tên máy trước khi khách đồng ý; lỗi ghi file trạng thái làm dịch vụ thôi đọc; cộng dồn ngưỡng tách khoá). Cấy 39 lỗi, test bắt cả 39. Bàn giao `docs/ban-giao/qltb-test.md`. Chạy lại toàn bộ test và build bốn đời Rà độc lập ba việc thêm của bước 15 (agent bước 15 tự viết) |
| 17b | Quản lý thiết bị phần D: skill `Admin` gán theo máy (máy chủ và add-in) | `rvt/qltb-skill-admin` | tip `rvt/qltb-test` + quy tắc `290e327` | đang làm | | | | Thêm theo nhánh quy tắc `46ce925`: chủ dự án đưa phần D từ mức 2 lên bản này. Máy chủ và add-in không chung file, giao được cho hai agent cùng lúc |
| 17c | Test phần D | `rvt/qltb-skill-admin-test` | | | | | | Chạy lại toàn bộ test và build bốn đời |
| N0–NT | Đợt nâng cấp theo `docs/nang-cap/ke-hoach.md` (nhánh `rvt/nang-cap-ke-hoach`, `7354b41`; chủ dự án duyệt 09/12 ~10:50 UTC) | `rvt/nc0-cho-cam`, `rvt/nc<N>-…`, `rvt/nc-gop-<k>`, `rvt/nc-khep-<k>` | tip `rvt/test-tong` | | | | | Làn lệnh (N0 → lượt 1 N1, N2, N3 → lượt 2 N4, N5, N6) chạy song song với bước 16–17c; làn khung chat (lượt 3 N7, N8, N9) sau bước 17c; N10 gộp hai làn; NT test tổng thể đợt nâng cấp. Tối đa 3 agent viết cùng lúc. Tiến độ chi tiết ghi ở mục "Đợt nâng cấp" bên dưới |
| 18 | Báo cáo tổng quan `docs/bao-cao-tong-quan.md` | nhánh cuối | | | | | | Gom cả ba luồng |

**Phạm vi đổi ngày 09/12/2026:** lúc giao việc, phần "Quản lý thiết bị" không thuộc chuỗi (chờ chủ dự án duyệt). Nhánh
quy tắc tại `c15b87f` (09/12 06:43 giờ Việt Nam) ghi chủ dự án đã duyệt "Làm theo đề xuất" và dặn chuỗi làm thêm **mức
1** sau test tổng thể, trước báo cáo tổng quan (bước 16, 17 ở bảng trên; cách làm ở mục "Chạy chuỗi trên cloud" và
"Quản lý thiết bị" của `CLAUDE.md`). Luồng điều phối chỉ đọc được lời duyệt này qua file quy tắc, đã báo lại trong
phiên cloud.

**Chạy song song từ 09/12/2026:** nhánh quy tắc tại `3db7d97` (09/12 08:53 giờ Việt Nam) ghi chủ dự án dặn "giai đoạn
nào không liên quan đến nhau có thể chạy song song thì tách thành các thread riêng để chạy song song". Ba luồng chạy
cùng lúc, mỗi luồng một phiên cloud: **chuỗi** (file này), **bộ cài** (giai đoạn 6 và test, nhánh `rvt/gd6-bo-cai`,
`rvt/gd6-test`), **máy chủ quản lý thiết bị** (phần A, E và test, nhánh `rvt/qltb-may-chu`, `rvt/qltb-may-chu-test`).
Chuỗi bỏ bước 11, 12 khỏi việc của mình, chạy bước 7 và 9 cùng lúc sau bước 6, thêm bước gộp 12b, và ở bước 16 chỉ làm
phần B, C. Luồng điều phối chỉ đọc được lời dặn này qua file quy tắc, đã báo lại trong phiên cloud lúc 04:10 UTC. Lúc
đó cả bốn nhánh của hai luồng kia đã có trên GitHub.

**Phạm vi thêm lúc 05:50 UTC ngày 09/12/2026:** nhánh quy tắc tại `46ce925` (09/12 11:50 giờ Việt Nam) ghi chủ dự án
dặn chia skill thành ba nhãn `Default` / `You` / `Admin`, mở skill bằng Word, PDF hoặc Markdown, và đã chọn "Làm theo đề
xuất". Giai đoạn 5 làm thêm phần "Bổ sung 09/12/2026" trong kế hoạch (mục 2.7); phần D của quản lý thiết bị (skill
`Admin` gán theo máy) thành bước 17b, 17c. Bản quy tắc này tới đúng lúc mở giai đoạn 4 và 5 nên cả hai nhánh đã gộp nó
ngay từ đầu (`4d3d160`). Luồng điều phối chỉ đọc được lời dặn này qua file quy tắc, đã báo lại trong phiên cloud.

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

- Ubuntu 24.04, 4 nhân, 15 GB RAM. Bản clone chính tại `/home/user/ClaudeREVIT` cho các bước chạy nối tiếp. Hai bước
  chạy cùng lúc (giai đoạn 4 và 5) thì mỗi agent một bản clone riêng: `/home/user/aichat-gd4`, `/home/user/aichat-gd5`.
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
- 09/12 02:55 UTC: agent giai đoạn 3 dừng vì **hết hạn mức dùng 5 giờ** của tài khoản (báo có lại lúc 04:00 UTC), ngay
  sau khi đẩy `554b7f0`; phiên cloud cũng bị khởi động lại. 04:09: chủ dự án nhắn "Hãy thử lại", luồng điều phối cho
  chính agent đó làm nốt (đọc CI, ghi bàn giao). 04:10: báo xong tại `df783d8`. Luồng điều phối đã kiểm: nhánh trên
  GitHub đúng `df783d8`, thư mục làm việc sạch, `df783d8` chỉ khác commit mã `554b7f0` ở hai file tài liệu, CI
  `48216333018` xanh mọi bước và log ghi 549/549 cho cả ba nền; 5 commit đều đúng tác giả và dòng ghi công; trong
  `CLAUDE.md` chỉ khối cấu trúc và mục "Build và test" bị sửa; không có file nhị phân hay file cấm; server chỉ nghe
  `IPAddress.Loopback`, mã mới không gọi mạng ra ngoài, không chạy tiến trình.
- 09/12 04:10 UTC: nhánh quy tắc lên `3db7d97` (chạy song song, xem đoạn "Chạy song song" dưới bảng tiến độ). Gộp vào
  nhánh bước 6; sửa bảng: bước 11, 12 chuyển sang luồng bộ cài, thêm bước 12b, bước 16 chỉ còn phần B, C.
- 09/12 05:46 UTC: bước 6 (test giai đoạn 3) báo xong tại `76ec088`. Luồng điều phối đã kiểm: nhánh trên GitHub đúng
  `76ec088`, thư mục làm việc sạch, `76ec088` chỉ khác commit mã `496cfd3` ở hai file tài liệu, CI `48237172548` xanh
  mọi bước và log ghi 620/620 cho cả ba nền; 4 commit đúng tác giả và dòng ghi công; trong `CLAUDE.md` chỉ khối cấu
  trúc và mục "Build và test" bị sửa; không test nào bị bỏ qua; không file nhị phân, không gọi mạng ra ngoài. Lỗi thật
  đáng kể đã sửa: hộp xác nhận xoá không đếm phần tử Revit xoá kèm (xoá một tầng kéo theo cả tường, cột); `set_parameter`
  sửa được loại (đổi mọi phần tử dùng loại đó); cao độ tính sai khi dời gốc dự án; trên Windows câu trả lời lỗi của MCP
  server bị mất vì đóng kết nối quá gấp. Số đổi chờ duyệt: Claude Code chờ một lệnh 5 phút 30 giây (trước 5 phút).
- 09/12 05:50 UTC: mở bước 7 và bước 9 cùng lúc, mỗi agent một bản clone riêng (`/home/user/aichat-gd4`,
  `/home/user/aichat-gd5`), hai nhánh cùng tách từ `76ec088`. Luồng bộ cài đã có `docs/ban-giao/gd6-test.md` trên
  `rvt/gd6-test` (tip `9868581`, ghi xong, CI xanh ở `49895cf`); luồng máy chủ quản lý thiết bị đang ở bước test
  (`rvt/qltb-may-chu-test`). Trong lúc hai bước chạy cùng lúc, luồng điều phối cập nhật file này trên `rvt/gd3-test`
  (chỉ sửa tài liệu, không kích CI).
- 09/12 06:26 UTC: bước 7 (giai đoạn 4) báo xong tại `0e2fbf0`. Luồng điều phối đã kiểm: nhánh trên GitHub đúng
  `0e2fbf0`, thư mục làm việc sạch, `0e2fbf0` chỉ khác commit mã `15e2c58` ở file bàn giao, CI `48243058500` xanh mọi
  bước và log ghi 692/692 cho cả ba nền; 4 commit đúng tác giả và dòng ghi công; trong `CLAUDE.md` chỉ khối cấu trúc và
  mục "Build và test" bị sửa; không test nào bị xoá hay bỏ qua; không file nhị phân, không gọi mạng ra ngoài, không
  dùng registry. Con số chờ duyệt: hỏi xác nhận khi một lệnh đổi hơn 50 phần tử; Revit bận 60 giây (giữ nguyên); nhật
  ký mỗi file 1 MiB, giữ 10 file, cắt tham số ở 2000 và kết quả ở 500 ký tự; hạn ghi câu trả lời MCP 30 giây. Mở bước 8
  (test giai đoạn 4) trong cùng bản clone, agent mới.
- 09/12 06:56 UTC: bước 9 (giai đoạn 5) báo xong tại `d492d8c`. Luồng điều phối đã kiểm: nhánh trên GitHub đúng
  `d492d8c`, thư mục làm việc sạch, `d492d8c` chỉ khác commit mã `e86edb4` ở hai file tài liệu, CI `48246703547` xanh
  mọi bước và log ghi 749/749 cho cả ba nền; bước thăm dò PDF trong log ghi `header=%PDF`, `tounicode=yes` ở cả ba nền;
  5 commit đúng tác giả và dòng ghi công; trong `CLAUDE.md` chỉ khối cấu trúc và mục "Build và test" bị sửa; không test
  nào bị xoá hay bỏ qua; không gói NuGet mới, không file nhị phân. Chỗ chạy tiến trình mới: chỉ
  `src/AIchatREVIT.Skills/ExternalEditing.cs` (mở file skill bằng ứng dụng mặc định, hoặc Notepad); gọi hàm hệ thống
  mới: `XpsPrint.dll` (in PDF) và `shlwapi.dll` (hỏi máy có ứng dụng mở `.docx` không): giao bước test rà kỹ. Skill mẫu
  nằm ở `out/Revit<đời>/AIchatREVIT/skills/` (cạnh file add-in). Giai đoạn này viết nhanh so với khối lượng (64 phút,
  hơn 11 000 dòng): dặn bước test rà sâu, không coi CI xanh là đủ. Mở bước 10 (test giai đoạn 5) trong cùng bản clone,
  agent mới.
- 09/12 07:46 UTC: bước 10 (test giai đoạn 5) báo xong tại `1fb89f3`. Luồng điều phối đã kiểm: nhánh trên GitHub đúng
  `1fb89f3`, thư mục làm việc sạch, `1fb89f3` chỉ khác commit mã `b9508b1` ở tài liệu, CI `48253318487` xanh mọi bước;
  log ghi 843 / 841 / 843 test: hai test chỉ biên dịch cho .NET 6 trở lên vì dùng `File.CreateSymbolicLink` để dựng lối
  tắt thử (phần chặn lối tắt vì vậy **chưa có test chạy trên net48**, ghi cho bước test tổng thể); bước thăm dò PDF
  `exit=0` trên cả ba nền; 3 commit đúng tác giả và dòng ghi công; không test nào bị xoá; không gói NuGet mới. Lỗ hổng
  đáng kể đã sửa: Notepad và hai DLL hệ thống được gọi bằng tên trơn (file lạ trùng tên ở thư mục hiện hành có thể
  chạy); không chặn symlink / junction nên đọc, ghi được ra ngoài và thêm được skill nằm trong `.claude`; xuất thư mục
  skill ghi đè không hỏi; chỗ kiểm gói skill `Admin` dùng mã băm giả được (đổi sang SHA-256); file `.md` không phải
  UTF-8 bị đọc sai. Lỗi còn lại (tạo PDF trên luồng giao diện, có thể làm Revit đứng tới 60 giây) trái quy tắc "Không
  treo Revit": giao cho bước gộp 12b sửa.
- 09/12 07:50 UTC: bước 8 (test giai đoạn 4) báo xong tại `5ea5202`. Luồng điều phối đã kiểm: nhánh trên GitHub đúng
  `5ea5202`, thư mục làm việc sạch, `5ea5202` chỉ khác commit mã `298dd9a` ở tài liệu, CI `48253614891` xanh mọi bước và
  log ghi 754/754 cho cả ba nền; 3 commit đúng tác giả và dòng ghi công; không test nào bị xoá hay bỏ qua; không gói
  NuGet mới. Lỗi đáng kể đã sửa: bộ che chữ nhạy cảm chạy chậm theo bình phương độ dài (chuỗi 1 MB làm treo gần một
  giờ; trên net48 nặng hơn); hai Revit cùng ghi một file nhật ký thì mất dòng; xoay file nhật ký xoá nhầm file mới
  nhất; tên tài khoản Windows lộ trong nhật ký; `first-run.json` ghi phiên bản lời văn lớn hơn bản hiện tại vẫn được
  coi là đã đồng ý; `create_level` không đếm mặt bằng tạo kèm.
- 09/12 07:52 UTC: cả ba nhánh cần cho bước gộp đã có: `rvt/gd4-test` (`5ea5202`), `rvt/gd5-test` (`1fb89f3`),
  `rvt/gd6-test` (`9868581`, bàn giao ghi "Trạng thái: xong"). Luồng máy chủ quản lý thiết bị cũng đã đẩy bàn giao test
  (`rvt/qltb-may-chu-test` tại `2a837c4`). Mở bước 12b trong bản clone chính; hai bản clone phụ giữ lại tới khi gộp
  xong.
- Lần đẩy đầu của một nhánh mới luôn kích CI dù chỉ sửa tài liệu (đã thấy ở `52bcd3f`). Để đỡ tốn phút CI, luồng
  điều phối chỉ tạo nhánh trên máy; agent con đẩy nhánh lần đầu cùng với commit mã.

- 09/12 07:45–09:12 UTC, bước 12b (gộp): agent dừng ~40 phút vì hết hạn mức 5 giờ lúc chờ CI, luồng điều phối cho
  làm tiếp lúc 09:00. Báo `GOP XONG` tại `0233c90`. Luồng điều phối đã kiểm: nhánh trên GitHub trùng commit báo, thư
  mục sạch; `gd4-test`, `gd5-test`, `gd6-test` và quy tắc `46ce925` là tổ tiên (nhánh quy tắc sau đó thêm `c5b0e35`,
  chỉ sửa danh bạ, gộp ở bước 13); `0233c90` chỉ khác `45d0043` ở hai file tài liệu; CI `48266789627` trên `45d0043`
  xanh mọi bước, log ghi net48 1023/1023, net8.0 1025/1025, net10.0 1025/1025, PDF probe `exit=0` ba nền; 19 commit
  đều của `Tieudao-dot` (email noreply), đủ 19 dòng ghi công, không có tên model; không thêm file nhị phân, gói NuGet
  hay test bị bỏ qua; `docs/ke-hoach-trien-khai.md` giống bản quy tắc; `CLAUDE.md` chỉ khác ở khối "Cấu trúc" và mục
  "Build và test".
- Còn mở chuyển sang giai đoạn 7 và test tổng thể: test symlink không chạy trên net48; `set_parameter` đổi cao độ tầng
  chỉ đếm 1 phần tử; chia việc thành nhiều lần dưới 50 phần tử không cộng dồn; lời văn mới chờ duyệt (4 câu PDF trong
  `SkillTexts`, câu thêm vào `HuongDan.txt`); chưa chạy trên Revit thật, Claude Code thật, Word / PDF trên Windows thật.

- 09/12 09:12–09:55 UTC, bước 13 (giai đoạn 7): báo `GD7 XONG` tại `9433246`. Luồng điều phối đã kiểm: nhánh trên
  GitHub trùng commit báo, thư mục sạch; `9433246` chỉ khác `ad97f94` ở hai file tài liệu; CI `48273538502` trên
  `ad97f94` xanh mọi bước, log ghi 1054/1054 ở cả ba nền, bộ cài "all checks passed", PDF probe exit 0 ba nền; 3 commit
  đều của `Tieudao-dot`, đủ dòng ghi công, không tên model; không file nhị phân, gói mới hay test bị bỏ qua; `CLAUDE.md`
  chỉ khác ở khối "Cấu trúc" và "Build và test". Lỗi sửa đáng chú ý: nhận ra câu mất mạng và hết hạn mức kiểu mới của
  Claude Code; `set_parameter` đổi cao độ tầng nay đếm cả phần tử gắn tầng (chặt hơn); test lối tắt chạy cả net48;
  đọc file quy tắc khi nhiều cửa sổ Revit mở. Còn mở: nhiều lệnh dưới 50 phần tử không cộng dồn (cần số mới chủ dự án
  duyệt); chưa có lệnh liệt kê phần tử theo loại ("Xóa hết cột" ở cuộc trò chuyện mới cần id); 3 câu tiếng Việt mới
  chờ duyệt.
- 09/12 ~09:50 UTC: chủ dự án (đang dùng điện thoại) hỏi xem được giao diện khung chat chưa; luồng điều phối hỏi và chủ
  dự án chọn "Làm ngay, song song": mở bước 13b ảnh giao diện (agent riêng, bản clone `/home/user/aichat-ui`). Chủ dự
  án dặn gửi thông báo tới điện thoại khi có ảnh và khi giai đoạn 7 xong. Thread QnA, Lưu trữ bộ cài và luồng chính là
  phiên trên máy Mac, phiên cloud không nhắn tới được.

- 09/12 09:55–10:15 UTC, bước 14 (test giai đoạn 7): báo `GD7-TEST XONG` tại `93129d7`. Luồng điều phối đã kiểm: nhánh
  trên GitHub trùng commit báo, thư mục sạch; `93129d7` chỉ khác `293c03a` ở bàn giao; CI `48277883435` trên `293c03a`
  xanh mọi bước, log ghi 1062/1062 cả ba nền, bộ cài "all checks passed", PDF probe exit 0 ba nền; 3 commit đều của
  `Tieudao-dot`, đủ dòng ghi công, không tên model; không file nhị phân, gói mới, test bị bỏ qua hay bị xoá; `CLAUDE.md`
  chỉ thêm ở "Build và test". Chuyển cho test tổng thể: "Context limit reached" đang bị hiểu là hết hạn mức; "Prompt is
  too long" ra câu lỗi chung tiếng Anh (lỗi cũ từ giai đoạn 2); đổi cao độ tầng chưa đếm phần tử có đỉnh gắn tầng.
- 09/12 ~10:05 UTC: chủ dự án hỏi plugin còn gì cải thiện được; luồng điều phối đề xuất ba việc ưu tiên, chủ dự án dặn
  "Nhét 3 việc ưu tiên vào bước test tổng thể đi". Bước 15 làm thêm: (1) lệnh chỉ đọc liệt kê phần tử theo loại; (2)
  cộng dồn ngưỡng xác nhận trong một lượt chat (đề xuất dùng lại ngưỡng 50 cho tổng một lượt, vào bảng con số chờ
  duyệt); (3) lệnh di chuyển / sao chép phần tử. Vì agent test tổng thể tự viết ba việc này, bước 17 (test quản lý thiết
  bị) phải rà độc lập ba việc đó.
- 09/12 ~10:20 UTC: chủ dự án dặn "Các phần cải thiện plugin … lên plan để triển khai làm luôn cho tớ ngay sau khi test xong
  giai đoạn 7" và "giai đoạn nâng cấp nào không liên quan đến nhau thì gọi nhiều agent thực hiện đồng thời". Agent lập kế
  hoạch viết `docs/nang-cap/ke-hoach.md` (nhánh `rvt/nang-cap-ke-hoach`, `7354b41`, chỉ thêm file đó): 11 đợt N0–N10 và
  NT, 46 con số chờ duyệt, 14 điểm cần chốt (chuỗi làm theo đề xuất trong lúc chờ). Chủ dự án duyệt: "Ok, làm theo kế
  hoạch đó đi".
- 09/12 ~11:00 UTC: bước 15 xong (`0b2deef`, CI xanh `48284364637`, 1112/1112). Mở cùng lúc bước 16 (`rvt/qltb-muc-1`,
  bản clone `/home/user/aichat-qltb`) và N0 (`rvt/nc0-cho-cam`, bản clone `/home/user/aichat-nc0`), đều tách từ
  `0b2deef` cộng commit tiến độ này.

- 09/12 ~11:50–14:15 UTC: N0 xong (`9ebd535`), test N0 xong (`617d620`); bước 16 xong (`1d7a570`), mở bước 17
  (`rvt/qltb-test`). Mở lượt 1 đợt nâng cấp: N1, N2, N3 chạy cùng lúc, mỗi đợt một bản clone.
- 09/12 ~13:30 UTC: chủ dự án dặn gộp luồng chính trên Mac vào phiên cloud; luồng chính duy nhất là phiên cloud
  "AIchatREVIT", chỉ làm trên cloud (quy tắc `c5c7d76`, `1940671`, `60869e5`).
- 09/12 ~14:25 UTC: chủ dự án dặn gần chạm ngưỡng hạn mức token thì tạm dừng, có lại hạn mức thì làm tiếp từ chỗ dở
  (quy tắc `493c715`).
- 09/12 ~14:35 UTC: chủ dự án chọn đợt nâng cấp 2: nhóm 1 sửa hàng loạt, xuất bản; nhóm 2 vẽ thêm kiến trúc; không mở
  rộng phạm vi (quy tắc `388ced1`). Agent lập kế hoạch viết `docs/nang-cap-2/ke-hoach.md` trên `rvt/nang-cap-2-ke-hoach`.
- 09/12 ~14:45 UTC: chủ dự án dặn xong một lượt mọi kế hoạch thì test lại toàn bộ (`rvt/test-toan-bo`), rồi viết báo cáo
  tổng quan chi tiết (quy tắc `36e7611`). ~15:15 UTC: đợt 2 triển khai ngay khi có kế hoạch, không chờ duyệt; báo cáo
  chỉ viết khi ổn thỏa (quy tắc `290e327`).
- 09/12 ~15:00–15:05 UTC: N2 xong (`2397eec`), N1 xong (`53cc272`).
- 09/12 ~15:30 UTC: bước 17 xong (`bb8f407`, CI xanh `48326105470`, 1209/1209). Mở bước 17b (`rvt/qltb-skill-admin`).

## Đợt nâng cấp

Theo `docs/nang-cap/ke-hoach.md` (mục 3). Mỗi đợt một agent, một bản clone `/home/user/aichat-nc<N>`; agent test khác
agent viết.

| Đợt | Việc | Nhánh | Xuất phát | Trạng thái | Commit cuối | Test | Ghi chú |
| --- | --- | --- | --- | --- | --- | --- | --- |
| N0 | Chuẩn bị chỗ cắm | `rvt/nc0-cho-cam` | tip `rvt/test-tong` | xong | `9ebd535` (mã `2a0db12`) | 1143/1143 | CI xanh `48292046228` |
| N0 test | Test N0 | `rvt/nc0-test` | `9ebd535` + quy tắc | xong | `617d620` (mã `03ff160`) | 1148/1148 | CI xanh `48298489496` (lượt 2; test MCP chập chờn net48 `RestartedServer_HasNewPortAndToken`, theo dõi) |
| N1 | Xoay, mirror, lỗ mở, phòng | `rvt/nc1-xoay-phong-lo-mo` | tip `rvt/nc0-test` | xong | `53cc272` (mã `201a72a`) | 1186/1186 | CI xanh `48323795770`; lệnh `rotate_elements`, `mirror_elements`, `create_openings`, `create_rooms`, `list_rooms` |
| N2 | Dầm, mái, cầu thang | `rvt/nc2-dam-mai-cau-thang` | tip `rvt/nc0-test` | xong | `2397eec` (mã `51d617e`) | 1181/1181 | CI xanh `48323256360`; lệnh `create_beams`, `create_roof`, `create_stairs` |
| N3 | View, sheet, bảng thống kê | `rvt/nc3-view-sheet-schedule` | tip `rvt/nc0-test` | đang làm | | | |
| Lượt 1 | N1 xoay, mirror, lỗ mở, phòng; N2 dầm, mái, cầu thang; N3 view, sheet, bảng thống kê; gộp G1; test; khép K1 | | | | | | |
| Lượt 2 | N4 kích thước, tag; N5 kiểm lỗi mô hình; N6 ảnh view, đường CAD; gộp G2; test; khép K2 | | | | | | |
| Lượt 3 | N7 lịch sử chat; N8 gợi ý, làm lại, bảng; N9 ký số, ghi chú MCP Autodesk; gộp G3; test; khép K3 (sau 17c) | | | | | | |
| N10 | Gộp hai làn, chế độ xem trước | | | | | | |
| NT | Test tổng thể đợt nâng cấp, báo cáo | | | | | | |

## Việc còn lại sau chuỗi (ghi dần)

- Chủ dự án thử tay trên Revit thật theo `docs/checklist-gd<N>.md` của từng giai đoạn.
- Chủ dự án duyệt các bảng "Con số chờ chủ dự án duyệt" và "Quyết định tự chọn" (gom ở báo cáo tổng quan).
- Quản lý thiết bị: mức 1 phần B, C làm trong chuỗi (bước 16, 17), phần A, E do luồng máy chủ làm. Việc chỉ chủ dự án làm được (tài khoản Google, tạo Sheet, tạo
  và dán khóa, triển khai web app, repo phát hành) và mức 2 để sau.
