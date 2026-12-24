# Vẽ shop, việc A2: skill khung quy trình shop

Nhánh `rvt/ve-shop-a2`, tách từ `rvt/ve-shop` @ `70734d6`. Không đổi mã add-in, không thêm lệnh, không thêm thư viện.

## Đã làm

- `docs/ve-shop/skill/ve-shop/SKILL.md`: skill `ve-shop`, tám bước của mục "Quy trình vẽ shop trong một dự án".
- `docs/ve-shop/skill/README.md`: cách người dùng thêm vào mục Skill vẽ.
- Chưa vào `DefaultSkills` (kế hoạch: dùng ổn mới đưa vào bộ cài). `build.ps1` chép skill thành `out/SKILL-VE-SHOP.md`
  và checklist thành `out/HUONG-DAN-THU-VE-SHOP-A2.md`; bộ cài không đóng gói hai file này.
- `tests/AIchatREVIT.Tests/NghiemThu/VeShopA2Tests.cs`; hai dòng `InlineData` ở `BuildLayoutTests`.

## Điều kiện xong

| Điều kiện | Kiểm |
| --- | --- |
| Nhập được bằng đường nhập thật, trong giới hạn độ dài | `TheSkill_IsImportable…` (`SkillImporter.Preview`); kịch bản thêm bằng nút "Thêm…" qua `SkillsPanelViewModel` và kho skill thật |
| Không ghi số liệu quy cách | `TheSkill_HasNoDrawingNumbers`: ngoài số bước, giới hạn "10 file quy tắc" và "3D" thì không còn chữ số |
| Tên lệnh có thật hoặc khai "sẽ có" | `EveryToolName_IsReal_OrPlannedWithAFallback` |
| Hai dự án khác chuẩn, không sửa skill | `OneSkill_TwoProjects_EachFollowsItsOwnRules` (khung chat, MCP thật, thư mục dự án thật; Claude và Revit giả) |
| File chưa thuộc dự án | `FileWithoutAProject_HasNoProjectTools_AsTheSkillExpects` |

Giới hạn của kịch bản: Claude giả làm theo kịch bản test viết, nên test chứng minh đường đi (skill, thẻ ý, quy tắc theo dự án,
cổng "đọc quy tắc trước khi vẽ"), **không** chứng minh Claude thật làm đúng tám bước hay theo đúng quy cách. Việc đó thử tay
theo `docs/checklist-ve-shop-a2.md`.

## Việc sau (A5–A9, B1)

Danh sách "sẽ có" là `Planned` trong `VeShopA2Tests`: `set_view_settings`, `manage_view_templates`, `set_view_visibility`,
`create_text_notes`, `create_spot_elevations`, `auto_dimension_plan`, `create_detail_items` (A5), `check_3d` (A7),
`create_revisions` (A8). Skill đã viết "nếu có … Chưa có …" nên làm xong lệnh chỉ cần xoá tên khỏi danh sách. Lệnh đặt tên
khác kế hoạch thì sửa tên trong skill. A6 (đánh số mọi loại, bảng lên tờ), A8 (xuất theo chuẩn layer), A9 (ghi chú PDF), B1
(lưu danh sách tờ, sổ trình duyệt): skill đang nói theo lệnh hiện có (A5 cũng nâng `create_views`, `create_dimensions`,
`tag_elements`: sửa bước 6.1, 6.3, 6.4); làm xong nên sửa các câu ở bước 6.4, 6.7, 8.1, 8.2 và
5.4 cho khớp.

## Quyết định tự chọn

| Việc | Chọn | Vì sao |
| --- | --- | --- |
| Chỗ để file | `docs/ve-shop/skill/ve-shop/` | Đúng dạng thư mục skill, chưa vào bộ cài |
| Ba file quy tắc | Trợ lý đề xuất ý theo ba nhóm, người dùng đặt tên quy tắc khi tick | Add-in không cho trợ lý ghi quy tắc |
| Danh sách tờ khi chưa có lệnh lưu | Bảng trong câu trả lời, đề nghị người dùng lưu thành file trong thư mục dự án | Không thêm lệnh ở việc này |
| File chưa thuộc dự án | Dừng vẽ shop, nhờ tạo hoặc chọn dự án | Theo kế hoạch |

## Con số / câu chữ chờ chủ dự án duyệt

| Mục | Ở đâu | Người dùng thấy gì | Vì sao |
| --- | --- | --- | --- |
| Toàn bộ lời skill, tên `ve-shop`, mô tả | `SKILL.md` | Trong mục Skill vẽ, xem và sửa được | Trợ lý làm theo lời này |
| Tên ba quy tắc "Chuẩn trình bày", "Quy cách số liệu", "Quy trình trình duyệt" | `SKILL.md` bước 3 | Tên trong bảng Dự án | Lấy đúng tên trong kế hoạch |

## Chưa kiểm được

Chưa chạy trên Revit thật, chưa thử với Claude Code thật; chưa thử nút "Thêm…" trên Windows với file này.

## Tiến độ

Xong phần viết và test.
