---
name: luoi-truc-va-tang
description: Dựng lưới trục chữ nhật và các tầng (cao độ, tên tầng, mặt bằng) cho một công trình mới, khi người dùng nói số nhịp, bước trục hoặc chiều cao tầng.
---

# Lưới trục và tầng

Dùng khi người dùng muốn dựng khung ban đầu cho công trình: các tầng và lưới trục theo phương X (trục số 1, 2, 3…) và phương Y (trục chữ A, B, C…). Mọi kích thước tính bằng milimét (mm).

## Các bước

1. Đọc mô hình trước: gọi `get_model_info` hoặc `list_levels` để xem các tầng đã có (tên, cao độ). Không tạo trùng tên tầng.
2. Hỏi lại người dùng những gì còn thiếu, mỗi lần một câu ngắn:
   - số tầng và chiều cao từng tầng (mm), hoặc cao độ từng tầng;
   - bước trục theo phương X (giữa các trục số) và theo phương Y (giữa các trục chữ), tính bằng mm;
   - tên trục đầu tiên nếu khác 1 và A.
3. Tạo tầng bằng `create_level`: một lần gọi cho tất cả tầng, mỗi tầng có `elevation_mm` và `name`. Tầng đã có thì bỏ qua, không tạo lại. Bật `create_plan_views` để có mặt bằng cho mỗi tầng mới.
4. Vẽ lưới trục bằng `create_grids` với `rectangular`: `x_spacings_mm` là danh sách bước trục số từ trái sang phải, `y_spacings_mm` là danh sách bước trục chữ từ dưới lên. N bước tạo N+1 trục. Gốc `origin` mặc định (0, 0) là giao của trục số đầu và trục chữ đầu.
5. Đọc kết quả lệnh trả về: số trục, tên trục, cao độ thật đã tạo. So với yêu cầu và nói rõ chỗ khác nếu có.

## Ví dụ

Người dùng: "Dựng 3 tầng, mỗi tầng cao 3600 mm, lưới 4 nhịp theo X mỗi nhịp 6000 mm, 2 nhịp theo Y mỗi nhịp 7200 mm."

- `create_level`: tầng có cao độ 0, 3600, 7200 (đặt tên theo kiểu tên tầng đang có trong mô hình, ví dụ "Tầng 1", "Tầng 2", "Tầng 3"), và cao độ mái 10800 nếu người dùng muốn có tầng mái.
- `create_grids`: `rectangular` với `x_spacings_mm` = [6000, 6000, 6000, 6000] (5 trục số), `y_spacings_mm` = [7200, 7200] (3 trục chữ).

## Lưu ý

- Mỗi lần gọi lệnh là một bước hoàn tác (Ctrl+Z) trong Revit: gom hết tầng vào một lần gọi, hết trục vào một lần gọi.
- Không đoán số liệu người dùng chưa nói: hỏi lại.
- Cuối lượt, tóm tắt đã tạo những gì (số tầng, cao độ, số trục, bước trục, đơn vị mm).
