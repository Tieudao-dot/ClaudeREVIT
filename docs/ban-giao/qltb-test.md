# Bàn giao — test quản lý thiết bị mức 1 (bước 17)

Bước 17 của chuỗi cloud, agent test (chưa viết phần nào của bước 15, 16). Nhánh `rvt/qltb-test`, tách từ tip bước 16
`1d7a570` + gộp quy tắc `60869e5` (HEAD lúc nhận việc `7d36410`). Việc: test phần B (add-in), C (bộ cài) cùng phần A (máy
chủ) đã gộp; rà độc lập ba việc thêm của bước 15 (`list_elements`, ngưỡng hỏi lại cộng dồn mỗi lượt, `move_elements` /
`copy_elements`).

## Tiến độ

| Mốc | Trạng thái |
| --- | --- |
| Đọc tài liệu, chạy test gốc (1180/1180 .NET, 122/122 Node) | Xong |
| Rà mã thiết bị (Device, Chat.Core/Device, DeviceHost, bộ cài, máy chủ, hướng dẫn) | Xong |
| Sửa 4 lỗi + test thử phá (commit `cec8ddf`) | Xong |
| Cấy lỗi: 39 lỗi, chạy toàn bộ test mỗi lỗi; 1 lỗi sống sót → thêm test, chạy lại: 39/39 bị bắt | Xong |
| Rà ba việc bước 15, thêm test (`Buoc15RaSoatTests`) | Xong |
| Build bốn đời (0 cảnh báo), `AllTestFrameworks` (0 cảnh báo), test 1209/1209, Node 122/122 | Xong |
| Đẩy nhánh, CI Windows | Xong: xanh, run 48326105470 trên commit mã `77823d5` |

Bị ngắt thì: đọc bảng trên, `git status` / `git log` nhánh này, làm tiếp mốc dở. Nếu đang chờ CI: đọc lần chạy mới nhất
của nhánh bằng `gh api 'repos/<chủ>/<repo>/actions/runs?branch=rvt/qltb-test&per_page=5'`.

## Đã kiểm

- Đọc `CLAUDE.md` (Quản lý thiết bị, Bí mật, Quy tắc kỹ thuật, Build và test), `spec.md`, `ke-hoach.md` (B, C, mục 3, 6, 7),
  `giao-thuc.md`, `huong-dan-chu-du-an.md`, bàn giao bước 16, máy chủ và test tổng thể; rà từng file của
  `src/AIchatREVIT.Device/`, `Chat.Core/Device/`, `Addin/DeviceHost.cs`, phần nối trong `SafetyServices.cs`, `ChatPaneHost.cs`,
  phần thiết bị của `installer/AIchatREVIT.iss`.
- Đối chiếu giao thức: kiểm phong bì đúng thứ tự mục 4.1 (JSON → lỗi không ký → v → base64 → chữ ký → nội dung → mã máy →
  nonce, loại); phong bì đã lưu chỉ kiểm mã máy (4.1a); mã ngoại tuyến đủ năm bước mục 8; chỉ lưu khi `may` khác null; mã
  máy, key, link tải tự ghép, so phiên bản như mục 5.2, 6, 7.
- Thử phá (test mới, `tests/AIchatREVIT.Tests/Device/DeviceAttackTests.cs`), thêm vào các test sẵn có của bước 16:
  - đường mạng thật `HttpDeviceTransport` với `HttpMessageHandler` giả: thân rất dài không báo độ dài, thân báo độ dài 1 TB,
    thân nhỏ giọt mãi với luồng không nghe lệnh huỷ, chuyển hướng 302 → GET không thân tới `script.googleusercontent.com`,
    chuyển hướng ra máy lạ / `http` / tên máy giả / `//máy-lạ`, vòng chuyển hướng, lỗi 500, không phân giải được tên;
  - máy chủ trả rác qua cả dịch vụ (2 MB, JSON sâu 100.000 tầng, mảng, ký tự NUL, nội dung có chữ ký nhưng sai dạng): giữ
    nguyên trạng thái đã lưu;
  - phong bì trực tuyến đóng thành `AICR1.…` và nội dung mã ngoại tuyến trả như trả lời trực tuyến: đều bị loại; mã ngoại
    tuyến ký bằng khoá khác bị loại;
  - không tự gửi gì trước khi khách đồng ý bước dữ liệu (lịch hỏi và hỏi lại khi bấm Gửi), hàm hỏi đồng ý ném lỗi = chưa đồng
    ý, nút khách bấm vẫn gửi;
  - thứ tự các cổng của khung chat: đọc mã add-in (cổng thiết bị nằm trong `SafetyServices.Guard`, khung chat chỉ có một
    đường tới bên trả lời) và chạy ghép như add-in: chưa đồng ý thì không kiểm thiết bị, không gọi Claude; bị khoá thì
    `BeginTurn` rồi chặn trước Claude; mở khoá thì đủ ba bước theo thứ tự;
  - file trạng thái: ghi lỗi một lần rồi ghi lại được thì đọc lại file như thường (thấy "Disabled" do phiên Revit khác ghi);
    hai phiên ghi dồn dập 2 × 60 lần vào cùng file không mất lần nào, không để lại file tạm.
- Các ca giao việc nêu và đã có test của bước 16 (chạy lại, đều đạt): chữ ký giả / sai khoá, phát lại nonce cũ, máy khác,
  việc khác, sửa file trạng thái, đồng hồ lùi, 7 ngày không hỏi được, khoá giữa lượt (Đ10), Đăng xuất khi bị khoá (Đ16), chưa
  nối thì không khoá, chữ máy chủ không vào lời gửi Claude, link tải tự ghép, không chặn khởi động, key dài / ký tự lạ /
  toàn khổ, tin nhắn có ký tự đảo chiều.
- Bộ cài: đọc mã trang dữ liệu (bỏ qua khi `WizardSilent` — cả `/SILENT` và `/VERYSILENT`; có người xem thì nút Tiếp khoá tới
  khi tích "Tôi đồng ý") và báo gỡ (kiểm dạng mã máy, tiền tố link, đuôi `/exec`, chỉ chữ số và `-_.`; chờ 5 giây; lỗi bỏ qua).
  `InstallerTests` (có `pwsh` trên máy này) chạy `check-package.ps1` chặn `PRIVATE KEY` và link Sheet.
- Bí mật: quét repo không có khoá riêng thật, file `.pem` / `.pfx`, link web app thật; `phong-bi-mau.json` chỉ có khoá công khai
  thử (add-in từ chối dấu vân tay `7AC2-C0E6-1137-8311`); khoá thử của test C# sinh lúc chạy. `DeviceServerSettings.cs` vẫn
  trống; `SettingsInTheRepo_AreEmptyOrComplete_AndHoldNoSecret` vẫn đúng ý (đạt cả khi điền đủ, như test mục 8 làm).
- Hướng dẫn chủ dự án khớp mã: tên hàm (`kiemTraMayChu`, `taoMaNgoaiTuyen`, `dungSheet`, menu "AIchatREVIT ▸ Kiểm tra máy
  chủ / Tạo mã ngoại tuyến / Dựng lại cấu trúc Sheet"), tên trang (Thiết bị, Nhật ký, Phiên bản, Tổng quan), tên Thuộc tính
  tập lệnh (`KHOA_RIENG_RSA`, `BI_MAT_KEY`, `KHOA_CONG_KHAI`), file `MayChu`, chỗ điền `DeviceServerSettings.cs`
  (`WebAppUrl`, `PublicKeyJson`). Lệnh tạo khoá mục 4.1, 4.2 chạy thật trên Linux (`DeviceOwnerSetupTests`, có openssl, perl,
  shasum, base64): dòng JSON in ra add-in nhận, dấu vân tay trùng. **Chưa thử trên macOS.**
- Build `src/AIchatREVIT.Addin` Release đủ 2024, 2025, 2026, 2027: 0 lỗi, 0 cảnh báo. `-p:AllTestFrameworks=true` (net48, net8.0,
  net10.0): 0 lỗi, 0 cảnh báo. `tests/AIchatREVIT.UiSnapshot`: 0 cảnh báo. `dotnet test` (net10.0, Linux): **1209/1209**; bộ test
  thiết bị và ngưỡng chạy lại 3 lần liền, đều đạt. Node: **122/122**.

## Lỗi tìm được và cách sửa

| # | Lỗi | Hậu quả | Sửa |
| --- | --- | --- | --- |
| 1 | `HttpDeviceTransport` đọc thân trả lời bằng `ReadAsByteArrayAsync()` khi không có độ dài, và thời gian chờ 15 giây không áp cho lúc đọc thân | Máy chủ (hay proxy lỗi) trả thân rất dài không báo độ dài: đọc hết vào bộ nhớ; trả nhỏ giọt mãi: lần hỏi treo vô hạn, dịch vụ kẹt ở "Đang hỏi" (mọi lần hỏi sau, kể cả Kiểm tra lại, đều báo bận) | Đọc từng khúc 8 KB, dừng ngay khi quá 256 KB; đọc theo hạn của lần hỏi, hết giờ thì đóng luồng (luồng mạng .NET Framework không nghe lệnh huỷ); lỗi `IOException` / `ObjectDisposedException` giữa chừng → "máy chủ không trả lời". Hàm dựng `internal` nhận `HttpMessageHandler` cho test |
| 2 | Add-in tự hỏi máy chủ (gửi tên máy, tài khoản Windows) 5–60 giây sau khi mở Revit dù khách chưa bấm "Tôi đồng ý" ở bước "Dữ liệu add-in gửi cho chủ plugin" của khung chat (bước đó nói "đồng ý để add-in gửi"); cài im lặng bỏ qua cả trang đồng ý của bộ cài | Dữ liệu cá nhân đi trước khi khách đồng ý | `DeviceServiceOptions.MaySendAutomatically`: lịch hỏi và lần hỏi lại khi bấm Gửi chỉ chạy khi bước đó đã đồng ý (xem lại mỗi phút, không gửi gì); add-in nối `SafetyServices.DeviceDataStepAccepted` (đọc `FirstRunState`, thêm khoá để đọc từ luồng nền). Nút khách bấm trên thẻ vẫn gửi. Không khoá oan: khách chưa đồng ý thì khung chat vốn chưa chạy lượt nào |
| 3 | Ghi file trạng thái lỗi một lần (vd phần mềm diệt virus giữ file) làm dịch vụ thôi đọc file tới hết phiên Revit | Phiên Revit này không thấy trạng thái phiên khác vừa ghi (vd "Disabled") cho tới lần tự hỏi máy chủ sau | Ghi lại được thì đọc file như thường (`_storeBroken` về false) |
| 4 | `SafetyPolicyGate.Review` đọc tổng cộng dồn rồi mới cộng, hai bước tách khoá | Hai lệnh ghi xét cùng lúc cùng thấy tổng cũ và cùng lọt dưới ngưỡng 50 (trong Revit các lệnh ghi chạy lần lượt trên luồng chính nên chưa xảy ra; là lưới an toàn của cổng) | Xét và cộng trong cùng một khoá |

Cấy lỗi còn chỉ ra một chỗ test cũ chưa giữ (không phải lỗi mã): dời tường mà cửa trên tường do người khác giữ (workshared)
— đã thêm test `MoveElements_DoorOnTheWallHeldByAnotherUser_IsRefusedBeforeAsking`.

Không sửa file nào trong danh sách đợt N0 đang tách (`ToolNames.cs`, `ToolService.cs`, `ToolLimits.cs`, `Backend.cs`,
`src/AIchatREVIT.Tools/Revit*.cs`, `FakeRevit.cs`, `SafetyPolicyTests.cs`, `ClaudeWorkspace.cs`). File mã đã sửa:
`src/AIchatREVIT.Device/DeviceTransport.cs`, `DeviceService.cs`, `DeviceLimits.cs`; `src/AIchatREVIT.Chat.Core/Safety/FirstRunState.cs`;
`src/AIchatREVIT.Addin/DeviceHost.cs`, `SafetyServices.cs`; `src/AIchatREVIT.Tools.Core/SafetyPolicy.cs` (chỉ hàm `Review`);
`tests/AIchatREVIT.Tests/AIchatREVIT.Tests.csproj` (tham chiếu `System.Net.Http` cho net48). Test mới ở ba file riêng, không sửa
test cũ.

## Cấy lỗi

Script ngoài repo: mỗi lỗi sửa một chỗ trong `src/`, chạy **toàn bộ** `dotnet test` (net10.0), rồi `git checkout`. 39 lỗi, 38
bị bắt ở lượt đầu; lỗi E03 sống sót → thêm test → chạy lại: bị bắt. Kết quả cuối **39/39**.

| Mã | Lỗi cấy | Test bắt |
| --- | --- | --- |
| D01 | bỏ kiểm nonce / loại việc | `ForgedOrReplayedAnswers_ChangeNothing`, `RuntimeKey_RoundTrip…`, `OnlineEnvelope_PackedAsAnOfflineCode…` |
| D02 | phong bì đã lưu không kiểm mã máy | `SavedEnvelope_IsCheckedAgain_WithoutNonce` |
| D03 | kiểm chữ ký luôn đúng | 5 test (khoá khác, sửa nội dung, mã ngoại tuyến giả…) |
| D04 | bỏ kiểm đồng hồ lùi | `ClockTurnedBack_Locks…` |
| D05 | bỏ hạn 7 ngày không hỏi được / hạn mã ngoại tuyến | `NoServerFor7Days_Locks…`, `OfflineCode_ActivatesOnlyThisMachine…` |
| D06 | cho dán lại mã ngoại tuyến cũ | `SampleFile_OfflineCode…`, `OfflineCode_ActivatesOnlyThisMachine…` |
| D07 | cổng thiết bị bỏ qua lý do chặn | `LockArrivingMidTurn…`, `GatesComposed_AsTheAddinDoes…` |
| D08 | nhận khoá thử của file mẫu | `SampleFile_PublicKeyFingerprint_IsTheRejectedTestKey` |
| D09 | không bỏ ký tự đảo chiều trong tin nhắn | `OwnerMessage_IsCleaned_AndCapped` |
| D10 | đi theo chuyển hướng tới máy bất kỳ | `Transport_FollowsOnlyGoogleRedirects`, `Transport_RedirectOutsideGoogle…` |
| D11 | đọc thân không giới hạn | `Transport_HugeAnswerWithoutLength…` |
| D12 | chuyển hướng gửi lại thân POST | `Transport_FollowsGoogleRedirect_WithAGetWithoutBody…` |
| D13 | máy Chờ duyệt được chat | `PendingMachine_ShowsTheLockCard…`, `ActivationFlow…` |
| D14 | lưu cả trả lời `may: null` | `ActivationFlow_RequestThenWrongKeyThenRightKey` |
| D15 | nhận key 15 chữ | `Key_WrongShape_IsRejectedLocally` |
| D16 | bản "đã gửi gì" lộ nonce | `RequestBody_HoldsOnlyTheAgreedFields` |
| D17 | bỏ chờ khách đồng ý | `NoAutomaticCheck_BeforeTheCustomerAgrees…`, `ConsentCheckThatThrows…` |
| D18 | gửi nguyên chữ `claude --version` | `ClaudeVersion_IsSentAsANumberOnly` |
| D19 | bỏ kiểm hết hạn | `OwnerLocksOrSetsExpiry…` |
| D20 | bản chưa nối cũng khoá | `NotConnected_…` (3 test) |
| D21 | file khoá cho phiên khác cùng mở | `TwoSessions_WritingAtTheSameTime_LoseNoUpdate`, `TwoRevitSessions_ShareOneStateFile` |
| D22 | lỗi ghi file làm thôi đọc file mãi | `StateFileFailure_IsTemporary…` |
| D23 | trả lời trực tuyến không kiểm mã máy | 3 test |
| D24 | tin lỗi không ký | `MalformedAnswers_AreRejected`, `SampleFile_UnsignedError…` |
| S01 | bỏ ngưỡng cộng dồn | 10 test |
| S02 | xoá được đồng ý cũng đếm lại từ 0 | `Delete_IsAlwaysAskedOnItsOwn…` |
| S03 | xét và cộng tách khoá (lỗi 4) | `TwoWritesAtTheSameTime_CannotBothSlipUnderTheTurnLimit` |
| S04 | khung chat không báo lượt mới | 4 test (nghiệm thu cộng dồn, ghép cổng…) |
| S05 | lệnh ghi không qua cổng | 38 test |
| E01 | `copy_elements` không đếm cửa chép theo | `EveryCreateTool_CountsExactly…`, `CopyElements_WallWithDoor…` |
| E02 | `move_elements` không đếm cửa dời theo | `MoveElements_MovesByTheVectorInMm…` |
| E03 | `move_elements` không kiểm quyền sửa cửa dời theo | lượt đầu sống sót; nay `MoveElements_DoorOnTheWallHeldByAnotherUser…` |
| E04 | đổi cao độ tầng không đếm phần tử có đỉnh gắn tầng | `SetParameter_LevelElevation_AlsoCounts…` |
| E05 | `list_elements` bỏ lọc tầng | `ListElements_Columns…` |
| E06 | bỏ giới hạn số phần tử sao chép | `CopyElements_BadCombinations…` |
| E07 | bỏ kiểm phần tử bị ghim trước Revit | `MoveElements_Refuses_Pinned…` |
| E08 | bỏ lọc phần tử đang chọn | `ListElements_SelectedOnly…` |
| E09 | cho `to_level` đi cùng `dz_mm` | `CopyElements_BadCombinations…` |
| E10 | véc-tơ mm không đổi đơn vị | 5 test (qua HTTP, nghiệm thu…) |

## Rà ba việc bước 15

- **`list_elements`:** chỉ đọc, không mở Transaction, không vào cổng ngưỡng; lọc tầng / chọn / tên; trang theo `offset`; kết
  quả dừng trước trần độ dài và nói còn bao nhiêu. Phần Revit (`RevitElementQuery`) dùng `Element.LevelId`, tham số
  `WALL_HEIGHT_TYPE` / `FAMILY_TOP_LEVEL_PARAM`, `Category.BuiltInCategory` (có từ 2023): đều có trong `RevitAPI.xml` của
  gói Nice3point 2024.0.0, 2025.0.2, 2026.0.4, 2027.0.0, build bốn đời đạt. **Chưa chắc** `Element.LevelId` của cột kết cấu
  luôn trả tầng chân (nếu Revit trả `InvalidElementId` thì lọc tầng và `copy_elements to_level` bỏ sót / từ chối cột kết cấu,
  `RevitWriter.PutOnLevel` cũng dựa vào `LevelId`): không sửa vì không kiểm được ngoài Revit; đưa vào checklist phần C. Nếu
  đúng là lỗi, cách sửa gọn: lấy tầng chân từ `FAMILY_BASE_LEVEL_PARAM` khi `LevelId` không hợp lệ, gom ở `RevitCompat.cs`
  (bước gộp hai làn xử lý, vì N0 đang tách các file `Revit*.cs`).
- **Ngưỡng cộng dồn 50 mỗi lượt:** `BeginTurn` chỉ `GuardedChatBackend` gọi (test tĩnh có sẵn); bấm Có thì đếm lại từ 0; xoá
  luôn hỏi riêng, không cộng, không đặt lại; bấm Không thì tổng giữ. Thử lách: chia nhỏ lệnh (kể cả `copy_elements` nhiều bản,
  test mới), lệnh đọc xen giữa, lệnh song song (lỗi 4, đã sửa), lượt mới chỉ do khách gửi tin. Lượt bị huỷ: lượt sau chờ bên trả
  lời của lượt trước xong mới `BeginTurn` (`ChatViewModel`), nên không có hai lượt chồng nhau. Lượt bị thiết bị chặn vẫn đã gọi
  `BeginTurn` (đặt tổng về 0 khi không lệnh nào chạy): không ảnh hưởng, vì lượt trước đã xong và lượt được chạy tiếp theo cũng
  đặt về 0.
- **`move_elements` / `copy_elements`:** đếm cả phần tử gắn theo (`GetDependentElements`, bỏ sketch); quyền sửa workshared kiểm
  cả phần tử dời theo (test mới); sao chép không cần quyền sửa bản gốc; `copies` ≤ 20, số phần tử mới ≤ 1000, `to_level` không đi
  với `copies` > 1 hay `dz_mm`; một Transaction, lỗi thì rollback; mm qua `UnitUtils`. Phần Revit: `ElementTransformUtils.MoveElements`
  / `CopyElements(Document, ICollection<ElementId>, XYZ)` có ở cả bốn đời. Tài liệu Autodesk của `CopyElements` bản này ghi
  "không hợp cho phần tử được chứa trong phần tử khác vì không chuyển chủ": chép **riêng một cửa** (không kèm tường) có thể lỗi
  ở Revit; mã rollback và báo lỗi (không để mô hình dở), nhưng chưa có lời báo riêng. Đưa vào checklist phần C; đề xuất cho bước
  sau: từ chối sớm cửa đi / cửa sổ mà tường chứa nó không có trong danh sách, gợi ý chép cả tường.
- **Thứ tự hai cổng:** `GuardedChatBackend` (lần chạy đầu → `BeginTurn`) → `DeviceGuardedChatBackend` → Claude; khung chat chỉ có
  một đường tới bên trả lời (`SafetyServices.Guard(claude.Backend)`); test tĩnh và test ghép mới giữ thứ tự này.

## Con số chờ chủ dự án duyệt

Không có số khách gặp mới. Số kỹ thuật mới (khách không thấy rõ): chờ khách đồng ý thì lịch hỏi xem lại mỗi **1 phút**
(`DeviceLimits.ConsentRecheckInterval`): đồng ý xong, lần hỏi đầu tới trong khoảng một phút. Đọc thân trả lời theo khúc 8 KB,
tối đa 256 KB (giới hạn cũ `MaxResponseChars × 4` byte). Các số của bước 16 giữ nguyên (bảng ở `qltb-muc-1.md`).

## Quyết định tự chọn

1. **Chưa đồng ý bước dữ liệu thì không tự hỏi máy chủ**; nút khách bấm trên thẻ (Gửi yêu cầu kích hoạt, Kiểm tra lại, Nhập
   key) vẫn gửi vì đó là thao tác rõ ràng của khách. Rẻ, đổi lại được (bỏ một dòng `MaySendAutomatically` trong `DeviceHost`).
2. **Không sửa phần Revit của ba việc bước 15** khi chưa thấy lỗi chắc chắn (cột kết cấu, chép riêng cửa): ghi checklist và đề
   xuất cách sửa, để tránh đụng các file `Revit*.cs` mà N0 đang tách.
3. **`AppId` của link báo gỡ trong bộ cài cho phép dấu chấm** (`IsSafeToken`), chặt kém regex của add-in (`[A-Za-z0-9_-]`):
   máy vẫn cố định `script.google.com`, nên giữ nguyên, chỉ ghi lại.

## Chưa kiểm được

- **Chưa chạy trên Revit thật** (cả bốn đời): thẻ, khoá ô nhập, bước lần chạy đầu, cửa sổ Giới thiệu, `MachineGuid` thật, hai
  phiên Revit thật; ba lệnh bước 15 trên Revit thật (cột kết cấu, chép riêng cửa, `GetDependentElements` thật). Checklist:
  `docs/checklist-qltb.md` (thêm mục B4 và phần C).
- **Chưa nối máy chủ Google thật** (chỉ chủ dự án tạo được): chuyển hướng thật, thời gian trả lời, email, Sheet.
- Trang dữ liệu của bộ cài khi có người xem và báo gỡ có gọi mạng thật: chỉ đọc mã, CI cài im lặng.
- Lệnh tạo khoá của hướng dẫn chưa chạy trên macOS (chỉ Linux).
- Test trên net48, net8.0 chỉ chạy trong CI Windows (máy này chỉ biên dịch).

## Ghi chú cho bước 17b (skill Admin)

- Gói skill (`may.skill`) đi cùng phong bì: thân trả lời sẽ dài hơn (tới khoảng 400 KB cho 20 skill × 40.000 ký tự) — vượt giới
  hạn kỹ thuật hiện tại (`DeviceLimits.MaxResponseChars` 64 K ký tự, đọc tối đa 256 KB, `MaxStateFileChars` 256 K). Phải nâng các
  số này cùng lúc (và test `Transport_HugeAnswer…` vẫn phải giữ trần), hoặc tách gói skill khỏi phong bì trạng thái.
- Phong bì lưu nguyên trong `trang-thai.json`: lưu cả gói skill ở đây làm file lớn và mỗi lần bấm Gửi phải kiểm lại chữ ký trên
  cả gói (`CheckBeforeTurn` → `Reload`, chỉ kiểm lại khi phong bì đổi). Cân nhắc lưu gói riêng.
- Skill `Admin` là chữ từ máy chủ duy nhất được tới Claude: thêm test kiểu `ServerText_HasNoPathIntoClaudeRequests` cho đúng
  một đường (sau khi khách xem và bật), và giữ test tin nhắn / thông báo không bao giờ tới Claude.
- Lịch tự hỏi máy chủ giờ chờ khách đồng ý bước dữ liệu: skill `Admin` mới chỉ tới sau khi khách đồng ý.
- Script cấy lỗi dùng ở bước này (mỗi lỗi một chỗ, chạy toàn bộ test, `git checkout`) làm lại được cho phần D với danh sách lỗi
  mới (bỏ kiểm chữ ký gói, nạp file lạ trong `skills-admin\`, bật skill khi chưa xem…).

## CI

Run `48326105470` trên commit `77823d5` (commit cuối có mã / test): **xanh**, lượt đầu, không cần lượt sửa theo CI.
Build bốn đời 0 cảnh báo; `dotnet test` net48, net8.0, net10.0 mỗi nền 1209/1209; Node 122/122; bước thử cài in
`RESULT: all checks passed.` Commit sau đó chỉ sửa bàn giao (`docs/**`, CI bỏ qua).

## Thời gian

Khoảng 3 giờ làm (không tính lúc dừng vì hết hạn mức; không xem được số token chính xác). Tốn nhất: chạy cấy lỗi (39 lần chạy
toàn bộ test, khoảng 1 giờ máy, chạy nền) và rà mã thiết bị.
