# Bàn giao: UX / UI khung chat đợt 3

Kế hoạch và chốt: `docs/cai-thien/ke-hoach-ux3.md`, điểm "22/12/2026, UX / UI khung chat đợt 3" trong `CLAUDE.md`. Đi theo quy
trình gọn: chưa đẩy lên repo build, chưa có CI Windows, chưa có lượt test độc lập (làm ở cuối đợt).

## Đợt A (ý 1, 2, 4, 5, 6), nhánh `rvt/ux3`

**Chưa chạy trên Revit thật; giao diện WPF chưa xem bằng mắt** (máy cloud Linux chỉ biên dịch được).

| Ý | Đã làm | Chỗ chính |
| --- | --- | --- |
| 1 Bảng thật | Bộ đọc nhận bảng kiểu GitHub, chỉ cho câu trả lời (nơi khác gọi bộ đọc, kể cả xuất PDF skill, giữ như cũ); tối đa 30 hàng dữ liệu, 8 cột; cuộn ngang; nút Chép vẫn ra chữ gốc | `Markdown/MarkdownParser.cs`, `Controls/MarkdownView.cs` |
| 2 Chép | Câu trả lời luôn thấy nút Chép mờ, rõ khi rê chuột hoặc khi bàn phím đứng ở nút; khối mã có "Chép mã"; chép được thì hiện "Đã chép" 2 giây. Tin của khách và tin hệ thống giữ như cũ | `ChatPane.xaml`, `Controls/CopyFeedback.cs` |
| 4 Có tin mới | Nút nổi góc dưới danh sách, chỉ hiện khi khách đã cuộn lên **và** có tin mới hay chữ mới; bấm hoặc tự cuộn xuống cuối thì ẩn | `ViewModels/ScrollFollower.cs` |
| 5 Đồng hồ | " · 0:42" ngay sau chữ trạng thái từ đầu lượt (từ một giờ: " · 1:02:03"); hẹn giờ chỉ chạy khi có lượt, tắt khi lượt xong và khi khung đóng | `ViewModels/ChatViewModel.DongHo.cs`, `ChatPane.xaml.cs` |
| 6 Nhãn | File xuất cuộc trò chuyện ghi "Trợ lý" (nhãn trên màn hình vốn đã là "Trợ lý") | `ChatTexts.Ux2C.cs` |

### Cách hiểu đã dùng (chủ dự án đổi được)

- "30 hàng" là 30 hàng dữ liệu, không tính hàng tiêu đề.
- Số ô của dòng tiêu đề và dòng gạch lệch nhau thì không coi là bảng (hiện nguyên văn). Hàng thiếu ô thì bù ô trống; hàng thừa
  ô thì phần thừa gộp vào ô cuối, ngăn bằng " | ", để không mất chữ.
- Bảng phải có dấu `|` ở dòng gạch. Căn lề cột (`:---:`) chưa làm: chữ trong ô căn trái.

### Số khách gặp

| Số | Ở đâu | Trạng thái |
| --- | --- | --- |
| 30 hàng, 8 cột | `Ux3Limits.cs` | Đã chốt 22/12/2026 |
| "Đã chép" 2 giây | `Ux3Limits.cs` | Đã chốt 22/12/2026 |
| Ô bảng rộng tối đa 240 (quá thì xuống dòng trong ô) | `RevitTheme.cs` (`TableCellMaxWidth`) | **Chờ duyệt** (đề xuất: bằng bề rộng tối thiểu của khung chat) |
| Nút Chép mờ 55 % | `RevitTheme.cs` (`FadedOpacity`) | **Chờ duyệt** |

### Lời văn mới (đợt A), chờ duyệt

| Chỗ hiện | Câu cũ | Câu mới |
| --- | --- | --- |
| Nút ở khối mã | (không có) | Chép mã |
| Rê chuột vào "Chép mã" | (không có) | Chép đoạn mã này. |
| Nút Chép / Chép mã sau khi bấm | (không đổi chữ) | Đã chép |
| Nút nổi | (không có) | ↓ Có tin mới |
| Rê chuột vào nút nổi | (không có) | Xuống cuối cuộc trò chuyện. |
| Dưới bảng quá hàng | (không có) | Còn 12 hàng, bấm Chép để lấy cả bảng. |
| Dưới bảng quá cột | (không có) | Còn 3 cột, bấm Chép để lấy cả bảng. |
| Dưới bảng quá cả hai | (không có) | Còn 12 hàng và 3 cột, bấm Chép để lấy cả bảng. |
| Cạnh dòng trạng thái | (không có) | · 0:42 |
| Người nói trong file xuất | AIchatREVIT | Trợ lý |

Câu "còn N hàng…" là câu đã chốt; hai câu có "cột" là câu viết thêm theo cùng kiểu.

### Kiểm

- `dotnet test` (net10.0, máy cloud): 4262/4262 (trước đợt: 4238/4238; thêm 24 ca ở `tests/AIchatREVIT.Tests/Chat/Ux3ATests.cs`).
  Không sửa, không bỏ test cũ. `build.ps1` thêm một dòng chép `checklist-ux3.md` vào `out/` (test
  `BuildScript_CopiesEveryChecklist` đòi; commit `103e640` còn thiếu nên đỏ đúng 1 ca đó, đã sửa ở commit sau).
- Build add-in Revit 2025 (Release) và `AIchatREVIT.UiSnapshot` (kéo theo khung chat WPF trên net48, net8.0, net10.0): 0 cảnh báo.
- Chưa kiểm: hình dạng thật của bảng, cuộn ngang và lăn chuột trên bảng, nút mờ / rõ, vị trí nút nổi và đồng hồ, cỡ 240 px, giao
  diện tối; net48 và net8.0 chưa chạy test; ảnh chụp CI chưa có cảnh cho các ý này (ý 7).
