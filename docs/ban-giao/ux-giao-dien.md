# Bàn giao: đợt cải thiện UX, bước 2 (giao diện nhóm A và nhóm E)

Nhánh `rvt/ux-giao-dien`, tách từ `rvt/ux-agent` (`9c7f7c9`), đã gộp `rvt/ux-may-chu` (`321fa02`) và `rvt/quy-tac-lam-viec` (không có
gì mới để gộp). Soạn 10/12/2026. Phạm vi: giao diện nhóm A (Cài đặt) và nhóm E (lời chào, báo hết thời hạn); **chưa làm** nhóm B
(Kiểm tra hệ thống, gói báo lỗi), phần hiển thị nhóm C (dòng nhắc sắp hết hạn mức, `IUsageWarningSink` chưa nối vào khung chat) và nhóm
D (tiến độ, nút Huỷ): để bước 3. **Chưa thử trên Revit thật, chưa thử đăng nhập / cài / đăng xuất / mở trình duyệt trên Windows
thật.** Kết quả CI: xem cuối file.

## Đã làm

1. **Bảng Cài đặt (nhóm A).**
   - Bỏ khối tài khoản ở đầu `ChatPane.xaml` (ba nút Đăng nhập / Đăng xuất / Kiểm lại). Thanh công cụ nay là một `WrapPanel` bốn nút
     (Skill vẽ, **Cài đặt**, Lịch sử, Cuộc trò chuyện mới) để ở bề rộng tối thiểu 240 px các nút xuống dòng thay vì bị che.
   - `Views/SettingsBar.xaml` (nút + `Popup` có nền / viền theo theme, không `ContextMenu`, cùng cách đóng mở với `HistoryBar`) và
     `Views/SettingsPanel.xaml` (nội dung, tách riêng để chương trình chụp ảnh vẽ được). Bốn phần:
     1. **Tài khoản:** trạng thái (chưa cài / đang chuẩn bị / chờ trình duyệt / cần dán mã trong cửa sổ lệnh / đã đăng nhập kèm gói /
        gói không dùng được), nút Đăng nhập, Đăng xuất, Kiểm lại; khi cài ngầm lỗi thì hiện lệnh cài và nút **Chép lệnh cài**.
        Không hiện email.
     2. **Model:** "Theo Claude Code" (mặc định, không thêm cờ) + danh sách (do Claude Code báo khi mở bảng lần đầu nếu hỏi được, không
        thì danh sách cố định opus / sonnet / haiku / fable), mỗi dòng một câu giải thích; model đã lưu mà danh sách không có vẫn hiện.
     3. **Mức suy nghĩ:** Theo Claude Code / Thấp / Vừa / Cao (= low / medium / high), mỗi dòng một câu giải thích.
     4. **Tuỳ chọn:** công tắc "Lưu lịch sử trò chuyện" (cùng công tắc với menu Lịch sử, menu giữ nguyên làm lối tắt).
   - View model (không dính WPF): `Chat.Core/ViewModels/SettingsViewModel.cs`; phần tài khoản hiện cho khách ở
     `ChatViewModel.CaiDat.cs`; `ChatViewModel.cs` chỉ sửa chỗ đăng nhập (dùng `IAccountSetupService.LoginAsync(progress, …)` khi có,
     báo giai đoạn qua `AccountPhase`; giữ cách cũ cho dịch vụ chỉ có `IAccountService`).
   - **Dòng nhắc đăng nhập** ở đầu khung chat (`ShowAccountNag`): chưa cài (có trình cài: "Bấm Đăng nhập: AIchatREVIT sẽ cài giúp…";
     không: "mở Cài đặt xem cách cài"), chưa đăng nhập, gói không dùng được (Free), hoặc đang đăng nhập / chuẩn bị (chữ tiến trình,
     không nút). Nút mở thẳng phần **Tài khoản** của bảng Cài đặt.
   - Lỗi từ lượt chat: `ChatFailureKind.PlanNotUsable` → `NotePlanNotUsable()` rồi mở phần Tài khoản; `ModelUnavailable` → mở phần
     Model. Lỗi khác không mở gì.
   - **Lưu lựa chọn:** `Chat.Core/Settings/ChatPreferences.cs`, file `%LocalAppData%\AIchatREVIT\settings\chat-preferences.json`
     (chỉ `model` đã kiểm và `effort`; trường lạ bỏ khi đọc và không ghi lại; file quá lớn / hỏng / thư mục là lối tắt thì dùng mặc định;
     ghi qua file tạm). Nối ở `ChatPaneHost`: đọc và áp ngay lúc dựng khung chat; đổi thì đặt `ClaudeCodeOptions.RunPreferences` cho lượt
     sau. Không lưu được thì vẫn dùng đến khi đóng Revit và hiện một dòng báo.
2. **Lời chào (nhóm E).** `ViewModels/GreetingViewModel.cs` + thẻ trong `ChatPane.xaml` (nằm cùng chỗ các thẻ thiết bị, **ngoài danh sách
   tin** nên không vào lời gửi Claude, không vào lịch sử). Hiện ở file chưa có tin của người dùng hoặc trợ lý; thôi chào khi khách gửi câu
   đầu, khi bấm Đóng (nhớ theo từng file trong phiên Revit), hoặc khi mở lại file đã có lịch sử. Chữ ở `ChatTexts.ChaoHoi.cs`:
   dòng chào; "Cần hỗ trợ, liên hệ {Tên} qua Zalo / số điện thoại: {số}." (bỏ khi chưa có liên hệ; thiếu tên hay số thì chỉ hiện phần
   có); "Phiên bản đang cài … · Phiên bản mới nhất …" (chưa biết bản mới nhất thì chỉ hiện bản đang cài); bản cũ thêm "Đã có bản mới … Liên hệ
   … để nhận bản cài."; bản mới nhất thêm "Bạn đang dùng bản mới nhất." Không có chữ "Claude" hay "Revit" ngoài tên AIchatREVIT (test). Nguồn:
   `DeviceStatus.Contact` / `Version` (bước 1a, đã làm sạch), cộng `Machine.AddinVersion` khi chưa nối máy chủ.
3. **Báo hết thời hạn (nhóm E).** Thẻ khoá `Expired` của `DeviceCardsViewModel` nay dùng `ChatTexts.ExpiredBlocked(status.Contact)`
   ("Bản cài AIchatREVIT trên máy này đã hết thời hạn sử dụng, bạn không thể dùng tiếp. Vui lòng liên hệ … để gia hạn."; thiếu liên hệ thì
   bỏ câu cuối, không tự đặt số) và dòng phụ "Hết hạn từ …". Hành vi chặn không đổi (kiểm bằng test, không sửa): ô nhập và nút Gửi khoá,
   lượt đang chạy xong rồi mới khoá (`DeviceGuardedChatBackend`), Cài đặt và Đăng xuất bấm được. Thẻ khoá `Disabled` đổi một câu: "bằng nút
   Đăng xuất ở trên" thành "trong Cài đặt" (nút đó không còn ở trên). Hàm `DeviceTexts.ExpiredText` (không còn ai dùng) đã xoá.
4. **Giao diện theo kiểu Revit:** kiểu `CR.ChoiceButton` (dòng chọn: nền đậm hơn và viền nổi khi chọn) ở `RevitStyles.xaml`; hai khoá
   `CR.SettingsPopupWidth` (340), `CR.SettingsPopupMaxHeight` (480) ở `RevitTheme.cs`; không màu, phông, cỡ chữ viết cứng
   (`UiHygieneTests`, `ThemeKeyCollisionTests` đạt).
5. **Ảnh giao diện:** `tests/AIchatREVIT.UiSnapshot` thêm cảnh `13-cai-dat` (nội dung `SettingsPanel` trong một cửa sổ, vì Popup là cửa sổ
   riêng không có trong ảnh khung chat), `14-loi-chao`, `15-goi-free`; cảnh `03` đổi lời mô tả. Chỉ CI Windows chụp; máy này chỉ kiểm biên
   dịch (net48, net8.0-windows, net10.0-windows). **Chưa có ảnh thẻ hết thời hạn** (dùng chung `DeviceCardsView` với các thẻ thiết bị; kiểm
   bằng test view model).

## Lệnh chạy lại

```
export DOTNET_ROOT=/opt/dotnet-ms/usr/share/dotnet DOTNET_CLI_TELEMETRY_OPTOUT=1   # nếu SDK nằm ở đó
dotnet test tests/AIchatREVIT.Tests -c Release -p:EnableWindowsTargeting=true
dotnet build tests/AIchatREVIT.Tests -c Release -p:EnableWindowsTargeting=true -p:AllTestFrameworks=true
dotnet build src/AIchatREVIT.Addin -c Release -p:RevitVersion=2024 -p:EnableWindowsTargeting=true   # rồi 2025, 2026, 2027
dotnet build tests/AIchatREVIT.UiSnapshot -c Release -p:EnableWindowsTargeting=true -f net8.0-windows
node --test "server/apps-script/test/*.test.js"
```

## Kết quả (máy cloud, SDK 10.0.405)

- `dotnet test` net10.0: **3039 / 3039 đạt** (trước bước này 2991; thêm 48: `Chat/SettingsTests.cs` 27, `Chat/GreetingAndExpiryTests.cs` 17,
  `UiHygieneTests` 3 mới và 1 sửa, `BuildLayoutTests` 2 dòng).
- Build `-p:AllTestFrameworks=true` (net48, net8.0, net10.0), add-in bốn đời (2024 đến 2027), UiSnapshot ba nền: đạt. Node: 146 / 146.
- Test net48 và net8.0 chỉ kiểm biên dịch trên máy này (không có runtime); chạy thật ở CI.

## Bảng "Con số chờ chủ dự án duyệt"

| Số | Dùng ở | Khách thấy gì | Vì sao đề xuất |
| --- | --- | --- | --- |
| Rộng bảng Cài đặt 340 px, cao tối đa 480 px (rồi có thanh cuộn) | `RevitTheme.cs` (`CR.SettingsPopupWidth`, `CR.SettingsPopupMaxHeight`) | cỡ bảng mở ra từ nút Cài đặt | đủ chỗ cho dòng giải thích mà không che hết bảng Revit |
| Tên và số liên hệ tối đa 60 điểm mã | từ bước 1a (`DeviceLimits`) | dòng liên hệ ở lời chào và thẻ hết hạn | như bảng của `ux-may-chu.md` |

Các số của bước 1b (đăng nhập 5 phút / 3 giây / 60 giây, cài 10 phút, ba mức suy nghĩ) giữ như `ux-agent.md`.

## Lời văn chờ duyệt

Mọi chữ mới ở `ChatTexts.CaiDat.cs` và `ChatTexts.ChaoHoi.cs` (đề xuất): tên bốn phần (Tài khoản, Model, Mức suy nghĩ, Tuỳ chọn), câu
giải thích mức suy nghĩ ("Trả lời nhanh, ít cân nhắc…", "Cân bằng…", "Cân nhắc kỹ hơn…"), ba câu dòng nhắc đăng nhập, câu hướng dẫn dán mã
khi hiện cửa sổ lệnh. Câu chào và câu hết thời hạn dùng đúng chữ chủ dự án dặn.

## Quyết định tự chọn

1. **Không tự chặn Gửi khi đọc được gói Free**, chỉ nhắc (dòng nhắc, dòng đỏ trong Cài đặt). Lý do: gói đọc qua giao thức ngoài tài liệu;
   đọc sai thì chặn oan người trả phí. Claude Code từ chối thì báo và mở Cài đặt. Đổi lại được bằng một điều kiện ở `CanSend`.
2. **Tài khoản Team / Enterprise và đăng nhập bằng API key: cho dùng như hiện nay, không chặn gì** (chủ dự án chưa chốt; chọn cách an toàn
   là không đổi hành vi đang chạy). Chỉ hiện trạng thái và tên gói (hoặc "API (Console)"); không có luật nào riêng cho hai loại này.
3. **Đăng xuất (chủ dự án chốt 10/12/2026, nguyên văn):** "đăng xuất = xoá đăng nhập máy + mở trang Claude hướng dẫn đăng xuất trình duyệt; giữ
   Đăng xuất khi hết hạn". Đã làm: nút Đăng xuất trong Cài đặt (hộp hỏi xác nhận như cũ), dòng thông báo (có hướng dẫn mở trang Claude) hiện
   trong khung chat, và nút Đăng xuất **vẫn bấm được khi máy hết thời hạn hay bị khoá** (test `ExpiredMachine_…SettingsAndLogoutStayUsable`).
4. **Nút "Cài đặt" bằng chữ, chưa có biểu tượng bánh răng:** không kiểm được WPF trên máy này; dữ liệu hình vẽ gõ tay mà sai thì khung chat không
   mở được. Thêm biểu tượng sau khi chủ dự án xem ảnh CI.
5. **Dòng chọn dùng nút bật / tắt của theme (`CR.ChoiceButton`), không dùng `RadioButton` / `CheckBox` của Windows** (không theo bộ màu Revit;
   `UiHygieneTests` chặn dùng lại).
6. **Lời chào nhớ "đã đóng / đã chat" theo file trong phiên Revit**, không ghi ra đĩa: mở lại Revit, file chưa chat mà đã đóng thẻ thì chào lại.
   Sau khi đã chat ở file đó, bấm "Cuộc trò chuyện mới" cũng không chào lại.
7. **Mở bảng Cài đặt tự động khi lỗi gói / model:** theo lời dặn; bảng là Popup tự đóng khi bấm ra ngoài.
8. **Danh sách model hỏi khi mở bảng lần đầu** (và lần mở sau mỗi lần đăng nhập / đăng xuất), chạy nền; chưa hỏi được thì giữ danh sách cố định.

## Chưa kiểm được

- Giao diện thật (bố cục, màu, Popup, cuộn tới phần Tài khoản / Model, chữ không bị cắt ở 240 px) chỉ xem được trên Windows / Revit: xem ảnh CI
  (artifact `AIchatREVIT-ui-<commit>`) và `docs/checklist-cai-dat.md`.
- Đăng nhập ẩn, cài ngầm, kiểm chữ ký, đọc gói và danh sách model qua giao thức điều khiển, mở trang Claude khi đăng xuất: mọi thứ thuộc
  bước 1b vẫn chưa thử trên Windows thật (xem `ux-agent.md`).
- Chưa nối máy chủ quản lý thật: lời chào đầy đủ và thẻ hết thời hạn chỉ thấy sau khi chủ dự án dựng Sheet và điền hai ô liên hệ.

## CI

Lần chạy CI `48525093902` trên commit `d92c6f3` (nhánh `rvt/ux-giao-dien`): **thành công** (job "Build và test (Windows)", không có bước đỏ), đọc bằng
`gh api` 10/12/2026. Không phải sửa lượt nào theo CI. Ảnh giao diện CI chụp (artifact `AIchatREVIT-ui-d92c6f3`) chưa ai xem; chủ dự án xem giúp các
cảnh `13-cai-dat`, `14-loi-chao`, `15-goi-free`, `03-chua-dang-nhap`.
