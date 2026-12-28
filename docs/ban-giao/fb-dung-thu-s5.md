# S5: thẻ hỏi tự thành "Không" — phương án A

## Gốc và cách sửa (25/12/2026)

- **Gốc** (thread Dùng thử chứng minh trên Revit 2024 thật): thẻ hỏi lấy cửa sổ chủ bằng `Process.MainWindowHandle`. Đúng lúc thẻ trước vừa đóng,
  Windows hiện một cửa sổ bóng đổ tạm (lớp `SysShadow`, sống 0,06–0,16 giây) và hàm đó trả nhầm nó. Bóng đổ mất thì Windows đóng luôn thẻ mới, nhật
  ký ghi `WindowClosedExternally`, lệnh thành "Không". Bằng chứng: 21 thẻ xoá liên tiếp, 5 thẻ tự mất (75–177 ms), cả 5 thuộc `SysShadow`; 16 thẻ
  thuộc cửa sổ Revit không thẻ nào mất.
- **Sửa** (chủ dự án bấm "Cho sửa"; chỉ đổi nơi thẻ gắn vào): cửa sổ chủ lấy từ `UIControlledApplication.MainWindowHandle`, giữ cho cả phiên
  (`OwnerWindow`, đọc ở `RevitUiCompat.ReadMainWindow`, đọc sẵn lúc Revit khởi động xong). Có ở cả bốn đời; tài liệu Revit API ghi cách cũ không còn đáng tin từ Revit 2019.
- **Áp cho** cửa sổ thẻ, cửa sổ báo cáo, nháy taskbar, cửa sổ soạn skill, hộp chọn thư mục dự án. Các hộp mở / lưu file khác để Windows tự chọn cửa
  sổ đang hoạt động, không dùng cách đoán cũ: không đổi.
- **Revit đưa số 0:** thẻ vẫn hiện, giữa màn hình, trên cùng (như trước). **Số không hợp lệ:** cửa sổ không mở được thì "chưa hỏi được", chưa đổi gì,
  lần sau hỏi lại Revit. Không đường nào thành đồng ý; luật cổng và phần A giữ nguyên.
- **Đề xuất, chưa làm:** `WindowClosedExternally` nay biết chắc có ca không phải khách đóng, nhưng vẫn tính là từ chối. Có thể chuyển sang "chưa hỏi
  được" (vẫn là "Không", trợ lý được hỏi lại một lần). Luồng chính chọn 25/12/2026: chưa đổi, chờ kết quả thử lượt 2.
- Bài canh `S5OwnerWindowTests`: cấm `Process.MainWindowHandle` và các hàm đoán cửa sổ quay lại trong `src/`. **Chưa thử lại trên Revit thật.**

## Kết luận của phần A (24/12/2026, trước khi biết gốc)

- **Chưa sửa được gốc, và chưa biết gốc.** Bản này để lần sau biết chắc, và để trợ lý thôi nói sai.
- Nhật ký lệnh nay ghi **vì sao thẻ kết thúc**. Gói báo lỗi giữ được lý do, không kèm tham số.
- Khi thẻ **không hỏi được**, trợ lý được báo đúng là "không hỏi được, chưa đổi gì, khách không từ chối", thử lại đúng
  một lần. Khách bấm Không, Esc, Dừng, hết giờ vẫn là từ chối như cũ.
- **Không đường nào thành đồng ý.** Điều kiện đồng ý không đổi; lý do chỉ chọn câu báo, dòng nhật ký và bộ đếm.
- Test: đủ bộ net10.0 6160/6160 (sau đó chỉ đổi một bài test trong `FbDungThu`, chạy lại riêng nhóm đó); build Revit
  2024–2027 không lỗi, không cảnh báo; biên dịch test ba nền không lỗi. **Chưa chạy trên Revit, WPF hay Claude Code thật.**

Điều tra ban đầu (bảng các đường, giả thuyết): `fb-dung-thu-s5-dieu-tra.md`.

## Lý do ghi trong nhật ký

Cột riêng trong `commands.log`, ví dụ `… | 55 ms | thẻ: PaneNotShown | tham số: … | …`. Lệnh hỏi nhiều thẻ thì liệt kê
lần lượt. Lệnh không có thẻ thì dòng như cũ.

| Mã | Nghĩa | Tính là |
|---|---|---|
| `Yes` / `ButtonNo` | khách bấm đồng ý / Không | đồng ý / từ chối |
| `EscapeOrClose` | Esc, X, Alt+F4 | từ chối |
| `StopOrNewChat`, `Cancelled` | Dừng, cuộc trò chuyện mới, lượt bị huỷ | từ chối |
| `Timeout` | thẻ quá 210 giây | từ chối |
| `WindowClosedExternally` | cửa sổ thẻ đóng không qua add-in và không qua X / Esc (vd cửa sổ chủ mất) | từ chối (xem dưới) |
| `NoRevitContext` | không có ngữ cảnh Revit | chưa hỏi được |
| `PaneNotShown` | khung chat vẫn chưa hiện ngay sau `Show()` | chưa hỏi được |
| `PaneCheckFailed` | hỏi khung chat thì lỗi | chưa hỏi được |
| `WindowFailed` | không mở được cửa sổ thẻ | chưa hỏi được |
| `WaiterFailed` / `WaiterReturnedEarly` | vòng chờ lỗi / thoát sớm | chưa hỏi được |
| `NoSurface`, `SurfaceClosed` | chưa có / đã đóng nơi hiện thẻ | chưa hỏi được |
| `NestedAsk`, `TurnWaitFailed`, `PresentFailed`, `BadChoice`, `Unknown` | hiếm / lỗi mã | chưa hỏi được |

Mã lạ cũng là "Không".

### Đóng từ ngoài so với khách bấm X: không chắc, nên tính là từ chối

Theo mã: X / Alt+F4 / Esc đi qua `CardWindow.OnClosing`, add-in huỷ việc đóng rồi trả lời "Không", nên sự kiện `Closed`
không nổ. `Closed` nổ mà add-in không đóng thì nhiều khả năng cửa sổ bị huỷ từ ngoài. Điều này dựa vào cách WPF /
Windows đóng cửa sổ, **chưa chạy thử**; và một thứ khác gửi lệnh đóng cho cửa sổ thì trông y như khách bấm X. Vì vậy:
ghi mã riêng, vẫn báo trợ lý "khách từ chối", không gợi ý thử lại. Nếu nhật ký thật cho thấy mã này xuất hiện khi không
ai bấm, đổi một dòng trong `CardEnds.IsUserRefusal` (cần chủ dự án quyết).

## Đã làm

- `Tools.Core/CardOutcome.cs` (mới): `CardEnd`, `CardLog` / `CardTrace` (đưa lý do từ `ApprovalBroker` về nơi hỏi),
  `CardMissMemory`, hai câu báo trợ lý. `ToolErrors.cs` không đụng.
- `ApprovalBroker`, `ApprovalCardViewModel`, `CardDeskViewModel.WindowLost`, `CardWindows`, `ApprovalHost.WhyNotShown`:
  gắn lý do.
- Áp cho: xoá, quá ngưỡng, cộng dồn, kế hoạch tạo, xuất, dữ liệu dự án, phát hành lần sửa (`SafetyPolicyGate`), thẻ đổi
  file, ảnh view, đọc file dự án, `run_steps`. Đổi file và đọc file: hụt thì **không** ghi nhớ là khách từ chối.
- `CardPrompts` (xoá skill, đăng xuất, xoá lịch sử): không gửi gì cho trợ lý, không ghi "khách từ chối", nên không đổi.
- Nhật ký: thêm kết quả `CardNotAsked` ("Chưa hỏi được người dùng").
- Bộ đếm: hụt thẻ kế hoạch thì trả lại phần phần-sửa của chính lệnh đó; suất xuất và suất nạp family được trả.
- Thử lại: đếm theo lệnh; tin mới của khách đếm lại; không nhớ câu trả lời nào.

## Bài test

`Tools/FbDungThu/S5CardNotAskedTests.cs` và `S5CardWithoutClickTests.cs`: mọi giá trị lý do đều không đồng ý; từng đường
hụt; từng kiểu từ chối; thử lại một lần và đi qua thẻ đầy đủ; bộ đếm cộng dồn, xuất, nạp family; `run_steps`, đổi file,
ảnh, đọc file dự án; cột nhật ký và gói báo lỗi. Bỏ phần đổi trong `src/` thì các bài này không biên dịch hoặc đỏ (chưa
chạy thử riêng từng đoạn).

## Bài test cũ đã đổi

| Bài | Trước | Sau | Lý do |
|---|---|---|---|
| `CommandLogTests.LogEntry_CarriesNoChatOrLoginFields` | 7 trường | thêm `Cards`, kèm kiểm kiểu là danh sách enum | trường mới, không mang chữ của khách |
| `DoiFile.FileAtSendTests.ClosedTimedOutStoppedOrPaneGone_IsNo("pane")` | câu "did not allow" | câu "The user did not decline" | khung chat không hiện thì chưa hỏi được; vẫn lỗi, mô hình không đổi |

Không bài canh nào bị nới hay xoá (`SafetyBypassTests`, `ApprovalBrokerTests`, `ApprovalStaticTests` giữ nguyên).

## Chờ chủ dự án duyệt

| Chữ cũ | Chữ mới | Hiện ở đâu |
|---|---|---|
| "The user declined …" | "The AIchatREVIT confirmation card could not be shown or answered, so nothing was changed. The user did not decline. You may try this call once more; if it fails again, tell the user." | trợ lý đọc, sẽ thuật lại |
| (chưa có) | "The AIchatREVIT confirmation card could not be shown or answered again, so nothing was changed. The user did not decline. Do not retry; tell the user that the confirmation card did not work." | như trên, lần hụt thứ hai liên tiếp |
| (chưa có) | "Chưa hỏi được người dùng" | `commands.log`, gói báo lỗi |
| (chưa có) | cột "thẻ: …" với mã ở bảng trên | như trên |

## Giới hạn, chưa kiểm

- Thẻ xếp hàng sau thẻ khác tới hết 210 giây mà chưa hiện vẫn ghi `Timeout` (tính là từ chối, như cũ).
- `run_steps` hỏi thẻ ở bước sau mà hụt thì số phần tử các bước trước vẫn nằm trong bộ đếm của lượt, dù cả nhóm đã hoàn
  tác (có từ trước, giống khi khách bấm Không; chỉ làm cổng chặt hơn).
- Lớp Revit / WPF (`ApprovalHost`, `CardWindows`) chỉ kiểm biên dịch và đọc mã.

## Tham khảo nhánh khác

Đọc (không gộp) `rvt/fb-dung-thu-12-loi` @ `67bb8c0`, `docs/ban-giao/fb-dung-thu.md` mục S5:

- một lần gặp xảy ra khi không có thẻ nào vừa đóng: thêm căn cứ loại bấm đúp;
- giả thuyết: cửa sổ thẻ gắn vào `Process.MainWindowHandle`, có lúc là cửa sổ tạm của Revit; cửa sổ tạm mất thì thẻ mất
  theo (nhật ký bản này sẽ ra `WindowClosedExternally` hoặc `WindowFailed`). Phương án dùng
  `UIApplication.MainWindowHandle` **không làm** ở đây (ngoài phương án A);
- nhánh đó cũng ghi lý do (`errors.log`) và sửa cùng các file (`ApprovalHost`, `CardWindows`, `ApprovalBroker`): gộp hai
  nhánh sẽ chồng nhau, cần chọn một cách ghi.

## Cần thử trên Revit 2024 thật

| Làm | Tham số | Phải thấy |
|---|---|---|
| Đóng khung chat, `delete_elements` một tường thử | `{"ids":[<id>]}` | có cửa sổ hỏi; hoặc trợ lý báo không hỏi được và `commands.log` có `thẻ: PaneNotShown` |
| Khung chat nằm sau tab Properties, gọi lại | như trên | như trên |
| Gọi 20 lần, lần nào cũng bấm Không | như trên | mọi dòng `thẻ: ButtonNo`; dòng nào tự mất thì có mã khác |
| Thẻ đang mở, bấm X; thẻ đang mở, bấm Dừng | như trên | `EscapeOrClose`; `StopOrNewChat` |
| Gọi lệnh ngay lúc Revit đang mở / đóng một cửa sổ tạm (vd đang tải family) | lệnh quá 50 phần tử | ghi mã nếu thẻ tự mất |
