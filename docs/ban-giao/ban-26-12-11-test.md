# Test độc lập: đường `main` của bản 26.12.11

29/12/2026. Agent chưa viết phần nào. Xuất phát `rvt/ban-26-12-11-gop-test` @ `4a02835` (chưa đẩy).

**Kết luận: ĐẠT phần dựng lại được trên máy cloud.** Không tìm ra lỗi mã; không sửa mã. Đường `main` thật vẫn chỉ kiểm được
trên CI Windows.

## Dựng lại đường `main`

Link và khoá công khai giả tự sinh; không đọc Secrets. `script.google.com` và `script.googleusercontent.com` trỏ về chính máy
(mount namespace riêng) trong lúc build và chạy thử.

1. `build.ps1 -Official -RequireInstaller -SkipTests` (pwsh, bản clone tạm, `GITHUB_REF=refs/heads/main`): bốn đời đạt, cả bốn
   in cùng dấu vân tay khoá giả, `out/setup-key/` đủ ba file, bộ cài có `/DNeedKey` biên dịch bằng ISCC 6.7.1.
2. `test-installer.ps1 -OfficialBuild:$true` chạy **thật** trong wine 9 (PowerShell 7.4.6, wine-mono 9.0, nên chương trình phụ
   đã nối chạy được): **RESULT: all checks passed**. Gồm 0, 0b, 1–7, 9, 10a–10d, 11.
   - 0b: mã 7, không ghi gì, nhật ký có `local = NEED_KEY`, dòng thiếu `/KEYCAI`, đúng một câu hỏi.
   - 11: chương trình phụ trong `out/setup-key` (không có file `.config`) trả `NEED_KEY`, cả khi còn file trạng thái rác của
     kịch bản 5.
   - File hosts được trả về đúng nội dung cũ, kể cả ở một lần chạy bị ném lỗi giữa chừng.
3. Sau đó `mark-unverified` rồi `-Restore`, `build.ps1 -PackageOnly -Official` (đường của bước thử ký): đạt.
4. Build lại dự án dùng `AIchatREVIT.Device` mà không có cấu hình (như ảnh giao diện, PDF sau bước build chính thức): DLL mới
   không còn cấu hình máy chủ.
5. `dotnet test` net10.0 với `GITHUB_ACTIONS=true`, `GITHUB_REF=refs/heads/main`: 6510 / 6510. `node --test`: 206 / 206.

Chỗ phải giả trong wine: `Get-CimInstance` (hàm rỗng), `dotnet` (chương trình phụ giả build sẵn trên Linux), chương trình chủ
PowerShell tự viết (console của `pwsh.exe` không chạy trong wine).

## Soi theo ràng buộc

- (a) Máy build không gọi máy chủ thật: bộ cài chính thức chỉ chạy ở 0b (câu `local`), chương trình phụ ở 11 cũng `local`;
  `CheckLocal` không gọi mạng. Test .NET, ảnh giao diện, PDF không dùng cấu hình đã nhúng. Quên `-OfficialBuild` thì không kịch
  bản nào truyền `/KEYCAI` cho file thật, nên vẫn không gọi mạng (suy từ mã, không chạy).
- (b) Mọi kịch bản vẫn chạy, trên cùng `PackageRoot` và số bản; mục 10 chạy.
- (c), (d): đạt như mục 2.

## Chỉ kiểm được trên `main` thật

Kịch bản 8 (tài khoản thường; wine không có `net user`); `Get-CimInstance`; file hosts chặn được trên Windows thật (wine không
đọc hosts của nó, ở đây chặn ở tầng Linux); .NET Framework thật thay wine-mono; PowerShell 7 của runner; hai Secrets thật và dấu
vân tay `8A13-B222-9250-20C9`; ký số (không có chứng thư).

## Ghi nhận, không sửa

- Trên máy riêng mà diệt virus cấm sửa file hosts thì bài thử cài đỏ (dừng an toàn, chưa cài gì).

# Test độc lập lần 2: lượt đọc / ghi trạng thái thiết bị về muộn (`b4ddd77`)

29/12/2026. Agent chưa viết phần nào; nền trước sửa `0312361`. Không sửa `src/`; thêm một bài canh.

**Kết luận: ĐẠT trên máy cloud.** Không tìm ra lỗi mới đáng sửa. Net48 / net8.0 chỉ biên dịch.

## Đọc mã

- Khoá chéo: không. `_gate` chỉ giữ lúc đọc / gán trong bộ nhớ; kho, RSA, đồng hồ, sự kiện đều ở ngoài.
- Treo giao diện: không thêm khoá chờ. Bị chen thì đọc lại thêm một lần (hạn 200 ms), có thể kiểm chữ ký lại.
- Lặp mãi: mỗi lần thử lại nghĩa là luồng khác vừa áp xong; số luồng áp hữu hạn và không áp liên tục.
- Bản cũ đè bản mới: `_state` / `_saved` / `_verified*` chỉ gán trong `TryApplyState`.
- `_storeBroken`: như cũ, thêm việc làm lại thay đổi trên bản mới nhất.

## Hai điểm người viết nêu (dựng bài tạm, chạy trên cả `0312361` và `b4ddd77`)

- Đọc lại hụt, `Read` trả rỗng: hiện "Chờ duyệt" tới lần đọc sau, không ghi đè file (phong bì trên đĩa còn). `Reload` cũ đã
  vậy, gồm cả trong `CheckBeforeTurn` (một lượt bị chặn oan). Có từ trước; sau sửa chỉ thêm một lần đọc khi bị chen. Mức thấp.
- Không giành được khoá file mà bị chen: sau sửa `Status` theo bản trên đĩa ngay (dựng: trả lời Disabled hiện `Active`; trước
  sửa hiện `Disabled`). Lượt chat không đổi: cả trước và sau, `CheckBeforeTurn` đọc lại file nên đều `Active`. Mốc giờ, "đã
  đọc", lần hỏi cuối mất thì được ghi lại ở lượt sau. Việc trả lời của máy chủ không lưu được khi khoá bị giữ quá 3 giây là
  giới hạn có từ trước. Mức thấp, không sửa.

## Bài canh

- `DeviceStaleApplyTests` trên `0312361`: 4 đỏ, 1 xanh (`AWriteThatLosesTheRace_IsStillApplied`, canh hành vi của mã mới).
- Cấy lỗi: bỏ lần kiểm `_applied` đầu, bỏ `_applied++` ở đường nhanh, lấy số sau khi đọc, bỏ `Reload()` sau khi ghi bị chen:
  đều có bài đỏ. Bỏ việc đọc lại trong `Reload` khi bị chen: không bài nào đỏ, nên thêm
  `ANewReadThatLosesTheRace_IsReadAgain` (đỏ khi cấy, xanh trên mã hiện tại và cả `0312361`).
- **Chưa có bài canh** (không chèn được chốt nếu không sửa `src/`): lần kiểm `_applied` thứ hai (sau khi kiểm RSA) và việc làm
  lại trên bản mới ở đường đĩa hỏng.

## Chạy

- Nhóm `Tests.Device` dưới tải (tiến trình ngốn CPU tự khởi động, tắt đúng PID): 22 lượt, 0 đỏ.
- Bài thăm dò tạm lặp kịch bản `ClockTurnedBack_…` (chung một khoá RSA): mã mới 318 499 lượt, 0 sai. Mã cũ 324 274 và 248 222
  lượt cũng 0 sai, tức bài thăm dò **không tái hiện được lỗi cũ**: số lượt này không phải bằng chứng; bằng chứng là các bài
  canh ép thứ tự.

## Kiểm rig test đổi file

Kiểm độc lập bản sửa `a423a9a` (trước sửa `e5f895b`). net10.0 trên Linux, 4 nhân; chưa chạy net48 / net8.0 (chỉ biên dịch),
chưa thử Revit thật.

**Đọc diff:** không đụng `src/`; không dòng kiểm tra nào bị bớt hay đổi; không thêm `Sleep` hay thử lại. Móc `_whileQueued` /
`_whileWaiting` vẫn chạy ở cùng thời điểm (lượt `Execute` của lệnh kế). Đổi file lúc thẻ đang mở vẫn gán ngay. `WhenIdle` có hạn
20 giây, không treo.

**Một chỗ còn hở, đã sửa (chỉ 3 dòng ở 2 file test):** `cardOpen` đọc `_card.IsOpen`. `Choose` trả lời lệnh trước rồi mới tắt
`IsOpen`, nên test có thể nhận kết quả khi `IsOpen` còn `true`, gán ngay, và vòng `Drain` cũ lại vớt lệnh mới. Dựng được bằng chèn
chờ tạm (150 ms trong `DrainCore`, 300 ms trong `Choose` sau `Resolve`): 6 bài đỏ, trong đó 3 bài do đua này
(`Refused_ThenBackToA_…`, `Continue_FollowsTheFileOfTheLastWrite_…`, `Accepted_TheTurnTreatsBAsRight_…`); 3 bài còn lại đỏ cả khi
chỉ chèn chờ ở `Choose` (do chính phép chèn). Đổi sang `_card.HasPendingCard` (tắt ngay khi thẻ được trả lời, đọc có khoá): chỉ
còn 3 bài do phép chèn. Ngoài phép chèn, khe này chưa thấy đỏ tự nhiên.

**Tái hiện lỗi gốc** (chèn `if (ran > 0) Thread.Sleep(150);`, cả bộ):

- `e5f895b`: đỏ 9 / 6516: `SwitchedFileTests.CheckShow_…`; `FileAtSendTests.Refused_ThenBackToA_…`, `SkillDraftRequest_…`,
  `RunForReal_AfterAPreviewWithNoFile_…`, `SameFile_…`, `Continue_…`, `Accepted_…`;
  `SwitchedFileHttpTests.Preview_SameFileBehavesAsBefore_…`; `VeShopTongTests.TwoProjects_…` (mục trên đo 8, vì bài `VeShopTong`
  này chỉ lộ tuỳ máy);
- `a423a9a`: 6516 / 6516. Sau sửa thêm: nhóm `DoiFile` + `VeShopTong` 46 / 46.

**Cấy lỗi sản phẩm** (nhóm `DoiFile` + `VeShopTong`, 46 bài; số bài đỏ, tên bài giống hệt nhau giữa `e5f895b`, `a423a9a` và bản
sửa thêm):

| Lỗi cấy | Đỏ |
| --- | --- |
| Bỏ `DocumentGuard.Check` ở `ToolService` | 3 |
| Bỏ cả bốn `DocumentGuard.Check` ở `ToolContext` | 10 |
| Bỏ cả hai chỗ trên | 15 |
| Bỏ thẻ hỏi đổi file (`FileSwitchGate.Check`) | 19 |
| Bỏ kiểm file sau khi thẻ đổi file đóng | 1 |
| Bỏ kiểm file sau thẻ ở đường ghi dữ liệu dự án (phép thay dòng 243 của `ToolContext`) | 1 |
| Không nhớ khách đã từ chối file (`turn.Refuse`) | 2 |
| Không nhớ khách đã đồng ý file (`turn.Allow`) | 5 |

**Lượt chạy** (dưới tải = 8 tiến trình ngốn CPU tự khởi động, đã tắt đúng PID):

| Mã | Lượt | Đỏ |
| --- | --- | --- |
| `a423a9a` | cả bộ dưới tải: 8 | 0 (6516 mỗi lượt) |
| `a423a9a` | nhóm `DoiFile` + `VeShopTong` dưới tải: 110 | 0 (46 mỗi lượt) |
| sau sửa thêm | nhóm trên dưới tải: 100 | 0 |
| sau sửa thêm | cả bộ dưới tải: 1; không tải: 1 | 0 (6516) |

`-p:AllTestFrameworks=true` biên dịch đủ net48, net8.0, net10.0: 0 lỗi.

**Máy khách** (đọc từ `McpHost.cs`, `RevitBackend.cs`, `ToolService.cs`, `ToolContext.cs`, `DocumentGuard.cs`; **chưa thử trên
Revit thật**): mỗi lượt `Execute` dùng tài liệu đang xem lúc lượt bắt đầu cho mọi lệnh vớt trong lượt đó. Lệnh ghi và xuất bị từ
chối nếu tài liệu đó khác file lúc lệnh tới hoặc khác file đang xem (đọc trực tiếp từ Revit). Lệnh đọc không qua chốt: nếu Revit
cho khách đổi file trong lúc một thẻ đang chờ, lệnh đọc vớt trong cùng lượt về lý thuyết đọc file cũ. Chưa biết Revit có cho đổi
file lúc đó không.
