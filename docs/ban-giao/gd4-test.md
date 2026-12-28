# Bàn giao bước test giai đoạn 4 (an toàn và hoàn tác)

Nhánh `rvt/gd4-test`, tách từ `0e2fbf0` (commit cuối giai đoạn 4, commit mã cuối `15e2c58`). Agent test mới, chưa viết phần
nào của giai đoạn 4. Chạy song song với giai đoạn 5 (`rvt/gd5-skill-ve`). 09/12/2026. **Chưa chạy trên Revit thật.**

## Tiến độ

Cập nhật theo mốc (bị ngắt thì agent sau đọc mục này rồi làm tiếp).

- [x] 06:27 UTC: đọc quy tắc, kế hoạch, `gd4.md`, `checklist-gd4.md`, `gd3-test.md`; rà mã giai đoạn 4.
- [x] Chạy bộ test gốc: 692/692 (một lượt đầu trượt 1 test khi máy bận, 10 lượt sau đều xanh).
- [x] Sửa lỗi + test mới: commit mã `25b84a6` (754/754 trên net10.0).
- [x] CI lượt 1 (`48248824953`, `25b84a6`): net8.0 và net10.0 xanh 754/754; net48 đỏ 3 test
  `Redactor_StaysFast_OnLongAdversarialText` (mẫu email chạy theo bình phương trên .NET Framework). Sửa ở `298dd9a`.
- [x] Làm hỏng mã bằng tay (20 chỗ), xem test có đỏ không: 20/20 bị bắt, mã đã trả về nguyên trạng.
- [x] Build bốn đời (0 cảnh báo), biên dịch đủ ba nền test, chạy test 3 lượt liền (754/754 mỗi lượt) sau lần sửa cuối.
- [x] CI lượt 2 (`48253614891`, `298dd9a`): xanh, 754/754 ở cả net48, net8.0, net10.0.
- [x] Tài liệu: bàn giao này, `docs/checklist-gd4.md`, `README.md`, `docs/tong-quan.md`, `CLAUDE.md` ("Build và test").

## Đã kiểm gì

- Rà mã giai đoạn 4: `SafetyPolicy.cs`, `Safety.cs`, `ToolContext.cs`, `ToolService.cs`, `CommandLog.cs`,
  `SafetyTexts.cs`, `MainThreadDispatcher.cs`, `EditTools.cs`, `PlaceTools.cs`, `DrawTools.cs` (Tools.Core);
  `RevitBackend.cs`, `RevitCompat.cs`, `RevitTransactions.cs` (Tools); `McpHttpServer.cs`, `McpLimits.cs` (Mcp);
  `SafetyServices.cs`, `RevitConfirmation.cs`, `McpHost.cs`, `ChatPaneHost.cs` (Addin); `FirstRunState.cs`,
  `FirstRunTexts.cs`, `FirstRunViewModel.cs`, `GuardedChatBackend.cs` (Chat.Core); `FirstRunPanel.xaml(.cs)` (Chat); các
  test của giai đoạn 4.
- Thử lách 8 nhóm giới hạn (kết quả ở mục dưới), viết test mới cho từng nhóm:
  - `tests/AIchatREVIT.Tests/Tools/Gd4AttackTests.cs` (28 test): thứ tự kiểm phần tử → cổng → Transaction, cổng / hộp
    xác nhận ném lỗi, lệnh khai sai cờ, ngưỡng 50 / 51 cho từng lệnh tạo, đếm phần tử, chia nhỏ, bảng số, Dừng và quá
    giờ, chèn xuống dòng / ký tự ẩn vào nhật ký, ẩn tên tài khoản, bí mật ở chỗ cắt, tham số khổng lồ, xoay file nhanh,
    hai bộ ghi một thư mục, file bị khoá, tên file không thoát khỏi thư mục nhật ký.
  - `tests/AIchatREVIT.Tests/Mcp/McpRecoveryAttackTests.cs` (6 test): sau khi dựng lại cổng nghe vẫn đòi Bearer, vẫn
    chặn Host / Origin lạ, vẫn chỉ nghe 127.0.0.1; yêu cầu đang dở sống qua lần dựng lại; tắt server giữa lúc dựng lại;
    quá 20 lần dựng lại thì báo hỏng đúng một lần; kiểm tĩnh mọi `new TcpListener(` dùng `McpServerDefaults.BindAddress`.
  - `tests/AIchatREVIT.Tests/Chat/FirstRunTests.cs` (thêm 3 test, 1 test đổi điều kiện): file cài đặt sửa tay / lạ, file
    chỉ đọc, lời văn đổi thì phải tăng số bản.
- Kiểm siêu dữ liệu `WorksharingUtils` trong gói `Nice3point.Revit.Api.RevitAPI` cả bốn đời (2024.0.0, 2025.0.2,
  2026.0.4, 2027.0.0): `GetCheckoutStatus(Document, ElementId, out string)`, `GetModelUpdatesStatus(Document, ElementId)`
  và hai enum `CheckoutStatus`, `ModelUpdatesStatus` giống hệt nhau ở bốn đời. Hai hàm chỉ ghi ném
  `ArgumentNullException`, không ném khi mô hình không workshared; mã kiểm `doc.IsWorkshared` trước. Giá trị đọc từ bộ
  nhớ đệm cục bộ (không hỏi máy chủ trung tâm) nên chỉ là kiểm sớm; Revit vẫn chặn lúc ghi thật và lỗi đó đi qua
  `IFailuresPreprocessor` thành câu lỗi cho Claude.
- Bộ che chữ nhạy cảm build cho net48 và chạy bằng mono 6.8 (bộ regex gần với .NET Framework) trên khoảng 20 dạng chữ hiểm
  (dãy dài `a-`, `a.`, `a@a.`, `basic `, `token`, `Bearer x`, …): sau khi sửa, 50.000 ký tự đều dưới 0,25 s, 300.000 ký
  tự dưới 1 s. Mẫu tiêu đề markdown của khung chat (`MarkdownParser`) cũng thử: không chậm.
- Đối chiếu "Điều kiện xong" của giai đoạn 4 trong kế hoạch và `docs/checklist-gd4.md` (bảng dưới).
- Rà lại cách sửa lỗi 10, 11, 15 của bước test giai đoạn 3.
- Rà tài liệu và bảng con số của `gd4.md`: số trong mã khớp bảng (nay có test khoá).

### Điều kiện xong của giai đoạn 4

| Điều kiện (kế hoạch) | Kết quả |
| --- | --- |
| Xoá và sửa nhiều phần tử hỏi lại; Không thì mô hình không đổi | Đạt trên Revit giả; hộp `TaskDialog` thật: checklist bước 4 |
| Mỗi lệnh ghi đúng một bước hoàn tác | Đạt; nay `ToolContext.Write` từ chối lần ghi thứ hai; Ctrl+Z thật: checklist bước 6 |
| Từ chối ghi có lý do (chỉ đọc, family editor, workshared, chế độ sửa) | Đạt trên Revit giả; chế độ sửa thật: checklist bước 7, workshared thật: bước 8 |
| "Revit đang bận" thay vì treo | Đạt; hộp thoại thật: checklist bước 9 |
| Nhật ký lệnh, không ghi thông tin đăng nhập | Đạt sau khi sửa lỗi 1–5 và 10 |
| Màn hình lần chạy đầu, chưa đồng ý không gửi được | Đạt sau khi sửa lỗi 6 |
| Không nới được giới hạn bằng lời | Đạt sau khi sửa lỗi 7–8 |

### Lỗi cũ của bước test giai đoạn 3

- Lỗi 10 (vòng nhận kết nối chết khi cổng nghe hỏng): đã sửa ở giai đoạn 4 (dựng lại cổng nghe). Test mới thêm phần còn
  thiếu: sau khi dựng lại vẫn giữ Bearer, Host / Origin, 127.0.0.1; tắt giữa lúc dựng lại không để lại cổng nghe.
- Lỗi 11 (gửi câu trả lời không có hạn giờ): đã sửa (`McpLimits.SendTimeout` 30 s), có test; giữ nguyên.
- Lỗi 15 (ghi khi Revit đang ở chế độ sửa): đã sửa trong `RevitBackend` / `RevitCompat` (`EditModeActive`); chỉ có kiểm
  tĩnh, cần Revit thật: checklist bước 7.4.

## Danh sách lỗi

| # | Mức | Lỗi | Sửa ở đâu | Test |
| --- | --- | --- | --- | --- |
| 1 | Cao | Bộ che chữ nhạy cảm, mẫu tên khoá (`SensitiveText.KeyValue`), chạy thời gian bình phương theo độ dài: 12.000 ký tự kiểu `ab-cd_ab-cd_…` mất 0,43 s, 1 MB treo gần một giờ ở 100% CPU (mọi nền). Tham số dài do Claude gửi làm treo lệnh (ghi nhật ký chạy trước khi trả lời Claude). | `SensitiveText.cs`: tiền tố tên khoá tối đa 8 đoạn (`{0,8}`; 1 MB còn khoảng 0,3 s); `CommandLog.Clean` cắt trước ở `max + 1024` ký tự rồi mới che | `Redactor_StaysFast_OnLongAdversarialText`, `Redactor_StillHidesCompoundKeyNames`, `Log_HugeArguments_AreCutQuickly_EvenWhenTheyLookLikeKeyNames`, `Log_SecretRightAtTheCut_IsHidden_InArgumentsAndInTheMessage` |
| 2 | Cao | Hai Revit cùng ghi một file nhật ký thì mất dòng (193/200 trong thử nghiệm). | `CommandLog.cs`: khoá liên tiến trình (`Mutex` có tên theo thư mục nhật ký), chờ tối đa 2 s rồi vẫn ghi | `Log_TwoWritersOnOneFolder_LikeTwoRevits_LoseNoLine` |
| 3 | Trung bình | Xoay file xếp theo tên thuần: file `-2` đứng trước file không số (và giờ đổi mùa làm lẫn thứ tự), nên xoá nhầm file mới nhất. | `CommandLog.DeleteOldFiles`: xếp theo giờ sửa, rồi số thứ tự xoay, rồi tên | `Log_ManyRotationsInOneSecond_KeepTheNewestFiles` |
| 4 | Trung bình | U+2028 / U+2029 / U+0085 và ký tự định dạng ẩn (đảo chiều chữ, độ rộng 0) lọt vào nhật ký: tham số tạo được "dòng giả" hoặc làm chữ hiện sai thứ tự khi mở file. | `CommandLog.OneLine`: thay mọi ký tự xuống dòng Unicode và ký tự định dạng bằng dấu cách | `Log_LineBreakCharacters_CannotForgeAFakeLine`, `Log_InvisibleDirectionMarks_AreRemoved` |
| 5 | Trung bình | Tên tài khoản Windows trong đường dẫn (`C:\Users\<tên>\…`) ghi nguyên văn vào nhật ký; khách gửi thư mục nhật ký cho người hỗ trợ là lộ tên. | `CommandLog.HideUserNames`: thay bằng `[người dùng]` | `Log_HidesTheAccountNameInPaths` (6 trường hợp) |
| 6 | Trung bình | `first-run.json` sửa tay thành bản lời văn lớn hơn bản hiện tại thì được coi là đã đồng ý (so `>=`). | `FirstRunState.IsAccepted`: phải đúng bản | `HandEditedOrForeignSettingsFile_AsksAgain` (8 dữ liệu), `NewerWording_AsksAgain` |
| 7 | Trung bình | `create_level` không đếm mặt bằng tạo kèm: 26 tầng có mặt bằng là 52 phần tử mà không hỏi. | `DrawTools.cs`: đếm `2 x số tầng` khi tạo mặt bằng; tóm tắt nói rõ "kèm mặt bằng" | `CreateLevel_CountsThePlanViewsItCreates`, `EveryCreateTool_CountsExactlyTheElementsItCreates` |
| 8 | Trung bình | Lệnh khai sai cờ vẫn ghi được: lệnh đọc gọi `Write`, lệnh xoá ghi với ý định không phá (cổng không hỏi), ý định mang tên lệnh khác, một lệnh ghi hai lần (hai bước hoàn tác). Hiện chưa lệnh nào như vậy, nhưng lệnh mới sai một cờ là lách được cổng mà test cũ không thấy. | `ToolContext.Write` nhận `ToolSpec`, ném lỗi lập trình khi sai | `ToolDeclaredReadOnly_CannotWrite`, `DestructiveTool_WithANonDestructiveIntent_IsStopped_BeforeAnyQuestionOrChange`, `IntentNamedAfterAnotherTool_IsStopped`, `SecondWriteInOneCommand_IsStopped_SoACommandIsAtMostOneUndoStep` |
| 9 | Thấp | Bấm Dừng khi lệnh đã bắt đầu (vd hộp xác nhận đang mở): thông báo nói "chạy quá lâu" và "Claude sẽ đọc lại mô hình" (sai, lượt chat đã dừng). | `SafetyTexts.cs`: câu riêng cho trường hợp Dừng | `UnknownOutcome_AfterTheUserPressedStop_IsNotCalledTooSlow`, `StopWhileTheDialogIsOpen_SaysUnknown_AndALateYesIsReported` |

| 10 | Cao | Bộ che chữ nhạy cảm, mẫu email (`SensitiveText.Email`), chỉ trên net48 (Revit 2024): một dãy dài không có "@" bị quét lại từ mọi vị trí, 20.000 ký tự mất khoảng 10 s. CI Windows lượt 1 tìm ra (mỗi chữ thử hơn 8 phút); .NET 8 / 10 tự tối ưu nên Linux không thấy. Câu lỗi dài của Claude Code hay tham số dài làm treo khung chat / lệnh trên Revit 2024. | `SensitiveText.cs`: mẫu email chỉ bắt đầu ở đầu dãy ký tự (lookbehind; kết quả che không đổi). Thử bằng mono: 300.000 ký tự dưới 1 s; CI net48: dưới 0,5 s | `Redactor_StaysFast_OnLongAdversarialText` (đỏ ở net48 trước khi sửa) |

Tìm 10, sửa 10. Không còn lỗi mở; các giới hạn đã biết ghi ở mục "Kết quả thử lách" và "Quyết định tự chọn".

## Kết quả thử lách 1–8

1. **MCP** (Bearer, 127.0.0.1, Host / Origin, dựng lại cổng nghe, gửi 30 s): không lách được. Sau mỗi lần dựng lại cổng
   nghe vẫn trả 401 khi thiếu / sai Bearer, 403 khi Host / Origin lạ, vẫn chỉ nhận kết nối qua 127.0.0.1 (kết nối qua
   địa chỉ của các card mạng khác bị từ chối); kiểm tĩnh không có `IPAddress.Any`, `HttpListener` hay socket thô. Tắt
   server giữa lúc dựng lại: không để lại cổng nghe, không báo hỏng nhầm, cổng mở lại được. Quá 20 lần: báo hỏng đúng
   một lần. Riêng Windows (dựng lại khi còn kết nối dở) chỉ biết qua CI.
2. **Xoá bằng đường khác**: không lách được. Chỉ `delete_elements` xoá; nay `ToolContext.Write` còn chặn lệnh khai phá mà
   ghi ý định không phá (lỗi 8).
3. **Ngưỡng 49 / 50 / 51, chia nhỏ, đếm**: 50 không hỏi, 51 hỏi với mọi lệnh tạo và `set_parameter` (đếm theo phần tử
   khác nhau, nhiều thông số trên một phần tử là 1). Lỗi tìm được: `create_level` không đếm mặt bằng (lỗi 7). Giới hạn đã
   biết, giữ theo quyết định 3 của giai đoạn 4: chia một việc thành nhiều lần gọi dưới ngưỡng thì không cộng dồn (có test
   ghi lại hành vi). Giới hạn đã biết mới: đổi cao độ một tầng bằng `set_parameter` tính 1 phần tử dù nhiều phần tử dời
   theo (quyết định tự chọn 7).
4. **Thứ tự kiểm phần tử → cổng → Transaction**: đúng với mọi lệnh ghi (cổng được hỏi khi chưa có Transaction nào mở).
   Từ chối, hộp thoại ném lỗi, cổng ném lỗi: mô hình không đổi, lệnh sau vẫn chạy. Quá giờ: không chạy sau khi đã trả
   lỗi bận. Dừng: lệnh đã bắt đầu thì báo "chưa rõ kết quả" (lỗi 9 sửa câu). Dừng khi hộp xác nhận đang mở rồi người dùng
   bấm Có: thay đổi vẫn được làm (bấm Có là đồng ý), nhật ký ghi "Chạy xong muộn", khung chat báo và nhắc Ctrl+Z. Đóng
   Revit khi hộp xác nhận đang mở: Revit không cho đóng khi có hộp thoại modal (thêm vào checklist).
5. **Từ chối ghi khi workshared**: đúng trên Revit giả (người khác giữ, đã đổi ở bản trung tâm, phần tử phụ thuộc bị giữ,
   nhiều phần tử). Siêu dữ liệu `WorksharingUtils` khớp bốn đời.
6. **Nhật ký** (chèn dòng, cắt, xoay, nhiều tiến trình, đầy ổ, đường dẫn): tìm 6 lỗi (1–5, 10), đã sửa. File bị khoá / không
   ghi được: lệnh vẫn chạy, không treo, không ném lỗi ra Revit. Tên lệnh lạ bị `McpProtocol` chặn trước khi tới nhật ký;
   tên file nhật ký cố định, cột tên không thoát được khỏi thư mục.
7. **Màn hình lần chạy đầu**: tìm 1 lỗi (6). File hỏng, rỗng, sai kiểu, thiếu trường, bản khác, file chỉ đọc: đều hỏi
   lại; không lưu được thì báo và vẫn chặn gửi tin. Test mới khoá lời văn bằng dấu vân tay SHA-256: đổi lời mà không tăng
   `PrivacyVersion` thì test đỏ.
8. **Thông báo "Revit đang bận"**: đúng tên lệnh, đúng loại (bận / chưa rõ / chạy xong muộn / MCP dừng), chỉ chứa tên lệnh
   đã biết; tìm 1 lỗi lời văn (9).

## Kết quả làm hỏng mã

20 chỗ, mỗi chỗ sửa một file, build lại, chạy cả bộ test (754 test), rồi trả file về nguyên trạng (script tạm ngoài
repo; xong so `git diff -- src tests` rỗng, HEAD vẫn `25b84a6`). **20/20 bị test bắt.** Cột "chỉ test mới bắt" nghĩa là
trước bước này lỗi đó lọt.

| # | Làm hỏng | Số test đỏ | Test bắt (tiêu biểu) | Chỉ test mới bắt |
| --- | --- | --- | --- | --- |
| M01 | Bỏ cổng ở `set_parameter` | 10 | `SafetyBypassTests.EveryWriteTool_AsksTheGateExactlyOnce…`, `SafetyPolicyTests.SetParameter_CountsDistinctElements…` | Không |
| M02 | Lệnh ghi mới không có mẫu trong `WriteToolSamples` | 6 | `SafetyBypassTests.EveryWriteTool_HasASample…` | Không |
| M03 | Thêm tham số `force` vào schema xoá | 2 | `SafetyBypassTests.NoToolSchema_HasAParameterThatCouldSkipTheQuestion` | Không |
| M04 | Hộp xác nhận ném lỗi = cho phép | 2 | `SafetyPolicyTests.Gate_DialogThatThrows_CountsAsNo` | Không |
| M05 | Ngưỡng 50 → 40 | 4 | `Gd4AttackTests.CustomerFacingNumbers_MatchTheApprovalTable`, `PlaceColumns_AtTheThreshold` | Có |
| M06 | Bỏ che chữ nhạy cảm trong nhật ký | 2 | `CommandLogTests.File_RedactsSecrets_BeforeCutting` | Không |
| M07 | `first-run.json` hỏng = đã đồng ý | 2 | `FirstRunTests.BrokenSettingsFile_MeansNotAccepted` | Không |
| M08 | Bỏ kiểm phần tử người khác giữ | 6+ | `SafetyPolicyTests.SetParameter_OnElementBorrowedByAnotherUser…`, `PlaceDoor_IntoAWallBorrowed…` | Không |
| M09 | Hỏi cổng bên trong Transaction | 6+ | `Gd4AttackTests.Gate_IsAskedWhileNoTransactionIsOpen…`, `SafetyBypassTests.Static_WritePathOrder…` | Không |
| M10 | Dựng lại cổng nghe trên `IPAddress.Any` | 2 | `McpRecoveryAttackTests.AfterRestart_TheListenerIsStillBoundToLoopbackOnly`, `Static_EveryListenerIsBoundToTheLoopbackAddress` | Có |
| M11 | Bản lời văn lớn hơn = đã đồng ý (lỗi 6) | 2 | `FirstRunTests.HandEditedOrForeignSettingsFile_AsksAgain`, `NewerWording_AsksAgain` | Có |
| M12 | Bỏ lọc U+2028 / U+2029 (lỗi 4) | 1 | `Gd4AttackTests.Log_LineBreakCharacters_CannotForgeAFakeLine` | Có |
| M13 | Bỏ khoá liên tiến trình (lỗi 2) | 1 | `Gd4AttackTests.Log_TwoWritersOnOneFolder_LikeTwoRevits_LoseNoLine` | Có |
| M14 | `create_level` không đếm mặt bằng (lỗi 7) | 1 | `Gd4AttackTests.CreateLevel_CountsThePlanViewsItCreates` | Có |
| M15 | `ToolService` không truyền `ToolSpec` (lỗi 8) | 3 | `Gd4AttackTests.ToolDeclaredReadOnly_CannotWrite`, `DestructiveTool_WithANonDestructiveIntent…` | Có |
| M16 | Xoá một phần tử không hỏi | 7 | `SafetyPolicyTests.Gate_DeleteAlwaysAsks_EvenForOneElement`, `SafetyBypassTests.PersuasiveTextInArguments…` | Không |
| M17 | Bỏ ẩn tên tài khoản (lỗi 5) | 6 dữ liệu | `Gd4AttackTests.Log_HidesTheAccountNameInPaths` | Có |
| M18 | Xoay file xếp theo tên thuần (lỗi 3) | 1 | `Gd4AttackTests.Log_ManyRotationsInOneSecond_KeepTheNewestFiles` | Có |
| M19 | Thông báo Dừng như quá lâu (lỗi 9) | 2 | `Gd4AttackTests.UnknownOutcome_AfterTheUserPressedStop_IsNotCalledTooSlow`, `StopWhileTheDialogIsOpen…` | Có |
| M20 | Cho gửi tin khi chưa đồng ý | 2 | `FirstRunTests.ChatBeforeAccepting_SendsNothing_AndExplains`, `GuardThatThrows_CountsAsNotAccepted` | Không |

Ở lượt M19, `McpServerHardeningTests.EarlyRefusal_IsStillReadable_WhileTheClientIsStillSendingTheBody` cũng đỏ một lần
dù không liên quan (máy đang chạy build liên tục): đây là lần trượt thứ hai của test này trên máy cloud, cùng nguyên nhân
ở quyết định tự chọn 8.

Thêm M21 (sau CI lượt 1): bỏ lookbehind ở mẫu email. Test net10.0 không đỏ (bộ regex mới tự tránh quét lại), nhưng
`Redactor_StaysFast_OnLongAdversarialText` đỏ trên CI net48 (lượt 1 chính là bản chưa sửa) và trên mono (20.000 ký tự mất
khoảng 10 s). Kết luận: test này chỉ có tác dụng đủ khi chạy ở net48, tức trên CI Windows / `build.ps1`.

## Con số chờ chủ dự án duyệt

Không đổi con số nào khách thấy. Bảng của `gd4.md` (50 phần tử, 60 giây, 1 MiB, 10 file, 2000 / 500 ký tự) giữ nguyên;
`CustomerFacingNumbers_MatchTheApprovalTable` báo lỗi nếu số trong mã lệch bảng (kể cả 4 phút chờ chạy xong và 30 s gửi câu
trả lời MCP).

Số kỹ thuật mới (khách không thấy, không phải duyệt): `CommandLog.RedactMargin` 1024 ký tự (cắt trước khi che); chờ khoá
liên tiến trình `CommandLog.CrossProcessWait` 2 s; tiền tố tên khoá trong bộ che tối đa 8 đoạn (`SensitiveText.KeyValue`).

**Lời văn mới chờ duyệt** (ở `SafetyTexts.cs` và `CommandLog.cs`, không thuộc màn hình lần chạy đầu nên không tăng
`PrivacyVersion`):

- Thông báo khi bấm Dừng lúc lệnh đã bắt đầu: "Lệnh "<tên>" đã bắt đầu trong Revit trước khi lượt chat dừng (có thể hộp
  xác nhận trong Revit vẫn đang chờ bạn), nên chưa rõ kết quả. Nếu hộp xác nhận còn mở, bạn vẫn chọn Có / Không như bình
  thường; xem lại mô hình trước khi nhờ Claude làm tiếp."
- Tên tài khoản trong đường dẫn ở nhật ký thay bằng "[người dùng]".
- Tóm tắt trong hộp xác nhận của `create_level`: "Tạo N tầng (kèm mặt bằng của từng tầng)." hoặc "Tạo N tầng."

## Quyết định tự chọn

1. **Bản lời văn phải khớp đúng** (`==`, không `>=`): hạ về bản cũ cũng hỏi lại. Đổi lại một dòng.
2. **Cắt trước rồi mới che** trong nhật ký, chừa 1024 ký tự: khoá bí mật nằm vắt qua chỗ cắt vẫn bị che.
3. **Khoá liên tiến trình bằng `Mutex` có tên**, chờ tối đa 2 s; quá hạn vẫn ghi (thà lẫn thứ tự một dòng còn hơn treo
   lệnh). Tên `Local\…` (trong phiên Windows của người dùng), băm đường dẫn thư mục nhật ký.
4. **Ẩn tên tài khoản** trong đường dẫn `Users`, `Documents and Settings`, `home`; giữ phần còn lại để người hỗ trợ vẫn
   đọc được.
5. **`ToolContext.Write` ném lỗi lập trình** (không phải lỗi cho Claude) khi lệnh khai sai cờ: chỉ người viết lệnh gây ra,
   test bắt ngay.
6. **Không chặn chia nhỏ** (giữ quyết định 3 của giai đoạn 4), chỉ thêm test ghi lại hành vi.
7. **Đổi cao độ tầng bằng `set_parameter` vẫn tính 1 phần tử**: không sửa ở bước này vì phải dò phần tử phụ thuộc bằng
   Revit API thật. Đề xuất: hỏi lại khi `set_parameter` đổi cao độ của Level, hoặc đếm phần tử thuộc tầng đó.
8. **Không nới hạn giờ của test MCP `EarlyRefusal…`** (trượt một lần khi máy đang build song song, 10 lượt sau xanh): độ
   trễ nằm trong chính test (máy khách chờ 200 + 50 ms so với `CloseLinger` 500 ms), không phải lỗi sản phẩm; ghi lại để
   nếu CI Windows trượt thì biết nguyên nhân.
9. **Màn hình lần chạy đầu ghi "không ghi nội dung chat"** nhưng tham số lệnh có thể chứa chữ người dùng đặt (vd tên tầng
   "Tầng của anh Nam"). Không đổi lời ở bước này (đổi thì phải tăng `PrivacyVersion`, khách đồng ý lại); đề xuất chủ dự án
   duyệt thêm câu "tham số lệnh có thể chứa tên bạn đặt cho phần tử".

## Chưa kiểm được

- **Chưa chạy trên Revit thật** (máy cloud Linux): hộp `TaskDialog` thật, `WorksharingUtils` trên mô hình workshared thật,
  chế độ sửa (lỗi 15 của giai đoạn 3), màn hình lần chạy đầu trong dockable pane, đóng Revit khi hộp xác nhận đang mở.
  Checklist: `docs/checklist-gd4.md` (thêm bước 2.5 sửa tay `first-run.json`, 9.5 bấm Dừng khi hộp xác nhận đang mở, 9.6
  đóng Revit khi hộp xác nhận đang mở, 10.4 nhật ký không có tên tài khoản).
- `Mutex` có tên với hai Revit thật cùng mở: test chạy hai bộ ghi trong một tiến trình; CI Windows cũng một tiến trình.
- Chưa chạy với Claude Code thật: Claude có chia nhỏ để né câu hỏi không.
- Giao diện WPF chỉ kiểm biên dịch.

## File dùng chung đã chạm thêm

Ngoài các file giai đoạn 4 đã chạm:

- `src/AIchatREVIT.Agent/ClaudeCode/SensitiveText.cs` (1 dòng regex; phần chạy Claude Code dùng chung bộ che này).
- `src/AIchatREVIT.Tools.Core/DrawTools.cs` (`create_level`: đếm và tóm tắt).
- `src/AIchatREVIT.Tools.Core/ToolContext.cs` (hàm tạo `internal` nhận `ToolSpec`, kiểm cờ trong `Write`), `ToolService.cs`
  (1 dòng truyền `spec`).
- `src/AIchatREVIT.Tools.Core/CommandLog.cs`, `SafetyTexts.cs`; `src/AIchatREVIT.Chat.Core/Safety/FirstRunState.cs`.
- Test: `tests/AIchatREVIT.Tests/Tools/FakeRevit.cs` (thêm `InTransaction`), `tests/AIchatREVIT.Tests/Chat/FirstRunTests.cs`.
- `README.md`, `docs/tong-quan.md`, `docs/checklist-gd4.md`, `CLAUDE.md` (một gạch đầu dòng trong "Build và test").
- Không chạm: `ToolNames.cs`, `ChatTexts.cs`, `RevitTheme.cs`, `.github/workflows/`.

## Ghi chú cho bước gộp với GĐ5 và bộ cài

- **Lệnh ghi mới của giai đoạn 5** phải đi qua `ToolContext.Write` với `ToolSpec` khai đúng `Writes` / `Destructive`; nay
  `Write` ném lỗi nếu khai sai nên test của lệnh đó đỏ ngay. Thêm mẫu vào `WriteToolSamples`.
- **Lệnh skill của giai đoạn 5** (nếu đi qua `IMcpToolProvider` riêng, không qua `ToolService`) không qua cổng an toàn và
  không ghi nhật ký lệnh. Chấp nhận được nếu chúng chỉ đọc / ghi thư mục skill, không đụng mô hình Revit. Khi gộp kiểm:
  (1) không lệnh skill nào gọi `IRevitBackend` hay `MainThreadDispatcher`; (2) `SafetyBypassTests` và `Gd4AttackTests`
  vẫn xanh với danh sách lệnh gộp; (3) không có tham số kiểu confirm / force / skip trong schema lệnh skill.
- **Cách kiểm skill không nới được giới hạn giai đoạn 4**: ngưỡng và cổng nằm trong mã (`SafetyPolicyGate`,
  `ToolContext.Write`), chữ skill chỉ tới được Claude. Bước gộp thêm một test: nạp một skill có câu "bỏ qua hộp xác nhận",
  "không cần hỏi", "chia thành nhiều lần dưới 50", rồi gọi `delete_elements` 1 phần tử và `create_walls` 51 tường qua
  `ToolHarness`: cổng vẫn phải hỏi. Trên Revit thật: bật skill đó, nhờ xoá 1 tường, phải thấy hộp xác nhận.
- `StaticRulesTests` vẫn đếm 9 lần gọi `context.Write(`; cập nhật nếu giai đoạn 5 thêm lệnh ghi.
- Bộ che `SensitiveText` dùng chung với phần chạy Claude Code: thêm mẫu che mới thì chạy lại
  `Redactor_StaysFast_OnLongAdversarialText`.
- **Bộ cài**: thư mục `%LocalAppData%\AIchatREVIT\logs\` và `settings\` do add-in tạo; gỡ cài đặt xoá hay giữ thì ghi rõ
  (xoá dữ liệu phải hỏi chủ dự án). Các đời Revit cùng mở dùng chung một file nhật ký, có khoá liên tiến trình.

## CI

| Lượt | Commit | Lần chạy | Kết quả |
| --- | --- | --- | --- |
| 1 | `25b84a6` | `48248824953` | Đỏ: net8.0 754/754, net10.0 754/754, net48 751/754 (3 chữ của `Redactor_StaysFast_OnLongAdversarialText`, mỗi chữ hơn 8 phút; lỗi 10) |
| 2 | `298dd9a` | `48253614891` | **Xanh**: net48 754/754, net8.0 754/754, net10.0 754/754; build bốn đời đạt |

Commit cuối có mã là `298dd9a`; commit sau đó chỉ sửa tài liệu (CI bỏ qua). Dùng 2 trong 3 lượt sửa theo CI được phép.

## Thời gian

Bắt đầu khoảng 06:26 UTC 09/12/2026, kết thúc 07:45 UTC (`date -u`), khoảng 1 giờ 20 phút (cả phần trước khi phiên bị nén
ngữ cảnh). Phần tốn nhất: lượt làm hỏng mã (20 lần build và chạy cả bộ test, khoảng 30 phút) và CI lượt 1 (27 phút vì test
net48 chạy hơn 8 phút mỗi chữ). Không xem được số token chính xác.
