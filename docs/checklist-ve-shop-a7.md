# Thử tay: dò va chạm (vẽ shop, việc A7)

Trên Revit 2024, **chưa chạy trên Revit thật**. Chuẩn bị: dự án mới từ template mặc định, gắn vào một dự án trong add-in (nút **Dự án**), để khung chat mở.

1. Dựng: trục A, B, 1, 2; một tường có một cửa đi; một dầm đặt thấp xuyên qua cửa (khoảng 100 mm chồng); một tường khác chỉ chạm mặt tường thứ nhất.
2. Gõ: **Dò va chạm giữa dầm và cửa đi**. Phải thấy: đúng 1 va chạm, có tầng, gần trục nào, mã dầm và mã cửa, bề sâu khoảng 100 mm. Mô hình không đổi (không có bước Ctrl+Z mới).
3. Gõ: **Dò va chạm giữa tường, sàn, cửa và cột**. Phải thấy: cửa trong tường chủ, tường nối đầu nhau, tường chạm mặt không bị báo; trả lời nói đã bỏ bao nhiêu cặp.
4. Gõ: **Cho mình xem chỗ va chạm đó**. Phải thấy: Revit chọn và phóng tới dầm và cửa.
5. Liên kết: tạo file thứ hai có một cột lệch vào tường, **Link Revit** vào file kiến trúc (thử cả đặt lệch gốc và xoay 90 độ). Gõ: **Dò va chạm giữa tường trong mô hình và cột trong file liên kết**. Phải thấy: va chạm đúng vị trí, có tên file liên kết. Thử Unload liên kết rồi hỏi lại: phải nói rõ chưa soát file đó, không nói là sạch.
6. Gõ: **Dò khoảng hở 50 mm giữa dầm và tường** (đặt dầm cách tường 30 mm). Phải thấy: báo quá sát, khoảng hở khoảng 30 mm.
7. Hình khó: tường cong, mái dốc cắt cột, family dựng tại chỗ. Ghi lại cặp nào bị báo "không soát được".
8. Mô hình lớn (vài nghìn phần tử): hỏi dò tường với ống / dầm. Xem Revit đứng bao lâu; khi quá lâu phải báo "chưa soát hết" và gõ **soát tiếp** thì làm tiếp.

## Thêm sau test độc lập (chỉ Revit thật kiểm được)
- Cho ống hoặc máng cáp thành mỏng xuyên qua dầm: phải thấy va chạm.
- Join dầm với tường rồi gõ "dò va chạm tường và dầm": cặp đã nối đúng không bị báo. Thấy báo kèm ghi chú đã nối mà mắt không thấy chồng thì chụp lại gửi.
- File workshared: đóng một workset rồi dò: kết quả phải nói chưa soát hết và nhắc mở workset.
- Có file liên kết mà chỉ dò mô hình đang mở: trợ lý phải nói file liên kết chưa được soát.
- File liên kết bị lật (Mirror), tường xếp tầng, tường kính có cửa: không có báo lạ; cặp không soát được phải được nói ra.
