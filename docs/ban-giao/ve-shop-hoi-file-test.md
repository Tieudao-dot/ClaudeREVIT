# Test độc lập: thẻ "ghi vào file này?"

Nhánh `rvt/ve-shop-hoi-file-kiem`, tách từ `rvt/ve-shop-hoi-file` @ `3c9b511`. **Chưa chạy trên Revit thật.**

## Lỗi tìm được và đã sửa (đều tái hiện bằng test trước khi sửa)

1. **Ghi nhầm:** lệnh của lượt cũ còn trong hàng đợi, Revit chạy sau khi lượt mới bắt đầu, thì được xét theo file của lượt mới và ghi không
   hỏi. Nay `ToolService` ghi lại lượt lúc lệnh tới; lệnh của lượt trước bị từ chối.
2. **Ghi sau khi Dừng:** bấm Dừng khi lệnh ghi còn chờ Revit, lệnh vẫn có thể ghi vào file đã đổi sang. Nay lượt mang lệnh Dừng: đã Dừng thì
   không mở thêm thẻ, không ghi vào file chưa được cho phép, thẻ đang mở bị gỡ.
3. **Hỏi oan / hỏi sai:** khách đồng ý ghi vào B rồi quay về A làm tiếp, "Tiếp tục việc dở" vẫn coi B là file đúng. Nay theo file của lệnh ghi
   cuối.

Bài `RunSteps_AsksOnce_BeforeTheDryRun` không bắt được việc bỏ câu hỏi trước lượt chạy thử (chạy thử luôn hoàn tác): nay đếm nhóm tạm.

## Đã kiểm thêm

- Đường bắt đầu lượt: năm lời gọi `StartTurn` đều mang file; test tĩnh mới `EveryTurnStart_CarriesTheFileAtSend` giữ điều đó.
- Cấy lỗi (bỏ chốt lượt cũ, bỏ ghi nhớ "Không", bỏ kiểm đổi file sau thẻ, bỏ hỏi ở dữ liệu dự án, bỏ hỏi trước chạy thử, bỏ file của tin chờ,
  bỏ file lượt trước ở "Làm thật", bỏ cập nhật file làm tiếp): test đều đỏ. Riêng hai lần kiểm `IsCancellationRequested` là lớp đệm, bỏ một
  lần thì thẻ vẫn là "Không" nhờ lệnh Dừng truyền vào `ApprovalBroker`.
- Quy tắc / ý của dự án: trợ lý không tự ghi; chỉ đề xuất ý, thẻ ghi rõ tên dự án, khách chọn và bấm mới thêm, theo đúng dự án của thẻ. Đổi
  file giữa lượt thì danh sách file đã đọc bị bỏ. Không thấy đường ghi nhầm.
- Hai bài canh cũ bị sửa (`ApprovalBrokerTests`, `UxAttackTests`): chỉ thêm một mục vào danh sách đúng, không nới.
- `RevitAPI.xml` 2024: `GetHashCode` giống nhau cho mọi bản thể của cùng tài liệu đang mở, mở lại thì khác; `Title` đổi theo tên file, có thể
  rỗng khi file tách (detached), khi đó thẻ ghi "khác".

## Kết quả

Add-in 2024 – 2027: 0 lỗi, 0 cảnh báo. Test biên dịch ba nền: 0 lỗi. `test-shards.sh`: 6095 bài GREEN (net10.0). Không chạy CI.

## Còn lại (không sửa)

- Sau Dừng, lệnh đã chờ sẵn vào file ĐÃ được cho phép (không đổi file) vẫn chạy như trước việc này.
- Thời gian đọc thẻ được trừ tối đa ba thẻ (`ApprovalPauseBudget`); thẻ đổi file là một thẻ thêm, `run_steps` nhiều thẻ xoá có thể vượt.
- Đóng file đang xem mà Revit không báo view mới: coi là không biết file lúc gửi, không hỏi (chốt đổi file lúc lệnh chờ vẫn còn).
- Trên Revit thật chưa thử: đọc `Title` / `IsValidObject` lúc bấm gửi (ngoài lệnh API), `ViewActivated` khi đổi và đóng thẻ file.

## CI Windows (nền Revit 2024)

- Lần 1, `51546497973` trên `012142c`: đỏ một bài, không thuộc thẻ hỏi: `PathPinTests.Excel_IsNeverCreatedThroughALinkPlantedAtItsName`
  (`ArgumentOutOfRangeException` ở `PinChain.Leaf`). Gốc: `ExportHold._current` nhớ theo luồng; bài chạy ngay trước
  (`PinInheritanceTests.ExportFolderAndKeeper_…`, có `await` trong lúc giữ, chỉ chạy trên Windows) nhả ở luồng khác, nên luồng đã giữ vẫn trỏ tới lần
  giữ đã nhả. Lúc đỏ lúc xanh tuỳ luồng nào chạy tiếp. Add-in giữ và nhả trên cùng luồng chính của Revit nên khách không gặp.
- Sửa ở `Files/PathPin.cs`: lần giữ đã nhả coi như không có, người gọi giữ lại thư mục (không bớt bước kiểm nào). Bài tái hiện
  `PathPinTests.AHoldReleasedOnAnotherThread_IsNotUsedByTheNextExcel` đỏ trước khi sửa, xanh sau khi sửa, chạy được cả trên Linux.
- Lần 2, `51549146082` trên `0a218bb`: **xanh**, 6 083 bài + 3 bài nhóm chập chờn trên net48 (lần thường: Revit 2024). Chưa chạy lần đủ cho phần này; bản thử
  26.12.7 không có thẻ hỏi.
