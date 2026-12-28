# Test độc lập commit `87bace4` (S5 cửa sổ chủ, N1)

**Kết luận: đạt trên phần kiểm được ở máy cloud. Không đường nào thành đồng ý, luật cổng không đổi. Chưa chạy trên Revit hay Windows.** Không sửa mã trong `src/`.

## Đã kiểm

- `git diff 1e708f7 87bace4` không chạm `Tools.Core` (`SafetyPolicy`, `ApprovalBroker`, bộ đếm, phần A).
- `src/` không còn chỗ đoán cửa sổ chủ. Cửa sổ thẻ, báo cáo, soạn skill, chọn thư mục đều gán cửa sổ Revit. Hộp mở / lưu file (`ShowDialog()` không chủ) do WPF lấy
  `GetActiveWindow()` (đọc `CommonDialog.cs`, `Window.cs` của `dotnet/wpf` nhánh `release/8.0`; bản .NET Framework 4.8 chưa đọc): bóng đổ không nhận kích hoạt nên
  theo suy luận không cùng rủi ro. Popup thuộc cửa sổ chứa nút mở; `TaskDialog` do Revit gắn chủ.
- Số 0 hoặc đọc lỗi: thẻ đứng giữa màn hình, trên cùng, không nháy taskbar, lần sau đọc lại. Số đã chết: mở cửa sổ ném lỗi, thẻ là "Không", `Forget`, lần sau đọc lại.
  Cửa sổ chủ bị huỷ khi thẻ đang mở: `WindowLost`, "Không". Không ca nào đi qua nút đồng ý.
- N1: số khai cho cổng không đổi; "tạo thừa" trong `run_steps` đếm theo id mô hình, không theo kết quả lệnh.
- Cấy lỗi trên `S5OwnerWindowTests`: trước khi thêm bài, ba lỗi không bị bắt (bỏ `SetOwner`, bỏ `Own` của cửa sổ báo cáo, `WithHosted` gán thuộc tính). Đã thêm; bảy lỗi cấy đều đỏ.
- Build bốn đời 0 lỗi, biên dịch test ba nền 0 lỗi, `dotnet test` net10.0 6318 / 6318.

## Còn lại (chưa sửa)

1. N1 làm kết quả `copy_elements` trên Revit thật có thêm id cửa, nên trong `run_steps` thì `$bước.ids` gồm cả cửa và thứ tự đổi khi `copies` > 1 (tường 1, cửa 1,
   tường 2…). Bước `set_parameter` đặt thông số của tường cho `$bước.ids` sẽ lỗi ở cửa (cả nhóm hoàn tác). Revit giả đã trả như vậy từ trước.
2. Revit giả coi bản chép cửa được gắn lại tầng; Revit thật (theo nhận xét N1) không trả id cửa nên `CopyToLevel` không xử lý cửa. Tầng ghi ở cửa chờ thử.
3. `UIControlledApplication` được giữ và đọc sau `OnStartup`, ngoài ngữ cảnh API ở vài đường (thẻ "Sẽ làm"). Tài liệu không nói cấm, cũng không bảo đảm. Nếu đọc lỗi
   thì thẻ vẫn chờ bấm nhưng đứng trên mọi ứng dụng: đã thêm cách nhận ra vào `docs/dung-thu/can-thu-lai.md` bước 2.
4. Cửa sổ soạn skill không gọi `Forget` khi số cửa sổ chết; thẻ kế tiếp gọi giúp.

## Sau bước test (thread làm sửa thêm, 25/12/2026)

- Điểm 1 (`$bước.ids` gồm cả cửa): bỏ `WithHosted`, nêu cửa ở mục riêng không có id, làm ở `Tools.Core`. Revit giả có `CopyLeavesOutHostedIds` để
  cư xử như Revit thật; bài mới trong `FbS234Tests`.
- Điểm 3 (đọc cửa sổ ngoài lượt gọi của Revit): đọc sẵn ở sự kiện `ApplicationInitialized`; chưa đọc được mới đọc lại lúc cần.
- Điểm 4: cửa sổ soạn skill nay cũng gọi `Forget` khi không mở được.
- Điểm 2 (tầng ghi ở cửa) chờ thử trên Revit thật: mục 4 của `can-thu-lai.md`.

## Test phần sửa thêm (`cd0c472`)

- Mục `also_copied_with_them` không có khoá `id` / `ids` nên `$bước.ids` và chạy thử của `run_steps` không đổi; thẻ "Đã tạo" và xem trước không đọc kết quả này.
- Sửa ba điểm ở `ElementTools`: đọc lỗi sau khi đã ghi thì lệnh vẫn trả thành công kèm ghi chú (trước đó trả lỗi, trợ lý có thể chép lần nữa); gốc không có
  phần gắn kèm thì không đọc lại; phần dùng chung của hai bản sao chỉ đếm một lần. Thêm một bài trong `FbS234Tests`; bốn bài mới đã cấy lỗi và đỏ.
- `ApplicationInitialized` có trong `RevitAPI.xml` cả bốn đời.
- Chưa kiểm: thời gian đọc phần gắn kèm trên Revit thật khi chép hàng trăm tường có cửa (mỗi bản sao một lần `GetDependentElements`). Mục này đếm mọi phần
  phụ thuộc người dùng thấy được theo luật của số khai cho cổng (gồm đố, tấm kính; trên Revit thật có thể có loại lạ như ràng buộc), không chỉ cửa.
