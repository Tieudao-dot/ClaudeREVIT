# Key lúc cài đặt: điểm chờ cậu duyệt

*28/12/2026. Chi tiết ở `ke-hoach.md`.*

## (a) Điểm cần cậu chọn

### C1. Nút "Nhập key" trong khung chat (sau khi đã có key cài đặt)

Vì sao phải quyết: khách vừa nhập một key ở bộ cài, mở Revit lại thấy "Nhập key" sẽ tưởng nhập lại key đó, và bị báo sai.

| Lựa chọn | Được | Mất |
| --- | --- | --- |
| **Ẩn nút ở bản mới (đề xuất)** | Khách chỉ gặp key một lần; đúng ý "chờ duyệt trên Sheet" | Muốn mở máy cho khách thì phải mở Sheet đổi Active (hoặc gửi mã ngoại tuyến) |
| Giữ nút, key hai loại khác nhau | Cậu còn cách mở máy bằng cách gửi thêm một key | Hai loại key, dễ gửi nhầm, khách dễ rối |
| Một key dùng cả hai chỗ | Đơn giản nhất | Trái lựa chọn "Vẫn chờ duyệt trên Sheet" của cậu: khách tự kích hoạt được |

### C2. Máy không có mạng lúc cài

| Lựa chọn | Được | Mất |
| --- | --- | --- |
| **Ô nhập nhận cả mã ngoại tuyến `AICR1.…` (đề xuất)** | Máy không mạng vẫn cài được, dùng menu cậu đang có | Mã dài khoảng 900 ký tự, phải gửi bằng tin nhắn để dán. Mã này cũng mở máy luôn (tối đa 30 ngày), vì tạo mã tức là cậu duyệt |
| Bắt buộc có mạng lúc cài | Đơn giản hơn | Máy không mạng không cài được |

### C3. Cài im lặng lần đầu (người quản trị cài hàng loạt bằng dòng lệnh, không hiện cửa sổ)

| Lựa chọn | Được | Mất |
| --- | --- | --- |
| **Phải kèm `/KEYCAI=…` (đề xuất)** | Vẫn cài hàng loạt được | Cần mã máy trước để cấp key cho từng máy |
| Không cho cài im lặng lần đầu | Đơn giản | Mất hẳn cách cài này cho máy mới |

### C4. Thử với máy chủ thật trước khi gửi khách

Vì sao: chỉ bản build từ `main` mới nối máy chủ, nên bước xin key chưa thử thật được trước khi phát hành.

| Lựa chọn | Được | Mất |
| --- | --- | --- |
| **Phát hành lên `main`, cậu cài thử trước, đạt mới gửi khách (đề xuất)** | Khách không gặp lỗi đầu tiên; không đổi quy trình | Khách chờ thêm một lượt thử của cậu; lỗi thì phải sửa và phát hành lại |
| Phát hành và gửi khách luôn | Nhanh | Lỗi (nếu có) làm khách **không cài được** |

## (b) Câu chữ khách thấy chờ duyệt

`{liên hệ}` là tên và số điện thoại đang ghi sẵn trong add-in (màn hình giới thiệu).

| Chỗ | Câu đề xuất |
| --- | --- |
| Tiêu đề trang | Nhập key cài đặt |
| Dòng dưới tiêu đề | Lần cài đầu trên máy này cần key do chủ plugin gửi |
| Hướng dẫn | Bộ cài đã gửi yêu cầu cho chủ plugin. Hãy liên hệ {liên hệ}, đọc mã máy bên dưới để nhận key. Bạn có thể đóng bộ cài và mở lại sau, key không đổi. |
| Nhãn | Mã máy: · Key cài đặt: |
| Nút | Chép mã máy · Gửi lại yêu cầu |
| Đang gửi | Đang gửi yêu cầu… |
| Đã gửi trước đó | Yêu cầu đã được gửi trước đó. |
| Không gửi được email | Chưa gửi được thông báo cho chủ plugin. Hãy liên hệ {liên hệ} và đọc mã máy. |
| Sai dạng | Key không đúng dạng CD-XXXX-XXXX-XXXX-XXXX. |
| Sai key | Key không đúng. |
| Thử quá nhiều | Bạn đã thử quá nhiều lần. Đợi một giờ rồi thử lại. |
| Không có mạng | Không kết nối được máy chủ quản lý. Kiểm tra mạng rồi bấm Thử lại, hoặc liên hệ {liên hệ} để nhận mã cài không cần mạng. |
| Máy chủ chưa sẵn sàng | Máy chủ quản lý chưa sẵn sàng. Liên hệ {liên hệ}. |
| Máy bị khoá | Máy này đang bị tạm khoá. Liên hệ {liên hệ}. |
| Lỗi chạy chương trình phụ | Không kiểm tra được key trên máy này (có thể phần mềm diệt virus đã chặn). Liên hệ {liên hệ}. |
| Cài im lặng thiếu key | Lần cài đầu cần /KEYCAI. Chưa cài gì. |
| Trang dữ liệu, "Gửi lúc nào" | khi cài đặt lần đầu (để chủ plugin cấp key cài đặt, qua email), khi mở Revit, mỗi giờ khi Revit đang mở, khi bạn bấm các nút kích hoạt trong khung chat, và một lần khi gỡ cài đặt. |
| Trang dữ liệu, "Để làm gì" | cấp key cài đặt, kích hoạt máy, thời hạn sử dụng, báo có phiên bản mới. |
| Thẻ chờ duyệt (nếu chọn C1 đề xuất) | Gửi yêu cầu kích hoạt cho chủ plugin rồi chờ duyệt. |

## (c) Con số chờ chủ dự án duyệt

| Số | Đề xuất | Khách / cậu thấy gì |
| --- | --- | --- |
| Dạng key cài đặt | `CD-` + 16 ký tự (4 nhóm) | Nhìn là biết khác key kích hoạt |
| Hạn của key | Không hết hạn, gắn với một máy | Nhận một lần, dùng lại được trên đúng máy đó |
| Số lần nhập sai | 10 lần mỗi máy mỗi giờ (như key hiện nay) | Quá thì phải đợi |
| Chờ máy chủ | 15 giây (như nay) | Trang đứng tối đa 15 giây |
| Email | 1 mỗi máy mỗi 30 phút, 10 mỗi giờ, 40 mỗi ngày (dùng chung với email xin kích hoạt) | Trên 40 máy một ngày thì thiếu email |
| Mã ngoại tuyến | Hiệu lực tối đa 30 ngày (như nay) | |

## Quyết định tự chọn

- Dùng chương trình phụ `.exe` kèm bộ cài thay vì chỉ Pascal Script (mới kiểm được chữ ký).
- Chỉ bản build chính thức mang bước xin key (`/DNeedKey`); bản khác không kèm chương trình phụ.
- Key cài đặt tính từ chuỗi bí mật sẵn có với đầu vào khác; không thêm bí mật.
- Không thêm trạng thái mới trên Sheet; chỉ thêm cột "Nhập key cài lúc" và menu "Gửi lại key cài đặt".
- Máy đã Active, hoặc đã từng nhập key đúng, thì không hỏi lại (kể cả gỡ rồi cài lại).
- Máy Disabled: không cho cài mới; cài đè vẫn chạy như nay.
- Không chạy được chương trình phụ thì không cài (không tự cho qua).
- Giữ nguyên bước dữ liệu trong add-in và số bản lời của nó; chỉ đổi trang dữ liệu của bộ cài.
