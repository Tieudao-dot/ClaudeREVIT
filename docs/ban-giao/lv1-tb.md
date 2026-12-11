# Bàn giao: đợt LV1, thông báo và xác nhận khác vào khung chat (LV1-TB)

Nhánh `rvt/lv1-tb-thong-bao`, tách từ `origin/rvt/lv1-at-cong-test` (`f57bea4`), gộp `origin/rvt/quy-tac-lam-viec`. Soạn 11/12/2026.
**Chưa chạy trên Revit thật** (cloud không có Revit, Windows, WPF): thẻ vẽ và bấm được lúc `DispatcherFrame` trên luồng giao diện cho xác nhận của skill, mở lại khung chat từ nút ribbon,
giao diện thẻ sáng / tối, bấm đúp thật chỉ kiểm được bằng view model + đồng hồ giả; cậu thử theo `docs/checklist-lv1.md` mục "Thông báo và xác nhận khác nằm trong khung chat (LV1-TB)".

## Yêu cầu
Chủ dự án (11/12/2026): "tất cả các thông báo từ add-in phải thực hiện trong khung chat, không hiển thị ra ngoài; nếu khách chat gì thì phải yêu cầu khách hoàn thành xác nhận trước rồi mới
thực hiện tác vụ khác". LV1-AT đã đưa hộp của cổng an toàn và hộp hỏi ảnh view vào khung chat; task này làm phần còn lại, dùng lại cơ chế thẻ của LV1-AT (một thẻ một lúc, hàng đợi, Gửi tắt
khi còn thẻ, không đường nào để Claude / skill / tin nhắn bấm hộ, quá hạn / khung đóng / Dừng = "Không").

## Danh sách đã chuyển và giữ ngoài
| Chỗ | Trước | Nay | Lý do (nếu giữ ngoài) |
| --- | --- | --- | --- |
| Nút **Thư mục xuất** (`OpenExportFolderCommand`): thư mục không an toàn, lỗi mở | `TaskDialog` | **Thẻ một nút Đóng** trong khung chat (`ChatNotice.Show`); mở lại khung chat nếu đang đóng | Khung chat không hiện được (chưa mở dự án, chưa dựng) thì dùng hộp của Revit, qua đúng một hàm dự phòng |
| Nút **Giới thiệu** khi cửa sổ WPF lỗi (`AboutCommand`) | `TaskDialog` | Thẻ một nút Đóng (cùng cách trên) | |
| Nút **Giới thiệu** (cửa sổ chẩn đoán `AboutWindow`) | cửa sổ WPF | **GIỮ cửa sổ** | Là bảng chẩn đoán nhiều dòng, bôi đen được, có nút **Chép** không đóng cửa sổ: thẻ chặn khung chat và chỉ có nút bấm một lần không hợp. Thông tin tương tự đã có trong Cài đặt > Kiểm tra hệ thống / Xuất gói báo lỗi (trong khung chat). Không phải xác nhận hay thông báo lỗi. Chủ dự án muốn bỏ hẳn nút này thì nói |
| Nút **Chat** lỗi lạ khi bật / tắt (`ChatToggleCommand`, nhánh `catch`) | `TaskDialog` | Thẻ một nút Đóng nếu khung hiện được; không thì hộp của Revit | |
| Nút **Chat**: khung chat chưa đăng ký được lúc khởi động; chưa mở dự án nên Revit không hiện bảng | `TaskDialog` | **GIỮ hộp của Revit** | Không có khung chat để hiện thẻ (yêu cầu của chủ dự án: "khi khung chat chưa mở được") |
| Báo lỗi khởi động add-in (`App.cs` `TryShow`) | `TaskDialog` | **GIỮ** | Khung chat chưa tồn tại ở lúc khởi động |
| `ConfirmWindow` (`WpfChatPrompts`): đăng xuất Claude Code, xoá lịch sử dự án / toàn bộ | cửa sổ WPF | **Thẻ hai nút** (`CardPrompts.Confirm`) | |
| `WpfSkillDialogs.Confirm`: xoá skill, khôi phục bản trước, ghi đè file xuất | `ConfirmWindow` | Thẻ hai nút | |
| `WpfSkillDialogs.ShowMessage`: mọi lỗi / báo của Skill vẽ (hơn 20 chỗ) | `ConfirmWindow` một nút | Thẻ một nút Đóng (`CardPrompts.Notify`, không chờ) | |
| Cửa sổ **soạn / xem skill** (`SkillEditorWindow`) | cửa sổ WPF | **GIỮ cửa sổ** | Là trình soạn chữ nhiều dòng (tên, mô tả, nội dung dài, danh sách lưu ý, ô "Bật sau khi lưu"), không phải thông báo hay xác nhận; khung chat hẹp và đang dock không đủ chỗ sửa văn bản dài. Làm thành màn hình trong khung chat đòi viết lại `SkillsPanelViewModel` (hơn 1000 dòng, 7 chỗ gọi đồng bộ) và không có cách thử giao diện ở cloud: rủi ro lớn cho lợi ích nhỏ. Nó đã chặn khung chat (modal). Làm thành màn hình chat được nếu cậu muốn, là một task riêng |
| Hộp **mở / lưu file** của Windows (thêm skill, xuất skill, đính kèm bảng, gói báo lỗi) | hộp của Windows | **GIỮ** (chủ dự án cho phép) | |

Còn thẻ chưa trả lời trong khung chat thì: hộp mở / lưu file và cửa sổ soạn skill không mở (thẻ nhắc hoàn thành thẻ trước); hỏi xác nhận mới bị từ chối (là "Không") kèm nhắc.

## Đã làm
- **`CardPrompts`** (`Chat.Core/Safety/CardPrompts.cs`, thay `WpfChatPrompts`/`ConfirmWindow`, cài `IChatPrompts`): `Confirm` hiện thẻ hai nút ("Không" là mặc định) rồi chờ bằng `IApprovalWaiter` (add-in: bơm tin nhắn
  của luồng giao diện, `DispatcherFrameWaiter` như thẻ của cổng); `Notify` hiện thẻ một nút Đóng, không chờ, xếp hàng sau thẻ đang mở. Hết giờ (`SafetyLimits.ApprovalAnswerTimeout`), chưa gắn khung chat,
  khung đóng, lỗi, còn thẻ khác đang mở: là "Không", không bao giờ tự đồng ý.
- **`ChatNotice`** (`Addin/ChatNotice.cs`): `Show(app, heading, message)` cho nút ribbon: mở lại khung chat nếu đang đóng, hiện thẻ; chưa được thì hộp của Revit (nơi dự phòng DUY NHẤT).
- **Chống bấm đúp (e/a):** `ApprovalCardViewModel` bỏ qua mọi cú bấm trong `SafetyLimits.ApprovalIgnoreClicksFor` (0,5 giây) đầu của MỌI thẻ (xác nhận lệnh, kế hoạch, ảnh view, skill, thông báo); thẻ kế tiếp trong
  hàng đợi có khoảng riêng của nó. Đồng hồ đơn điệu, test truyền đồng hồ giả.
- Giao diện thẻ dùng chung (`Views/ApprovalCard.xaml`, file theme duy nhất); dòng nhắc "tin chưa được gửi" đổi thành "bấm một nút ở thẻ phía trên" (thẻ thông báo không có Đồng ý / Không). Xoá `ConfirmWindow`.
- Ảnh UiSnapshot: cảnh `07` và `08` nay chụp thẻ trong khung chat, thêm `19-the-thong-bao`.
- Test: `tests/AIchatREVIT.Tests/Tools/Lv1Tb/CardPromptsTests.cs` (thẻ thông báo, thẻ xác nhận, hàng đợi lẫn loại, tin chen vào, bấm đúp trong 0,5 s với đồng hồ giả, khung đóng / Dừng / hết giờ / lỗi) và
  `LvTbStaticTests.cs` (danh sách đóng cửa sổ ngoài còn lại, `TaskDialog` chỉ ở `App.cs`, `ChatNotice.cs` và hai chỗ của `ChatToggleCommand`); `LvAtTestTests` thu hẹp danh sách `TaskDialog` còn lại,
  ghim con số 500 ms. Mười mấy test cũ của LV1-AT dựng thẻ với khoảng bỏ qua 0 (`TimeSpan.Zero`) để bấm ngay.

## Việc để bước gộp (không làm ở nhánh này)
- **Thẻ hỏi ảnh nhiều góc phải nêu số ảnh (`angles.Count`)** (phát hiện ở test L3): nằm ở nhánh L3 (`origin/rvt/lv1-l3-nhin-3d-test` @ `3db1fba`), bước gộp làm; thẻ `ImageConsentTexts`/`ImageConsentRequest` ở nhánh này chưa có số ảnh.
- Lời văn màn hình lần chạy đầu (`FirstRunTexts`) vẫn nói "Revit hiện hộp hỏi lại": chưa đổi, không đổi `PrivacyVersion` (chờ chủ dự án duyệt lời văn).

## Con số chờ chủ dự án duyệt
| Số | Dùng ở | Khách thấy | Đề xuất / lý do |
| --- | --- | --- | --- |
| Thẻ mới bỏ qua mọi cú bấm trong 0,5 giây đầu | `SafetyLimits.ApprovalIgnoreClicksFor` | bấm vội vào thẻ vừa hiện không có tác dụng, phải bấm lại | 0,5 giây: đủ cho cú bấm đúp (thường dưới 0,3 s), chưa đủ lâu để khách thấy chậm. Đổi một chỗ ở `ToolLimits.cs` |
| Hết giờ thẻ xác nhận của skill / đăng xuất / lịch sử: dùng lại 210 giây | `SafetyLimits.ApprovalAnswerTimeout` | thẻ tự biến mất, việc đó không làm | dùng lại số đã duyệt, không thêm số mới |

## Quyết định tự chọn
1. **Giữ giao diện đồng bộ của `IChatPrompts` / `ISkillDialogs`** (`Confirm` trả bool ngay): thẻ chờ bằng bơm tin nhắn như thẻ của cổng, thay vì viết lại hơn 20 chỗ gọi thành bất đồng bộ.
2. **Hỏi xác nhận mới lúc còn thẻ khác thì là "Không" kèm nhắc, không xếp hàng**: tránh hai vòng chờ lồng nhau trên một luồng (vòng trong không thoát được trước vòng ngoài); thông báo (không chờ) thì xếp hàng.
3. **Thông báo không có hạn giờ**: thẻ thông báo nằm đó tới khi khách bấm Đóng (khách cần thấy tin; tới khi đóng thì Gửi tắt, đúng ý "hoàn thành xác nhận trước"). Dừng / cuộc trò chuyện mới / đóng khung dọn thẻ.
4. **Không có đường dự phòng bằng cửa sổ cho `Confirm` / `Notify` của khung chat** (đã xoá `ConfirmWindow`): khung chat đã đóng thì mục Skill vẽ và Cài đặt cũng không còn để bấm.
5. **`AboutWindow`, `SkillEditorWindow` giữ** (lý do ở bảng trên).
6. **Thẻ thông báo dùng khung của thẻ xác nhận** (một nút, "Đóng" là nút mặc định), không dựng kiểu thứ hai.

## Phần chưa kiểm được
- Chưa chạy trên Revit thật: `DispatcherFrameWaiter` cho `CardPrompts.Confirm` (bấm nút Xoá skill → thẻ vẽ được và trả lời được), `pane.Show()` từ lệnh ribbon, thẻ lúc khung chat thả nổi / nhiều màn hình,
  cú bấm đúp thật (có thể 0,5 s quá ngắn / dài). Ảnh giao diện do CI Windows chụp.
- Việc Revit gọi lệnh ExternalEvent của Claude trong lúc `CardPrompts.Confirm` đang bơm tin nhắn: lệnh sẽ xếp hàng sau thẻ (`_oneAtATime` của broker), vòng của `Confirm` chờ tới khi vòng của lệnh xong; không gây hại, cần xem trên Revit thật.

## Tiến độ
- Mã, test, tài liệu xong. Build add-in bốn đời 0 lỗi / 0 cảnh báo; `dotnet test` net10.0 3355 đạt, 0 lỗi (3336 + 19 test mới); build test ba nền 0 lỗi; build UiSnapshot 0 lỗi.
- Commit mã `84543c5`, đã đẩy lên `origin/rvt/lv1-tb-thong-bao`. CI run `48732352725` (job `149804483196`) trên `84543c5`: **thành công ngay lượt đầu**, không dùng lượt sửa theo CI nào.
  Test: net48 3355 / 3355, net8.0 3355 / 3355, net10.0 3355 / 3355 (0 lỗi); Node `# pass 146`, `# fail 0`; `RESULT: all checks passed.`; thử cài / cài đè / gỡ / PDF / bước ký thành công;
  ảnh giao diện `exit=0 images=76` (có cảnh `07`, `08` mới và `19-the-thong-bao`).
