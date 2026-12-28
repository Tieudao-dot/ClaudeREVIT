# Bàn giao: bước test LV1-TB (thông báo và xác nhận khác chuyển vào khung chat, chống bấm đúp 0,5 giây)

Nhánh `rvt/lv1-tb-thong-bao-test`, tách từ `eb604ea` (tip của `rvt/lv1-tb-thong-bao`, mã `84543c5`; nhánh đó tách từ `rvt/lv1-at-cong-test` `f57bea4`). Soạn 11/12/2026 bằng agent chưa viết phần nào của task.
**Chưa chạy trên Revit thật, chưa thử Claude Code thật** (cloud không có Revit, Windows, WPF): `DispatcherFrameWaiter` thật, thẻ vẽ và bấm được trên WPF thật, bấm đúp thật,
thông báo khi khung chat chưa dựng được chỉ kiểm được bằng view model + đồng hồ giả + Revit giả; ảnh giao diện do CI Windows chụp. Việc cậu tự thử: `docs/checklist-lv1.md` mục B.1 – B.4.

## Đã kiểm gì
- Đọc toàn bộ `git diff f57bea4..eb604ea` phần mã (24 file): `CardPrompts`, `ApprovalCardViewModel` (khoảng bỏ qua, `ChooseFor`), `ChatNotice`, `ChatPaneHost`, `ChatToggleCommand`, `AboutCommand`,
  `OpenExportFolderCommand`, `WpfSkillDialogs`, `SkillHost`, `DispatcherFrameWaiter` (`ApprovalHost.cs`), `ApprovalBroker`, các chỗ gọi `IChatPrompts` / `ISkillDialogs` trong `ChatViewModel`, `ChatHistoryController`, `SkillsPanelViewModel`.
- Build bốn đời, toàn bộ test, build test ba nền, build `AIchatREVIT.UiSnapshot`; soát từng test cũ bị sửa; lập bảng đối chiếu chỗ gọi cũ → thẻ mới; cấy 24 lỗi có chọn lọc; sửa / thêm test.
- Kết luận về an toàn: **không tìm thấy đường nào tự đồng ý hoặc chạy hành động phá dữ liệu mà khách chưa bấm nút đồng ý**. Chỉ có lỗ hổng về TEST (bốn chỗ xác nhận chưa có test nào đòi hỏi, mục dưới), không có lỗi mã.

## Build và test
| Hạng mục | Kết quả |
| --- | --- |
| Build add-in 2024 / 2025 / 2026 / 2027 (`-p:RevitVersion`), cloud | 0 lỗi, **0 cảnh báo** cả bốn đời |
| `dotnet test tests/AIchatREVIT.Tests -c Release` (net10.0), cloud | trên `eb604ea`: 3355 đạt / 0 lỗi; sau thêm test: **3390** đạt / 0 lỗi (35 test mới) |
| Build test `-p:AllTestFrameworks=true` (net48, net8.0, net10.0) và `AIchatREVIT.UiSnapshot`, cloud | 0 lỗi |
| CI (Windows, chạy thật net48 / net8.0 / net10.0, Node, thử cài, ảnh) | xem mục "CI" cuối file |

## Bảng đối chiếu: mọi chỗ gọi xác nhận / thông báo cũ ở `f57bea4` → nay
(quét `ConfirmWindow`, `WpfChatPrompts`, `TaskDialog`, `MessageBox`, `ShowDialog`, `IChatPrompts`, `ISkillDialogs` trên toàn `src/` và `tests/` ở hai commit)
| Chỗ gọi cũ (`f57bea4`) | Loại | Nay (`eb604ea`) | Xác nhận còn nguyên? |
| --- | --- | --- | --- |
| `ChatViewModel.Logout` → `IChatPrompts.Confirm` → `WpfChatPrompts` / `ConfirmWindow` | xác nhận phá (đăng xuất cả máy) | `CardPrompts.Confirm`: thẻ hai nút, "Huỷ" mặc định | Có (test mới 6 đường không-đồng-ý + 1 đường đồng ý) |
| `ChatHistoryController.ClearProject` / `ClearAll` → `IHistoryChatSurface.Confirm` → `IChatPrompts` | xác nhận phá (xoá lịch sử) | `CardPrompts.Confirm` | Có (`ClearProject` đã có test; **`ClearAll` chưa test nào đòi hỏi hỏi, đã thêm**) |
| `SkillsPanelViewModel.Delete` → `ISkillDialogs.Confirm` → `WpfSkillDialogs` → `WpfChatPrompts` | xác nhận phá (xoá skill) | `WpfSkillDialogs.Confirm` → `CardPrompts.Confirm` | Có |
| `SkillsPanelViewModel.Restore` (khôi phục bản trước) | xác nhận phá | như trên | Có (**chưa test nào, đã thêm**) |
| `SkillsPanelViewModel.Export` dạng thư mục (ghi đè file xuất) | xác nhận phá | như trên | Có (có test ở `SkillHardeningTests`; thêm test qua thẻ) |
| `WpfSkillDialogs.ShowMessage` (hơn 20 chỗ báo lỗi / báo) | thông báo (`ConfirmWindow` một nút) | `CardPrompts.Notify`: thẻ một nút "Đóng" | Không phải xác nhận |
| `OpenExportFolderCommand` (2 chỗ `TaskDialog`) | thông báo | `ChatNotice.Show` (thẻ; hộp Revit chỉ khi thẻ không hiện được) | Không phải xác nhận |
| `AboutCommand` (cửa sổ lỗi) | thông báo | `ChatNotice.Show` | Không phải xác nhận |
| `ChatToggleCommand` (3 `TaskDialog`) | thông báo | 1 chỗ lỗi lạ → `ChatNotice.Show`; 2 chỗ "khung chat chưa mở được" giữ `TaskDialog` | Không phải xác nhận |
| `App.cs` (1 `TaskDialog`, lỗi khởi động) | thông báo | giữ (khung chat chưa tồn tại) | Không phải xác nhận |
| `AboutCommand` → `AboutWindow.ShowDialog` | cửa sổ chẩn đoán | giữ | Không phải xác nhận |
| `WpfSkillDialogs.ShowEditor` → `SkillEditorWindow.ShowDialog` | trình soạn skill | giữ | Không phải xác nhận |
| `WpfSkillDialogs.PickImportFile / PickExportPath`, `WpfSupportBundleDialog`, `WpfTablePicker` | hộp mở / lưu file của Windows | giữ (chủ dự án cho phép) | Không phải xác nhận |
| `ApprovalBroker` (cổng an toàn, ảnh view), LV1-AT | xác nhận | không đổi (đã là thẻ) | Có (không đụng) |
| UiSnapshot cảnh `07`, `08` (`ConfirmWindow`) | ảnh | vẽ thẻ trong khung chat | n/a |

**Kết luận bảng:** không mất xác nhận nào. Hai nơi gọi xác nhận còn dùng kiểu `_prompts == null || …` (lịch sử, `ChatViewModel.LichSu.cs`) và `_prompts != null && !…` (đăng xuất): nếu KHÔNG có `IChatPrompts`
thì tự đồng ý. Có từ trước task này, trong add-in luôn truyền `CardPrompts` (không bao giờ null), nhưng nếu ai đó dựng `ChatViewModel` không truyền prompts thì đăng xuất / xoá lịch sử không hỏi (xem "Lỗi còn lại").

## Các điểm soi (kết quả)
1. **Xác nhận phá dữ liệu, mọi đường mặc định là "Không".** Đã kiểm bằng test (mỗi đường × đăng xuất, xoá skill, khôi phục bản trước, ghi đè file xuất): khách bấm "Không", Dừng, khung chat đóng,
   hết giờ (không ai bấm), bấm "Đồng ý" quá vội trong 0,5 giây → luôn giữ nguyên; chưa gắn khung chat / lỗi của cách chờ / còn thẻ khác đang mở → "Không" (test có sẵn + test mới). Chỉ nút "Đồng ý"
   do khách bấm sau 0,5 giây mới chạy. Nút của thẻ cũ bấm muộn không trả lời thẻ mới (test mới qua `CardPrompts`, trước đó chỉ test ở thẻ cổng). Dừng / khung đóng trả "Không" ngay chứ không đợi 210 giây (test mới).
2. **Chống bấm đúp 0,5 giây.** Khoảng bỏ qua nằm ở một chỗ duy nhất (`ApprovalCardViewModel.Choose`, tính từ lúc thẻ được HIỆN, không phải lúc được xếp hàng) nên áp cho MỌI thẻ qua `Present`: thẻ cổng
   (xác nhận ghi / kế hoạch / ảnh view), thẻ xác nhận của skill / đăng xuất / lịch sử, thẻ thông báo (test mới dựng đủ bốn kiểu thẻ). Cú bấm sớm bị BỎ, không xếp hàng chạy sau (test mới: để đồng hồ chạy 10 giây rồi
   thẻ vẫn mở). Kịch bản hai thẻ liền nhau đi qua `ApprovalBroker` thật trên luồng nền (xoá rồi kế hoạch), bấm đúp cả nút mới lẫn nút cũ: thẻ hai không bị duyệt (test mới). Test dùng đồng hồ giả (`ManualClock`);
   hai test dùng đồng hồ thật chỉ khẳng định khi chưa quá 200 ms trôi qua (trước đó `TheRealClock_AlsoIgnoresAnImmediateClick` có thể chập chờn khi máy CI đứng hình gần nửa giây giữa hai dòng; đã sửa). Số 0,5 ở
   `SafetyLimits.ApprovalIgnoreClicksFor` và ở bảng "Con số chờ chủ dự án duyệt" của `lv1-tb.md`; `LvAtTestTests` ghim con số 500 ms.
3. **Test cũ bị sửa** (bảng dưới): không cái nào yếu đi.
4. **Thông báo xếp hàng.** 40 thông báo liên tiếp hiện lần lượt, không mất cái nào (test mới); thông báo xảy ra lúc thẻ xác nhận đang chờ không thay thế nó, hiện sau nó (test mới + `Notices_QueueBehindAnOpenCard…`).
   Chữ trong thẻ (ngoại lệ, đường dẫn) không đi vào `ChatTurnRequest`, danh sách tin hay lịch sử (test mới với chuỗi "khoá bí mật" + đường dẫn hồ sơ người dùng; cấy lỗi làm lọt chữ thẻ vào lời gửi: test mới bắt).
   Chữ lỗi hiện trong thẻ (`ex.GetType().Name`, `ex.Message`, đường dẫn thư mục xuất) giống hệt chữ của `TaskDialog` trước đó, không thêm thông tin; thẻ không vào lịch sử, nhật ký lệnh hay gói báo lỗi.
5. **`DispatcherFrameWaiter` cho xác nhận skill (đọc mã, không chạy được trên Revit thật).** Đã rà: `task.IsCompleted` trả ngay; gọi từ luồng khác → chặn luồng bằng `BlockingApprovalWaiter` (không bơm); khung bơm thoát khi
   có câu trả lời (`ContinueWith` → `BeginInvoke`), khi hết giờ (`DispatcherTimer`), và khi khung chat đóng (`Dispose` → `DeclineAll` → hoàn tất công việc → khung thoát, test mới đo "ngay, không đợi hạn dài").
   Vào lại: lúc bơm khung, bấm nút khác dẫn tới xác nhận thứ hai → `CardPrompts.Confirm` thứ hai thấy `HasPendingCard` nên trả "Không" kèm nhắc, không đẩy khung lồng thứ hai (test mới, cách chờ giả bơm lại).
   Còn mở, **chỉ Revit thật kiểm được**: (a) lệnh của Claude đến (ExternalEvent) trong lúc khung bơm của `CardPrompts.Confirm` đang chạy: lệnh xếp thẻ của cổng SAU thẻ xác nhận skill và đẩy khung bơm thứ hai lồng bên trong
   khung đầu; khung đầu chỉ thoát được sau khi khung trong xong, nên việc "xoá skill" khách vừa bấm Đồng ý chỉ thực hiện sau khi khách trả lời thẻ của Claude (chậm, không sai, không tự đồng ý; xem B.4);
   (b) khung bơm lúc khung chat thả nổi / nhiều màn hình; (c) bấm đúp thật.
6. **Ba trần chữ** (số thật, `ThreeBudgets_HoldInBothModes…`): nạp hết (công tắc tắt) **77 825** ≤ 110 000; nạp sẵn (công tắc bật) **12 166** ≤ 24 000 (9 lệnh lõi); kho lệnh (công tắc bật, cộng hết) **71 787** ≤ 180 000;
   mô tả / lời dặn ≤ 4 096 (lời dặn nạp theo nhu cầu 1 311). 50 lệnh. Công tắc nạp theo nhu cầu vẫn TẮT mặc định (`OverHttp_DefaultEndpointIsUnchanged…` đạt). Task này không đụng `tools/list`.

## Soát test cũ bị sửa (`git diff f57bea4..eb604ea -- <file>`)
| File | Thay đổi | Đánh giá |
| --- | --- | --- |
| `Tools/Lv1At/ApprovalCardTests` | 9 chỗ `new ApprovalCardViewModel(new InlineUiDispatcher())` → thêm `TimeSpan.Zero` | Không yếu đi: các test này kiểm hàng đợi / Dừng / ô tích, không phải khoảng bỏ qua; khoảng bỏ qua có test riêng (cũ của task + mới) |
| `Tools/Lv1At/LvAtTestTests` | 2 chỗ thêm `TimeSpan.Zero`; thêm ghim `ApprovalIgnoreClicksFor == 500 ms`; danh sách `TaskDialog` được phép **hẹp lại** (bỏ `AboutCommand`, `OpenExportFolderCommand`, thêm `ChatNotice.cs`) | Mạnh hơn: thêm một ghim, danh sách chỉ hẹp; `ChatNotice.cs` thay hai lệnh, và `LvTbStaticTests` chặn thứ tự (thẻ trước, hộp Revit sau) |
| `NghiemThu/NghiemThuRig` | thẻ dựng với `TimeSpan.Zero` | Rig nghiệm thu bấm ngay, không phải kiểm bấm đúp; bấm đúp được kiểm ở `CardPromptsTests` + test mới. Không nới luật nào |
| `UiSnapshot/Program.cs` | cảnh 07, 08 vẽ thẻ; thêm cảnh 19 | Chương trình ảnh, không phải test an toàn; +4 ảnh (72 → 76 ở CI) |
Danh sách `.ShowDialog(` còn lại trong `LvTbStaticTests.ModalWindows_AreOnlyTheKnownOnes` là danh sách đóng (đúng 4 file, mỗi file có lý do); `TaskDialog` chỉ ở `App.cs`, `ChatNotice.cs`, `ChatToggleCommand.cs` (hai chỗ).

## Lỗi tìm được
| # | Mức | Điều (lời thường) | Xử lý |
| --- | --- | --- | --- |
| 1 | Vừa (về kiểm thử) | **Xoá toàn bộ lịch sử trò chuyện không hỏi** vẫn không có test nào bắt: cấy lỗi "bỏ hộp hỏi xoá lịch sử toàn bộ" thì 3355 test vẫn xanh (`ClearAll_…` chỉ kiểm xoá, mặc định trả lời "Có") | Thêm test: phải hỏi, trả lời "Không" thì mọi file và tin còn nguyên; bắt được |
| 2 | Vừa (về kiểm thử) | **Khôi phục bản trước của skill không hỏi** cũng không test nào bắt (không có test nào cho nút Khôi phục ở mục Skill vẽ) | Thêm test qua thẻ: 5 đường không-đồng-ý giữ nguyên bản hiện tại, đường đồng ý khôi phục; bắt được |
| 3 | Nhẹ (về kiểm thử) | Khi khung chat đóng / bấm Dừng lúc đang hỏi xác nhận skill, nếu mã quên trả lời ngay thì **vẫn ra "Không" sau 210 giây** nên test cũ vẫn xanh (chỉ chậm, khung bơm của Revit đứng đó 3,5 phút) | Thêm test đo "trả lời Không trong vài giây dù hạn 10 phút"; bắt được |
| 4 | Nhẹ (về kiểm thử) | `TheRealClock_AlsoIgnoresAnImmediateClick` dùng đồng hồ thật, đỏ oan nếu máy CI đứng hình gần nửa giây giữa `Present` và `Choose` | Chỉ khẳng định khi trôi qua dưới 200 ms (cả test cũ và test mới tương tự) |
| 5 | Nhẹ (về kiểm thử) | Test của tôi viết lần đầu cho "đăng xuất không hỏi" chưa chờ việc đăng xuất chạy nền nên không bắt được cấy lỗi 10 | Sửa (chờ `CurrentAccountTask`), nay bắt; test vào lại (`Confirm` đệ quy) nay không sập bộ test khi mã sai |
Không có lỗi trong mã `src/` cần sửa; không sửa file nào trong `src/`.

## Lỗi / rủi ro còn lại (không sửa)
| Mức | Điều | Vì sao không sửa | Đề xuất |
| --- | --- | --- | --- |
| Nhẹ | Dựng `ChatViewModel` **không truyền `IChatPrompts`** thì đăng xuất và xoá lịch sử chạy không hỏi (`_prompts == null ||` / `!= null &&`). Có từ trước task, add-in luôn truyền `CardPrompts` | Đổi sẽ đổi hành vi test cũ; không có đường nào trong add-in thật | Lần sau: đổi thành "không có prompts thì không làm", sửa test dựng không prompts |
| Nhẹ | Thẻ **thông báo không có hạn giờ**: để nguyên thì thẻ cổng của Claude xếp sau nó và hết hạn 210 giây (lệnh bị từ chối, an toàn) | Đã là quyết định tự chọn 3 của task; khách cần thấy tin | Nếu gặp phiền khi thử tay, đặt hạn dài (vài phút) cho thẻ thông báo |
| Nhẹ | Hộp mở / lưu file và cửa sổ soạn skill **không mở lúc còn thẻ**; ngược lại cửa sổ soạn skill và `AboutWindow` đang mở (modal) chặn khung chat; một thẻ thông báo (từ nút ribbon) có thể hiện phía sau cửa sổ modal đó | Cửa sổ giữ ngoài theo quyết định của task | xem mục "Đánh giá" bên dưới |
| Ghi nhận | Nút **Chat**: hai chỗ "khung chat chưa mở được" vẫn là `TaskDialog` (đúng yêu cầu); `ChatNotice.Show` rơi về hộp Revit khi khung chat chưa dựng (mở Revit rồi bấm Thư mục xuất trước khi mở khung chat lần nào): B.4 mục 1 hỏi cậu thấy gì | Chỉ Revit thật biết khung có được dựng lúc bấm không | Chấp nhận được theo lời chủ dự án ("thông báo khi khung chat chưa mở được") |
| Ghi nhận | Enter / Esc: nút của thẻ không có `IsDefault` / `IsCancel`; chỉ nhận phím khi đang được chọn bằng Tab. Cần xem trên WPF thật: sau khi gõ Enter gửi tin, nút nào có tiêu điểm khi thẻ hiện? | Chỉ WPF thật kiểm được | B.4 mục 5 |

## Đánh giá hai cửa sổ giữ ngoài (chỉ ghi nhận, không sửa)
- **`SkillEditorWindow`** (trình soạn skill): không phải thông báo hay xác nhận, nhưng **là cửa sổ modal ngoài khung chat**, nằm ngoài hai ngoại lệ chủ dự án nêu (hộp mở / lưu file của Windows, thông báo khi khung chat chưa mở được).
  Lý do giữ (soạn nhiều dòng trong khung hẹp, 1000 dòng `SkillsPanelViewModel`) hợp lý về kỹ thuật, nhưng đây là lệch so với lời dặn nếu hiểu chặt. **Cậu quyết**: giữ, hay làm một task riêng đưa trình soạn thành màn hình trong khung chat.
- **`AboutWindow`** (Giới thiệu): bảng chẩn đoán có nút Chép; thông tin tương tự đã có ở Cài đặt › Kiểm tra hệ thống / Xuất gói báo lỗi trong khung chat. Giữ được, hoặc bỏ nút này cho khỏi còn cửa sổ ngoài. Không phải xác nhận.

## Cấy lỗi (24 lỗi, trong bản sao `scratchpad/lvtb-cay`, chạy toàn bộ test, phục hồi sau mỗi lỗi; lỗi 6, 10, 11, 14, 19 chạy lại sau khi thêm test)
| # | Lỗi cấy | Kết quả |
| --- | --- | --- |
| 1 | Bỏ hẳn chống bấm đúp | Bắt (9 test đỏ) |
| 2 | Chỉ thẻ đầu tiên có khoảng bỏ qua (thẻ sau không) | Bắt (3) |
| 3 | Thẻ một nút (thông báo) không chống bấm đúp | Bắt (2) |
| 4 | Hết giờ xác nhận skill coi là Đồng ý | Bắt (5) |
| 5 | Chưa gắn khung chat coi là Đồng ý | Bắt (1) |
| 6 | Còn thẻ khác đang mở mà vẫn hỏi tiếp (bỏ chặn vào lại của `Confirm`) | Lần đầu: bộ test sập (đệ quy vô hạn trong test vào lại, không phải đỏ); sau sửa test: **bắt (2 test đỏ)** |
| 7 | Lỗi của cách chờ coi là Đồng ý | Bắt (1) |
| 8 | Bỏ `ChooseFor` (nút thẻ cũ trả lời thẻ mới) | Bắt (3) |
| 9 | Thông báo mới huỷ thẻ xác nhận đang chờ (`DeclineAll` trước `Present`) | Bắt (3) |
| 10 | Đăng xuất không hỏi | Bắt (2 test cũ); test mới của tôi lúc đầu **không** bắt (thiếu chờ việc nền), sau sửa **bắt (8)** |
| 11 | Xoá lịch sử toàn bộ không hỏi | **Không bắt** (bộ cũ 3376 xanh) → thêm test → bắt (1) |
| 12 | Xoá lịch sử của dự án không hỏi | Bắt (1) |
| 13 | Xoá skill không hỏi | Bắt (7) |
| 14 | Khôi phục bản trước không hỏi | **Không bắt** (bộ cũ xanh) → thêm test → bắt (5) |
| 15 | Ghi đè file xuất không hỏi | Bắt (1, `SkillHardeningTests`) + test mới |
| 16 | Một chỗ gọi cũ vẫn dùng `TaskDialog` (`OpenExportFolderCommand`) | Bắt (2, test tĩnh) |
| 17 | Nút mặc định của thẻ xác nhận là Đồng ý (`declineIndex: 0`) | Bắt (3) |
| 18 | Dừng không gỡ thẻ đang hiện | Bắt (3, kể cả `PressingStopWhileTheCardIsOpen_IsNo`) |
| 19 | Khung chat đóng không trả lời thẻ đang mở (bỏ `DeclineAll` trong `Dispose`) | **Không bắt** (bộ test xanh, vì cuối cùng vẫn ra "Không" sau hạn) → thêm test đo "ngay" → bắt (1) |
| 20 | Cho gửi tin khi còn thẻ (bỏ chặn) | Bắt (3) |
| 21 | Chữ của thẻ thông báo lọt vào lời gửi Claude | Bắt (2, test mới + `PreviewWiringTests`) |
| 22 | Khoảng bỏ qua đặt về 0 trong `SafetyLimits` | Bắt (10) |
| 23 | Thông báo bị từ chối khi còn thẻ khác (thay vì xếp hàng) | Bắt (3) |
| 24 | `MainThreadDispatcher.Drain` vào lại chạy lồng | Bắt (1, `TheMainThreadQueue_DoesNotRunAnotherCommandInsideACommandThatIsWaitingOnACard`) |
**Tổng cấy 24, bắt 24.** Trong đó 19 lỗi bị bộ test cũ hoặc test mới bắt ngay lần chạy đầu; 5 lỗi (6, 10, 11, 14, 19) lần đầu không bị bắt "sạch": 11, 14, 19 là lỗ hổng thật của bộ test cũ (xoá lịch sử toàn bộ, khôi phục bản trước, khung đóng trả lời chậm), 6 và 10 do test mới của tôi viết lần đầu chưa đủ chặt. Cả 5 đã thêm / sửa test và chạy lại, đều bắt. Sau mỗi lần mã đã phục hồi; cây chính không bị cấy.

## Test mới (`tests/AIchatREVIT.Tests/Tools/Lv1Tb/LvTbTestTests.cs`, 35 test)
Xoá skill / đăng xuất / khôi phục bản trước / ghi đè file xuất × 5 đường không-đồng-ý (khách bấm "Không", Dừng, khung đóng, hết giờ, bấm "Đồng ý" trong 0,5 giây) + đường đồng ý bằng nút; xoá lịch sử toàn bộ; nút thẻ cũ không trả lời thẻ mới;
Dừng / khung đóng trả lời ngay; xác nhận vào lại lúc bơm khung; thông báo không thay thẻ đang chờ, 40 thông báo không mất; chữ thẻ không vào `ChatTurnRequest` và danh sách tin; bấm đúp qua `ApprovalBroker` thật;
đủ bốn kiểu thẻ có khoảng bỏ qua; cú bấm sớm không xếp hàng; đồng hồ thật chịu được máy CI đứng hình.

## Việc thread làm cần sửa / điểm cần chủ dự án quyết
- Không có sửa bắt buộc cho `src/`.
- Quyết: `SkillEditorWindow` giữ hay đưa vào khung chat; `AboutWindow` giữ hay bỏ; thẻ thông báo có đặt hạn giờ không; bước gộp nhánh L3 (thẻ ảnh nhiều góc nêu số ảnh) vẫn chờ.

## Phần chưa kiểm được
Chưa chạy trên Revit thật, chưa thử Claude Code thật: `DispatcherFrameWaiter` thật, thẻ trên WPF thật (sáng / tối, thả nổi, nhiều màn hình), bấm đúp thật và độ dài 0,5 giây, thông báo khi khung chat chưa dựng (B.4 mục 1),
nút Enter / Esc, lệnh của Claude đến lúc thẻ xoá skill đang mở. Cách thử: `docs/checklist-lv1.md` B.1 – B.4.

## CI
Run `48738261628` trên `bcd60a2` (mã test; nhánh `rvt/lv1-tb-thong-bao-test`), job `149823906080`: **thành công ngay lượt đầu**, không dùng lượt sửa theo CI nào.
Test: ba lần chạy (net48, net8.0, net10.0) mỗi lần `Total tests: 3390`, `Passed: 3390`, 0 lỗi (không có test chập chờn lần này); Node `# pass 146`, `# fail 0`; `RESULT: all checks passed.` (hai lần);
thử cài / cài đè / gỡ bằng `test-installer.ps1` đạt; ảnh giao diện `== UI snapshot exit=0 images=76` (trước task 72; thêm 4 ảnh `19-the-thong-bao`: sáng / tối × 100% / 150%).
Commit cuối của nhánh chỉ sửa bàn giao và checklist (không đổi mã), nên không chạy lại CI cho commit đó.
