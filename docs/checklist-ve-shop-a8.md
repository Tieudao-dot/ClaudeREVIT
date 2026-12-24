# Thử tay trên Revit 2024: vẽ shop việc A8 (lần sửa và xuất bộ bản vẽ)

Chưa ai thử trên Revit thật. Cần: một file thử (dự án mới từ mẫu) đã gắn vào một dự án của add-in, có ba sheet có khung tên (A101, A102, A103), một mặt bằng
đặt trên A101, một mặt cắt đặt trên A102, vài tường.

1. Gõ "Liệt kê các lần sửa". Phải thấy: cách đánh số (theo dự án hay theo tờ), danh sách lần sửa (có thể trống).
2. Gõ "Góp ý trên tờ A101: dời tường phía đông. Tạo lần sửa, đánh mây quanh tường đó trên mặt bằng". Phải thấy: trong Revit, lần sửa mới ở View > Sheet
   Issues/Revisions; mây quanh tường trên mặt bằng, bướu mây hướng ra ngoài; ghi chú trong thuộc tính mây; khung tên A101 hiện lần sửa; A102, A103 không đổi.
   Bấm Ctrl+Z một lần: mất cả lần sửa lẫn mây. Làm lại.
3. Đặt thêm view phụ thuộc của mặt bằng đó lên A103, rồi nhờ đánh mây "chỉ tờ A101". Phải thấy: trợ lý báo A103 cũng sẽ đổi và không làm gì.
4. Đánh mây quanh một tường trong mặt cắt trên A102. Phải thấy: mây đứng đúng chỗ tường.
5. Gõ "Đánh dấu lần sửa đó là đã phát hành". Phải thấy: cửa sổ xác nhận nói rõ "ĐÃ PHÁT HÀNH", liệt kê tờ. Bấm Không: không đổi gì. Làm lại, bấm Đồng ý, rồi nhờ
   thêm mây vào lần sửa đó: trợ lý báo đã phát hành, không thêm được.
6. Gõ "Xuất bộ A103, A101, A102 ra một file PDF". Phải thấy: một file trong Documents\AIchatREVIT\Xuat, trang theo đúng thứ tự A103, A101, A102.
   **Kiểm thứ tự trang** (chưa chắc Revit giữ thứ tự truyền vào).
7. Gõ "Xuất từng tờ, tên file: số tờ - tên - lần sửa". Phải thấy: tên file đúng mẫu, tờ chưa có lần sửa thì không có đuôi thừa.
8. Gõ "Xuất DWG đời 2013, tường ra layer A-WALL màu 3, trục ra layer A-GRID". Mở DWG bằng AutoCAD: kiểm đời file, tên layer, màu; nét cắt của tường cũng ra
   A-WALL. Nếu kết quả có "layers_not_applied" hay layer không đổi, ghi lại.
9. Lưu thiết lập DWG tên "Chuan" (File > Export > Settings) rồi xuất "theo thiết lập Chuan": kiểm layer khác của thiết lập còn nguyên; mở lại Revit, thiết lập
   "Chuan" không bị đổi.
10. Xuất bộ có một số tờ không tồn tại: kết quả nêu tờ thiếu và các tờ của dự án không nằm trong danh sách.
