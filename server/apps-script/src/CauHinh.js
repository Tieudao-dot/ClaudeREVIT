/**
 * AIchatREVIT — máy chủ quản lý thiết bị (Google Apps Script). Tên file trong trình sửa Apps Script: CauHinh
 *
 * Mọi con số và tên dùng ở máy chủ nằm ở khối này (một chỗ dễ đổi). Các số có ghi "mục 6 #N" là số trong bảng mục 6
 * của docs/quan-ly-thiet-bi/ke-hoach.md, chủ dự án duyệt theo cột "Đề xuất" ngày 09/12/2026. Số ghi "kỹ thuật" là số
 * bên trong, khách không thấy. Số ghi "chờ duyệt" nằm trong bảng "Con số chờ chủ dự án duyệt" của
 * docs/ban-giao/qltb-may-chu.md.
 *
 * File này KHÔNG chứa bí mật. Khóa riêng RSA và chuỗi bí mật của key nằm trong Script Properties (Cài đặt dự án ▸
 * Thuộc tính tập lệnh), tên thuộc tính ở CAU_HINH.thuocTinh.
 *
 * Quy ước chung của mọi file: chỉ khai báo hàm và hằng ở mức ngoài cùng, không chạy gì lúc nạp file (Apps Script nạp
 * các file theo thứ tự trong trình sửa); không dùng cú pháp `?.`, `??`, số BigInt viết liền `0n`.
 */
const CAU_HINH = Object.freeze({
  // Số phiên bản mã máy chủ, hiện ở ?action=ping. Tăng khi dán mã mới.
  banMayChu: '1.2.0',
  // Trường "v" của yêu cầu, phong bì, nội dung phong bì, latest.json (docs/quan-ly-thiet-bi/giao-thuc.md).
  dinhDang: 1,

  tenBangTinh: 'AIchatREVIT — Quản lý thiết bị',
  trang: Object.freeze({
    thietBi: 'Thiết bị',
    nhatKy: 'Nhật ký',
    phienBan: 'Phiên bản',
    tongQuan: 'Tổng quan',
    // Phần D (skill Admin gán theo máy, đưa lên bản này 09/12/2026).
    skill: 'Skill',
    ganSkill: 'Gán skill',
    // Quyền tính năng theo máy (26/12/2026): mỗi tính năng một cột ô tick (CAU_HINH.tinhNang).
    tinhNang: 'Tính năng',
  }),

  // Tên thuộc tính trong Script Properties. Hai thuộc tính đầu là BÍ MẬT; thuộc tính thứ ba không bí mật.
  thuocTinh: Object.freeze({
    khoaRieng: 'KHOA_RIENG_RSA',
    biMatKey: 'BI_MAT_KEY',
    khoaCongKhai: 'KHOA_CONG_KHAI',
    // Máy chủ tự ghi khi chạy kiemTraMayChu, để web app mở đúng Sheet. Không bí mật.
    idBangTinh: 'ID_BANG_TINH',
  }),

  // Múi giờ Việt Nam: UTC+7, không đổi giờ theo mùa. Chữ ngày giờ trên Sheet viết theo giờ này, dạng dd/MM/yyyy HH:mm.
  muiGio: 'Asia/Ho_Chi_Minh',
  lechMuiGioPhut: 7 * 60,

  // Cột trang Thiết bị, theo thứ tự lúc dựng mới (spec.md mục 2.2). Máy chủ tìm cột theo tiêu đề, nên chủ dự án được đổi
  // chỗ, chèn cột riêng; không đổi chữ tiêu đề. ai: mayChu = máy chủ ghi, chuDuAn = chủ dự án ghi, congThuc = công thức.
  cotThietBi: Object.freeze([
    { khoa: 'maMay', tieuDe: 'Mã máy', ai: 'mayChu' },
    { khoa: 'tenMay', tieuDe: 'Tên máy', ai: 'mayChu' },
    { khoa: 'userWindows', tieuDe: 'User Windows', ai: 'mayChu' },
    { khoa: 'ngayXin', tieuDe: 'Ngày xin', ai: 'mayChu' },
    { khoa: 'ngayKichHoat', tieuDe: 'Ngày kích hoạt', ai: 'mayChu' },
    { khoa: 'trangThai', tieuDe: 'Trạng thái', ai: 'chuDuAn' },
    { khoa: 'lanCuoiDung', tieuDe: 'Lần cuối dùng', ai: 'mayChu' },
    { khoa: 'phienBan', tieuDe: 'Phiên bản add-in', ai: 'mayChu' },
    { khoa: 'doiRevit', tieuDe: 'Đời Revit', ai: 'mayChu' },
    { khoa: 'doiRevitGanNhat', tieuDe: 'Đời Revit gần nhất', ai: 'mayChu' },
    { khoa: 'banClaudeCode', tieuDe: 'Bản Claude Code', ai: 'mayChu' },
    { khoa: 'ghiChu', tieuDe: 'Ghi chú', ai: 'chuDuAn' },
    { khoa: 'capNhatLenBan', tieuDe: 'Cập nhật lên bản', ai: 'chuDuAn' },
    { khoa: 'kieuThongBao', tieuDe: 'Kiểu thông báo', ai: 'chuDuAn' },
    { khoa: 'thongBao', tieuDe: 'Thông báo', ai: 'chuDuAn' },
    { khoa: 'thongBaoDaGuiLuc', tieuDe: 'Thông báo đã gửi lúc', ai: 'mayChu' },
    { khoa: 'daGoLuc', tieuDe: 'Đã gỡ lúc', ai: 'mayChu' },
    { khoa: 'thoiHan', tieuDe: 'Thời hạn', ai: 'chuDuAn' },
    { khoa: 'ngayBatDau', tieuDe: 'Ngày bắt đầu', ai: 'mayChu' },
    { khoa: 'hetHan', tieuDe: 'Hết hạn', ai: 'mayChu' },
    { khoa: 'conLai', tieuDe: 'Còn lại (ngày)', ai: 'congThuc' },
    // Key lúc cài đặt (28/12/2026). Để cuối danh sách: Sheet mới và Sheet đang có đều thêm cột này ở cuối.
    { khoa: 'keyCaiLuc', tieuDe: 'Nhập key cài lúc', ai: 'mayChu' },
  ]),
  // Cột chủ dự án sửa mà Nhật ký ghi lại (spec.md mục 5.3).
  cotGhiNhatKyKhiSua: Object.freeze(['trangThai', 'capNhatLenBan', 'kieuThongBao', 'thongBao', 'thoiHan', 'ngayBatDau']),

  chuTrangThai: Object.freeze({ choDuyet: 'Chờ duyệt', active: 'Active', disabled: 'Disabled' }),
  chuKieuThongBao: Object.freeze({ khongBao: 'Không báo', chiBao: 'Chỉ báo', baoTaiVe: 'Báo + nút Tải về' }),

  // mục 6 #1: các mốc thời hạn (số ngày) và chữ "Vĩnh viễn". Cột Thời hạn trống = Vĩnh viễn (mục 6 #3).
  mocThoiHan: Object.freeze([
    Object.freeze({ chu: '7 ngày', soNgay: 7 }),
    Object.freeze({ chu: '30 ngày', soNgay: 30 }),
    Object.freeze({ chu: '90 ngày', soNgay: 90 }),
    Object.freeze({ chu: '365 ngày', soNgay: 365 }),
  ]),
  chuVinhVien: 'Vĩnh viễn',
  // Ô Thời hạn gõ tay "N ngày" ngoài danh sách thì vẫn hiểu, trong khoảng này (kỹ thuật, chặn số vô lý).
  soNgayThoiHanToiDa: 3650,
  // mục 6 #2: mốc báo trước hạn (số ngày còn lại), theo số ngày của thời hạn.
  baoTruocHan: Object.freeze({ 365: [30, 7, 1], 90: [15, 7, 1], 30: [7, 3, 1], 7: [3, 1] }),
  // Thời hạn gõ tay không có trong bảng trên (vd "15 ngày"): dùng các mốc này, bỏ mốc không nhỏ hơn số ngày (chờ duyệt).
  baoTruocHanMacDinh: Object.freeze([7, 3, 1]),

  // mục 6 #12: ghi Lần cuối dùng / Phiên bản tối đa 30 phút một lần mỗi máy (khi không có gì khác đổi).
  ghiLanCuoiDungPhut: 30,
  // mục 6 #13: tô vàng / đỏ cả dòng khi Lần cuối dùng cách đây quá 7 / 30 ngày.
  toVangSauNgay: 7,
  toDoSauNgay: 30,
  // mục 6 #14: tô cam ô Còn lại khi còn ≤ 7 ngày.
  toCamConLaiNgay: 7,
  // mục 6 #16: độ dài tin nhắn tới máy (ký tự). Dài hơn thì máy chủ cắt bớt khi gửi.
  doDaiTinNhan: 500,
  // mục 6 #20: email xin kích hoạt.
  email: Object.freeze({
    chongTrungPhut: 30,
    toiDaMoiGio: 10,
    toiDaMoiNgay: 40,
    mayMoiMoiGio: 30,
    // Còn ít hơn số này trong hạn mức gửi mail hằng ngày của Google thì không gửi email xin (chừa cho email thử). Chờ duyệt.
    chuaLaiHanMuc: 10,
  }),
  // mục 6 #22: số dòng Nhật ký giữ lại; xóa bớt khi vượt thêm "nhatKyDu" dòng (kỹ thuật, để không xóa mỗi lần ghi).
  soDongNhatKy: 5000,
  nhatKyDu: 200,
  // mục 6 #23: đọc latest.json tối đa mỗi 6 giờ (bộ hẹn giờ). Apps Script chỉ nhận 1, 2, 4, 6, 8 hoặc 12 (everyHours).
  chuKyDocBanGio: 6,
  // mục 6 #24: mã ngoại tuyến có hiệu lực bằng thời hạn còn lại, tối đa 30 ngày.
  maNgoaiTuyenToiDaNgay: 30,
  // Tiền tố của mã ngoại tuyến (giao-thuc.md). Đổi thì add-in không đọc được mã cũ.
  tienToMaNgoaiTuyen: 'AICR1',

  // Mức 2, chưa dùng (giữ để một chỗ đủ 24 số): mục 6 #15, #21. Ba số skill (#17, #18, #19) dùng từ phần D: khối skill.
  mucHai: Object.freeze({
    nguongLauKhongDungNgay: 7,
    nguongSapHetHanNgay: 7,
    emailTuan: 'Thứ Hai, khoảng 8–9 giờ',
  }),

  // Phần D: skill Admin gán theo máy (spec.md mục 7, giao-thuc.md mục 5.5 và 2.4).
  skill: Object.freeze({
    // mục 6 #17: số skill tối đa mỗi máy (kể cả skill đang Ẩn: file vẫn nằm trên máy).
    soSkillMoiMay: 20,
    // mục 6 #18: độ dài tối đa của cả ô Nội dung SKILL.md (ký tự, tính như JavaScript: một biểu tượng cảm xúc là 2).
    doDaiSkill: 40000,
    // mục 6 #19: tổng cỡ các skill của một máy (KB, tính theo byte UTF-8 của SKILL.md).
    tongGoiSkillKB: 400,
    // Tên skill: chữ thường không dấu, số, gạch nối; dài tối đa (khớp SkillLimits.MaxNameLength của add-in). Chờ duyệt.
    doDaiTenSkill: 64,
    // Dòng description: dài tối đa (khớp SkillLimits.MaxDescriptionChars của add-in; dài hơn thì add-in không nạp).
    doDaiMoTa: 1024,
    // Kỹ thuật: một trả lời goiSkill chứa tối đa chừng này KB JSON skill (base64 thêm 1/3, vẫn dưới 256 KB add-in đọc).
    goiMotLanKB: 160,
    // Kỹ thuật: nhớ tạm bản tóm tắt trang Skill và trang Gán skill (giây); sửa hai trang này thì xóa ngay.
    nhoGiay: 60,
  }),
  chuHanhDongSkill: Object.freeze({ them: 'Thêm', an: 'Ẩn', xoa: 'Xóa' }),
  // Cột trang Skill (spec.md mục 7.2) và Gán skill (mục 7.3), tìm theo tiêu đề như trang Thiết bị.
  cotSkill: Object.freeze([
    { khoa: 'ten', tieuDe: 'Tên', ai: 'chuDuAn' },
    { khoa: 'phienBan', tieuDe: 'Phiên bản', ai: 'mayChu' },
    { khoa: 'noiDung', tieuDe: 'Nội dung SKILL.md', ai: 'chuDuAn' },
    { khoa: 'ghiChu', tieuDe: 'Ghi chú', ai: 'mayChu' },
  ]),
  cotGanSkill: Object.freeze([
    { khoa: 'maMay', tieuDe: 'Mã máy', ai: 'chuDuAn' },
    { khoa: 'tenSkill', tieuDe: 'Tên skill', ai: 'chuDuAn' },
    { khoa: 'hanhDong', tieuDe: 'Hành động', ai: 'chuDuAn' },
    { khoa: 'ghiChu', tieuDe: 'Ghi chú', ai: 'mayChu' },
  ]),

  // Quyền tính năng theo máy (giao-thuc.md mục 5.6). macDinh: máy mới / chưa có dòng có được dùng không (chủ dự án chốt
  // 26/12/2026: tắt). Thêm tính năng sau này là thêm một mục ở đây; dungSheet thêm cột.
  tinhNang: Object.freeze([
    Object.freeze({ khoa: 'thuMucDuAn', tieuDe: 'Thư mục dự án', macDinh: false }),
  ]),
  // Cột cố định của trang Tính năng; các cột tính năng nằm giữa Tên máy và Ghi chú (lúc dựng mới), tìm theo tiêu đề.
  cotTinhNang: Object.freeze([
    { khoa: 'maMay', tieuDe: 'Mã máy', ai: 'mayChu' },
    { khoa: 'tenMay', tieuDe: 'Tên máy', ai: 'mayChu' },
    { khoa: 'ghiChu', tieuDe: 'Ghi chú', ai: 'chuDuAn' },
  ]),

  // Kỹ thuật.
  nhoTongQuanGiay: 300, // nhớ ô Tổng quan 5 phút
  choKhoaMs: 8000, // chờ khóa LockService tối đa, quá thì trả lỗi BAN
  doDaiChuoiMay: 100, // cắt chuỗi máy gửi lên
  doDaiPhienBan: 32,
  doDaiThanYeuCau: 8192, // byte tối đa của thân POST
  soDoiRevitToiDa: 10,
  doDaiKeyGoToiDa: 64,
  nhapKeyToiDaMoiGio: 10, // số lần nhập key mỗi máy mỗi giờ (chờ duyệt: khách thấy "thử quá nhiều lần")
  // Key lúc cài đặt (giao-thuc.md mục 7.1; con số duyệt ở docs/key-cai-dat/cho-duyet.md).
  keyCaiDatToiDaMoiGio: 10, // số lần nhập key cài mỗi máy mỗi giờ, đếm riêng với nhapKey
  tienToKeyCaiDat: 'CD', // key cài đặt: CD-XXXX-XXXX-XXXX-XXXX
  duLieuKeyCaiDat: 'cai-dat|', // đứng trước mã máy khi tính HMAC, để hai loại key không thay nhau được
  daGoChongTrungPhut: 10, // một máy ghi "đã gỡ" tối đa một lần mỗi 10 phút
  nhatKyMotLanGiay: 21600, // sự kiện lặp (hết hạn, nhiều dòng, báo phiên bản) ghi tối đa 6 giờ một lần mỗi máy
  soDongNhatKyDemEmail: 1000, // đếm email trong ngày bằng cách đọc chừng này dòng cuối Nhật ký
  tienToMaMay: 'RVT-',
});
