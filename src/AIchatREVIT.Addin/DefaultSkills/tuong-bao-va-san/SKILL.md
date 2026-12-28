---
name: tuong-bao-va-san
description: Vẽ tường bao quanh theo lưới trục có sẵn và sàn kín theo cùng chu vi, cho một hoặc nhiều tầng, khi người dùng muốn dựng vỏ ngoài của công trình.
---

# Tường bao và sàn theo lưới trục

Dùng khi mô hình đã có tầng và lưới trục, và người dùng muốn vẽ tường bao ngoài chạy theo các trục biên rồi đổ sàn kín bên trong. Mọi kích thước tính bằng milimét (mm).

## Các bước

1. Đọc mô hình: `get_model_info` hoặc `list_levels` để biết các tầng (tên, cao độ); `list_types` với loại tường và loại sàn để biết tên loại có sẵn. Chỉ dùng đúng tên tầng và tên loại đã có.
2. Xác định chu vi theo lưới trục. Nếu người dùng vừa dựng lưới trong cuộc trò chuyện này, dùng lại tọa độ của lưới đó (trục số đầu ở x = gốc, mỗi bước trục cộng dồn; trục chữ tương tự theo y). Nếu không biết tọa độ trục, hỏi người dùng bước trục hoặc tọa độ bốn góc (mm). Không đoán.
3. Hỏi những gì còn thiếu, mỗi lần một câu ngắn: vẽ cho tầng nào; loại tường; tường cao bao nhiêu mm hay lên tới tầng trên; loại sàn.
4. Vẽ tường bằng `create_walls` trên từng tầng: dùng `polyline` với bốn góc theo thứ tự ngược chiều kim đồng hồ và `closed` = true. Chiều cao: `height_mm`, hoặc `top_level` là tầng ngay trên. Một lần gọi cho mỗi tầng.
5. Vẽ sàn bằng `create_floor` trên cùng tầng với `boundary` là bốn góc đó (mm) và loại sàn đã chọn.
6. Đọc kết quả: số tường, chiều dài, chiều cao, diện tích sàn Revit trả về. So với yêu cầu và nói rõ chỗ khác nếu có; cảnh báo của Revit (tường chồng nhau…) thì kể lại cho người dùng.

## Ví dụ

Lưới có trục số cách nhau 6000 mm (5 trục, tổng 24000 mm) và trục chữ cách nhau 7200 mm (3 trục, tổng 14400 mm), gốc (0, 0):

- Bốn góc: (0, 0), (24000, 0), (24000, 14400), (0, 14400).
- `create_walls`: `level` là tên tầng, `wall_type` là một loại tường có trong `list_types`, `polyline` với bốn góc trên và `closed` = true, `top_level` là tầng ngay trên.
- `create_floor`: `level` cùng tầng, `floor_type` là một loại sàn có sẵn, `boundary` là bốn góc trên.

## Lưu ý

- Đường định vị của tường là đường trục; muốn mặt ngoài tường trùng trục thì hỏi người dùng trước khi dịch tọa độ.
- Mỗi lần gọi lệnh là một bước hoàn tác (Ctrl+Z). Không vẽ lại khi lệnh trước đã thành công; muốn sửa thì hỏi người dùng.
- Lệnh xoá hỏi người dùng trước (trừ khi họ tick ô "Tự động"); skill này không xoá gì.
- Cuối lượt, tóm tắt: tầng nào, bao nhiêu tường, chiều cao, loại tường, diện tích sàn (mm, m²).
