# Bàn giao: bước test LV1-AT (cổng an toàn trong khung chat và kế hoạch tạo mới Q2b)

Nhánh `rvt/lv1-at-cong-test`, tách từ `265a4e8` (tip của `rvt/lv1-at-cong`, mã `994c2c4`; quy tắc `81dc96a` đã gộp). Soạn 11/12/2026 bằng agent chưa viết phần nào của task.
**Chưa chạy trên Revit thật, chưa thử Claude Code thật** (cloud không có Revit, Windows, WPF): cách chờ thẻ bằng `DispatcherFrame` trên luồng chính của Revit, mở lại khung chat từ
`ExternalEvent`, đếm phần tử thật của Revit và giao diện thẻ sáng / tối chỉ kiểm được biên dịch + view model + Revit giả; ảnh giao diện do CI Windows chụp.

## Đã kiểm gì
- Đọc toàn bộ `git diff 96c2406..265a4e8` phần mã (46 file): `ApprovalBroker`, `ApprovalCardViewModel`, `ChatViewModel.XacNhan`, `ApprovalHost` (DispatcherFrame), `CreationPlan`, `SafetyPolicyGate.ReviewPlan`,
  `ToolContext.Write` (đối chiếu số phần tử), `SafetyServices`, `McpHost`, `ChatPaneHost`, `RevitBackend.Lv1At`.
- Build bốn đời, chạy toàn bộ test, build test ba nền, soát từng test an toàn bị sửa, thử lách (thẻ, vào lại, kế hoạch, Xem trước), con số khách gặp, ba trần chữ của LV1-0.
- Cấy 21 lỗi có chọn lọc vào mã an toàn và chạy lại test (bảng bên dưới); sửa lỗi thật tìm được ở phạm vi tối thiểu; thêm 13 test thử phá.

## Build và test
| Hạng mục | Kết quả |
| --- | --- |
| Build add-in 2024 / 2025 / 2026 / 2027 (`-p:RevitVersion`), cloud | 0 lỗi, **0 cảnh báo** cả bốn đời (trước và sau sửa) |
| `dotnet test tests/AIchatREVIT.Tests -c Release` (net10.0), cloud | trên `265a4e8` 3323 đạt / 0 lỗi; sau sửa **3336** đạt / 0 lỗi (nhiều lần chạy liên tiếp, kể cả khi máy bị làm nặng) |
| Build test `-p:AllTestFrameworks=true` (net48, net8.0, net10.0), cloud | 0 lỗi (cảnh báo xUnit1031 / xUnit2029 là của test cũ và mới, không chặn) |
| CI (Windows, chạy thật net48 / net8.0 / net10.0, Node, thử cài, ảnh) | xem mục "CI" ở cuối file |

## Soát các test an toàn cũ bị sửa (`git diff 96c2406..265a4e8 -- <file>`)
Kết luận: **không chỗ nào bị nới**; ba chỗ kiểm chữ trong mã đã đổi thành kiểm hành vi mạnh hơn hoặc kiểm chữ ở chỗ mới.
| File | Thay đổi | Đánh giá |
| --- | --- | --- |
| `SafetyBypassTests` | thêm tên trường `_planElementsInTurn` vào danh sách trường không-readonly của cổng, vẫn đòi `int` | Không nới: vẫn cấm cờ bật / tắt; chỉ thêm một bộ đếm số nguyên |
| `SafetyPolicyTests` | bỏ `DefaultButton = No`, `SafetyTexts.Confirmation(intent)`, `return false;` trong `RevitConfirmation.cs`; thay bằng "file đó không còn" + `declineIndex: 1` và `SafetyTexts.Confirmation(intent)` trong `ApprovalBroker.cs` | Tương đương về chữ; phần `return false;` (lỗi là Không) được test hành vi thay (`SurfaceThatCannotShow_ThrowsOrWaiterThrows_IsNo`, `PaneClosedAndCannotOpen_IsNo…`); thêm mới: không còn hộp Revit nào trong đường xác nhận (`LvAtTestTests`) |
| `M0ExportTests` | cùng thay như trên (kiểm `declineIndex: 1`, `SafetyTexts.Confirmation(`) | Tương đương |
| `Nc6WiringAndLogTests` | bỏ kiểm `catch → return No` và `DoesNotContain ImageConsentTexts.` ở `RevitImageConsent.cs`; thêm kiểm trong `ApprovalBroker.cs`: ba nút theo thứ tự, `declineIndex: 2`, ô tắt hẳn → TurnOff, `default → No`, `Choice < 0 → No`, đúng hai chỗ trả ThisTime / UntilRevitCloses | Hơi yếu ở một điểm (không còn kiểm văn bản của khối `catch`) nhưng mọi chuyện bất thường của thẻ được test hành vi (`ImageCard_…EverythingOddIsNo`, `NoSurfaceAttached_IsNo`) và cấy lỗi 15 bắt được |
| `Gd4AttackTests` | chữ "Có / Không" thành "Đồng ý / Không" | Theo đổi chữ thẻ |
| `BuildLayoutTests`, `UiHygieneTests` | Chat.Core được tham chiếu thêm `AIchatREVIT.Tools.Core` | Đúng thiết kế (netstandard2.0, không WPF / Revit); danh sách tham chiếu vẫn kiểm đúng từng phần tử |
| `NghiemThuRig` | thêm tuỳ chọn `chatCards`, mặc định tắt | Rig cũ không đổi hành vi |
`RevitConfirmation.cs` đã xoá: không còn `TaskDialog` ở cổng an toàn, thẻ, MCP, hàng đợi, ảnh view (quét mã, test mới `NoRevitDialogIsLeftOnAnyConfirmationPath…`). Các `TaskDialog.Show` còn lại nằm ở
`App.cs`, `AboutCommand`, `ChatToggleCommand`, `OpenExportFolderCommand`: thông báo, không phải xác nhận ghi / xuất / ảnh (thuộc task LV1-TB). Mặc định khi không có khung chat, khung đóng không mở lại được, lỗi,
hết giờ, nút ngoài tầm, Dừng, cuộc trò chuyện mới, đóng khung: **Từ chối** (xác minh bằng test và cấy lỗi 1 – 5, 14, 15).

## Lỗi tìm được
| # | Mức | Lỗi (lời thường) | Xử lý |
| --- | --- | --- | --- |
| 1 | Vừa | Nút "Đồng ý" của một thẻ cũ (thẻ vừa hết giờ hay vừa bị Dừng) bấm muộn một chút lại **trả lời cho thẻ mới** đang hiện: lệnh bị duyệt bằng một cú bấm khách không định bấm cho nó | Sửa: mỗi nút gắn với đúng thẻ của nó (`ApprovalCardViewModel.ChooseFor`); cú bấm của thẻ không còn là thẻ đang hiện bị bỏ. 2 test mới |
| 2 | Vừa | Lúc Revit chờ khách bấm thẻ (bơm tin nhắn), nếu Revit gọi lại hàng đợi lệnh trên cùng luồng và một lệnh khác chen vào hỏi thẻ, lệnh chen vào **chờ tới hết 210 giây với giao diện đứng** (thẻ không bấm được vì luồng đang bị chặn), rồi mới bị từ chối | Sửa hai lớp: broker từ chối ngay câu hỏi vào lại trên cùng luồng (`ApprovalBroker._asking`); hàng đợi luồng chính không chạy lồng việc khác (`MainThreadDispatcher.Drain` vào lại trả 0, việc còn trong hàng đợi, vòng ngoài lấy sau). 2 test mới |
| 3 | Nhẹ | `ApprovalCardViewModel.Advance` (dọn thẻ cũ, hiện thẻ mới) không chạy trọn vẹn khi hai luồng gọi lẫn nhau: dọn có thể xoá giao diện của thẻ vừa hiện. Trên Revit thật mọi lần gọi ở luồng giao diện nên không xảy ra; trong test (Inline dispatcher) làm test mới chập chờn | Sửa: `Advance` chạy dưới một khoá riêng (vào lại được) |
| 4 | Nhẹ | Test `TwoRequestsAtOnce_ShowOneCardAtATime` có các hạn 5 / 10 giây, một lần đỏ khi máy bị làm nặng | Hạn nâng lên 30 / 60 giây, thêm `Assert` cho các lần chờ |
| 5 | Nhẹ | Con số 300 (trần kế hoạch) không có test nào ghim giá trị (cấy lỗi 9 không bị bắt) | Thêm test ghim mọi con số của bảng chờ duyệt, trần đúng 300 (hỏi) / 301 (từ chối không hỏi) |

## Lỗi / rủi ro còn lại (không sửa; ghi cho luồng điều phối và chủ dự án)
| Mức | Điều | Vì sao không sửa | Đề xuất |
| --- | --- | --- | --- |
| Nhẹ | **Bấm đúp "Đồng ý"** khi lệnh hiện hai thẻ liền nhau (một lệnh gộp có cả xoá / sửa lẫn kế hoạch quá 50): cú bấm thứ hai của cú bấm đúp có thể rơi vào thẻ kế hoạch, duyệt luôn khi khách chưa đọc. Thẻ kế hoạch chỉ chứa phần TẠO MỚI (có danh sách), xoá vẫn đã được hỏi riêng | Cần con số mới (thời gian thẻ mới bỏ qua cú bấm) và đồng hồ trong view model; khách gặp con số nên phải duyệt | Thẻ mới bỏ qua cú bấm trong khoảng ngắn đầu (vd 0,5 giây), thêm vào bảng "Con số chờ duyệt". Bước thử tay A.5 trong checklist |
| Nhẹ | Hai thẻ liền nhau (xoá rồi kế hoạch) tối đa 2 × 210 = 420 giây, dài hơn `FinishTimeout` (240 giây): nếu khách bấm chậm ở thẻ thứ hai, Claude nhận "chưa rõ kết quả" dù lệnh vẫn chạy sau khi khách bấm Đồng ý (và Claude được dặn đọc lại mô hình) | Không gây hại (mô hình đúng với những gì khách đã duyệt); cần thiết kế lại hạn chung | Tính hạn thẻ thứ hai theo thời gian còn lại, hoặc coi 2 thẻ chung một hạn |
| Nhẹ | Đối chiếu "tạo thừa" so với kế hoạch dùng **số phần tử ròng** (sau trừ trước): lệnh vừa xoá N cái vừa tạo thừa N so với kế hoạch không bị bắt (xoá đã phải qua thẻ xoá riêng) | Kế hoạch do mã lệnh tính, không do Claude; cần đếm theo từng việc, ngoài phạm vi | Khi có lệnh gộp thật: lệnh gộp tự kiểm số đã tạo trong từng bước |
| Nhẹ | `ApprovalBroker.Ask` từ chối ngay khi chưa gắn nơi hiện thẻ, **trước khi** thử mở lại khung chat: nếu khung chat chưa từng được dựng (Revit chưa gọi nội dung pane) thì không bao giờ có thẻ | Từ chối an toàn; chỉ Revit thật mới biết pane có luôn được dựng lúc khởi động | Thử A.2 trong checklist ngay sau khi mở Revit, trước khi mở khung chat lần đầu |
| Ghi nhận | Lời văn màn hình lần chạy đầu (`FirstRunTexts` dòng 73) còn nói "Revit hiện hộp hỏi lại" | Đổi lời văn phải tăng `PrivacyVersion`, chờ chủ dự án duyệt (theo tin giao việc: không sửa) | Sửa cùng lúc với lời văn thẻ |

## Cấy lỗi (21 lỗi; chạy bộ lọc Lv1At + SafetyBypass + SafetyPolicy + Nc6 + M0Export + Preview + Gd4 + MainThread / Dispatcher, phục hồi `git checkout` sau mỗi lỗi)
| # | Lỗi cấy | Kết quả |
| --- | --- | --- |
| 1 | `Confirm` coi "không ai bấm" (-1) là Đồng ý | Bắt (10 test đỏ) |
| 2 | Hết giờ trả Đồng ý | Bắt (4) |
| 3 | Chưa gắn khung chat trả Đồng ý | Bắt (1) |
| 4 | Khung chat đóng không mở lại được trả Đồng ý | Bắt (2) |
| 5 | Dừng không gỡ thẻ | Bắt (1; trước đó cấy lỗi này treo cả bộ test 30 phút vì không có hạn, đã dùng hạn bộ test khi chạy lại) |
| 6 | Nút thẻ cũ trả lời thẻ mới (bỏ `ChooseFor`) | Bắt (2, test mới) |
| 7 | Kế hoạch gom cả xoá / sửa (bỏ phần hỏi riêng) | Bắt (6) |
| 8 | Bỏ đối chiếu số thật với kế hoạch (khai thấp hơn thật) | Bắt (3) |
| 9 | Nới trần kế hoạch 300 lên 300 000 | **Không bắt** ban đầu; thêm test ghim số + trần đúng 300 / 301, nay bắt |
| 10 | Không đặt lại số kế hoạch theo lượt | Bắt (1) |
| 11 | Xem trước không chặn | Bắt (8) |
| 12 | Kế hoạch lớn không hỏi thẻ | Bắt (17) |
| 13 | Tin chen không bị chặn khi còn thẻ | Bắt (2) |
| 14 | Nút mặc định thành Đồng ý | Bắt (4) |
| 15 | Ảnh view: không ai trả lời thành cho xem | Bắt (3) |
| 16 | Bỏ chặn vào lại ở broker | Bắt (1, test mới) |
| 17 | Bỏ chặn vào lại ở hàng đợi luồng chính | Bắt (2, một là test mới) |
| 18 | Bỏ từ chối trần kế hoạch | Bắt (3) |
| 19 | Thẻ kế hoạch không cộng số liệu lượt | Bắt (4) |
| 20 | `ElementCount` của kế hoạch bỏ phần sửa | Bắt (5) |
| 21 | Thêm `TaskDialog.Show` vào `ApprovalHost` | Bắt (test tĩnh mới) |
**Tổng cấy 21, bắt 21** (20 ngay, 1 sau khi bổ sung test). Sau mỗi lần, mã đã phục hồi; `git status` chỉ còn file của bước test.

## Ba trần chữ của LV1-0 và công tắc nạp theo nhu cầu (số thật, `ThreeBudgets_HoldInBothModes…`)
| Trần | Số thật | Trần cho phép |
| --- | --- | --- |
| `tools/list` nạp hết (công tắc tắt, mặc định) | **77 825** ký tự (50 lệnh) | ≤ 110 000 |
| Nạp sẵn khi bật công tắc (9 lệnh lõi) | **12 166** | ≤ 24 000 |
| Cả kho khi bật công tắc | **71 787** | ≤ 180 000 |
| Mô tả một lệnh / lời dặn server | lời dặn **1 311** | ≤ 4 096 |
Công tắc nạp theo nhu cầu vẫn **tắt** mặc định (`Preferences_OnDemandToggle_DefaultsOff…`, `Addin_WiresBothConfigFilesAndOnDemandOptions_AndKeepsDefaultsOff` đạt). Task LV1-AT không thêm lệnh MCP.

## Con số khách gặp
Chỉ nằm ở `SafetyLimits` / `ToolLimits` (300, 210 giây, 0, 50, 20, 40); đã có trong bảng "Con số chờ chủ dự án duyệt" của `docs/ban-giao/lv1-at.md`; test `CustomerNumbers_AreExactlyTheOnesInTheHandoffTable` ghim giá trị. Bước này không đổi con số nào.

## Phần chưa kiểm được
- Chưa chạy trên Revit thật: `DispatcherFrame` trong `ExternalEvent` (thẻ vẽ và bấm được, Revit có gọi lại ExternalEvent trong lúc bơm tin nhắn hay không: hai lớp chặn đã thêm là phòng xa), `pane.Show()` từ `ExternalEvent`, thoát khung chờ khi đóng tài liệu / đóng Revit,
  `RevitBackend.CountModelElements` (sàn / mái có thể sinh phần tử phụ), giao diện thẻ sáng / tối, bấm đúp.
- Chưa thử Claude Code thật. Test dùng Claude giả, Revit giả, MCP HTTP thật trên 127.0.0.1.
- Checklist `docs/checklist-lv1.md` mục "Cổng an toàn trong khung chat": thêm **A.5** (bấm đúp, lệnh chen vào lúc thẻ mở, đóng tài liệu / Revit khi thẻ mở, thẻ nổi) cho chủ dự án tự thử.

## Tiến độ
- Mã: commit `58bb2ee` (`d52d01f` sửa nút thẻ cũ và vào lại + 10 test, `58bb2ee` khoá `Advance`, ghim con số, test không còn hộp Revit, bớt chập chờn). Hai commit sau cùng chỉ sửa bàn giao / checklist.
- Cloud: build bốn đời 0 lỗi / 0 cảnh báo; 3336 test đạt (net10.0); build test ba nền 0 lỗi.

## CI
- Run `48729768733` trên `58bb2ee` (job `149795967974`): **thành công ngay lượt đầu, không phải chạy lại, không dùng lượt sửa theo CI nào**.
- Test: **net48 3336 / 3336, net8.0 3336 / 3336, net10.0 3336 / 3336** (Total / Passed, 0 lỗi, 0 bỏ qua); Node `# pass 146`, `# fail 0`.
- `RESULT: all checks passed.` (kiểm file cấm và kiểm gói `out/`); thử cài, cài đè, gỡ, cài lại bằng tài khoản thường, thử cài bản không quản lý thiết bị, thử PDF Skill vẽ, thử bước ký: đều thành công.
- Ảnh giao diện: `== UI snapshot exit=0 images=72` (có cảnh `18-the-xac-nhan`).
- Không có lỗi chập chờn của CI phải rerun lần này. Ở cloud thấy hai lần chập chờn của test (một của `TwoRequestsAtOnce_ShowOneCardAtATime` khi máy bị làm nặng, một của test mới trước khi khoá `Advance`); cả hai đã sửa, 50+ lượt chạy sau đó (kể cả khi máy bị làm nặng) không còn lỗi.
