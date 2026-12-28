# Bàn giao: đợt LV1, cổng an toàn trong khung chat (LV1-AT)

Nhánh `rvt/lv1-at-cong`, tách từ `origin/rvt/lv1-0-nen-test` (`96c2406`), gộp `origin/rvt/quy-tac-lam-viec`. Soạn 11/12/2026.
**Chưa chạy trên Revit thật** (cloud không có Revit): cách chờ thẻ trên luồng chính của Revit (`DispatcherFrame`), việc mở lại khung chat khi đang
đóng và bộ đếm phần tử thật của Revit chỉ kiểm được biên dịch; cậu thử theo `docs/checklist-lv1.md` mục "Cổng an toàn trong khung chat".

## Đã làm

### 1. Thẻ xác nhận trong khung chat (thay hộp TaskDialog của cổng an toàn)
Chủ dự án (11/12/2026): "tất cả các thông báo từ add-in phải thực hiện trong khung chat … nếu khách chat gì thì phải yêu cầu khách hoàn thành xác nhận trước
rồi mới thực hiện tác vụ khác". Phạm vi task này: hộp xác nhận lệnh ghi / xoá / xuất và hộp hỏi cho Claude xem ảnh view. Các hộp khác thuộc LV1-TB.

- **`ApprovalBroker`** (`Tools.Core/ApprovalBroker.cs`) cài cả `IUserConfirmation` và `IImageConsent` (hai giao diện giữ nguyên, cổng và `ViewImagePolicy` không đổi). Nó dựng
  `ApprovalRequest` (chữ lấy nguyên từ `SafetyTexts.Confirmation` và `ImageConsentTexts`) rồi đưa cho `IApprovalSurface`, chờ khách bấm.
  - Nút: **Đồng ý** / **Không** (`SafetyTexts.ConfirmYes/ConfirmNo`; "Không" mặc định); ảnh view: ba nút cũ + ô "Tắt hẳn", "Không" mặc định.
  - Mọi chuyện bất thường là "Không", không bao giờ tự đồng ý: chưa gắn khung chat, khung chat không hiện được (đóng và không mở lại được, lỗi), nơi hiện thẻ ném lỗi, hết giờ,
    số nút ngoài tầm, cách chờ ném lỗi.
  - Hết giờ: `SafetyLimits.ApprovalAnswerTimeout` = 210 giây (nhỏ hơn `FinishTimeout` 4 phút để lệnh còn kịp trả lời Claude); thẻ bị gỡ khỏi khung chat.
  - Mỗi lúc một thẻ: lệnh thứ hai xếp hàng chờ lệnh thứ nhất (và thẻ trong khung chat cũng xếp hàng, "Còn N thẻ nữa").
- **`ApprovalCardViewModel`** (`Chat.Core/Safety/`) là nơi hiện thẻ duy nhất (`IApprovalSurface`); `Views/ApprovalCard.xaml` ngay trên ô nhập, theo file theme (chỉ `{DynamicResource CR.…}`),
  chữ khung ở `ChatTexts.XacNhan.cs`. Chỉ nút trên thẻ (`ApprovalChoiceViewModel.Command` → `Choose`) trả lời được: không có lệnh MCP, skill, tham số, tin nhắn nào chạm tới (`ApprovalStaticTests`).
- **`ChatViewModel`** (`ChatViewModel.XacNhan.cs`): còn thẻ đang mở thì Gửi tắt; `Send`, `StartTurn` (mọi đường: Enter, "Làm thật", gợi ý, "Lưu cách vẽ") không bắt đầu lượt, **ô nhập giữ nguyên**, thẻ hiện dòng đậm
  "Tin của bạn chưa được gửi: hãy bấm Đồng ý hoặc Không…". Dừng, cuộc trò chuyện mới, đóng khung chat: mọi thẻ là "Không". Enter trong ô nhập lúc có thẻ cũng nhắc (`ChatPane.xaml.cs`).
- **Add-in:** `SafetyServices.Approvals` (một broker cho cả phiên), `SafetyPolicyGate(Approvals)`, `RevitImageConsent.Session` dùng broker; `RevitConfirmation.cs` xoá, `RevitImageConsent.Ask` xoá.
  `ChatPaneHost` gắn thẻ và broker (`Attach(card, ApprovalHost.EnsureChatPaneShown)`), gỡ khi khung đóng. Trên luồng chính của Revit, lệnh chờ bằng `DispatcherFrame` (`DispatcherFrameWaiter`):
  luồng chính cũng là luồng giao diện của khung chat nên không được chặn cứng; bơm tin nhắn làm thẻ vẫn vẽ và bấm được. `McpHost` đặt `UIApplication` của lượt ExternalEvent
  (`ApprovalHost.EnterRevitContext`) để mở lại khung chat nếu đang đóng (không mở được thì từ chối an toàn).
- Chữ có chỗ đổi theo: "Có / Không" thành "Đồng ý / Không" và "hộp xác nhận trong Revit" thành "thẻ xác nhận trong khung chat" ở `SafetyTexts` (thông báo nhật ký) và `ToolErrors` (câu gửi Claude).
- Chat.Core nay tham chiếu Tools.Core (netstandard2.0, không WPF / Revit); `BuildLayoutTests` và `UiHygieneTests` đã cập nhật.

### 2. Q2 phương án (b): kế hoạch tạo mới của lệnh gộp / `run_steps`
- **`CreationPlan`** (`Tools.Core/CreationPlan.cs`): danh sách "loại phần tử, số lượng" do MÃ lệnh tính từ chính danh sách nó sắp tạo (`WriteIntent.ForCreationPlan(tool, plan, editedExisting, destructive, summary, …)`).
  Không tham số lệnh nào nhận kế hoạch (`ApprovalStaticTests.CreationPlans_AreBuiltOnlyByCommandCode…`; không schema nào có tham số kiểu approve / plan). `ElementCount` = tổng kế hoạch + số phần tử có sẵn lệnh sửa / xoá, không có cách khai khác.
- **`SafetyPolicyGate.ReviewPlan`**, theo thứ tự: (1) kế hoạch > `SafetyLimits.MaxPlanElements` (300) → từ chối, KHÔNG hỏi (không có đồng ý nào nới trần); (2) phần sửa / xoá cái có sẵn đi đường CŨ (xoá luôn hỏi; quá ngưỡng 50 hoặc cộng dồn thì hỏi),
  bị từ chối thì dừng, thẻ kế hoạch không hiện; (3) phần tạo mới: ≤ 50 và cộng dồn trong lượt chưa quá thì như lệnh thường (cộng dồn); quá thì MỘT thẻ danh sách ("40 tường", "8 sàn"…), khách đồng ý thì không bị hỏi lại ngưỡng 50.
  Số tạo mới đã duyệt cộng vào `PlanElementsInTurn` (số liệu lượt, đặt lại ở `BeginTurn`); nó KHÔNG nới ngưỡng của lệnh khác (lệnh thường sau đó vẫn cộng dồn như cũ).
- **Đối chiếu sau khi chạy** (`ToolContext.Write`): đếm phần tử mô hình trước / sau trong Transaction (`IRevitBackend.CountModelElements`); thật nhiều hơn kế hoạch (cho phép thêm `PlanOvershootAllowed` = 0) thì ném lỗi, **cả lệnh hoàn tác**
  ("kế hoạch khai thấp hơn thật" không lách được). Bộ đếm trả null thì chạy theo kế hoạch đã khai. Revit thật: `RevitBackend.Lv1At.cs` đếm phần tử loại Model, bỏ `Sketch` / `SketchPlane` (chưa thử trên Revit thật).
- Lõi cơ chế, chưa có lệnh gộp thật (`create_room_layout`, `run_steps` dùng sau); test dùng lệnh thử.

### Tinh lại so với đề xuất của tin giao việc (lý do)
- Thẻ kế hoạch chỉ hiện khi phần tạo mới quá ngưỡng 50 (hoặc cộng dồn quá), không hiện cho mọi lệnh gộp: kế hoạch nhỏ không bị hỏi, như lệnh thường (cậu không muốn thêm hộp hỏi cho việc nhỏ). Đổi thành "luôn hỏi" chỉ là sửa `PlanNeedsCard`.
- Khai kế hoạch ở `WriteIntent` (không tách thành tham số của cổng) để `ToolContext.Write`, xem trước (N10), nhật ký, `WriteToolSamples` đều đi chung một đường.

## Test và build
- Build add-in bốn đời 2024 – 2027: 0 lỗi (`EnableWindowsTargeting`); UiSnapshot build được (không chạy được WPF ở cloud).
- `dotnet test tests/AIchatREVIT.Tests -c Release` (net10.0): xem mục "Tiến độ" (số test, CI) ở cuối file.
- Test mới ở `tests/AIchatREVIT.Tests/Tools/Lv1At/` (Revit giả + MCP HTTP thật qua `NghiemThuRig(chatCards: true)`):
  - `ApprovalBrokerTests`: không gắn khung chat / khung đóng / nơi hiện thẻ lỗi / hết giờ / nút ngoài tầm / hai lệnh đồng thời xếp hàng / ảnh view ba nút + ô tắt hẳn / broker không có hàm trả lời thay;
  - `ApprovalCardTests`: thẻ, hàng chờ, huỷ, Dừng / cuộc trò chuyện mới / đóng khung chat là "Không"; tin gõ lúc thẻ mở không được gửi (ô nhập giữ nguyên, thẻ nhắc), các đường bắt đầu lượt bị chặn;
  - `CreationPlanGateTests`: kế hoạch (gộp dòng, kiểm tên và số), thẻ một lần, miễn ngưỡng sau khi đồng ý, trần cứng không hỏi, xoá / sửa lẫn trong kế hoạch, xoá luôn hỏi, từ chối, thẻ lỗi, song song, lượt mới, lệnh tạo nhiều hơn kế hoạch bị hoàn tác;
  - `ChatCardE2ETests`: xoá qua thẻ (Đồng ý / Không), khung chat đóng, hết giờ, Dừng khi thẻ mở, hai thẻ liên tiếp, kế hoạch lớn đồng ý một lần, kế hoạch bị khai thiếu, kế hoạch quá trần, không lệnh MCP nào trả lời được thẻ;
  - `EverySampleThroughTheCardTests`: MỌI mẫu `WriteToolSamples` qua thẻ: "Không" chặn trước Transaction (mô hình không đổi), "Đồng ý" chạy đúng một Transaction, thẻ nào cũng đúng dạng;
  - `ApprovalStaticTests`: không còn TaskDialog ở cổng, chỉ `ApprovalBroker` trả lời cổng, chỉ `ApprovalCardViewModel` là nơi hiện thẻ và gọi `Choose`, kế hoạch chỉ do lõi dựng, thứ tự trần → sửa / xoá → thẻ kế hoạch.
- Test cũ cập nhật theo đúng thiết kế mới: `SafetyBypassTests.SafetyPolicyGate_HasNoSwitchToTurnItOff` (thêm bộ đếm số nguyên `_planElementsInTurn`, vẫn không có công tắc), `SafetyPolicyTests` / `M0ExportTests` / `Nc6WiringAndLogTests`
  (hộp Revit thành thẻ), `Gd4AttackTests` (chữ), `BuildLayoutTests`, `UiHygieneTests` (Chat.Core tham chiếu Tools.Core). Không bỏ hay tắt test nào.
- Ảnh giao diện: thêm cảnh `18-the-xac-nhan` ở `tests/AIchatREVIT.UiSnapshot` (chỉ CI Windows chụp).

## Phần chưa kiểm được
- Chưa chạy trên Revit thật: `DispatcherFrame` trong ExternalEvent (thẻ có vẽ và bấm được, Revit có xử lý sự kiện khác chen vào không), mở lại khung chat từ `ExternalEvent`, `RevitBackend.CountModelElements` (bản sàn / mái có thể sinh thêm phần tử phụ), giao diện thẻ sáng / tối.
- Khi một thẻ đang mở, Revit vẫn nhận thao tác khác của khách (không khoá cửa sổ): khách có thể sửa mô hình tay trong lúc chờ; kết quả lệnh vẫn đúng vì lệnh chạy sau khi bấm.
- Lời văn màn hình lần chạy đầu (`FirstRunTexts`) còn nói "Revit hiện hộp hỏi lại": chưa đổi vì đổi lời văn phải tăng `PrivacyVersion` (khách phải đồng ý lại). Đã duyệt và đổi 11/12/2026 (bước LV1-SAU, `PrivacyVersion` 3).
- CI: xem "Tiến độ".

## Con số chờ chủ dự án duyệt
| Số | Dùng ở | Khách thấy | Đề xuất / lý do |
| --- | --- | --- | --- |
| Trần kế hoạch tạo mới 300 phần tử mỗi lệnh | `SafetyLimits.MaxPlanElements` | lệnh gộp quá 300 bị từ chối, Claude được báo chia nhỏ | 300: một tầng nhà còn xa mới tới; chống kế hoạch vô hạn |
| Hết giờ thẻ 210 giây | `SafetyLimits.ApprovalAnswerTimeout` | thẻ tự biến mất, lệnh bị từ chối | nhỏ hơn `FinishTimeout` 4 phút để Claude nhận câu trả lời rõ |
| Tối đa 20 dòng loại phần tử, 40 ký tự mỗi tên | `MaxPlanItems`, `MaxPlanLabelChars` | thẻ kế hoạch không dài quá màn hình | số kỹ thuật |
| Cho phép tạo thừa so với kế hoạch: 0 | `SafetyLimits.PlanOvershootAllowed` | lệnh gộp bị hoàn tác nếu tạo nhiều hơn kế hoạch | 0; nới nếu thử Revit thật thấy hoàn tác oan do phần tử phụ |
| Ngưỡng thẻ kế hoạch: quá 50 (như ngưỡng cũ) | `SafetyPolicyGate.PlanNeedsCard` | kế hoạch nhỏ không hỏi | dùng lại ngưỡng đã duyệt |

## Quyết định tự chọn
1. **Broker nằm ở Tools.Core, thẻ ở Chat.Core**, thêm tham chiếu Chat.Core → Tools.Core (thay vì bắc cầu ở Addin) để toàn bộ đường đi (cổng, broker, thẻ, khung chat) test được trên Linux bằng test thật.
2. **Một thẻ mỗi lúc, thẻ khác xếp hàng** (cả ở broker lẫn khung chat) thay vì nhiều thẻ cùng hiện: câu trả lời luôn đúng thẻ của lệnh.
3. **Dừng = "Không" cho thẻ đang mở**: Claude Code đã bị tắt nên lệnh đang chờ không nên chạy tiếp ngoài ý khách.
4. **Khung chat đóng: tự mở lại; không mở được: từ chối** (không bao giờ tự đồng ý). Kiểm lại việc `pane.Show()` trong ExternalEvent trên Revit thật.
5. **Kế hoạch tạo mới nhỏ (≤ 50) không hỏi**, như lệnh thường; cộng dồn trong lượt vẫn áp dụng.
6. **Đối chiếu phần tử thật nghiêm (0 thừa), bộ đếm Revit thật loại Sketch / SketchPlane**: thà hoàn tác oan còn hơn tạo thừa; nới khi có số liệu thật.
7. **Chữ thẻ lấy lại nguyên từ `SafetyTexts` / `ImageConsentTexts`** (đổi "Có" thành "Đồng ý"), không viết lời văn thứ hai.

## Tiến độ
- Mã, test, tài liệu xong. Commit mã `994c2c4` đã đẩy lên `origin/rvt/lv1-at-cong`; CI run `48715476765` thành công trên `994c2c4` (đọc bằng `gh api`).
- Local (Linux, net10.0): 3323 test đạt, 0 lỗi; `-p:AllTestFrameworks=true` biên dịch đủ net48 / net8.0 / net10.0 (0 lỗi); build add-in bốn đời 0 lỗi 0 cảnh báo. Số ký tự `tools/list` không đổi (không thêm lệnh MCP).
- Việc còn lại: chủ dự án thử tay theo `docs/checklist-lv1.md` mục "Cổng an toàn trong khung chat"; duyệt bảng "Con số chờ duyệt" và lời văn thẻ.
