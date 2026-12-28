/**
 * AIchatREVIT — máy chủ quản lý thiết bị (Google Apps Script), BẢN GỘP MỘT FILE.
 * Tên file trong trình sửa Apps Script: MayChu
 *
 * Dán TOÀN BỘ file này vào một file duy nhất tên MayChu trong trình sửa (hướng dẫn: docs/quan-ly-thiet-bi/
 * huong-dan-chu-du-an.md, mục 3). Không dán thêm các file trong src/ nữa: trùng tên hàm sẽ lỗi.
 * File này sinh tự động từ server/apps-script/src/ bằng test/tao-mot-file.js; đừng sửa tay.
 * Không có bí mật trong file này: khóa riêng và chuỗi bí mật chỉ nằm trong Thuộc tính tập lệnh.
 */

// ===== Từ src/CauHinh.js =====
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

// ===== Từ src/ChayTay.js =====
/**
 * AIchatREVIT — máy chủ quản lý thiết bị. Tên file trong trình sửa Apps Script: ChayTay
 *
 * Hàm chủ dự án chạy tay (từ menu "AIchatREVIT" trong Sheet hoặc từ trình sửa Apps Script): kiemTraMayChu, dungSheet
 * (ở file Sheet), taoMaNgoaiTuyen, guiLaiKeyCaiDat. Kết quả hiện ở hộp thông báo của Sheet; chạy từ trình sửa thì xem ở Nhật ký thực thi.
 */

/** Sheet mở ra: thêm menu AIchatREVIT (bộ kích hoạt đơn giản của Google, tự chạy). */
function onOpen() {
  try {
    SpreadsheetApp.getUi().createMenu('AIchatREVIT')
      .addItem('Kiểm tra máy chủ', 'kiemTraMayChu')
      .addItem('Tạo mã ngoại tuyến', 'taoMaNgoaiTuyen')
      .addItem('Gửi lại key cài đặt', 'guiLaiKeyCaiDat')
      .addItem('Kiểm tra trang Skill', 'kiemTraSkill')
      .addItem('Dựng lại cấu trúc Sheet', 'dungSheet')
      .addToUi();
  } catch (loi) {
    // Mở không có giao diện (vd chạy từ trình sửa): bỏ qua.
  }
}

/** Hiện kết quả cho chủ dự án: hộp thông báo trong Sheet nếu được, luôn ghi vào nhật ký thực thi. */
function baoChoChuDuAn_(tieuDe, dong) {
  const noiDung = dong.join('\n');
  console.log(tieuDe + '\n' + noiDung);
  try {
    SpreadsheetApp.getUi().alert(tieuDe, noiDung, SpreadsheetApp.getUi().ButtonSet.OK);
  } catch (loi) {
    // Chạy từ trình sửa Apps Script: không có hộp thông báo, xem Nhật ký thực thi.
  }
}

/** Cài (hoặc cài lại cho đúng một bản) bộ kích hoạt "Khi chỉnh sửa" và bộ hẹn giờ đọc latest.json. */
function caiBoKichHoat_() {
  const cacHam = ['khiSuaO', 'docBanMoi'];
  ScriptApp.getProjectTriggers().forEach(function (boKichHoat) {
    if (cacHam.indexOf(boKichHoat.getHandlerFunction()) >= 0) {
      ScriptApp.deleteTrigger(boKichHoat);
    }
  });
  ScriptApp.newTrigger('khiSuaO').forSpreadsheet(layBangTinh_()).onEdit().create();
  ScriptApp.newTrigger('docBanMoi').timeBased().everyHours(CAU_HINH.chuKyDocBanGio).create();
}

/**
 * Kiểm kỹ cấu hình máy chủ (chạy sau mỗi lần dán mã mới): dựng Sheet; kiểm khóa riêng ký được; kiểm chữ ký bằng khóa
 * công khai (khớp cặp); kiểm chuỗi bí mật; cài bộ kích hoạt; đọc latest.json; gửi email thử. Trả danh sách dòng báo.
 */
function kiemTraMayChu() {
  const dong = [];
  let coLoi = false;
  const dat = function (chu) { dong.push('ĐẠT  ' + chu); };
  const loi = function (chu) { dong.push('LỖI  ' + chu); coLoi = true; };
  const chuY = function (chu) { dong.push('CHÚ Ý  ' + chu); };

  try {
    dungSheet().forEach(function (v) { dat(v); });
  } catch (e) {
    loi('Dựng Sheet: ' + e.message);
  }

  try {
    const skill = kiemTrangSkill_();
    kiemTrangGanSkill_();
    if (skill.soLoi > 0) {
      chuY('Trang Skill: ' + skill.soDung + ' skill dùng được, ' + skill.soLoi + ' dòng lỗi (xem cột Ghi chú)');
    } else {
      dat('Trang Skill: ' + skill.soDung + ' skill dùng được');
    }
  } catch (e) {
    loi('Kiểm trang Skill: ' + e.message);
  }

  const khoaRieng = docKhoaRieng_();
  let chuKyThu = null;
  const chuoiThu = 'kiemTraMayChu-' + Date.now();
  if (khoaRieng === null) {
    loi('Thiếu hoặc sai thuộc tính ' + CAU_HINH.thuocTinh.khoaRieng + ' (dán toàn bộ file khóa riêng, gồm dòng BEGIN / END)');
  } else {
    try {
      chuKyThu = kyChuoiAscii(chuoiThu, khoaRieng);
      dat('Khóa riêng ký được (' + (khoaRieng.indexOf('BEGIN RSA') >= 0 ? 'PKCS#1' : 'PKCS#8') + ')');
    } catch (e) {
      loi('Khóa riêng không ký được: ' + e.message + '. Thử dán bản khóa loại kia (hướng dẫn mục "Khóa loại kia")');
    }
  }

  const khoaCongKhai = docKhoaCongKhai_();
  if (khoaCongKhai === null) {
    loi('Thiếu hoặc sai thuộc tính ' + CAU_HINH.thuocTinh.khoaCongKhai + ' (dạng {"Modulus":"…","Exponent":"AQAB"})');
  } else {
    dong.push('     Dấu vân tay khóa công khai: ' + dauVanTayKhoa(khoaCongKhai) + ' (phải trùng số trong add-in)');
    if (chuKyThu !== null) {
      const khop = kiemChuKy(chuoiThu, chuKyThu, khoaCongKhai);
      if (khop === true) {
        dat('Khóa riêng và khóa công khai cùng một cặp (đã ký thử rồi tự kiểm chữ ký)');
      } else if (khop === false) {
        loi('Khóa riêng và khóa công khai KHÔNG cùng một cặp: chữ ký thử kiểm sai');
      } else {
        chuY('Chưa tự kiểm được chữ ký (máy chủ Google thiếu BigInt); kiểm bằng cách ở hướng dẫn mục "Kiểm tay cặp khóa"');
      }
    }
  }

  const biMat = docBiMatKey_();
  if (biMat === null) {
    loi('Thiếu thuộc tính ' + CAU_HINH.thuocTinh.biMatKey);
  } else if (biMat.length < 32) {
    loi('Chuỗi bí mật ' + CAU_HINH.thuocTinh.biMatKey + ' quá ngắn (cần ít nhất 32 ký tự; dùng lệnh trong hướng dẫn)');
  } else {
    dat('Có chuỗi bí mật của key');
  }

  try {
    caiBoKichHoat_();
    dat('Đã cài bộ kích hoạt: khiSuaO (khi sửa ô), docBanMoi (mỗi ' + CAU_HINH.chuKyDocBanGio + ' giờ)');
  } catch (e) {
    loi('Cài bộ kích hoạt: ' + e.message);
  }

  try {
    const ban = docBanMoi();
    if (ban === null) {
      chuY('Chưa đọc latest.json (ô "Link latest.json" trống hoặc đọc lỗi): tự gõ ô "Bản mới nhất" khi có bản mới');
    } else {
      dat('Đọc latest.json: bản mới nhất ' + ban);
    }
  } catch (e) {
    chuY('Đọc latest.json: ' + e.message);
  }

  try {
    guiEmail_('[AIchatREVIT] Email thử của máy chủ quản lý thiết bị',
      'Máy chủ quản lý thiết bị AIchatREVIT gửi được email tới địa chỉ này.\nLúc: ' + vietNgayGio(Date.now()) +
      '\nBản máy chủ: ' + CAU_HINH.banMayChu);
    dat('Đã gửi email thử tới ' + emailChuDuAn_());
  } catch (e) {
    loi('Gửi email thử: ' + e.message);
  }

  dong.push('');
  dong.push(coLoi ? 'CÒN LỖI: sửa các dòng LỖI rồi chạy lại.' :
    'Xong. Nếu vừa dán mã mới: Triển khai ▸ Quản lý triển khai ▸ sửa ▸ Phiên bản mới ▸ Triển khai.');
  baoChoChuDuAn_('Kiểm tra máy chủ AIchatREVIT (bản ' + CAU_HINH.banMayChu + ')', dong);
  return dong;
}

/**
 * Menu "Kiểm tra trang Skill": kiểm lại trang Skill và Gán skill, ghi cột Ghi chú từng dòng, báo số skill dùng được.
 */
function kiemTraSkill() {
  const khoa = layKhoa_();
  if (!khoa) {
    baoChoChuDuAn_('Kiểm tra trang Skill', ['Máy chủ đang bận, thử lại sau vài giây.']);
    return null;
  }
  try {
    quenSkillDaNho_();
    const kq = kiemTrangSkill_();
    kiemTrangGanSkill_();
    baoChoChuDuAn_('Kiểm tra trang Skill', [kq.soDung + ' skill dùng được, ' + kq.soLoi + ' dòng lỗi.',
      'Dòng lỗi ghi lý do ở cột Ghi chú của trang Skill và trang Gán skill.',
      'Máy nhận thay đổi ở lần hỏi kế tiếp (tối đa 60 phút, hoặc khách bấm Kiểm tra lại).']);
    return kq;
  } finally {
    khoa.releaseLock();
  }
}

/**
 * Mã ngoại tuyến cho máy không có mạng: đọc mã máy ở ô "Mã máy cần mã ngoại tuyến" (trang Tổng quan); máy chưa có
 * dòng thì thêm dòng Active; Chờ duyệt thì chuyển Active; Disabled hay đã hết hạn thì từ chối. Gửi key và mã ngoại tuyến
 * vào email chủ dự án; mã có hiệu lực bằng thời hạn còn lại, tối đa 30 ngày.
 */
function taoMaNgoaiTuyen() {
  const bayGio = Date.now();
  CacheService.getScriptCache().remove('tongQuan');
  const tongQuan = docTongQuan_();
  const maMay = chuanHoaMaMay(tongQuan.maMayNgoaiTuyen);
  if (!maMay) {
    baoChoChuDuAn_('Tạo mã ngoại tuyến', ['Ô "' + NHAN_TONG_QUAN.maMayNgoaiTuyen +
      '" ở trang Tổng quan chưa có mã máy đúng dạng RVT-XXXX-XXXX-XXXX.']);
    return null;
  }
  const khoaRieng = docKhoaRieng_();
  const biMat = docBiMatKey_();
  if (khoaRieng === null || biMat === null) {
    baoChoChuDuAn_('Tạo mã ngoại tuyến', ['Máy chủ chưa đủ khóa: chạy Kiểm tra máy chủ trước.']);
    return null;
  }
  const khoa = layKhoa_();
  if (!khoa) {
    baoChoChuDuAn_('Tạo mã ngoại tuyến', ['Máy chủ đang bận, thử lại sau vài giây.']);
    return null;
  }
  let maNgoaiTuyen;
  let may;
  let hieuLucDen;
  try {
    const bang = docTrangThietBi_();
    let cacDong = timCacDongMay_(bang, maMay);
    if (cacDong.length === 0) {
      themDongMay_(bang, {
        maMay: maMay,
        tenMay: '(mã ngoại tuyến)',
        ngayXin: vietNgayGio(bayGio),
        trangThai: CAU_HINH.chuTrangThai.active,
        ngayKichHoat: vietNgayGio(bayGio),
      });
      cacDong = timCacDongMay_(bang, maMay);
      ghiNhatKy(maMay, 'Thêm máy bằng mã ngoại tuyến', '');
    }
    const yeuCauTrong = { viec: 'ngoaiTuyen', maMay: maMay, nonce: null, tenMay: '', userWindows: '', phienBan: '',
      doiRevit: [], doiRevitDangChay: '', banClaudeCode: '' };
    let kq = tinhChoMay_(bang, cacDong, yeuCauTrong, bayGio, tongQuan);
    if (kq.may.trangThai === 'disabled') {
      baoChoChuDuAn_('Tạo mã ngoại tuyến', ['Máy ' + maMay + ' đang Disabled: đổi Trạng thái trước nếu muốn mở lại.']);
      return null;
    }
    // Kiểm hết hạn trước khi chuyển Chờ duyệt → Active, để lần từ chối không đổi Trạng thái của máy.
    if (kq.may.daHetHan) {
      baoChoChuDuAn_('Tạo mã ngoại tuyến', ['Máy ' + maMay + ' đã hết thời hạn: gia hạn (chọn lại ô Thời hạn) trước.']);
      return null;
    }
    if (kq.may.trangThai === 'choDuyet') {
      ghiCacO_(bang, kq.chiSo, { trangThai: CAU_HINH.chuTrangThai.active });
      ghiNhatKy(maMay, 'Kích hoạt để tạo mã ngoại tuyến', '');
      kq = tinhChoMay_(bang, cacDong, yeuCauTrong, bayGio, tongQuan);
    }
    // Lần hỏi qua mạng sẽ không xảy ra: không ghi Lần cuối dùng; tin nhắn và báo bản mới không đi theo mã ngoại tuyến.
    delete kq.ghi.lanCuoiDung;
    delete kq.ghi.thongBaoDaGuiLuc;
    kq.nhatKy = [];
    apDung_(bang, { maMay: maMay }, kq);
    may = Object.assign({}, kq.may, { capNhat: null, tinNhan: null });
    const hetHanMs = may.hetHan === null ? null : Date.parse(may.hetHan);
    hieuLucDen = hanMaNgoaiTuyen(hetHanMs, bayGio);
    const noiDung = dungNoiDung('ngoaiTuyen', maMay, null, bayGio, 'ok', null, may, { hieuLucDen: vietIsoUtc(hieuLucDen) });
    maNgoaiTuyen = vietMaNgoaiTuyen(noiDung, khoaRieng);
    ghiNhatKy(maMay, 'Tạo mã ngoại tuyến', 'Hiệu lực đến ' + vietNgayGio(hieuLucDen));
  } finally {
    khoa.releaseLock();
  }
  const key = tinhKey(maMay, biMat);
  guiEmail_('[AIchatREVIT] Mã ngoại tuyến cho máy ' + maMay, [
    'Mã máy: ' + maMay,
    'Key: ' + key,
    'Mã ngoại tuyến có hiệu lực đến ' + vietNgayGio(hieuLucDen) + ' (giờ Việt Nam).',
    '',
    'Gửi cho khách đoạn mã dưới đây (chép trọn, từ AICR1 tới hết). Khách dán vào ô "Mã ngoại tuyến" trong khung chat:',
    '',
    maNgoaiTuyen,
  ].join('\n'));
  ghiOTongQuan_('maMayNgoaiTuyen', '');
  baoChoChuDuAn_('Tạo mã ngoại tuyến', ['Đã gửi key và mã ngoại tuyến của máy ' + maMay + ' vào email của cậu.',
    'Mã có hiệu lực đến ' + vietNgayGio(hieuLucDen) + '.']);
  return maNgoaiTuyen;
}

/**
 * Gửi lại key cài đặt (email thất lạc): đọc mã máy ở ô "Mã máy cần gửi lại key cài đặt" (trang Tổng quan), gửi key vào
 * email chủ dự án. Không đổi trạng thái, không thêm dòng. Máy Disabled thì từ chối. Không tính vào hạn mức email xin.
 * Trả key đã gửi, hoặc null.
 */
function guiLaiKeyCaiDat() {
  const tieuDe = 'Gửi lại key cài đặt';
  CacheService.getScriptCache().remove('tongQuan');
  const maMay = chuanHoaMaMay(docTongQuan_().maMayKeyCai);
  if (!maMay) {
    baoChoChuDuAn_(tieuDe, ['Ô "' + NHAN_TONG_QUAN.maMayKeyCai +
      '" ở trang Tổng quan chưa có mã máy đúng dạng RVT-XXXX-XXXX-XXXX.']);
    return null;
  }
  const biMat = docBiMatKey_();
  if (biMat === null) {
    baoChoChuDuAn_(tieuDe, ['Máy chủ chưa đủ khóa: chạy Kiểm tra máy chủ trước.']);
    return null;
  }
  const bang = docTrangThietBi_();
  const chinh = dongChinhCuaMay_(bang, timCacDongMay_(bang, maMay));
  if (chinh.trangThai === 'disabled') {
    baoChoChuDuAn_(tieuDe, ['Máy ' + maMay + ' đang Disabled: đổi Trạng thái trước nếu muốn mở lại.']);
    return null;
  }
  const dong = chinh.chiSo < 0 ? {} : docDongMay_(bang, chinh.chiSo);
  const key = tinhKeyCaiDat(maMay, biMat);
  guiEmailKeyCai_({ maMay: maMay, tenMay: chuoiTuO_(dong.tenMay), userWindows: chuoiTuO_(dong.userWindows),
    doiRevit: chuoiTuO_(dong.doiRevit), phienBan: chuoiTuO_(dong.phienBan) }, key, Date.now());
  ghiNhatKy(maMay, SU_KIEN_GUI_LAI_KEY_CAI, '');
  ghiOTongQuan_('maMayKeyCai', '');
  baoChoChuDuAn_(tieuDe, ['Đã gửi key cài đặt của máy ' + maMay + ' vào email của cậu.'].concat(
    chinh.chiSo < 0 ? ['Chú ý: máy này chưa có dòng nào ở trang Thiết bị. Kiểm lại mã máy đã gõ.'] : []));
  return key;
}

// ===== Từ src/Email.js =====
/**
 * AIchatREVIT — máy chủ quản lý thiết bị. Tên file trong trình sửa Apps Script: Email
 *
 * Email gửi cho chủ dự án (địa chỉ của tài khoản Google chạy script; không viết địa chỉ nào trong mã).
 */

/** Địa chỉ email của chủ dự án (tài khoản chạy script), hoặc chuỗi rỗng. */
function emailChuDuAn_() {
  try {
    return Session.getEffectiveUser().getEmail() || '';
  } catch (loi) {
    return '';
  }
}

function guiEmail_(tieuDe, noiDung) {
  const nguoiNhan = emailChuDuAn_();
  if (nguoiNhan === '') {
    throw new Error('Không đọc được email của tài khoản chạy script');
  }
  MailApp.sendEmail({ to: nguoiNhan, subject: tieuDe, body: noiDung });
}

/**
 * Hạn mức chung của hai loại email xin (kích hoạt, key cài đặt): số email trong ngày, hạn mức gửi mail của Google, số
 * email trong giờ. Còn thì tính một lượt của giờ này và trả true; hết thì ghi Nhật ký, trả false.
 */
function conHanMucEmailXin_(boNho, bayGio) {
  if (demEmailHomNay_(bayGio) >= CAU_HINH.email.toiDaMoiNgay) {
    ghiNhatKyMotLan('', 'Không gửi email xin: đủ số email trong ngày', String(CAU_HINH.email.toiDaMoiNgay), 'ngay');
    return false;
  }
  if (MailApp.getRemainingDailyQuota() < CAU_HINH.email.chuaLaiHanMuc) {
    ghiNhatKyMotLan('', 'Không gửi email xin: sắp hết hạn mức gửi mail của Google', '', 'hanMuc');
    return false;
  }
  if (!demTrongCuaSo(boNho, 'emailGio', CAU_HINH.email.toiDaMoiGio, 3600, bayGio)) {
    ghiNhatKyMotLan('', 'Không gửi email xin: đủ số email trong giờ', String(CAU_HINH.email.toiDaMoiGio), 'gio');
    return false;
  }
  return true;
}

/**
 * Email báo máy mới xin kích hoạt, có key dự phòng. Giới hạn: một máy tối đa một email mỗi 30 phút; cả máy chủ tối đa
 * 10 email mỗi giờ và 40 email mỗi ngày; chừa lại hạn mức gửi mail của Google. Gọi trong lúc giữ khóa LockService.
 * Trả true nếu đã gửi.
 */
function guiEmailXinKichHoat_(dong, bayGio) {
  const boNho = CacheService.getScriptCache();
  const maMay = chuoiTuO_(dong.maMay);
  const khoaChongTrung = 'emailXin:' + maMay;
  if (boNho.get(khoaChongTrung) !== null) {
    return false;
  }
  if (!conHanMucEmailXin_(boNho, bayGio)) {
    return false;
  }
  const biMat = docBiMatKey_();
  const key = biMat === null ? '(chưa có chuỗi bí mật BI_MAT_KEY, chưa tính được key)' : tinhKey(maMay, biMat);
  const ten = chuoiTuO_(dong.tenMay);
  const noiDung = [
    'Có máy mới xin kích hoạt AIchatREVIT.',
    '',
    'Tên máy: ' + ten,
    'User Windows: ' + chuoiTuO_(dong.userWindows),
    'Mã máy: ' + maMay,
    'Đời Revit: ' + chuoiTuO_(dong.doiRevit),
    'Phiên bản add-in: ' + chuoiTuO_(dong.phienBan),
    'Bản Claude Code: ' + chuoiTuO_(dong.banClaudeCode),
    'Lúc: ' + vietNgayGio(bayGio) + ' (giờ Việt Nam)',
    '',
    'Duyệt: mở Sheet, trang "' + CAU_HINH.trang.thietBi + '", đổi ô Trạng thái của dòng này thành Active.',
    layBangTinh_().getUrl(),
    '',
    'Key kích hoạt dự phòng (chỉ dùng cho add-in còn nút "Nhập key", tới bản 26.12.10): ' + key,
    'Tên máy và user do máy tự khai. Chỉ gửi key cho đúng người xin, sau khi đã hỏi lại qua kênh liên lạc riêng.',
  ].join('\n');
  try {
    guiEmail_('[AIchatREVIT] Máy mới xin kích hoạt: ' + (ten === '' ? maMay : ten), noiDung);
  } catch (loi) {
    // Hết hạn mức của Google, lỗi tạm thời…: dòng máy đã có trên Sheet, không biến cả lượt thành lỗi máy chủ.
    console.error('Không gửi được email xin: ' + loi);
    ghiNhatKyMotLan('', 'Không gửi được email xin kích hoạt', String(loi && loi.message ? loi.message : loi), 'loiGui');
    return false;
  }
  boNho.put(khoaChongTrung, '1', CAU_HINH.email.chongTrungPhut * 60);
  ghiNhatKy(maMay, SU_KIEN_EMAIL_XIN, ten);
  return true;
}

/**
 * Gửi email có key cài đặt vào email chủ dự án. thongTin: { maMay, tenMay, userWindows, doiRevit, phienBan }. Ném lỗi khi
 * không gửi được.
 */
function guiEmailKeyCai_(thongTin, key, bayGio) {
  guiEmail_('[AIchatREVIT] Xin key cài đặt: ' + (thongTin.tenMay === '' ? thongTin.maMay : thongTin.tenMay), [
    'Tên máy: ' + thongTin.tenMay,
    'User Windows: ' + thongTin.userWindows,
    'Mã máy: ' + thongTin.maMay,
    'Đời Revit: ' + thongTin.doiRevit,
    'Phiên bản bộ cài: ' + thongTin.phienBan,
    'Lúc: ' + vietNgayGio(bayGio) + ' (giờ Việt Nam)',
    '',
    'KEY CÀI ĐẶT: ' + key,
    'Key này chỉ cho cài. Muốn khách chat được: đổi ô Trạng thái của dòng này thành Active.',
    layBangTinh_().getUrl(),
    '',
    'Tên máy và user do máy tự khai. Chỉ gửi key cho đúng người xin, sau khi đã hỏi lại qua kênh liên lạc riêng.',
  ].join('\n'));
}

/**
 * Email key cài đặt theo yêu cầu của bộ cài, chung hạn mức với email xin kích hoạt; chống trùng 30 phút tính riêng cho loại
 * email này. Gọi trong lúc giữ khóa LockService. Trả 'daGui', 'daGuiTruocDo' (đang trong khoảng chống trùng) hoặc 'chuaGui'.
 */
function guiEmailXinCaiDat_(thongTin, biMat, bayGio) {
  const boNho = CacheService.getScriptCache();
  const khoaChongTrung = 'emailCai:' + thongTin.maMay;
  if (boNho.get(khoaChongTrung) !== null) {
    return 'daGuiTruocDo';
  }
  if (!conHanMucEmailXin_(boNho, bayGio)) {
    return 'chuaGui';
  }
  try {
    guiEmailKeyCai_(thongTin, tinhKeyCaiDat(thongTin.maMay, biMat), bayGio);
  } catch (loi) {
    console.error('Không gửi được email key cài đặt: ' + loi);
    ghiNhatKyMotLan('', 'Không gửi được email key cài đặt', String(loi && loi.message ? loi.message : loi), 'loiGuiCai');
    return 'chuaGui';
  }
  boNho.put(khoaChongTrung, '1', CAU_HINH.email.chongTrungPhut * 60);
  ghiNhatKy(thongTin.maMay, SU_KIEN_EMAIL_CAI, thongTin.tenMay);
  return 'daGui';
}

// ===== Từ src/Ky.js =====
/**
 * AIchatREVIT — máy chủ quản lý thiết bị. Tên file trong trình sửa Apps Script: Ky
 *
 * Ký phong bì, tính key, mã ngoại tuyến, tự kiểm khóa riêng khớp khóa công khai. Dùng Utilities của Apps Script (test
 * Node thay bằng bản giả dựng trên node:crypto). Định dạng chính xác ở docs/quan-ly-thiet-bi/giao-thuc.md.
 */

/**
 * Đưa khóa riêng đọc từ Script Properties về đúng dạng PEM: ô nhập của trang Cài đặt dự án có thể nuốt xuống dòng, hoặc
 * chủ dự án dán bản có "\n" viết bằng chữ. Nhận cả "BEGIN PRIVATE KEY" (PKCS#8) lẫn "BEGIN RSA PRIVATE KEY" (PKCS#1).
 * Trả chuỗi PEM xuống dòng chuẩn (64 ký tự một dòng) hoặc null nếu không nhận ra.
 */
function chuanHoaPem(giaTri) {
  if (typeof giaTri !== 'string') {
    return null;
  }
  const chuoi = giaTri.replace(/\\n/g, '\n').replace(/\r/g, '');
  const khop = /-----BEGIN (RSA PRIVATE KEY|PRIVATE KEY)-----([\s\S]*?)-----END \1-----/.exec(chuoi);
  if (!khop) {
    return null;
  }
  const than = khop[2].replace(/\s+/g, '');
  if (than.length < 100 || !/^[A-Za-z0-9+/]+={0,2}$/.test(than)) {
    return null;
  }
  const dong = [];
  for (let i = 0; i < than.length; i += 64) {
    dong.push(than.substring(i, i + 64));
  }
  return '-----BEGIN ' + khop[1] + '-----\n' + dong.join('\n') + '\n-----END ' + khop[1] + '-----\n';
}

/** Đọc một thuộc tính trong Script Properties (null nếu không có hay rỗng). */
function docThuocTinh_(ten) {
  const giaTri = PropertiesService.getScriptProperties().getProperty(ten);
  return giaTri === null || giaTri === undefined || String(giaTri).trim() === '' ? null : String(giaTri);
}

/** Khóa riêng đã chuẩn hóa, hoặc null. Không bao giờ ghi khóa ra nhật ký hay trả về máy. */
function docKhoaRieng_() {
  return chuanHoaPem(docThuocTinh_(CAU_HINH.thuocTinh.khoaRieng));
}

/** Chuỗi bí mật của key (đã cắt khoảng trắng hai đầu), hoặc null. */
function docBiMatKey_() {
  const giaTri = docThuocTinh_(CAU_HINH.thuocTinh.biMatKey);
  return giaTri === null ? null : giaTri.trim();
}

/**
 * Khóa công khai cất ở Script Properties (không bí mật), dạng JSON {"Modulus":"<base64>","Exponent":"<base64>"} giống
 * hệt chỗ add-in nhúng. Trả đối tượng hoặc null.
 */
function docKhoaCongKhai_() {
  const giaTri = docThuocTinh_(CAU_HINH.thuocTinh.khoaCongKhai);
  if (giaTri === null) {
    return null;
  }
  try {
    const doiTuong = JSON.parse(giaTri);
    if (typeof doiTuong.Modulus === 'string' && typeof doiTuong.Exponent === 'string') {
      return { Modulus: doiTuong.Modulus.replace(/\s+/g, ''), Exponent: doiTuong.Exponent.replace(/\s+/g, '') };
    }
  } catch (loi) {
    // Không phải JSON: coi như không có.
  }
  return null;
}

/** Byte (số -128..127 hoặc 0..255) → chuỗi hex chữ thường. */
function byteSangHex(cacByte) {
  let hex = '';
  for (let i = 0; i < cacByte.length; i++) {
    const b = cacByte[i] & 0xff;
    hex += (b < 16 ? '0' : '') + b.toString(16);
  }
  return hex;
}

/** SHA-256 của chuỗi (UTF-8), hex chữ thường. */
function sha256Hex(chuoi) {
  return byteSangHex(Utilities.computeDigest(Utilities.DigestAlgorithm.SHA_256, chuoi, Utilities.Charset.UTF_8));
}

/**
 * Ký một chuỗi chỉ gồm ký tự ASCII (ở đây luôn là chuỗi base64 noiDung): RSASSA-PKCS1-v1_5 với SHA-256
 * (Utilities.computeRsaSha256Signature). Trả chữ ký base64 chuẩn (có dấu =).
 */
function kyChuoiAscii(chuoi, khoaRiengPem) {
  if (!/^[\x20-\x7e]*$/.test(chuoi)) {
    throw new Error('Chỉ ký chuỗi ASCII');
  }
  return Utilities.base64Encode(Utilities.computeRsaSha256Signature(chuoi, khoaRiengPem));
}

/**
 * Đóng phong bì: noiDung = base64 chuẩn của JSON nội dung (UTF-8); chuKy = chữ ký của đúng chuỗi noiDung đó.
 * Trả đối tượng { v, noiDung, chuKy }.
 */
function dongPhongBi(noiDungDoiTuong, khoaRiengPem) {
  const noiDung = Utilities.base64Encode(JSON.stringify(noiDungDoiTuong), Utilities.Charset.UTF_8);
  return { v: CAU_HINH.dinhDang, noiDung: noiDung, chuKy: kyChuoiAscii(noiDung, khoaRiengPem) };
}

/** Key của một máy: HMAC-SHA256(khóa = chuỗi bí mật, dữ liệu = mã máy RVT-…), UTF-8, viết bằng vietKeyTuByte. */
function tinhKey(maMay, biMat) {
  return vietKeyTuByte(Utilities.computeHmacSha256Signature(maMay, biMat, Utilities.Charset.UTF_8));
}

/**
 * Key cài đặt của một máy: "CD-" + key tính như tinhKey nhưng dữ liệu là "cai-dat|" + mã máy. Chỉ cho cài, không kích hoạt.
 */
function tinhKeyCaiDat(maMay, biMat) {
  return CAU_HINH.tienToKeyCaiDat + '-' + tinhKey(CAU_HINH.duLieuKeyCaiDat + maMay, biMat);
}

/** Mã ngoại tuyến: "AICR1." + noiDung + "." + chuKy (cùng cách ký như phong bì). */
function vietMaNgoaiTuyen(noiDungDoiTuong, khoaRiengPem) {
  const phongBi = dongPhongBi(noiDungDoiTuong, khoaRiengPem);
  return CAU_HINH.tienToMaNgoaiTuyen + '.' + phongBi.noiDung + '.' + phongBi.chuKy;
}

// ---------- Tự kiểm chữ ký bằng khóa công khai (Apps Script không có hàm kiểm RSA) ----------

/** Byte → BigInt (số không âm, byte đầu là byte cao nhất). Không dùng số BigInt viết liền để file nạp được ở mọi nơi. */
function byteSangBigInt_(cacByte) {
  let so = BigInt(0);
  const tam = BigInt(256);
  for (let i = 0; i < cacByte.length; i++) {
    so = so * tam + BigInt(cacByte[i] & 0xff);
  }
  return so;
}

function luyThuaMod_(coSo, mu, mod) {
  let ketQua = BigInt(1);
  let b = coSo % mod;
  let e = mu;
  const khong = BigInt(0);
  const hai = BigInt(2);
  while (e > khong) {
    if (e % hai === BigInt(1)) {
      ketQua = (ketQua * b) % mod;
    }
    e = e / hai;
    b = (b * b) % mod;
  }
  return ketQua;
}

/** Tiền tố DigestInfo của SHA-256 trong RSASSA-PKCS1-v1_5 (RFC 8017 mục 9.2). */
const DIGEST_INFO_SHA256 = [0x30, 0x31, 0x30, 0x0d, 0x06, 0x09, 0x60, 0x86, 0x48, 0x01, 0x65, 0x03, 0x04, 0x02, 0x01,
  0x05, 0x00, 0x04, 0x20];

/**
 * Kiểm chữ ký RSASSA-PKCS1-v1_5 SHA-256 của một chuỗi ASCII bằng khóa công khai {Modulus, Exponent} (base64), dùng
 * BigInt. Trả true / false; trả null nếu môi trường không có BigInt (khi đó kiemTraMayChu báo "chưa tự kiểm được").
 */
function kiemChuKy(chuoi, chuKyBase64, khoaCongKhai) {
  if (typeof BigInt !== 'function') {
    return null;
  }
  const modulusByte = Utilities.base64Decode(khoaCongKhai.Modulus);
  let k = modulusByte.length;
  let dau = 0;
  while (dau < modulusByte.length && (modulusByte[dau] & 0xff) === 0) {
    dau++;
    k--;
  }
  const n = byteSangBigInt_(modulusByte);
  const e = byteSangBigInt_(Utilities.base64Decode(khoaCongKhai.Exponent));
  const chuKyByte = Utilities.base64Decode(chuKyBase64);
  if (chuKyByte.length !== k) {
    return false;
  }
  const s = byteSangBigInt_(chuKyByte);
  if (s >= n) {
    return false;
  }
  const bam = Utilities.computeDigest(Utilities.DigestAlgorithm.SHA_256, chuoi, Utilities.Charset.US_ASCII);
  const em = [0x00, 0x01];
  const soFF = k - 3 - DIGEST_INFO_SHA256.length - bam.length;
  if (soFF < 8) {
    return false;
  }
  for (let i = 0; i < soFF; i++) {
    em.push(0xff);
  }
  em.push(0x00);
  for (let i = 0; i < DIGEST_INFO_SHA256.length; i++) {
    em.push(DIGEST_INFO_SHA256[i]);
  }
  for (let i = 0; i < bam.length; i++) {
    em.push(bam[i] & 0xff);
  }
  return luyThuaMod_(s, e, n) === byteSangBigInt_(em);
}

/** Dấu vân tay khóa công khai: 16 ký tự hex chữ hoa đầu của SHA-256 các byte modulus, nhóm 4 (để so với add-in). */
function dauVanTayKhoa(khoaCongKhai) {
  const bam = Utilities.computeDigest(Utilities.DigestAlgorithm.SHA_256, Utilities.base64Decode(khoaCongKhai.Modulus));
  const hex = byteSangHex(bam).substring(0, 16).toUpperCase();
  return hex.substring(0, 4) + '-' + hex.substring(4, 8) + '-' + hex.substring(8, 12) + '-' + hex.substring(12, 16);
}

// ===== Từ src/NhatKy.js =====
/**
 * AIchatREVIT — máy chủ quản lý thiết bị. Tên file trong trình sửa Apps Script: NhatKy
 *
 * Ghi trang Nhật ký (Lúc | Mã máy | Sự kiện | Chi tiết), giữ 5.000 dòng mới nhất; hàm khiSuaO chạy khi chủ dự án sửa ô
 * (bộ kích hoạt "Khi chỉnh sửa" do kiemTraMayChu cài).
 */

const SU_KIEN_EMAIL_XIN = 'Đã gửi email xin kích hoạt';
// Ghi khi email key cài đặt đã gửi theo yêu cầu của bộ cài (tính vào số email trong ngày).
const SU_KIEN_EMAIL_CAI = 'Xin key cài đặt';
// Ghi khi chủ dự án gửi lại từ menu (không tính vào số email trong ngày).
const SU_KIEN_GUI_LAI_KEY_CAI = 'Gửi lại key cài đặt';

/** Ghi một dòng Nhật ký. Lỗi khi ghi nhật ký không làm hỏng việc chính (chỉ ghi vào nhật ký thực thi). */
function ghiNhatKy(maMay, suKien, chiTiet) {
  try {
    const trang = layBangTinh_().getSheetByName(CAU_HINH.trang.nhatKy);
    if (!trang) {
      return;
    }
    const soDong = dongTrongKeTiep_(trang);
    const vung = trang.getRange(soDong, 1, 1, 4);
    vung.setNumberFormat('@');
    vung.setValues([[vietNgayGio(Date.now()), chuoiChoO_(maMay || '', 40), chuoiChoO_(suKien, 100),
      chuoiChoO_(chiTiet || '', 600)]]);
    const thua = soDong - 1 - CAU_HINH.soDongNhatKy;
    if (thua > CAU_HINH.nhatKyDu) {
      trang.deleteRows(2, thua);
    }
  } catch (loi) {
    console.error('Không ghi được Nhật ký: ' + loi);
  }
}

/** Ghi Nhật ký tối đa một lần mỗi 6 giờ cho cùng máy, sự kiện và khóa phụ (sự kiện lặp mỗi lần máy hỏi). */
function ghiNhatKyMotLan(maMay, suKien, chiTiet, khoaPhu) {
  const khoa = 'nk:' + maMay + ':' + suKien + ':' + (khoaPhu || '');
  if (lanDauTrongKhoang(CacheService.getScriptCache(), khoa, CAU_HINH.nhatKyMotLanGiay)) {
    ghiNhatKy(maMay, suKien, chiTiet);
  }
}

/** Số email xin kích hoạt và xin key cài đặt đã gửi hôm nay (giờ Việt Nam), đếm ở các dòng cuối Nhật ký. */
function demEmailHomNay_(bayGio) {
  const trang = layBangTinh_().getSheetByName(CAU_HINH.trang.nhatKy);
  if (!trang || trang.getLastRow() < 2) {
    return 0;
  }
  const homNay = vietNgayGio(bayGio).substring(0, 10);
  const soDong = Math.min(trang.getLastRow() - 1, CAU_HINH.soDongNhatKyDemEmail);
  const giaTri = trang.getRange(trang.getLastRow() - soDong + 1, 1, soDong, 3).getValues();
  let dem = 0;
  for (let i = 0; i < giaTri.length; i++) {
    const suKien = chuoiTuO_(giaTri[i][2]);
    if (chuoiTuO_(giaTri[i][0]).substring(0, 10) === homNay &&
        (suKien === SU_KIEN_EMAIL_XIN || suKien === SU_KIEN_EMAIL_CAI)) {
      dem++;
    }
  }
  return dem;
}

/** Máy này đã từng có email key cài đặt (bộ cài xin, hoặc gửi lại từ menu) còn ghi ở Nhật ký. */
function daTungGuiKeyCai_(maMay) {
  const trang = layBangTinh_().getSheetByName(CAU_HINH.trang.nhatKy);
  if (!trang || trang.getLastRow() < 2) {
    return false;
  }
  return trang.getRange(2, 2, trang.getLastRow() - 1, 2).getValues().some(function (dong) {
    const suKien = chuoiTuO_(dong[1]);
    return chuoiTuO_(dong[0]) === maMay && (suKien === SU_KIEN_EMAIL_CAI || suKien === SU_KIEN_GUI_LAI_KEY_CAI);
  });
}

/**
 * Bộ kích hoạt "Khi chỉnh sửa" (cài bằng kiemTraMayChu, không đặt tên onEdit để không chạy hai lần).
 * Trang Tổng quan: xóa bộ nhớ tạm. Trang Skill, Gán skill: xuLySuaSkill_ (file Skill). Trang Tính năng: xuLySuaTinhNang_ (file TinhNang). Trang Thiết bị: ghi Nhật ký khi sửa cột của chủ dự án; đổi Thời hạn thì Ngày bắt đầu =
 * lúc này và tính lại Hết hạn; sửa Ngày bắt đầu thì tính lại Hết hạn; sửa Thông báo thì xóa "Thông báo đã gửi lúc";
 * đổi sang Active thì ghi Ngày kích hoạt nếu chưa có.
 */
function khiSuaO(e) {
  if (!e || !e.range) {
    return;
  }
  const trang = e.range.getSheet();
  const tenTrang = trang.getName();
  if (tenTrang === CAU_HINH.trang.tongQuan) {
    CacheService.getScriptCache().remove('tongQuan');
    return;
  }
  if (tenTrang === CAU_HINH.trang.skill || tenTrang === CAU_HINH.trang.ganSkill) {
    const khoaSkill = LockService.getScriptLock();
    const coKhoaSkill = khoaSkill.tryLock(CAU_HINH.choKhoaMs);
    try {
      xuLySuaSkill_(e);
    } finally {
      if (coKhoaSkill) {
        khoaSkill.releaseLock();
      }
    }
    return;
  }
  if (tenTrang === CAU_HINH.trang.tinhNang) {
    xuLySuaTinhNang_(e);
    return;
  }
  if (tenTrang !== CAU_HINH.trang.thietBi) {
    return;
  }
  const khoa = LockService.getScriptLock();
  const coKhoa = khoa.tryLock(CAU_HINH.choKhoaMs);
  try {
    xuLySuaThietBi_(e, Date.now());
  } finally {
    if (coKhoa) {
      khoa.releaseLock();
    }
  }
}

function xuLySuaThietBi_(e, bayGio) {
  const bang = docTrangThietBi_();
  const dongDau = e.range.getRow();
  const cotDau = e.range.getColumn();
  const soDong = e.range.getNumRows();
  const soCot = e.range.getNumColumns();
  if (dongDau === 1) {
    ghiNhatKy('', 'Sửa tiêu đề cột', e.range.getA1Notation() + ': máy chủ tìm cột theo tiêu đề, đổi chữ tiêu đề làm mất cột');
    return;
  }
  // Cột (khóa) nằm trong vùng vừa sửa.
  const khoaBiSua = Object.keys(bang.cot).filter(function (k) {
    const c = bang.cot[k] + 1;
    return c >= cotDau && c < cotDau + soCot;
  });
  const coCotTheoDoi = khoaBiSua.some(function (k) { return CAU_HINH.cotGhiNhatKyKhiSua.indexOf(k) >= 0; });

  if (soDong === 1 && soCot === 1) {
    if (coCotTheoDoi) {
      const tieuDe = CAU_HINH.cotThietBi.filter(function (d) { return d.khoa === khoaBiSua[0]; })[0].tieuDe;
      const cu = e.oldValue === undefined || e.oldValue === '' ? '(trống)' : String(e.oldValue);
      const moi = e.value === undefined || e.value === '' ? '(trống)' : String(e.value);
      const maMay = chuoiTuO_(bang.hang[dongDau - 2] ? bang.hang[dongDau - 2][bang.cot.maMay] : '');
      ghiNhatKy(maMay, 'Sửa ' + tieuDe, cu + ' → ' + moi);
    }
  } else if (coCotTheoDoi) {
    ghiNhatKy('', 'Sửa nhiều ô', e.range.getA1Notation());
  }

  const toiDa = Math.min(dongDau + soDong - 1, bang.hang.length + 1);
  for (let soDongSheet = dongDau; soDongSheet <= toiDa; soDongSheet++) {
    const chiSo = soDongSheet - 2;
    const dong = docDongMay_(bang, chiSo);
    if (chuoiTuO_(dong.maMay) === '') {
      continue;
    }
    const ghi = viecSauKhiSua(khoaBiSua, dong, bayGio);
    if (Object.keys(ghi).length > 0) {
      ghiCacO_(bang, chiSo, ghi);
    }
    if (khoaBiSua.indexOf('thoiHan') >= 0 || khoaBiSua.indexOf('ngayBatDau') >= 0) {
      datCongThucConLai_(bang, soDongSheet);
    }
  }
}

/**
 * Logic thuần của khiSuaO cho một dòng: các ô máy chủ phải ghi sau khi chủ dự án sửa các cột khoaBiSua.
 */
function viecSauKhiSua(khoaBiSua, dong, bayGio) {
  const ghi = {};
  const dongMoi = Object.assign({}, dong);
  if (khoaBiSua.indexOf('thoiHan') >= 0) {
    // Chọn (lại) một mốc = tính từ lúc này; chọn lại đúng mốc cũ cũng là gia hạn từ hôm nay.
    const han = docThoiHan(dong.thoiHan);
    ghi.ngayBatDau = han.loai === 'ngay' ? vietNgayGio(bayGio) : '';
    dongMoi.ngayBatDau = ghi.ngayBatDau;
  }
  if (khoaBiSua.indexOf('thongBao') >= 0) {
    ghi.thongBaoDaGuiLuc = '';
  }
  Object.assign(ghi, tinhViecGhiTheoO(dongMoi, bayGio));
  // Ngày bắt đầu sửa tay thành chữ không đọc được: giữ nguyên chữ chủ dự án gõ, ô Hết hạn báo lỗi thay vì ghi đè.
  if (khoaBiSua.indexOf('ngayBatDau') >= 0 && khoaBiSua.indexOf('thoiHan') < 0 && ghi.ngayBatDau !== undefined) {
    delete ghi.ngayBatDau;
    ghi.hetHan = '(Ngày bắt đầu không đọc được: gõ dạng dd/MM/yyyy HH:mm)';
  }
  return ghi;
}

// ===== Từ src/PhienBan.js =====
/**
 * AIchatREVIT — máy chủ quản lý thiết bị. Tên file trong trình sửa Apps Script: PhienBan
 *
 * Đọc latest.json của repo phát hành (mỗi 6 giờ, bộ hẹn giờ do kiemTraMayChu cài) để điền ô "Bản mới nhất" ở trang
 * Tổng quan và thêm dòng vào trang Phiên bản. Ô "Link latest.json" trống (chưa có repo phát hành công khai) thì không làm
 * gì: chủ dự án tự gõ Bản mới nhất. Máy chủ không bao giờ gửi link tải xuống máy (add-in tự ghép link).
 */

/**
 * Đọc nội dung latest.json (giao-thuc.md mục latest.json): { "v": 1, "phienBan": "0.2.0", ... }. Trả số phiên bản đã
 * gọn hoặc null nếu sai dạng.
 */
function docLatestJson(noiDung) {
  try {
    const doiTuong = JSON.parse(noiDung);
    if (doiTuong && typeof doiTuong.phienBan === 'string' && docPhienBan(doiTuong.phienBan) !== null) {
      return gonPhienBan(doiTuong.phienBan);
    }
  } catch (loi) {
    // JSON hỏng
  }
  return null;
}

/** Bộ hẹn giờ: đọc latest.json, cập nhật Tổng quan và trang Phiên bản. Trả số phiên bản đọc được, hoặc null. */
function docBanMoi() {
  const nguon = docTongQuan_().nguonLatest;
  if (nguon === '') {
    return null;
  }
  if (!/^https:\/\/[^\s]+$/.test(nguon)) {
    ghiNhatKyMotLan('', 'Link latest.json không hợp lệ', nguon, 'link');
    return null;
  }
  const traLoi = UrlFetchApp.fetch(nguon, { muteHttpExceptions: true, followRedirects: true });
  if (traLoi.getResponseCode() !== 200) {
    ghiNhatKyMotLan('', 'Không đọc được latest.json', 'Mã HTTP ' + traLoi.getResponseCode(), 'http');
    return null;
  }
  const ban = docLatestJson(traLoi.getContentText());
  if (ban === null) {
    ghiNhatKyMotLan('', 'latest.json sai định dạng', nguon, 'dinhDang');
    return null;
  }
  const khoa = LockService.getScriptLock();
  if (!khoa.tryLock(CAU_HINH.choKhoaMs)) {
    return null;
  }
  try {
    const cu = docTongQuan_().banMoiNhat;
    if (cu !== ban) {
      ghiOTongQuan_('banMoiNhat', ban);
      ghiNhatKy('', 'Bản mới nhất', (cu === '' ? '(trống)' : cu) + ' → ' + ban);
    }
    const trang = layBangTinh_().getSheetByName(CAU_HINH.trang.phienBan);
    if (trang) {
      const soDong = Math.max(trang.getLastRow() - 1, 0);
      const daCo = soDong === 0 ? [] : trang.getRange(2, 1, soDong, 1).getValues().map(function (h) {
        return gonPhienBan(h[0]);
      });
      if (daCo.indexOf(ban) < 0) {
        trang.insertRowBefore(2);
        trang.getRange(2, 1, 1, 2).setNumberFormat('@')
          .setValues([[ban, 'Tự thêm từ latest.json ' + vietNgayGio(Date.now())]]);
      }
    }
  } finally {
    khoa.releaseLock();
  }
  return ban;
}

// ===== Từ src/Sheet.js =====
/**
 * AIchatREVIT — máy chủ quản lý thiết bị. Tên file trong trình sửa Apps Script: Sheet
 *
 * Đọc, ghi trang Thiết bị và Tổng quan; dựng Sheet (dungSheet). Máy chủ tìm cột theo tiêu đề dòng 1.
 */

/** Bảng tính gắn với script; web app không mở được thì dùng ID đã lưu lúc chạy kiemTraMayChu. */
function layBangTinh_() {
  let bangTinh = null;
  try {
    bangTinh = SpreadsheetApp.getActiveSpreadsheet();
  } catch (loi) {
    bangTinh = null;
  }
  if (!bangTinh) {
    const id = PropertiesService.getScriptProperties().getProperty(CAU_HINH.thuocTinh.idBangTinh);
    if (id) {
      bangTinh = SpreadsheetApp.openById(id);
    }
  }
  if (!bangTinh) {
    throw new Error('Không tìm thấy Sheet: chạy kiemTraMayChu từ trình sửa Apps Script của Sheet trước.');
  }
  return bangTinh;
}

/** Dòng trống kế tiếp của một trang; thêm dòng ở cuối nếu trang đã đầy. */
function dongTrongKeTiep_(trang) {
  const dong = trang.getLastRow() + 1;
  if (dong > trang.getMaxRows()) {
    trang.insertRowsAfter(trang.getMaxRows(), 50);
  }
  return dong;
}

/**
 * Đọc trang Thiết bị: { trang, cot: { khoa: chỉ số cột từ 0 }, soCot, hang: các dòng từ dòng 2 }.
 * Thiếu trang hay thiếu cột bắt buộc (Mã máy, Trạng thái) thì ném lỗi có mã CHUA_DUNG_SHEET.
 */
function docTrangThietBi_() {
  const trang = layBangTinh_().getSheetByName(CAU_HINH.trang.thietBi);
  const loi = new Error('Chưa dựng Sheet: chạy kiemTraMayChu.');
  loi.maLoi = 'CHUA_DUNG_SHEET';
  if (!trang) {
    throw loi;
  }
  const giaTri = trang.getDataRange().getValues();
  const tieuDe = giaTri.length > 0 ? giaTri[0] : [];
  const cot = timCot_(tieuDe);
  if (cot.maMay === undefined || cot.trangThai === undefined) {
    throw loi;
  }
  return { trang: trang, cot: cot, soCot: tieuDe.length, hang: giaTri.slice(1) };
}

/** Tiêu đề dòng 1 → { khoa: chỉ số cột từ 0 } cho các cột có trong CAU_HINH.cotThietBi. */
function timCot_(tieuDe) {
  const cot = {};
  CAU_HINH.cotThietBi.forEach(function (dinhNghia) {
    for (let i = 0; i < tieuDe.length; i++) {
      if (String(tieuDe[i]).trim() === dinhNghia.tieuDe) {
        cot[dinhNghia.khoa] = i;
        return;
      }
    }
  });
  return cot;
}

/** Chỉ số (trong bang.hang) các dòng có mã máy này. */
function timCacDongMay_(bang, maMay) {
  const ketQua = [];
  for (let i = 0; i < bang.hang.length; i++) {
    if (chuoiTuO_(bang.hang[i][bang.cot.maMay]).toUpperCase() === maMay) {
      ketQua.push(i);
    }
  }
  return ketQua;
}

/** Một dòng → đối tượng { khoa: giá trị ô } (cột không có thì chuỗi rỗng). */
function docDongMay_(bang, chiSo) {
  const dong = {};
  CAU_HINH.cotThietBi.forEach(function (dinhNghia) {
    const c = bang.cot[dinhNghia.khoa];
    dong[dinhNghia.khoa] = c === undefined ? '' : bang.hang[chiSo][c];
  });
  return dong;
}

/** Ghi một số ô của một dòng (chỉ cột có trên trang), định dạng chữ thuần, chống công thức. */
function ghiCacO_(bang, chiSo, ghi) {
  Object.keys(ghi).forEach(function (khoa) {
    const c = bang.cot[khoa];
    if (c === undefined) {
      return;
    }
    const giaTri = ghi[khoa] === '' ? '' : chongCongThuc(String(ghi[khoa]));
    bang.trang.getRange(chiSo + 2, c + 1).setNumberFormat('@').setValue(giaTri);
    bang.hang[chiSo][c] = ghi[khoa];
  });
}

/** Thêm dòng máy mới ở cuối trang Thiết bị (giá trị: { khoa: chữ }), kèm công thức Còn lại. Trả chỉ số dòng mới. */
function themDongMay_(bang, giaTri) {
  const soCot = Math.max(bang.soCot, 1);
  const dong = [];
  for (let i = 0; i < soCot; i++) {
    dong.push('');
  }
  Object.keys(giaTri).forEach(function (khoa) {
    const c = bang.cot[khoa];
    if (c !== undefined) {
      dong[c] = giaTri[khoa] === '' ? '' : chongCongThuc(String(giaTri[khoa]));
    }
  });
  const soDong = dongTrongKeTiep_(bang.trang);
  const vung = bang.trang.getRange(soDong, 1, 1, soCot);
  vung.setNumberFormat('@');
  vung.setValues([dong]);
  datCongThucConLai_(bang, soDong);
  // Máy mới ở trang Thiết bị thì có ngay một dòng ở trang Tính năng (ô tick theo mặc định).
  themDongTinhNang_(giaTri.maMay, giaTri.tenMay || '');
  bang.hang.push(dong.slice());
  return bang.hang.length - 1;
}

/** Đặt công thức ô Còn lại cho một dòng trang Thiết bị (nếu có đủ hai cột). */
function datCongThucConLai_(bang, soDong) {
  if (bang.cot.conLai === undefined || bang.cot.hetHan === undefined) {
    return;
  }
  const o = bang.trang.getRange(soDong, bang.cot.conLai + 1);
  o.setNumberFormat('General');
  o.setFormula(congThucConLai(chuCot(bang.cot.hetHan + 1), soDong));
}

// ---------- Trang Tổng quan ----------

/** Nhãn ở cột A của trang Tổng quan; giá trị ở cột B cùng dòng. */
const NHAN_TONG_QUAN = Object.freeze({
  banToiThieu: 'Phiên bản tối thiểu',
  banMoiNhat: 'Bản mới nhất',
  nguonLatest: 'Link latest.json',
  maMayNgoaiTuyen: 'Mã máy cần mã ngoại tuyến',
  maMayKeyCai: 'Mã máy cần gửi lại key cài đặt',
});

/**
 * Hai nhãn ô cũ của trang Tổng quan (liên hệ nay ghi sẵn trong add-in, không đi qua Sheet). Mã không đọc, không thêm lại;
 * dungSheet chỉ xóa hẳn đúng hai dòng ô cũ này (xem xoaOTongQuanDaGo_). Nhãn khớp nguyên văn, không cắt khoảng trắng.
 */
const NHAN_TONG_QUAN_DA_GO = Object.freeze(['Tên liên hệ', 'Zalo / số điện thoại']);

/** Ghi chú cột C của trang Tổng quan, cùng thứ tự với NHAN_TONG_QUAN. */
const GHI_CHU_TONG_QUAN = Object.freeze({
  banToiThieu: 'Cậu gõ. Máy chạy bản thấp hơn luôn được nhắc cập nhật. Để trống = tắt.',
  banMoiNhat: 'Máy chủ tự điền từ latest.json; chưa có link latest.json thì cậu tự gõ khi phát hành bản mới (dạng x.y.z, vd 0.2.0). Máy hiện số này ở lời chào.',
  nguonLatest: 'Để trống tới khi có repo phát hành công khai (link https tới file latest.json).',
  maMayNgoaiTuyen: 'Gõ mã máy RVT-… rồi chạy menu AIchatREVIT ▸ Tạo mã ngoại tuyến.',
  maMayKeyCai: 'Gõ mã máy RVT-… rồi chạy menu AIchatREVIT ▸ Gửi lại key cài đặt.',
});

/** Đọc các ô Tổng quan (nhớ tạm 5 phút; sửa trang Tổng quan thì khiSuaO xóa bộ nhớ tạm). */
function docTongQuan_() {
  const boNho = CacheService.getScriptCache();
  const daNho = boNho.get('tongQuan');
  if (daNho) {
    return JSON.parse(daNho);
  }
  const ketQua = { banToiThieu: '', banMoiNhat: '', nguonLatest: '', maMayNgoaiTuyen: '', maMayKeyCai: '' };
  const trang = layBangTinh_().getSheetByName(CAU_HINH.trang.tongQuan);
  if (trang && trang.getLastRow() > 0) {
    const giaTri = trang.getRange(1, 1, trang.getLastRow(), 2).getValues();
    Object.keys(NHAN_TONG_QUAN).forEach(function (khoa) {
      for (let i = 0; i < giaTri.length; i++) {
        if (String(giaTri[i][0]).trim() === NHAN_TONG_QUAN[khoa]) {
          ketQua[khoa] = chuoiTuO_(giaTri[i][1]);
          return;
        }
      }
    });
  }
  boNho.put('tongQuan', JSON.stringify(ketQua), CAU_HINH.nhoTongQuanGiay);
  return ketQua;
}

/** Ghi ô giá trị (cột B) cạnh một nhãn của trang Tổng quan. */
function ghiOTongQuan_(khoa, giaTri) {
  const trang = layBangTinh_().getSheetByName(CAU_HINH.trang.tongQuan);
  if (!trang || trang.getLastRow() === 0) {
    return;
  }
  const nhan = trang.getRange(1, 1, trang.getLastRow(), 1).getValues();
  for (let i = 0; i < nhan.length; i++) {
    if (String(nhan[i][0]).trim() === NHAN_TONG_QUAN[khoa]) {
      trang.getRange(i + 1, 2).setNumberFormat('@').setValue(giaTri === '' ? '' : chongCongThuc(String(giaTri)));
      CacheService.getScriptCache().remove('tongQuan');
      return;
    }
  }
}

/**
 * Xóa HẲN DÒNG của hai ô cũ "Tên liên hệ" và "Zalo / số điện thoại" ở trang Tổng quan (chủ dự án chốt 15/12/2026: không để
 * dòng trống). Mã chỉ tìm theo nhãn, không có chỗ nào đọc theo số dòng cố định, nên các dòng dưới dịch lên không hại. Chỉ
 * động tới dòng có cột A KHỚP NGUYÊN VĂN nhãn cũ (không cắt khoảng trắng, phân biệt hoa thường: đúng từng ký tự); mỗi
 * nhãn chỉ dòng đầu tiên khớp. Xóa từ dòng DƯỚI lên để số dòng của dòng còn lại không lệch. Dòng có công thức vẫn xóa (so theo giá trị cột A mà getValues trả). Không thấy thì không làm gì;
 * chạy lại không hại. Không đụng trang nào khác. Trả danh sách dòng báo cho kiemTraMayChu (nhãn + số dòng TRƯỚC khi xóa).
 */
function xoaOTongQuanDaGo_(trang) {
  const viec = [];
  const soDong = trang.getLastRow();
  if (soDong < 1) {
    return viec;
  }
  const cotA = trang.getRange(1, 1, soDong, 1).getValues();
  const canXoa = [];
  NHAN_TONG_QUAN_DA_GO.forEach(function (nhan) {
    for (let i = 0; i < cotA.length; i++) {
      if (typeof cotA[i][0] === 'string' && cotA[i][0] === nhan) {
        // Chủ dự án chốt 15/12/2026: dòng có công thức VẪN xóa (khớp theo giá trị hiển thị của cột A); chỉ ghi chú vào dòng báo.
        const soCot = Math.max(trang.getLastColumn(), 3);
        const coCongThuc = trang.getRange(i + 1, 1, 1, soCot).getFormulas()[0].some(function (f) { return f !== ''; });
        canXoa.push({ nhan: nhan, dong: i + 1, coCongThuc: coCongThuc });
        return;
      }
    }
  });
  canXoa.slice().sort(function (x, y) { return y.dong - x.dong; }).forEach(function (m) {
    trang.deleteRow(m.dong);
  });
  canXoa.forEach(function (m) {
    viec.push('Trang Tổng quan: đã xóa hẳn dòng ô cũ "' + m.nhan + '" (dòng ' + m.dong + ' trước khi xóa, ' + (m.coCongThuc ? 'dòng có công thức, ' : '') + 'liên hệ không còn đi qua Sheet)');
  });
  return viec;
}

// ---------- Dựng Sheet ----------

/** Lấy trang theo tên, chưa có thì tạo. */
function layHoacTaoTrang_(bangTinh, ten) {
  const trang = bangTinh.getSheetByName(ten);
  return trang ? trang : bangTinh.insertSheet(ten);
}

/** Bảo đảm dòng 1 của trang có đủ các tiêu đề (theo thứ tự); thiếu thì thêm vào cuối. Trả danh sách tiêu đề đã thêm. */
function damBaoTieuDe_(trang, cacTieuDe) {
  const soCot = trang.getLastColumn();
  const hienCo = soCot > 0 ? trang.getRange(1, 1, 1, soCot).getValues()[0].map(function (h) { return String(h).trim(); }) : [];
  const conTrong = hienCo.every(function (h) { return h === ''; });
  const daThem = [];
  let cotKe = conTrong ? 1 : soCot + 1;
  cacTieuDe.forEach(function (tieuDe) {
    if (!conTrong && hienCo.indexOf(tieuDe) >= 0) {
      return;
    }
    if (cotKe > trang.getMaxColumns()) {
      trang.insertColumnsAfter(trang.getMaxColumns(), cotKe - trang.getMaxColumns());
    }
    trang.getRange(1, cotKe).setValue(tieuDe);
    daThem.push(tieuDe);
    cotKe++;
  });
  const soCotMoi = trang.getLastColumn();
  trang.getRange(1, 1, 1, soCotMoi).setFontWeight('bold').setBackground('#f3f3f3');
  trang.setFrozenRows(1);
  return daThem;
}

/** Danh sách chọn cho một cột (dòng 2 tới cuối). */
function datDanhSachChon_(trang, soCot, cacGiaTri, choGoKhac) {
  const soDong = Math.max(trang.getMaxRows() - 1, 1);
  const quyTac = SpreadsheetApp.newDataValidation().requireValueInList(cacGiaTri, true)
    .setAllowInvalid(choGoKhac === true).build();
  trang.getRange(2, soCot, soDong, 1).setDataValidation(quyTac);
}

/**
 * Dựng hoặc sửa cấu trúc Sheet: bảy trang (bốn trang mức 1, Tính năng, Skill và Gán skill của phần D), tiêu đề, danh sách chọn, định dạng chữ, tô màu, công thức Còn lại, nhãn
 * Tổng quan. Dữ liệu đã có được giữ nguyên. Chạy lại bao nhiêu lần cũng được. Trả danh sách việc đã làm.
 */
function dungSheet() {
  const bangTinh = layBangTinh_();
  const viec = [];
  if (bangTinh.getName() !== CAU_HINH.tenBangTinh) {
    bangTinh.rename(CAU_HINH.tenBangTinh);
    viec.push('Đổi tên Sheet thành "' + CAU_HINH.tenBangTinh + '"');
  }
  bangTinh.setSpreadsheetTimeZone(CAU_HINH.muiGio);

  // Trang Thiết bị.
  const thietBi = layHoacTaoTrang_(bangTinh, CAU_HINH.trang.thietBi);
  const themCot = damBaoTieuDe_(thietBi, CAU_HINH.cotThietBi.map(function (d) { return d.tieuDe; }));
  if (themCot.length > 0) {
    viec.push('Trang Thiết bị: thêm cột ' + themCot.join(', '));
  }
  const bang = docTrangThietBi_();
  const soDongDuLieu = Math.max(thietBi.getMaxRows() - 1, 1);
  CAU_HINH.cotThietBi.forEach(function (dinhNghia) {
    const c = bang.cot[dinhNghia.khoa];
    if (c !== undefined && dinhNghia.ai !== 'congThuc' && dinhNghia.khoa !== 'trangThai') {
      thietBi.getRange(2, c + 1, soDongDuLieu, 1).setNumberFormat('@');
    }
  });
  datDanhSachChon_(thietBi, bang.cot.trangThai + 1, [CAU_HINH.chuTrangThai.choDuyet, CAU_HINH.chuTrangThai.active,
    CAU_HINH.chuTrangThai.disabled], false);
  datDanhSachChon_(thietBi, bang.cot.kieuThongBao + 1, [CAU_HINH.chuKieuThongBao.khongBao,
    CAU_HINH.chuKieuThongBao.chiBao, CAU_HINH.chuKieuThongBao.baoTaiVe], false);
  datDanhSachChon_(thietBi, bang.cot.thoiHan + 1,
    CAU_HINH.mocThoiHan.map(function (m) { return m.chu; }).concat([CAU_HINH.chuVinhVien]), false);

  // Trang Phiên bản (cần trước danh sách chọn Cập nhật lên bản).
  const phienBan = layHoacTaoTrang_(bangTinh, CAU_HINH.trang.phienBan);
  damBaoTieuDe_(phienBan, ['Phiên bản', 'Ghi chú']);
  phienBan.getRange(2, 1, Math.max(phienBan.getMaxRows() - 1, 1), 1).setNumberFormat('@');
  const quyTacBan = SpreadsheetApp.newDataValidation()
    .requireValueInRange(phienBan.getRange('A2:A'), true).setAllowInvalid(true).build();
  thietBi.getRange(2, bang.cot.capNhatLenBan + 1, soDongDuLieu, 1).setDataValidation(quyTacBan);

  // Công thức Còn lại cho mọi dòng đã có máy.
  for (let i = 0; i < bang.hang.length; i++) {
    if (chuoiTuO_(bang.hang[i][bang.cot.maMay]) !== '') {
      datCongThucConLai_(bang, i + 2);
    }
  }

  // Tô màu có điều kiện (thay toàn bộ quy tắc tô màu của trang Thiết bị).
  const chuLanCuoi = chuCot(bang.cot.lanCuoiDung + 1);
  const chuConLai = chuCot(bang.cot.conLai + 1);
  const vungConLai = thietBi.getRange(2, bang.cot.conLai + 1, soDongDuLieu, 1);
  const vungDong = thietBi.getRange(2, 1, soDongDuLieu, thietBi.getLastColumn());
  thietBi.setConditionalFormatRules([
    SpreadsheetApp.newConditionalFormatRule().whenFormulaSatisfied('=$' + chuConLai + '2="Hết hạn"')
      .setBackground('#e06666').setFontColor('#ffffff').setRanges([vungConLai]).build(),
    SpreadsheetApp.newConditionalFormatRule()
      .whenFormulaSatisfied('=AND(ISNUMBER($' + chuConLai + '2),$' + chuConLai + '2<=' + CAU_HINH.toCamConLaiNgay + ')')
      .setBackground('#f6b26b').setRanges([vungConLai]).build(),
    SpreadsheetApp.newConditionalFormatRule().whenFormulaSatisfied(congThucLauKhongDung(chuLanCuoi, CAU_HINH.toDoSauNgay))
      .setBackground('#f4cccc').setRanges([vungDong]).build(),
    SpreadsheetApp.newConditionalFormatRule().whenFormulaSatisfied(congThucLauKhongDung(chuLanCuoi, CAU_HINH.toVangSauNgay))
      .setBackground('#fff2cc').setRanges([vungDong]).build(),
  ]);

  // Trang Nhật ký.
  const nhatKy = layHoacTaoTrang_(bangTinh, CAU_HINH.trang.nhatKy);
  damBaoTieuDe_(nhatKy, ['Lúc', 'Mã máy', 'Sự kiện', 'Chi tiết']);

  // Trang Tổng quan: nhãn ở cột A, giá trị ở cột B, ghi chú ở cột C.
  const tongQuan = layHoacTaoTrang_(bangTinh, CAU_HINH.trang.tongQuan);
  if (String(tongQuan.getRange(1, 1).getValue()).trim() === '') {
    tongQuan.getRange(1, 1).setValue(CAU_HINH.tenBangTinh).setFontWeight('bold');
  }
  const nhanCo = tongQuan.getRange(1, 1, Math.max(tongQuan.getLastRow(), 1), 1).getValues()
    .map(function (h) { return String(h[0]).trim(); });
  let dongKe = Math.max(tongQuan.getLastRow(), 2) + 1;
  Object.keys(NHAN_TONG_QUAN).forEach(function (khoa) {
    if (nhanCo.indexOf(NHAN_TONG_QUAN[khoa]) >= 0) {
      return;
    }
    tongQuan.getRange(dongKe, 1, 1, 3).setValues([[NHAN_TONG_QUAN[khoa], '', GHI_CHU_TONG_QUAN[khoa]]]);
    tongQuan.getRange(dongKe, 2).setNumberFormat('@');
    viec.push('Trang Tổng quan: thêm ô ' + NHAN_TONG_QUAN[khoa]);
    dongKe++;
  });
  xoaOTongQuanDaGo_(tongQuan).forEach(function (v) { viec.push(v); });

  // Quyền tính năng theo máy (file TinhNang): trang Tính năng và dòng cho máy đã có.
  dungTrangTinhNang_(bangTinh).forEach(function (v) { viec.push(v); });

  // Phần D: trang Skill và Gán skill (file Skill).
  dungTrangSkill_(bangTinh).forEach(function (v) { viec.push(v); });

  // Trang trống mặc định của Sheet mới (Trang tính1 / Sheet1): xóa nếu không có gì.
  bangTinh.getSheets().forEach(function (trang) {
    const ten = trang.getName();
    const cuaMinh = Object.keys(CAU_HINH.trang).some(function (k) { return CAU_HINH.trang[k] === ten; });
    if (!cuaMinh && trang.getLastRow() === 0 && trang.getLastColumn() === 0 && bangTinh.getSheets().length > 1) {
      bangTinh.deleteSheet(trang);
      viec.push('Xóa trang trống "' + ten + '"');
    }
  });

  CacheService.getScriptCache().remove('tongQuan');
  PropertiesService.getScriptProperties().setProperty(CAU_HINH.thuocTinh.idBangTinh, bangTinh.getId());
  viec.push('Cấu trúc Sheet đã đủ');
  return viec;
}

// ===== Từ src/Skill.js =====
/**
 * AIchatREVIT — máy chủ quản lý thiết bị. Tên file trong trình sửa Apps Script: Skill
 *
 * Phần D: skill Admin gán theo máy (spec.md mục 7, giao-thuc.md mục 2.4 và 5.5). Trang "Skill" là thư viện (Tên | Phiên
 * bản | Nội dung SKILL.md | Ghi chú); trang "Gán skill" giao skill cho từng máy (Mã máy | Tên skill | Hành động | Ghi chú).
 * Phong bì trạng thái chỉ mang danh sách skill (tên, sha256, cỡ, ẩn); nội dung đi bằng việc goiSkill, cũng có chữ ký.
 * Skill chỉ là chữ: máy chủ không gửi file nào khác SKILL.md, không gửi link; chữ ký chỉ chứng minh nguồn.
 */

/** Đọc một trang có tiêu đề ở dòng 1: { trang, cot: { khoa: chỉ số cột từ 0 }, hang }. Chưa có trang thì null. */
function docTrangCoTieuDe_(tenTrang, cacCot) {
  const trang = layBangTinh_().getSheetByName(tenTrang);
  if (!trang) {
    return null;
  }
  const giaTri = trang.getDataRange().getValues();
  const tieuDe = giaTri.length > 0 ? giaTri[0] : [];
  const cot = {};
  cacCot.forEach(function (dinhNghia) {
    for (let i = 0; i < tieuDe.length; i++) {
      if (String(tieuDe[i]).trim() === dinhNghia.tieuDe) {
        cot[dinhNghia.khoa] = i;
        return;
      }
    }
  });
  return { trang: trang, cot: cot, hang: giaTri.slice(1) };
}

/** Giá trị ô của một dòng theo khóa cột (cột không có thì chuỗi rỗng). */
function oCuaDong_(bang, dong, khoa) {
  const c = bang.cot[khoa];
  return c === undefined ? '' : dong[c];
}

/** Nhớ tạm một chuỗi JSON (bỏ qua nếu quá cỡ bộ nhớ tạm của Google, 100 KB mỗi khóa). */
function nhoTam_(khoa, doiTuong) {
  try {
    const chuoi = JSON.stringify(doiTuong);
    if (chuoi.length < 90000) {
      CacheService.getScriptCache().put(khoa, chuoi, CAU_HINH.skill.nhoGiay);
    }
  } catch (loi) {
    // Không nhớ được: lần sau đọc lại Sheet.
  }
}

function docNhoTam_(khoa) {
  try {
    const chuoi = CacheService.getScriptCache().get(khoa);
    return chuoi ? JSON.parse(chuoi) : null;
  } catch (loi) {
    return null;
  }
}

/** Xóa bộ nhớ tạm của hai trang skill (khi chủ dự án sửa, khi dựng Sheet). */
function quenSkillDaNho_() {
  const boNho = CacheService.getScriptCache();
  boNho.remove('thuVienSkill');
  boNho.remove('ganSkill');
}

/**
 * Tóm tắt trang Skill: { ten: { sha256, byte, loi } }. Tên sai, tên trùng (dòng dưới bị bỏ) hay nội dung sai thì loi là
 * câu báo. Nhớ tạm CAU_HINH.skill.nhoGiay giây.
 */
function docThuVienSkill_() {
  const daNho = docNhoTam_('thuVienSkill');
  if (daNho) {
    return daNho;
  }
  const ketQua = {};
  const bang = docTrangCoTieuDe_(CAU_HINH.trang.skill, CAU_HINH.cotSkill);
  if (bang && bang.cot.ten !== undefined && bang.cot.noiDung !== undefined) {
    bang.hang.forEach(function (dong) {
      const ten = chuoiTuO_(oCuaDong_(bang, dong, 'ten'));
      if (ten === '' || Object.prototype.hasOwnProperty.call(ketQua, ten) || kiemTenSkill(ten) !== null) {
        return;
      }
      const noiDung = chuanHoaNoiDungSkill(oCuaDong_(bang, dong, 'noiDung'));
      const loi = kiemNoiDungSkill(ten, noiDung);
      ketQua[ten] = loi === null ? { sha256: sha256Hex(noiDung), byte: doDaiUtf8(noiDung), loi: null } :
        { sha256: '', byte: 0, loi: loi };
    });
  }
  nhoTam_('thuVienSkill', ketQua);
  return ketQua;
}

/** Nội dung SKILL.md (đã chuẩn hóa) của một skill trên trang Skill; không có thì null. Đọc thẳng Sheet, không nhớ tạm. */
function docNoiDungSkill_(ten) {
  const bang = docTrangCoTieuDe_(CAU_HINH.trang.skill, CAU_HINH.cotSkill);
  if (!bang || bang.cot.ten === undefined || bang.cot.noiDung === undefined) {
    return null;
  }
  for (let i = 0; i < bang.hang.length; i++) {
    if (chuoiTuO_(oCuaDong_(bang, bang.hang[i], 'ten')) === ten) {
      return chuanHoaNoiDungSkill(oCuaDong_(bang, bang.hang[i], 'noiDung'));
    }
  }
  return null;
}

/** Các dòng trang Gán skill: [{ maMay, tenSkill, hanhDong }] theo thứ tự trên trang. Nhớ tạm như thư viện. */
function docGanSkill_() {
  const daNho = docNhoTam_('ganSkill');
  if (daNho) {
    return daNho;
  }
  const ketQua = [];
  const bang = docTrangCoTieuDe_(CAU_HINH.trang.ganSkill, CAU_HINH.cotGanSkill);
  if (bang && bang.cot.maMay !== undefined && bang.cot.tenSkill !== undefined) {
    bang.hang.forEach(function (dong) {
      const maMay = chuoiTuO_(oCuaDong_(bang, dong, 'maMay'));
      if (maMay !== '') {
        ketQua.push({ maMay: maMay, tenSkill: chuoiTuO_(oCuaDong_(bang, dong, 'tenSkill')),
          hanhDong: chuoiTuO_(oCuaDong_(bang, dong, 'hanhDong')) });
      }
    });
  }
  nhoTam_('ganSkill', ketQua);
  return ketQua;
}

/** Danh sách skill của một máy (trường may.skill). Lỗi khi đọc hai trang skill không làm hỏng trả lời trạng thái: []. */
function danhSachSkillChoMay_(maMay) {
  try {
    return dungDanhSachSkill(ganSkillChoMay(docGanSkill_(), maMay), docThuVienSkill_()).ds;
  } catch (loi) {
    console.error('Không đọc được trang Skill / Gán skill: ' + loi);
    return [];
  }
}

/**
 * Việc goiSkill: gửi nội dung các skill add-in xin (chỉ skill đang gán Thêm cho đúng máy này, máy Active). Không ghi gì
 * lên Sheet. Trả phong bì có ký, "may" là null (không thay trạng thái đã lưu của add-in).
 */
function goiSkill_(yeuCau, bayGio) {
  const tongQuan = docTongQuan_();
  const bang = docTrangThietBi_();
  const cacDong = timCacDongMay_(bang, yeuCau.maMay);
  let phan = { goiSkill: [], conLai: [] };
  if (cacDong.length > 0) {
    const cacTrangThai = cacDong.map(function (i) { return bang.hang[i][bang.cot.trangThai]; });
    const dong = docDongMay_(bang, cacDong[chonDongChinh(cacTrangThai)]);
    const may = dungPhanMay(dong, tongQuan, bayGio, sha256Hex, danhSachSkillChoMay_(yeuCau.maMay));
    if (may.trangThai === 'active' && may.skill) {
      phan = chiaGoiSkill(yeuCau.ten, may.skill, docNoiDungSkill_, sha256Hex);
    }
  }
  return traLoiOk_(yeuCau, bayGio, null, phan);
}

// ---------- Dựng hai trang, sửa ô ----------

/** Dựng hoặc sửa cấu trúc trang Skill và Gán skill (gọi từ dungSheet). Trả danh sách việc đã làm. */
function dungTrangSkill_(bangTinh) {
  const viec = [];
  const skill = layHoacTaoTrang_(bangTinh, CAU_HINH.trang.skill);
  const themSkill = damBaoTieuDe_(skill, CAU_HINH.cotSkill.map(function (d) { return d.tieuDe; }));
  if (themSkill.length > 0) {
    viec.push('Trang Skill: thêm cột ' + themSkill.join(', '));
  }
  const bangSkill = docTrangCoTieuDe_(CAU_HINH.trang.skill, CAU_HINH.cotSkill);
  const soDongSkill = Math.max(skill.getMaxRows() - 1, 1);
  ['ten', 'noiDung', 'ghiChu'].forEach(function (khoa) {
    skill.getRange(2, bangSkill.cot[khoa] + 1, soDongSkill, 1).setNumberFormat('@');
  });

  const gan = layHoacTaoTrang_(bangTinh, CAU_HINH.trang.ganSkill);
  const themGan = damBaoTieuDe_(gan, CAU_HINH.cotGanSkill.map(function (d) { return d.tieuDe; }));
  if (themGan.length > 0) {
    viec.push('Trang Gán skill: thêm cột ' + themGan.join(', '));
  }
  const bangGan = docTrangCoTieuDe_(CAU_HINH.trang.ganSkill, CAU_HINH.cotGanSkill);
  const soDongGan = Math.max(gan.getMaxRows() - 1, 1);
  ['maMay', 'tenSkill', 'ghiChu'].forEach(function (khoa) {
    gan.getRange(2, bangGan.cot[khoa] + 1, soDongGan, 1).setNumberFormat('@');
  });
  datDanhSachChon_(gan, bangGan.cot.hanhDong + 1, [CAU_HINH.chuHanhDongSkill.them, CAU_HINH.chuHanhDongSkill.an,
    CAU_HINH.chuHanhDongSkill.xoa], false);
  // Tên skill chọn từ cột Tên của trang Skill (vẫn cho gõ tay: máy chủ kiểm lại).
  const chuCotTen = chuCot(bangSkill.cot.ten + 1);
  const quyTacTen = SpreadsheetApp.newDataValidation()
    .requireValueInRange(skill.getRange(chuCotTen + '2:' + chuCotTen), true).setAllowInvalid(true).build();
  gan.getRange(2, bangGan.cot.tenSkill + 1, soDongGan, 1).setDataValidation(quyTacTen);
  quenSkillDaNho_();
  return viec;
}

/**
 * Kiểm lại cả trang Skill: ghi ô Ghi chú từng dòng ("OK" hoặc lỗi) và trả { soDung, soLoi }. Gọi khi sửa trang Skill và
 * trong kiemTraMayChu.
 */
function kiemTrangSkill_() {
  const bang = docTrangCoTieuDe_(CAU_HINH.trang.skill, CAU_HINH.cotSkill);
  const ketQua = { soDung: 0, soLoi: 0 };
  if (!bang || bang.cot.ten === undefined || bang.cot.noiDung === undefined || bang.cot.ghiChu === undefined) {
    return ketQua;
  }
  const daCo = {};
  bang.hang.forEach(function (dong, i) {
    const ten = chuoiTuO_(oCuaDong_(bang, dong, 'ten'));
    const noiDung = chuanHoaNoiDungSkill(oCuaDong_(bang, dong, 'noiDung'));
    if (ten === '' && noiDung.trim() === '') {
      return;
    }
    let loi = kiemTenSkill(ten);
    if (loi === null && Object.prototype.hasOwnProperty.call(daCo, ten)) {
      loi = 'Trùng tên với dòng ' + daCo[ten] + ': dòng này bị bỏ';
    }
    if (loi === null) {
      daCo[ten] = i + 2;
      loi = kiemNoiDungSkill(ten, noiDung);
    }
    const chu = loi === null ? 'OK (' + Math.ceil(doDaiUtf8(noiDung) / 1024) + ' KB)' : 'LỖI: ' + loi;
    if (loi === null) {
      ketQua.soDung++;
    } else {
      ketQua.soLoi++;
    }
    if (chuoiTuO_(oCuaDong_(bang, dong, 'ghiChu')) !== chu) {
      bang.trang.getRange(i + 2, bang.cot.ghiChu + 1).setNumberFormat('@').setValue(chongCongThuc(chu));
    }
  });
  return ketQua;
}

/** Kiểm lại trang Gán skill: ghi ô Ghi chú từng dòng (mã máy sai, skill không có, bị bỏ vì quá giới hạn…). */
function kiemTrangGanSkill_() {
  const bang = docTrangCoTieuDe_(CAU_HINH.trang.ganSkill, CAU_HINH.cotGanSkill);
  if (!bang || bang.cot.maMay === undefined || bang.cot.tenSkill === undefined || bang.cot.ghiChu === undefined) {
    return;
  }
  quenSkillDaNho_();
  const thuVien = docThuVienSkill_();
  const cacDong = docGanSkill_();
  const boQuaTheoMay = {};
  bang.hang.forEach(function (dong, i) {
    const maMayChu = chuoiTuO_(oCuaDong_(bang, dong, 'maMay'));
    const ten = chuoiTuO_(oCuaDong_(bang, dong, 'tenSkill'));
    if (maMayChu === '' && ten === '') {
      return;
    }
    const maMay = chuanHoaMaMay(maMayChu);
    let chu = '';
    if (!maMay) {
      chu = 'LỖI: Mã máy phải dạng RVT-XXXX-XXXX-XXXX';
    } else if (kiemTenSkill(ten) !== null) {
      chu = 'LỖI: ' + kiemTenSkill(ten);
    } else if (docHanhDongSkill(oCuaDong_(bang, dong, 'hanhDong')) === null) {
      chu = 'LỖI: Hành động chỉ là Thêm, Ẩn hoặc Xóa';
    } else if (!Object.prototype.hasOwnProperty.call(thuVien, ten)) {
      chu = 'LỖI: Không có skill "' + ten + '" trên trang Skill';
    } else {
      if (!Object.prototype.hasOwnProperty.call(boQuaTheoMay, maMay)) {
        boQuaTheoMay[maMay] = dungDanhSachSkill(ganSkillChoMay(cacDong, maMay), thuVien).boQua;
      }
      const boQua = boQuaTheoMay[maMay].filter(function (b) { return b.ten === ten; })[0];
      chu = boQua ? 'Không gửi: ' + boQua.lyDo : '';
    }
    if (chuoiTuO_(oCuaDong_(bang, dong, 'ghiChu')) !== chu) {
      bang.trang.getRange(i + 2, bang.cot.ghiChu + 1).setNumberFormat('@').setValue(chu === '' ? '' : chongCongThuc(chu));
    }
  });
}

/**
 * khiSuaO cho hai trang skill. Trang Skill: sửa ô Nội dung thì tăng Phiên bản; ghi Nhật ký; kiểm lại cả hai trang.
 * Trang Gán skill: ghi Nhật ký, kiểm lại trang. Máy nhận bản mới ở lần hỏi kế tiếp (tối đa 60 phút, hoặc nút Kiểm tra lại).
 */
function xuLySuaSkill_(e) {
  quenSkillDaNho_();
  const tenTrang = e.range.getSheet().getName();
  const dongDau = e.range.getRow();
  if (dongDau === 1) {
    ghiNhatKy('', 'Sửa tiêu đề cột', tenTrang + ' ' + e.range.getA1Notation() + ': máy chủ tìm cột theo tiêu đề');
    return;
  }
  if (tenTrang === CAU_HINH.trang.skill) {
    const bang = docTrangCoTieuDe_(CAU_HINH.trang.skill, CAU_HINH.cotSkill);
    const cotDau = e.range.getColumn();
    const suaNoiDung = bang.cot.noiDung !== undefined && bang.cot.noiDung + 1 >= cotDau &&
      bang.cot.noiDung + 1 < cotDau + e.range.getNumColumns();
    const toiDa = Math.min(dongDau + e.range.getNumRows() - 1, bang.hang.length + 1);
    for (let soDong = dongDau; soDong <= toiDa; soDong++) {
      const dong = bang.hang[soDong - 2];
      const ten = chuoiTuO_(oCuaDong_(bang, dong, 'ten'));
      if (suaNoiDung && bang.cot.phienBan !== undefined) {
        const cu = Number(chuoiTuO_(oCuaDong_(bang, dong, 'phienBan')));
        const moi = isFinite(cu) && cu >= 1 ? Math.floor(cu) + 1 : 1;
        bang.trang.getRange(soDong, bang.cot.phienBan + 1).setNumberFormat('@').setValue(String(moi));
      }
      if (ten !== '') {
        ghiNhatKy('', suaNoiDung ? 'Sửa nội dung skill' : 'Sửa trang Skill', ten);
      }
    }
    kiemTrangSkill_();
  } else {
    ghiNhatKy('', 'Sửa trang Gán skill', e.range.getA1Notation());
  }
  kiemTrangGanSkill_();
}

// ===== Từ src/ThuVien.js =====
/**
 * AIchatREVIT — máy chủ quản lý thiết bị. Tên file trong trình sửa Apps Script: ThuVien
 *
 * Logic thuần: không gọi dịch vụ Google nào (SpreadsheetApp, Utilities…), chỉ đọc CAU_HINH. Node chạy được để test
 * (server/apps-script/test/). Thời gian truyền vào dạng số mili giây UTC (Date.getTime()).
 */

// ---------- Chuỗi từ máy gửi lên: làm sạch, chống chèn công thức ----------

/** Ký tự điều khiển và ký tự đảo chiều chữ (dùng để giả mạo hiển thị). Có xuống dòng hay không tùy tham số. */
function boKyTuLa_(chuoi, giuXuongDong) {
  let ketQua = '';
  for (const kyTu of chuoi) {
    const ma = kyTu.codePointAt(0);
    if (giuXuongDong && ma === 10) {
      ketQua += '\n';
      continue;
    }
    if (ma < 32 || (ma >= 0x7f && ma <= 0x9f)) {
      continue;
    }
    if ((ma >= 0x202a && ma <= 0x202e) || (ma >= 0x2066 && ma <= 0x2069) || ma === 0x200e || ma === 0x200f ||
        ma === 0xfeff || ma === 0x2028 || ma === 0x2029) {
      continue;
    }
    // Nửa cặp UTF-16 lẻ (JSON cho phép "\ud800"): không phải chữ, bỏ.
    if (ma >= 0xd800 && ma <= 0xdfff) {
      continue;
    }
    ketQua += kyTu;
  }
  return ketQua;
}

/** Cắt theo số ký tự (code point), không cắt đôi một ký tự ngoài BMP. */
function catDoDai_(chuoi, doDaiToiDa) {
  const kyTu = Array.from(chuoi);
  return kyTu.length <= doDaiToiDa ? chuoi : kyTu.slice(0, doDaiToiDa).join('');
}

/**
 * Làm sạch một giá trị máy gửi lên: đổi sang chuỗi, bỏ ký tự điều khiển, cắt khoảng trắng hai đầu, cắt độ dài.
 * Không phải chuỗi / số thì trả chuỗi rỗng. Kết quả CHƯA chống công thức (xem chuoiChoO_).
 */
function lamSachChuoi(giaTri, doDaiToiDa, giuXuongDong) {
  if (typeof giaTri === 'number' && isFinite(giaTri)) {
    giaTri = String(giaTri);
  }
  if (typeof giaTri !== 'string') {
    return '';
  }
  const daCat = boKyTuLa_(giaTri.normalize('NFC'), giuXuongDong === true).trim();
  return catDoDai_(daCat, doDaiToiDa).trim();
}

/** Chuỗi bắt đầu bằng = + - @ thì Sheet có thể hiểu là công thức: thêm dấu nháy đơn để Sheet giữ là chữ thuần. */
function chongCongThuc(chuoi) {
  return /^[=+\-@]/.test(chuoi) ? "'" + chuoi : chuoi;
}

/** Giá trị chữ máy chủ ghi vào ô: làm sạch rồi chống công thức. */
function chuoiChoO_(giaTri, doDaiToiDa) {
  return chongCongThuc(lamSachChuoi(giaTri, doDaiToiDa, false));
}

/** Giá trị đọc từ ô, đổi về chuỗi để so sánh (bỏ dấu nháy đơn chống công thức ở đầu nếu có). */
function chuoiTuO_(giaTri) {
  if (giaTri === null || giaTri === undefined) {
    return '';
  }
  const chuoi = String(giaTri).trim();
  return chuoi.charAt(0) === "'" ? chuoi.substring(1) : chuoi;
}

// ---------- Mã máy, nonce, key ----------

/** Mã máy dạng RVT-XXXX-XXXX-XXXX (hex chữ hoa). Chuẩn hóa: cắt khoảng trắng, chữ hoa. Sai dạng thì null. */
function chuanHoaMaMay(giaTri) {
  if (typeof giaTri !== 'string' || giaTri.length > 40) {
    return null;
  }
  const chuoi = giaTri.trim().toUpperCase();
  return /^RVT-[0-9A-F]{4}-[0-9A-F]{4}-[0-9A-F]{4}$/.test(chuoi) ? chuoi : null;
}

/** Nonce do add-in sinh mỗi lần hỏi: 16–64 ký tự A–Z a–z 0–9 _ -. Sai dạng thì null. */
function kiemNonce(giaTri) {
  return typeof giaTri === 'string' && /^[A-Za-z0-9_-]{16,64}$/.test(giaTri) ? giaTri : null;
}

/** Bảng chữ của key: 32 ký tự, bỏ 0, 1, I, O cho khách khỏi đọc nhầm. */
const BANG_CHU_KEY = '23456789ABCDEFGHJKLMNPQRSTUVWXYZ';

/**
 * Viết key từ các byte HMAC-SHA256 (số -128..127 kiểu Apps Script hay 0..255 đều được): lấy 80 bit đầu (10 byte),
 * cắt thành 16 nhóm 5 bit từ bit cao nhất, mỗi nhóm là một chữ trong BANG_CHU_KEY, rồi viết XXXX-XXXX-XXXX-XXXX.
 */
function vietKeyTuByte(cacByte) {
  let chuoi = '';
  let dem = 0;
  let soBit = 0;
  for (let i = 0; i < 10; i++) {
    dem = (dem << 8) | (cacByte[i] & 0xff);
    soBit += 8;
    while (soBit >= 5) {
      soBit -= 5;
      chuoi += BANG_CHU_KEY.charAt((dem >> soBit) & 31);
    }
    dem &= (1 << soBit) - 1;
  }
  return chuoi.substring(0, 4) + '-' + chuoi.substring(4, 8) + '-' + chuoi.substring(8, 12) + '-' + chuoi.substring(12, 16);
}

/**
 * Chuẩn hóa key khách gõ: chữ hoa, bỏ khoảng trắng, gạch ngang, gạch dưới, dấu chấm. Còn đúng 16 chữ thuộc bảng chữ thì
 * trả dạng XXXX-XXXX-XXXX-XXXX, không thì null.
 */
function chuanHoaKey(giaTri) {
  if (typeof giaTri !== 'string' || giaTri.length > CAU_HINH.doDaiKeyGoToiDa) {
    return null;
  }
  const gon = giaTri.toUpperCase().replace(/[\s\-_.]/g, '');
  if (gon.length !== 16) {
    return null;
  }
  for (const kyTu of gon) {
    if (BANG_CHU_KEY.indexOf(kyTu) < 0) {
      return null;
    }
  }
  return gon.substring(0, 4) + '-' + gon.substring(4, 8) + '-' + gon.substring(8, 12) + '-' + gon.substring(12, 16);
}

/**
 * Chuẩn hóa key cài đặt khách gõ: chữ hoa, bỏ khoảng trắng, gạch ngang, gạch dưới, dấu chấm, dấu phẩy. Còn đúng 18 ký tự:
 * "CD" rồi 16 chữ thuộc bảng chữ của key thì trả dạng CD-XXXX-XXXX-XXXX-XXXX, không thì null.
 */
function chuanHoaKeyCaiDat(giaTri) {
  if (typeof giaTri !== 'string' || giaTri.length > CAU_HINH.doDaiKeyGoToiDa) {
    return null;
  }
  const gon = giaTri.toUpperCase().replace(/[\s\-_.,]/g, '');
  const tienTo = CAU_HINH.tienToKeyCaiDat;
  if (gon.length !== tienTo.length + 16 || gon.substring(0, tienTo.length) !== tienTo) {
    return null;
  }
  const than = chuanHoaKey(gon.substring(tienTo.length));
  return than === null ? null : tienTo + '-' + than;
}

/** So sánh hai chuỗi không dừng sớm (không để lộ key đúng tới chữ thứ mấy qua thời gian trả lời). */
function soSanhDeuThoiGian(a, b) {
  if (typeof a !== 'string' || typeof b !== 'string' || a.length !== b.length) {
    return false;
  }
  let khac = 0;
  for (let i = 0; i < a.length; i++) {
    khac |= a.charCodeAt(i) ^ b.charCodeAt(i);
  }
  return khac === 0;
}

// ---------- Ngày giờ ----------

function hai_(so) {
  return (so < 10 ? '0' : '') + so;
}

/** Mili giây UTC → "dd/MM/yyyy HH:mm" theo giờ Việt Nam (chữ ghi trên Sheet). */
function vietNgayGio(ms) {
  const d = new Date(ms + CAU_HINH.lechMuiGioPhut * 60000);
  return hai_(d.getUTCDate()) + '/' + hai_(d.getUTCMonth() + 1) + '/' + d.getUTCFullYear() + ' ' +
    hai_(d.getUTCHours()) + ':' + hai_(d.getUTCMinutes());
}

/** Mili giây UTC → "yyyy-MM-ddTHH:mm:ssZ" (giờ trong phong bì). */
function vietIsoUtc(ms) {
  const d = new Date(ms);
  return d.getUTCFullYear() + '-' + hai_(d.getUTCMonth() + 1) + '-' + hai_(d.getUTCDate()) + 'T' +
    hai_(d.getUTCHours()) + ':' + hai_(d.getUTCMinutes()) + ':' + hai_(d.getUTCSeconds()) + 'Z';
}

/**
 * Đọc ngày giờ từ ô: Date (ô Sheet tự đổi thành ngày) hoặc chữ "dd/MM/yyyy HH:mm" / "dd/MM/yyyy" theo giờ Việt Nam
 * (cho phép một chữ số ở ngày, tháng, giờ). Trả mili giây UTC hoặc null.
 */
function docNgayGio(giaTri) {
  if (giaTri instanceof Date || Object.prototype.toString.call(giaTri) === '[object Date]') {
    const ms = giaTri.getTime();
    return isFinite(ms) ? ms : null;
  }
  const chuoi = chuoiTuO_(giaTri);
  const khop = /^(\d{1,2})\/(\d{1,2})\/(\d{4})(?:\s+(\d{1,2}):(\d{2}))?/.exec(chuoi);
  if (!khop) {
    return null;
  }
  const ngay = Number(khop[1]);
  const thang = Number(khop[2]);
  const nam = Number(khop[3]);
  const gio = khop[4] === undefined ? 0 : Number(khop[4]);
  const phut = khop[5] === undefined ? 0 : Number(khop[5]);
  if (thang < 1 || thang > 12 || ngay < 1 || ngay > 31 || gio > 23 || phut > 59) {
    return null;
  }
  const ms = Date.UTC(nam, thang - 1, ngay, gio, phut) - CAU_HINH.lechMuiGioPhut * 60000;
  // Loại ngày không có thật (31/02…): Date.UTC tự tràn sang tháng sau.
  return new Date(ms + CAU_HINH.lechMuiGioPhut * 60000).getUTCDate() === ngay ? ms : null;
}

// ---------- Trạng thái, thời hạn ----------

/** Chữ ô Trạng thái → 'active' | 'disabled' | 'choDuyet'. Gõ sai chính tả, để trống cũng là Chờ duyệt. */
function docTrangThaiO(giaTri) {
  const chuoi = chuoiTuO_(giaTri).toLowerCase();
  if (chuoi === CAU_HINH.chuTrangThai.active.toLowerCase()) {
    return 'active';
  }
  if (chuoi === CAU_HINH.chuTrangThai.disabled.toLowerCase()) {
    return 'disabled';
  }
  return 'choDuyet';
}

/**
 * Một mã máy có nhiều dòng: một dòng Disabled là khóa; không thì có dòng Active là Active; còn lại Chờ duyệt.
 * Trả chỉ số (trong danh sách truyền vào) của dòng chính: dòng Disabled đầu tiên, rồi Active đầu tiên, rồi dòng đầu.
 */
function chonDongChinh(cacTrangThaiO) {
  let active = -1;
  for (let i = 0; i < cacTrangThaiO.length; i++) {
    const tt = docTrangThaiO(cacTrangThaiO[i]);
    if (tt === 'disabled') {
      return i;
    }
    if (tt === 'active' && active < 0) {
      active = i;
    }
  }
  return active >= 0 ? active : 0;
}

/**
 * Chữ ô Thời hạn → { loai: 'vinhVien' } | { loai: 'ngay', soNgay } | { loai: 'khongHieu' }.
 * Trống hoặc "Vĩnh viễn" = vĩnh viễn; "N ngày" (N từ 1 tới soNgayThoiHanToiDa) = N ngày.
 */
function docThoiHan(giaTri) {
  const chuoi = chuoiTuO_(giaTri).normalize('NFC');
  if (chuoi === '' || chuoi.toLowerCase() === CAU_HINH.chuVinhVien.toLowerCase()) {
    return { loai: 'vinhVien' };
  }
  const khop = /^(\d{1,4})\s*ngày$/i.exec(chuoi);
  if (khop) {
    const soNgay = Number(khop[1]);
    if (soNgay >= 1 && soNgay <= CAU_HINH.soNgayThoiHanToiDa) {
      return { loai: 'ngay', soNgay: soNgay };
    }
  }
  return { loai: 'khongHieu' };
}

/** Mốc báo trước hạn (ngày còn lại) cho một thời hạn N ngày, giảm dần. */
function mocBaoTruoc(soNgay) {
  const bang = CAU_HINH.baoTruocHan[soNgay];
  const moc = bang ? bang : CAU_HINH.baoTruocHanMacDinh;
  return moc.filter(function (m) { return m < soNgay; }).slice().sort(function (a, b) { return b - a; });
}

/**
 * Tính hạn từ ô Thời hạn và ô Ngày bắt đầu.
 * Trả { vinhVien: true } | { vinhVien: false, soNgay, batDauMs, hetHanMs } | { khongHieu: true } (Thời hạn gõ sai:
 * máy chủ coi như vĩnh viễn, ô Hết hạn ghi lời báo) | { thieuBatDau: true, soNgay } (có Thời hạn, Ngày bắt đầu trống
 * hoặc sai: máy chủ đặt Ngày bắt đầu = lúc này).
 */
function tinhHan(oThoiHan, oNgayBatDau) {
  const thoiHan = docThoiHan(oThoiHan);
  if (thoiHan.loai === 'vinhVien') {
    return { vinhVien: true };
  }
  if (thoiHan.loai === 'khongHieu') {
    return { vinhVien: true, khongHieu: true };
  }
  const batDauMs = docNgayGio(oNgayBatDau);
  if (batDauMs === null) {
    return { vinhVien: false, thieuBatDau: true, soNgay: thoiHan.soNgay };
  }
  return { vinhVien: false, soNgay: thoiHan.soNgay, batDauMs: batDauMs, hetHanMs: batDauMs + thoiHan.soNgay * 86400000 };
}

/** Chữ ghi vào ô Hết hạn cho một kết quả tinhHan. */
function chuHetHan(han) {
  if (han.khongHieu) {
    return '(Thời hạn không hợp lệ: coi như Vĩnh viễn)';
  }
  if (han.vinhVien || han.hetHanMs === undefined) {
    return '';
  }
  return vietNgayGio(han.hetHanMs);
}

// ---------- Phiên bản và thông báo cập nhật ----------

/** "0.1.0", "v0.2", "1.2.3.4", "0.2.0-thu1" → { so: [..], hauTo } hoặc null. */
function docPhienBan(giaTri) {
  const chuoi = chuoiTuO_(giaTri).replace(/^v/i, '');
  const khop = /^(\d{1,6}(?:\.\d{1,6}){0,3})(?:-([0-9A-Za-z.-]{1,20}))?$/.exec(chuoi);
  if (!khop) {
    return null;
  }
  const so = khop[1].split('.').map(Number);
  while (so.length < 4) {
    so.push(0);
  }
  return { so: so, hauTo: khop[2] === undefined ? '' : khop[2] };
}

/** So sánh hai số phiên bản: -1, 0, 1; một trong hai sai dạng thì null. Có hậu tố (bản thử) nhỏ hơn không hậu tố. */
function soSanhPhienBan(a, b) {
  const pa = docPhienBan(a);
  const pb = docPhienBan(b);
  if (!pa || !pb) {
    return null;
  }
  for (let i = 0; i < 4; i++) {
    if (pa.so[i] !== pb.so[i]) {
      return pa.so[i] < pb.so[i] ? -1 : 1;
    }
  }
  if (pa.hauTo === pb.hauTo) {
    return 0;
  }
  if (pa.hauTo === '' || pb.hauTo === '') {
    return pa.hauTo === '' ? 1 : -1;
  }
  return pa.hauTo < pb.hauTo ? -1 : 1;
}

/** Viết gọn số phiên bản để gửi máy: bỏ "v" đầu, cắt khoảng trắng. */
function gonPhienBan(giaTri) {
  return chuoiTuO_(giaTri).replace(/^v/i, '');
}

/** Chữ ô Kiểu thông báo → 'baoTaiVe' | 'chiBao' | 'khongBao'. Trống = Báo + nút Tải về; gõ sai = Chỉ báo (an toàn). */
function docKieuThongBao(giaTri) {
  const chuoi = chuoiTuO_(giaTri).toLowerCase().replace(/\s+/g, ' ');
  if (chuoi === '' || chuoi === CAU_HINH.chuKieuThongBao.baoTaiVe.toLowerCase()) {
    return 'baoTaiVe';
  }
  if (chuoi === CAU_HINH.chuKieuThongBao.khongBao.toLowerCase()) {
    return 'khongBao';
  }
  return 'chiBao';
}

/**
 * Bảng quyết định spec.md mục 4.3. Vào: bản máy đang chạy, ô Cập nhật lên bản, ô Kiểu thông báo, Bản mới nhất,
 * Phiên bản tối thiểu (ba ô sau ở trang Tổng quan). Ra: null (không hiện gì) hoặc
 * { ban, loai: 'banMoi' | 'banChoMay' | 'canCapNhat', nutTaiVe }.
 */
function chonThongBaoPhienBan(vao) {
  const banDangChay = gonPhienBan(vao.banDangChay);
  const capNhatLenBan = gonPhienBan(vao.capNhatLenBan);
  const banMoiNhat = gonPhienBan(vao.banMoiNhat);
  const banToiThieu = gonPhienBan(vao.banToiThieu);
  const kieu = docKieuThongBao(vao.kieuThongBao);

  // Máy dưới Phiên bản tối thiểu: luôn báo, kể cả Không báo; nút Tải về chỉ khi kiểu là Báo + nút Tải về.
  if (banToiThieu !== '' && soSanhPhienBan(banDangChay, banToiThieu) === -1) {
    // So sánh trả null khi một bên sai dạng; null >= 0 là true trong JavaScript nên phải so rõ với 0 và 1.
    const khongThapHon = function (a, b) {
      const kq = soSanhPhienBan(a, b);
      return kq === 0 || kq === 1;
    };
    let banDich = banToiThieu;
    if (capNhatLenBan !== '' && khongThapHon(capNhatLenBan, banToiThieu)) {
      banDich = capNhatLenBan;
    } else if (banMoiNhat !== '' && khongThapHon(banMoiNhat, banToiThieu)) {
      banDich = banMoiNhat;
    }
    return { ban: banDich, loai: 'canCapNhat', nutTaiVe: kieu === 'baoTaiVe' };
  }
  if (kieu === 'khongBao') {
    return null;
  }
  if (capNhatLenBan !== '') {
    if (docPhienBan(capNhatLenBan) === null || soSanhPhienBan(capNhatLenBan, banDangChay) === 0) {
      return null;
    }
    return { ban: capNhatLenBan, loai: 'banChoMay', nutTaiVe: kieu === 'baoTaiVe' };
  }
  if (banMoiNhat !== '' && soSanhPhienBan(banMoiNhat, banDangChay) === 1) {
    return { ban: banMoiNhat, loai: 'banMoi', nutTaiVe: kieu === 'baoTaiVe' };
  }
  return null;
}

// ---------- Yêu cầu từ máy ----------

const CAC_VIEC = Object.freeze(['ping', 'trangThai', 'xinKichHoat', 'nhapKey', 'daGo', 'goiSkill', 'xinCaiDat', 'keyCaiDat']);
const VIEC_CAN_NONCE = Object.freeze(['trangThai', 'xinKichHoat', 'nhapKey', 'goiSkill', 'xinCaiDat', 'keyCaiDat']);

/**
 * Kiểm và làm sạch thân yêu cầu (đã đọc JSON). Trả { yeuCau } hoặc { maLoi, viec?, maMay?, nonce? } (giữ những gì
 * đã đọc được để trả lời lỗi có ký). Trường lạ bị bỏ qua: máy chủ chỉ giữ đúng các trường dưới đây.
 */
function kiemYeuCau(tho) {
  if (tho === null || typeof tho !== 'object' || Array.isArray(tho)) {
    return { maLoi: 'YEU_CAU_HONG' };
  }
  const viec = typeof tho.viec === 'string' ? tho.viec : '';
  // Chỉ nhận số 1 hoặc chuỗi "1" (không nhận [1], true…: String([1]) cũng là "1").
  if (tho.v !== CAU_HINH.dinhDang && tho.v !== String(CAU_HINH.dinhDang)) {
    return { maLoi: 'YEU_CAU_HONG', viec: CAC_VIEC.indexOf(viec) >= 0 ? viec : null };
  }
  if (CAC_VIEC.indexOf(viec) < 0) {
    return { maLoi: 'VIEC_LA' };
  }
  if (viec === 'ping') {
    return { yeuCau: { viec: 'ping' } };
  }
  const nonce = kiemNonce(tho.nonce);
  const maMay = chuanHoaMaMay(tho.maMay);
  if (!maMay) {
    return { maLoi: 'MA_MAY_SAI', viec: viec, nonce: nonce };
  }
  if (VIEC_CAN_NONCE.indexOf(viec) >= 0 && !nonce) {
    return { maLoi: 'NONCE_SAI', viec: viec, maMay: maMay };
  }
  const yeuCau = {
    viec: viec,
    maMay: maMay,
    nonce: nonce,
    tenMay: lamSachChuoi(tho.tenMay, CAU_HINH.doDaiChuoiMay),
    userWindows: lamSachChuoi(tho.userWindows, CAU_HINH.doDaiChuoiMay),
    phienBan: lamSachChuoi(tho.phienBan, CAU_HINH.doDaiPhienBan),
    doiRevit: docDoiRevit_(tho.doiRevit),
    doiRevitDangChay: /^\d{4}$/.test(String(tho.doiRevitDangChay)) ? String(tho.doiRevitDangChay) : '',
    banClaudeCode: lamSachChuoi(tho.banClaudeCode, CAU_HINH.doDaiPhienBan),
  };
  if (viec === 'nhapKey' || viec === 'keyCaiDat') {
    if (typeof tho.key !== 'string' || tho.key.length > CAU_HINH.doDaiKeyGoToiDa) {
      return { maLoi: 'KEY_SAI_DINH_DANG', viec: viec, maMay: maMay, nonce: nonce };
    }
    yeuCau.key = tho.key;
  }
  if (viec === 'xinCaiDat') {
    // Chỉ đúng boolean false mới tắt email; thiếu hay kiểu khác là mặc định (gửi).
    yeuCau.guiEmail = tho.guiEmail !== false;
  }
  if (viec === 'goiSkill') {
    yeuCau.ten = docTenSkillYeuCau_(tho.ten);
  }
  return { yeuCau: yeuCau };
}

/** Danh sách tên skill add-in xin (goiSkill): mảng chuỗi; bỏ tên sai, bỏ trùng, tối đa soSkillMoiMay tên. */
function docTenSkillYeuCau_(giaTri) {
  const ketQua = [];
  if (!Array.isArray(giaTri)) {
    return ketQua;
  }
  for (let i = 0; i < giaTri.length && ketQua.length < CAU_HINH.skill.soSkillMoiMay; i++) {
    if (typeof giaTri[i] === 'string' && kiemTenSkill(giaTri[i]) === null && ketQua.indexOf(giaTri[i]) < 0) {
      ketQua.push(giaTri[i]);
    }
  }
  return ketQua;
}

/** Danh sách đời Revit: mảng (hay chuỗi cách nhau bằng dấu phẩy) các số 4 chữ số; bỏ phần tử sai, bỏ trùng, xếp tăng. */
function docDoiRevit_(giaTri) {
  let mang = [];
  if (Array.isArray(giaTri)) {
    mang = giaTri;
  } else if (typeof giaTri === 'string') {
    mang = giaTri.split(',');
  }
  const ketQua = [];
  for (let i = 0; i < mang.length && ketQua.length < CAU_HINH.soDoiRevitToiDa; i++) {
    const doi = String(mang[i]).trim();
    if (/^\d{4}$/.test(doi) && ketQua.indexOf(doi) < 0) {
      ketQua.push(doi);
    }
  }
  return ketQua.sort();
}

/** "2024, 2026" ↔ ['2024', '2026']. */
function vietDoiRevit(mang) {
  return mang.join(', ');
}

// ---------- Dòng máy: việc phải ghi, nội dung trả máy ----------

/**
 * Việc ghi khi một máy hỏi (trangThai, xinKichHoat, nhapKey). Vào: dòng hiện có (đối tượng khóa → giá trị ô, như
 * docDongMay_ trả), yêu cầu đã làm sạch, lúc này. Ra: { ghi: { khoa: giá trị }, nhatKy: [[sự kiện, chi tiết]] }.
 * Chỉ ghi cột của máy chủ; không đụng cột chủ dự án.
 */
function tinhViecGhiKhiHoi(dong, yeuCau, bayGio) {
  const ghi = {};
  const nhatKy = [];
  const doiGiaTri = function (khoa, moi) {
    if (moi !== '' && chuoiTuO_(dong[khoa]) !== moi) {
      ghi[khoa] = moi;
      return true;
    }
    return false;
  };

  const tenCu = chuoiTuO_(dong.tenMay);
  if (yeuCau.tenMay !== '' && tenCu !== '' && tenCu !== yeuCau.tenMay && tenCu.charAt(0) !== '(') {
    nhatKy.push(['Mã máy có nhiều tên máy', tenCu + ' → ' + yeuCau.tenMay]);
  }
  doiGiaTri('tenMay', yeuCau.tenMay);

  const userCu = chuoiTuO_(dong.userWindows);
  if (yeuCau.userWindows !== '' && userCu !== '' && userCu !== yeuCau.userWindows) {
    nhatKy.push(['User Windows đổi', userCu + ' → ' + yeuCau.userWindows]);
  }
  doiGiaTri('userWindows', yeuCau.userWindows);

  if (yeuCau.doiRevit.length > 0) {
    const cu = docDoiRevit_(chuoiTuO_(dong.doiRevit));
    const moiXuatHien = yeuCau.doiRevit.filter(function (d) { return cu.indexOf(d) < 0; });
    if (cu.length > 0 && moiXuatHien.length > 0) {
      nhatKy.push(['Đời Revit mới trên máy', vietDoiRevit(moiXuatHien)]);
    }
    doiGiaTri('doiRevit', vietDoiRevit(yeuCau.doiRevit));
  }
  doiGiaTri('phienBan', yeuCau.phienBan);
  doiGiaTri('doiRevitGanNhat', yeuCau.doiRevitDangChay);
  doiGiaTri('banClaudeCode', yeuCau.banClaudeCode);

  const lanCuoi = docNgayGio(dong.lanCuoiDung);
  if (Object.keys(ghi).length > 0 || lanCuoi === null || bayGio - lanCuoi >= CAU_HINH.ghiLanCuoiDungPhut * 60000) {
    ghi.lanCuoiDung = vietNgayGio(bayGio);
  }

  if (chuoiTuO_(dong.daGoLuc) !== '') {
    ghi.daGoLuc = '';
    nhatKy.push(['Dùng lại sau khi gỡ', 'Xóa ô Đã gỡ lúc (' + chuoiTuO_(dong.daGoLuc) + ')']);
  }

  Object.assign(ghi, tinhViecGhiTheoO(dong, bayGio));
  return { ghi: ghi, nhatKy: nhatKy };
}

/**
 * Việc ghi chỉ phụ thuộc các ô của dòng (dùng cả khi máy hỏi lẫn khi chủ dự án sửa ô):
 * Active mà chưa có Ngày kích hoạt → ghi; có Thời hạn mà thiếu Ngày bắt đầu → đặt lúc này; ô Hết hạn lệch → ghi lại.
 */
function tinhViecGhiTheoO(dong, bayGio) {
  const ghi = {};
  if (docTrangThaiO(dong.trangThai) === 'active' && chuoiTuO_(dong.ngayKichHoat) === '') {
    ghi.ngayKichHoat = vietNgayGio(bayGio);
  }
  let han = tinhHan(dong.thoiHan, dong.ngayBatDau);
  if (han.thieuBatDau) {
    ghi.ngayBatDau = vietNgayGio(bayGio);
    han = tinhHan(dong.thoiHan, ghi.ngayBatDau);
  }
  const chu = chuHetHan(han);
  if (chuoiTuO_(dong.hetHan) !== chu) {
    ghi.hetHan = chu;
  }
  return ghi;
}

/** Mã của một tin nhắn: 16 ký tự hex đầu của SHA-256 nội dung (hàm băm truyền vào). Add-in hiện mỗi mã một lần. */
function maTinNhan(noiDung, sha256Hex) {
  return sha256Hex(noiDung).substring(0, 16);
}

/** Số phiên bản mới nhất gửi máy để hiện ở lời chào: chặt dạng x.y.z (bỏ chữ v đầu); khác dạng thì null. */
function phienBanMoiNhatChoMay(giaTri) {
  const ban = gonPhienBan(giaTri);
  return /^\d{1,6}\.\d{1,6}\.\d{1,6}$/.test(ban) ? ban : null;
}

/**
 * Phần "may" của nội dung phong bì, tính từ dòng (đã gộp việc ghi) và ô Tổng quan. dong = null: máy chưa có dòng.
 * tongQuan = { banMoiNhat, banToiThieu }. sha256Hex: hàm băm cho mã tin nhắn. dsSkill: danh sách skill Admin của máy
 * (dungDanhSachSkill(...).ds), chỉ gửi khi máy Active; không truyền thì skill là null như bản 1. tinhNang: quyền tính
 * năng của máy (quyenTinhNangChoMay_), cũng chỉ gửi khi máy Active.
 */
function dungPhanMay(dong, tongQuan, bayGio, sha256Hex, dsSkill, tinhNang) {
  if (!dong) {
    return {
      trangThai: 'choDuyet', daXinLuc: null, kichHoatLuc: null, hetHan: null, thoiHanNgay: null, baoTruocNgay: [],
      daHetHan: false, duocDung: false, capNhat: null, tinNhan: null, skill: null,
      phienBanMoiNhat: phienBanMoiNhatChoMay(tongQuan.banMoiNhat), tinhNang: null,
    };
  }
  const trangThai = docTrangThaiO(dong.trangThai);
  const han = tinhHan(dong.thoiHan, dong.ngayBatDau);
  const hetHanMs = han.vinhVien || han.hetHanMs === undefined ? null : han.hetHanMs;
  const daHetHan = hetHanMs !== null && bayGio >= hetHanMs;
  const isoHoacNull = function (giaTri) {
    const ms = docNgayGio(giaTri);
    return ms === null ? null : vietIsoUtc(ms);
  };
  let tinNhan = null;
  let capNhat = null;
  if (trangThai === 'active') {
    const noiDung = lamSachChuoi(dong.thongBao, CAU_HINH.doDaiTinNhan, true);
    if (noiDung !== '') {
      tinNhan = { ma: maTinNhan(noiDung, sha256Hex), noiDung: noiDung };
    }
    capNhat = chonThongBaoPhienBan({
      banDangChay: dong.phienBan,
      capNhatLenBan: dong.capNhatLenBan,
      kieuThongBao: dong.kieuThongBao,
      banMoiNhat: tongQuan.banMoiNhat,
      banToiThieu: tongQuan.banToiThieu,
    });
  }
  return {
    trangThai: trangThai,
    daXinLuc: isoHoacNull(dong.ngayXin),
    kichHoatLuc: isoHoacNull(dong.ngayKichHoat),
    hetHan: hetHanMs === null ? null : vietIsoUtc(hetHanMs),
    thoiHanNgay: hetHanMs === null ? null : han.soNgay,
    baoTruocNgay: hetHanMs === null ? [] : mocBaoTruoc(han.soNgay),
    daHetHan: daHetHan,
    duocDung: trangThai === 'active' && !daHetHan,
    capNhat: capNhat,
    tinNhan: tinNhan,
    // Phần D: danh sách skill Admin (không có nội dung; nội dung lấy bằng việc goiSkill). Chỉ máy Active.
    skill: trangThai === 'active' && Array.isArray(dsSkill) ? dsSkill : null,
    // Giao diện: phiên bản mới nhất cho mọi trạng thái.
    phienBanMoiNhat: phienBanMoiNhatChoMay(tongQuan.banMoiNhat),
    // Quyền tính năng theo máy (giao-thuc.md mục 5.6). Chỉ máy Active.
    tinhNang: trangThai === 'active' && tinhNang ? tinhNang : null,
  };
}

/**
 * Quyền tính năng của một máy. cacDong: các dòng cùng mã máy trên trang Tính năng, mỗi dòng { khoa: giá trị ô } (cột
 * không có trên trang thì thiếu khoá). Chỉ ô tick thật (true) là được cấp; nhiều dòng thì một dòng chưa tick là không
 * cấp; không có dòng hay không có cột thì theo macDinh.
 */
function tinhQuyenTinhNang(cacDong) {
  const ketQua = {};
  CAU_HINH.tinhNang.forEach(function (tinhNang) {
    const cacO = cacDong.filter(function (d) { return d[tinhNang.khoa] !== undefined; });
    ketQua[tinhNang.khoa] = cacO.length === 0 ? tinhNang.macDinh === true
      : cacO.every(function (d) { return d[tinhNang.khoa] === true; });
  });
  return ketQua;
}

/** Nội dung phong bì (trước khi mã hóa và ký). may = null khi lỗi xảy ra trước lúc đọc được dòng máy. */
function dungNoiDung(viec, maMay, nonce, bayGio, ketQua, maLoi, may, them) {
  const noiDung = {
    v: CAU_HINH.dinhDang,
    loai: viec,
    ketQua: ketQua,
    maLoi: maLoi,
    maMay: maMay,
    nonce: nonce,
    lucMayChu: vietIsoUtc(bayGio),
    may: may,
  };
  if (them) {
    Object.assign(noiDung, them);
  }
  return noiDung;
}

/** Hạn của mã ngoại tuyến: sớm hơn giữa Hết hạn của máy và lúc này + maNgoaiTuyenToiDaNgay. */
function hanMaNgoaiTuyen(hetHanMs, bayGio) {
  const toiDa = bayGio + CAU_HINH.maNgoaiTuyenToiDaNgay * 86400000;
  return hetHanMs === null || hetHanMs > toiDa ? toiDa : hetHanMs;
}

// ---------- Giới hạn số lần (đếm bằng bộ nhớ tạm CacheService, không dùng Script Properties) ----------

/**
 * Đếm theo cửa sổ cố định. boNho: { get(khoa) → chuỗi|null, put(khoa, chuỗi, giây) }. Còn trong giới hạn thì tăng
 * đếm và trả true; đã đủ thì trả false (không tăng). Gọi trong lúc giữ khóa LockService để hai lượt không đếm lệch.
 */
function demTrongCuaSo(boNho, ten, toiDa, giay, bayGio) {
  const cuaSo = Math.floor(bayGio / (giay * 1000));
  const khoa = 'dem:' + ten + ':' + cuaSo;
  const daDem = Number(boNho.get(khoa)) || 0;
  if (daDem >= toiDa) {
    return false;
  }
  boNho.put(khoa, String(daDem + 1), giay + 60);
  return true;
}

/** Trả true và ghi dấu nếu khóa chưa có trong bộ nhớ tạm (dùng để chống làm trùng trong một khoảng thời gian). */
function lanDauTrongKhoang(boNho, khoa, giay) {
  if (boNho.get(khoa) !== null && boNho.get(khoa) !== undefined) {
    return false;
  }
  boNho.put(khoa, '1', giay);
  return true;
}

// ---------- Sheet: tên cột, công thức ----------

/** Số cột (1 = A) → chữ cột. */
function chuCot(soCot) {
  let chu = '';
  let so = soCot;
  while (so > 0) {
    const du = (so - 1) % 26;
    chu = String.fromCharCode(65 + du) + chu;
    so = Math.floor((so - 1) / 26);
  }
  return chu;
}

/** Biểu thức Sheets đổi chữ "dd/MM/yyyy HH:mm" ở một ô thành ngày giờ (không phụ thuộc ngôn ngữ của Sheet). */
function bieuThucNgayGio_(o) {
  return '(DATE(VALUE(MID(' + o + ',7,4)),VALUE(MID(' + o + ',4,2)),VALUE(LEFT(' + o + ',2)))' +
    '+TIME(VALUE(MID(' + o + ',12,2)),VALUE(MID(' + o + ',15,2)),0))';
}

/** Công thức ô Còn lại (ngày) của một dòng: trống, "Hết hạn", số ngày làm tròn lên, hoặc "?" khi ô Hết hạn không đọc được. */
function congThucConLai(chuCotHetHan, soDong) {
  const o = chuCotHetHan + soDong;
  const ngay = bieuThucNgayGio_(o);
  return '=IF(' + o + '="","",IFERROR(IF(' + ngay + '-NOW()<=0,"Hết hạn",ROUNDUP(' + ngay + '-NOW(),0)),"?"))';
}

/** Công thức tô màu theo Lần cuối dùng (cột tuyệt đối, dòng tương đối từ dòng 2). */
function congThucLauKhongDung(chuCotLanCuoi, soNgay) {
  const o = '$' + chuCotLanCuoi + '2';
  return '=AND(LEN(' + o + ')>=16,IFERROR(NOW()-' + bieuThucNgayGio_(o) + '>' + soNgay + ',FALSE))';
}

// ---------- Skill Admin (phần D): kiểm tên, nội dung, danh sách cho từng máy ----------

/** Tên thiết bị của Windows: không được làm tên thư mục skill (khớp SkillNames của add-in). */
const TEN_THIET_BI_WINDOWS = Object.freeze(['con', 'prn', 'aux', 'nul', 'com0', 'com1', 'com2', 'com3', 'com4', 'com5',
  'com6', 'com7', 'com8', 'com9', 'lpt0', 'lpt1', 'lpt2', 'lpt3', 'lpt4', 'lpt5', 'lpt6', 'lpt7', 'lpt8', 'lpt9', 'conin',
  'conout', 'clock']);

/**
 * Kiểm tên skill như add-in (SkillNames.Check): chữ thường a–z, số, gạch nối giữa các phần, dài 1–doDaiTenSkill, không
 * phải tên thiết bị của Windows. Trả câu báo lỗi (ghi vào ô Ghi chú) hoặc null nếu hợp lệ.
 */
function kiemTenSkill(ten) {
  if (typeof ten !== 'string' || ten === '') {
    return 'Thiếu tên skill';
  }
  if (ten.length > CAU_HINH.skill.doDaiTenSkill) {
    return 'Tên dài quá ' + CAU_HINH.skill.doDaiTenSkill + ' ký tự';
  }
  if (!/^[a-z0-9-]+$/.test(ten)) {
    return 'Tên chỉ được có chữ thường không dấu, số và gạch nối (vd nha-pho)';
  }
  if (ten.charAt(0) === '-' || ten.charAt(ten.length - 1) === '-' || ten.indexOf('--') >= 0) {
    return 'Gạch nối chỉ nằm giữa hai phần chữ (vd nha-pho)';
  }
  if (TEN_THIET_BI_WINDOWS.indexOf(ten) >= 0) {
    return 'Tên này Windows dành riêng, chọn tên khác';
  }
  return null;
}

/** Số byte UTF-8 của một chuỗi (nửa cặp UTF-16 lẻ tính 3 byte như ký tự thay thế). */
function doDaiUtf8(chuoi) {
  let soByte = 0;
  for (let i = 0; i < chuoi.length; i++) {
    const ma = chuoi.charCodeAt(i);
    if (ma < 0x80) {
      soByte += 1;
    } else if (ma < 0x800) {
      soByte += 2;
    } else if (ma >= 0xd800 && ma <= 0xdbff && i + 1 < chuoi.length && chuoi.charCodeAt(i + 1) >= 0xdc00 &&
        chuoi.charCodeAt(i + 1) <= 0xdfff) {
      soByte += 4;
      i++;
    } else {
      soByte += 3;
    }
  }
  return soByte;
}

/** Chữ ô Nội dung SKILL.md → nội dung gửi máy: xuống dòng kiểu Windows / Mac cũ đổi thành "\n". Không đổi gì khác. */
function chuanHoaNoiDungSkill(giaTri) {
  if (giaTri === null || giaTri === undefined) {
    return '';
  }
  return String(giaTri).replace(/\r\n?/g, '\n');
}

/**
 * Kiểm nội dung SKILL.md (đã chuẩn hóa) của skill tên `ten`, nhẹ hơn bộ kiểm của add-in nhưng cùng hướng: dài tối đa
 * doDaiSkill; mở đầu bằng phần đầu "---" … "---" có `name:` trùng Tên và `description:` không trống; có phần thân; không
 * có ký tự điều khiển (trừ xuống dòng, tab) hay nửa cặp UTF-16 lẻ. Trả câu báo lỗi hoặc null. Add-in vẫn tự kiểm lại.
 */
function kiemNoiDungSkill(ten, noiDung) {
  if (noiDung.trim() === '') {
    return 'Ô Nội dung SKILL.md trống';
  }
  if (noiDung.length > CAU_HINH.skill.doDaiSkill) {
    return 'Nội dung dài ' + noiDung.length + ' ký tự, quá giới hạn ' + CAU_HINH.skill.doDaiSkill;
  }
  for (let i = 0; i < noiDung.length; i++) {
    const ma = noiDung.charCodeAt(i);
    if ((ma < 32 && ma !== 10 && ma !== 9) || (ma >= 0x7f && ma <= 0x9f)) {
      return 'Nội dung có ký tự điều khiển lạ (dán từ chỗ khác?): xóa rồi gõ lại đoạn đó';
    }
    if (ma >= 0xd800 && ma <= 0xdbff) {
      const sau = i + 1 < noiDung.length ? noiDung.charCodeAt(i + 1) : 0;
      if (sau < 0xdc00 || sau > 0xdfff) {
        return 'Nội dung có ký tự hỏng';
      }
      i++;
    } else if (ma >= 0xdc00 && ma <= 0xdfff) {
      return 'Nội dung có ký tự hỏng';
    }
  }
  const dong = noiDung.split('\n');
  if (dong[0].replace(/\s+$/, '') !== '---') {
    return 'Dòng đầu phải là --- (phần đầu có name và description)';
  }
  let dong2 = -1;
  for (let i = 1; i < dong.length; i++) {
    if (dong[i].replace(/\s+$/, '') === '---') {
      dong2 = i;
      break;
    }
  }
  if (dong2 < 0) {
    return 'Phần đầu chưa đóng bằng dòng ---';
  }
  const docTruong = function (khoa) {
    for (let i = 1; i < dong2; i++) {
      const khop = new RegExp('^' + khoa + '\\s*:(.*)$').exec(dong[i]);
      if (khop) {
        return khop[1].trim().replace(/^(['"])(.*)\1$/, '$2').trim();
      }
    }
    return null;
  };
  if (docTruong('name') !== ten) {
    return 'Dòng name: trong phần đầu phải trùng cột Tên (' + ten + ')';
  }
  const moTa = docTruong('description');
  if (moTa === null || moTa === '') {
    return 'Thiếu dòng description: (skill dùng khi nào)';
  }
  if (moTa.length > CAU_HINH.skill.doDaiMoTa) {
    return 'Dòng description dài ' + moTa.length + ' ký tự, quá giới hạn ' + CAU_HINH.skill.doDaiMoTa + ' của add-in';
  }
  if (dong.slice(dong2 + 1).join('\n').trim() === '') {
    return 'Chưa có phần hướng dẫn sau dòng --- thứ hai';
  }
  return null;
}

/** Chữ ô Hành động → 'them' | 'an' | 'xoa' | null (gõ sai). Ô trống = Thêm. */
function docHanhDongSkill(giaTri) {
  const chuoi = chuoiTuO_(giaTri).normalize('NFC').toLowerCase();
  if (chuoi === '' || chuoi === CAU_HINH.chuHanhDongSkill.them.toLowerCase()) {
    return 'them';
  }
  if (chuoi === CAU_HINH.chuHanhDongSkill.an.toLowerCase()) {
    return 'an';
  }
  if (chuoi === CAU_HINH.chuHanhDongSkill.xoa.toLowerCase()) {
    return 'xoa';
  }
  return null;
}

/**
 * Các dòng trang Gán skill ([{ maMay, tenSkill, hanhDong }] theo thứ tự trên trang) → hành động cho một máy, theo thứ tự
 * lần đầu xuất hiện: [{ ten, hanhDong: 'them' | 'an' }]. Hai dòng trùng máy và skill thì dòng dưới thắng; Xóa và dòng gõ
 * sai (mã máy, tên, hành động) không vào danh sách.
 */
function ganSkillChoMay(cacDongGan, maMay) {
  const thuTu = [];
  const hanhDong = {};
  cacDongGan.forEach(function (dong) {
    if (chuanHoaMaMay(chuoiTuO_(dong.maMay)) !== maMay) {
      return;
    }
    const ten = chuoiTuO_(dong.tenSkill);
    const hd = docHanhDongSkill(dong.hanhDong);
    if (kiemTenSkill(ten) !== null || hd === null) {
      return;
    }
    if (!Object.prototype.hasOwnProperty.call(hanhDong, ten)) {
      thuTu.push(ten);
    }
    hanhDong[ten] = hd;
  });
  return thuTu.filter(function (ten) { return hanhDong[ten] !== 'xoa'; })
    .map(function (ten) { return { ten: ten, hanhDong: hanhDong[ten] }; });
}

/**
 * Danh sách skill gửi một máy (trường may.skill, giao-thuc.md mục 5.5). gan: kết quả ganSkillChoMay. thuVien: { ten:
 * { sha256, byte, loi } } (tóm tắt trang Skill; loi khác null = skill hỏng). Ra { ds: [{ ten, sha256, byte, an }],
 * boQua: [{ ten, lyDo }] }: skill không có trên trang Skill, hỏng, quá soSkillMoiMay hay làm tổng quá tongGoiSkillKB
 * bị bỏ (theo thứ tự gán, skill gán trước được giữ).
 */
function dungDanhSachSkill(gan, thuVien) {
  const ds = [];
  const boQua = [];
  let tong = 0;
  const tongToiDa = CAU_HINH.skill.tongGoiSkillKB * 1024;
  gan.forEach(function (muc) {
    const skill = Object.prototype.hasOwnProperty.call(thuVien, muc.ten) ? thuVien[muc.ten] : null;
    if (!skill) {
      boQua.push({ ten: muc.ten, lyDo: 'Không có trên trang Skill' });
    } else if (skill.loi) {
      boQua.push({ ten: muc.ten, lyDo: 'Skill đang lỗi: ' + skill.loi });
    } else if (ds.length >= CAU_HINH.skill.soSkillMoiMay) {
      boQua.push({ ten: muc.ten, lyDo: 'Quá ' + CAU_HINH.skill.soSkillMoiMay + ' skill cho một máy' });
    } else if (tong + skill.byte > tongToiDa) {
      boQua.push({ ten: muc.ten, lyDo: 'Tổng các skill của máy quá ' + CAU_HINH.skill.tongGoiSkillKB + ' KB' });
    } else {
      tong += skill.byte;
      ds.push({ ten: muc.ten, sha256: skill.sha256, byte: skill.byte, an: muc.hanhDong === 'an' });
    }
  });
  return { ds: ds, boQua: boQua };
}

/**
 * Chia phần trả lời goiSkill: tenXin (tên add-in xin, đã kiểm), ds (danh sách của máy), layNoiDung(ten) → chữ SKILL.md.
 * Chỉ gửi skill có trong ds, không Ẩn, nội dung còn đúng sha256 đã báo (chủ dự án vừa sửa thì bỏ, lần hỏi sau add-in xin
 * lại); dừng khi JSON các skill vượt goiMotLanKB (luôn gửi ít nhất một skill). Ra { goiSkill: [{ ten, sha256, noiDung }],
 * conLai: [tên chưa gửi vì quá cỡ] }.
 */
function chiaGoiSkill(tenXin, ds, layNoiDung, sha256Hex) {
  const goi = [];
  const conLai = [];
  let tong = 0;
  const toiDa = CAU_HINH.skill.goiMotLanKB * 1024;
  tenXin.forEach(function (ten) {
    const muc = ds.filter(function (m) { return m.ten === ten && !m.an; })[0];
    if (!muc) {
      return;
    }
    if (goi.length > 0 && tong >= toiDa) {
      conLai.push(ten);
      return;
    }
    const noiDung = layNoiDung(ten);
    if (typeof noiDung !== 'string' || sha256Hex(noiDung) !== muc.sha256) {
      return;
    }
    const phan = { ten: ten, sha256: muc.sha256, noiDung: noiDung };
    const co = doDaiUtf8(JSON.stringify(phan));
    if (goi.length > 0 && tong + co > toiDa) {
      conLai.push(ten);
      return;
    }
    tong += co;
    goi.push(phan);
  });
  return { goiSkill: goi, conLai: conLai };
}

// ===== Từ src/TinhNang.js =====
/**
 * AIchatREVIT — máy chủ quản lý thiết bị. Tên file trong trình sửa Apps Script: TinhNang
 *
 * Trang "Tính năng": quyền dùng tính năng theo máy, mỗi tính năng một cột ô tick (CAU_HINH.tinhNang). Máy chủ thêm dòng
 * và điền Mã máy, Tên máy; ô tick và Ghi chú do chủ dự án. Cột tìm theo chữ tiêu đề như trang Thiết bị.
 * Ô tick chỉ chèn vào đúng dòng được thêm, không chèn cả cột (cả cột thì mọi dòng trống thành FALSE, trang "đầy").
 */

/** Đọc trang Tính năng: { trang, cot: { khoa: chỉ số cột từ 0 }, hang: các dòng từ dòng 2 }; không có trang thì null. */
function docTrangTinhNang_() {
  const trang = layBangTinh_().getSheetByName(CAU_HINH.trang.tinhNang);
  if (!trang) {
    return null;
  }
  const giaTri = trang.getDataRange().getValues();
  const tieuDe = giaTri.length > 0 ? giaTri[0] : [];
  const cot = {};
  CAU_HINH.cotTinhNang.concat(CAU_HINH.tinhNang).forEach(function (dinhNghia) {
    for (let i = 0; i < tieuDe.length; i++) {
      if (String(tieuDe[i]).trim() === dinhNghia.tieuDe) {
        cot[dinhNghia.khoa] = i;
        return;
      }
    }
  });
  return { trang: trang, cot: cot, hang: giaTri.slice(1) };
}

/** Chỉ số (trong bang.hang) các dòng có mã máy này. */
function cacDongTinhNang_(bang, maMay) {
  const ketQua = [];
  if (bang.cot.maMay === undefined) {
    return ketQua;
  }
  for (let i = 0; i < bang.hang.length; i++) {
    if (chuoiTuO_(bang.hang[i][bang.cot.maMay]).toUpperCase() === maMay) {
      ketQua.push(i);
    }
  }
  return ketQua;
}

/** Quyền tính năng của một máy: { khoa: bool }. */
function quyenTinhNangChoMay_(maMay) {
  const bang = docTrangTinhNang_();
  if (bang === null) {
    return tinhQuyenTinhNang([]);
  }
  return tinhQuyenTinhNang(cacDongTinhNang_(bang, maMay).map(function (i) {
    const dong = {};
    CAU_HINH.tinhNang.forEach(function (tinhNang) {
      if (bang.cot[tinhNang.khoa] !== undefined) {
        dong[tinhNang.khoa] = bang.hang[i][bang.cot[tinhNang.khoa]];
      }
    });
    return dong;
  }));
}

/** Đặt ô tick cho một ô của dòng vừa thêm, luôn ghi giá trị theo mặc định: dấu tick cũ còn sót không được cấp quyền cho máy mới. */
function datOTick_(trang, soDong, soCot, macDinh) {
  const o = trang.getRange(soDong, soCot);
  o.insertCheckboxes();
  o.setValue(macDinh === true);
}

/** Thêm dòng cho một máy chưa có ở trang Tính năng. Máy đã có dòng thì không đụng gì. Trả true khi có thêm. */
function themDongTinhNang_(maMay, tenMay) {
  const ma = chuoiTuO_(maMay).toUpperCase();
  const bang = docTrangTinhNang_();
  if (bang === null || bang.cot.maMay === undefined || ma === '' || cacDongTinhNang_(bang, ma).length > 0) {
    return false;
  }
  // Ngay dưới dòng cuối có Mã máy (không theo getLastRow: cột bị chèn ô tick cả loạt vẫn không đẩy dòng mới xuống đáy).
  let cuoi = bang.hang.length;
  while (cuoi > 0 && chuoiTuO_(bang.hang[cuoi - 1][bang.cot.maMay]) === '') {
    cuoi--;
  }
  const soDong = cuoi + 2;
  if (soDong > bang.trang.getMaxRows()) {
    bang.trang.insertRowsAfter(bang.trang.getMaxRows(), 50);
  }
  const oMa = bang.trang.getRange(soDong, bang.cot.maMay + 1);
  oMa.setNumberFormat('@').setValue(chongCongThuc(ma));
  if (bang.cot.tenMay !== undefined) {
    const ten = chuoiTuO_(tenMay);
    bang.trang.getRange(soDong, bang.cot.tenMay + 1).setNumberFormat('@').setValue(ten === '' ? '' : chongCongThuc(ten));
  }
  CAU_HINH.tinhNang.forEach(function (tinhNang) {
    if (bang.cot[tinhNang.khoa] !== undefined) {
      datOTick_(bang.trang, soDong, bang.cot[tinhNang.khoa] + 1, tinhNang.macDinh);
    }
  });
  return true;
}

/** Máy chủ vừa ghi tên máy mới vào trang Thiết bị: chép sang các dòng của máy đó ở trang Tính năng. */
function capNhatTenMayTinhNang_(maMay, tenMay) {
  const bang = docTrangTinhNang_();
  if (bang === null || bang.cot.tenMay === undefined || tenMay === '') {
    return;
  }
  cacDongTinhNang_(bang, maMay).forEach(function (i) {
    bang.trang.getRange(i + 2, bang.cot.tenMay + 1).setNumberFormat('@').setValue(chongCongThuc(String(tenMay)));
  });
}

/**
 * Dựng hoặc sửa trang Tính năng và thêm dòng cho máy đã có ở trang Thiết bị. Dòng đã có không bị sửa ô tick, Ghi chú.
 * Cột tính năng mới thêm thì đặt ô tick cho các dòng máy còn trống. Trả danh sách việc đã làm.
 */
function dungTrangTinhNang_(bangTinh) {
  const viec = [];
  const trang = layHoacTaoTrang_(bangTinh, CAU_HINH.trang.tinhNang);
  const tieuDe = ['Mã máy', 'Tên máy']
    .concat(CAU_HINH.tinhNang.map(function (t) { return t.tieuDe; })).concat(['Ghi chú']);
  const themCot = damBaoTieuDe_(trang, tieuDe);
  if (themCot.length > 0) {
    viec.push('Trang Tính năng: thêm cột ' + themCot.join(', '));
  }
  let bang = docTrangTinhNang_();
  const soDongDuLieu = Math.max(trang.getMaxRows() - 1, 1);
  CAU_HINH.cotTinhNang.forEach(function (dinhNghia) {
    const c = bang.cot[dinhNghia.khoa];
    if (c !== undefined) {
      trang.getRange(2, c + 1, soDongDuLieu, 1).setNumberFormat('@');
    }
  });
  CAU_HINH.tinhNang.forEach(function (tinhNang) {
    const c = bang.cot[tinhNang.khoa];
    if (c === undefined || themCot.indexOf(tinhNang.tieuDe) < 0 || bang.cot.maMay === undefined) {
      return;
    }
    for (let i = 0; i < bang.hang.length; i++) {
      if (chuoiTuO_(bang.hang[i][bang.cot.maMay]) !== '' && bang.hang[i][c] === '') {
        datOTick_(trang, i + 2, c + 1, tinhNang.macDinh);
      }
    }
  });
  const thietBi = docTrangThietBi_();
  let soThem = 0;
  for (let i = 0; i < thietBi.hang.length; i++) {
    if (themDongTinhNang_(thietBi.hang[i][thietBi.cot.maMay],
      thietBi.cot.tenMay === undefined ? '' : thietBi.hang[i][thietBi.cot.tenMay])) {
      soThem++;
    }
  }
  if (soThem > 0) {
    viec.push('Trang Tính năng: thêm ' + soThem + ' dòng cho máy đã có (chưa tick thì máy không được dùng)');
  }
  return viec;
}

/** Sửa trang Tính năng: ghi Nhật ký khi đụng cột tính năng hay Mã máy (Ghi chú, tiêu đề dòng 1 thì không). */
function xuLySuaTinhNang_(e) {
  const bang = docTrangTinhNang_();
  const dongDau = e.range.getRow();
  if (bang === null || dongDau === 1) {
    return;
  }
  const cotDau = e.range.getColumn();
  const soCot = e.range.getNumColumns();
  const trongVung = function (khoa) {
    const c = bang.cot[khoa];
    return c !== undefined && c + 1 >= cotDau && c + 1 < cotDau + soCot;
  };
  const biSua = CAU_HINH.tinhNang.filter(function (t) { return trongVung(t.khoa); });
  if (biSua.length === 0 && !trongVung('maMay')) {
    return;
  }
  if (e.range.getNumRows() === 1 && soCot === 1 && biSua.length === 1) {
    const hang = bang.hang[dongDau - 2];
    const maMay = hang && bang.cot.maMay !== undefined ? chuoiTuO_(hang[bang.cot.maMay]) : '';
    const bat = hang && hang[bang.cot[biSua[0].khoa]] === true;
    ghiNhatKy(maMay, 'Đổi quyền tính năng', biSua[0].tieuDe + ': ' + (bat ? 'bật' : 'tắt'));
    return;
  }
  ghiNhatKy('', 'Đổi quyền tính năng', 'Sửa nhiều ô hoặc Mã máy: ' + e.range.getA1Notation());
}

// ===== Từ src/WebApp.js =====
/**
 * AIchatREVIT — máy chủ quản lý thiết bị. Tên file trong trình sửa Apps Script: WebApp
 *
 * Ứng dụng web: doPost nhận thân JSON (trangThai, xinKichHoat, nhapKey, daGo, goiSkill, xinCaiDat, keyCaiDat, ping); doGet cho ?action=ping
 * và ?viec=daGo. Mọi trả lời có nội dung là phong bì có chữ ký (giao-thuc.md). Ai có link cũng gọi được: chỉ xinKichHoat,
 * xinCaiDat, nhapKey và keyCaiDat (hai việc sau: key đúng) thêm dòng; xinKichHoat và xinCaiDat bị giới hạn; daGo chỉ ghi
 * chú vào dòng đã có; key sai không lộ gì. Key cài đặt không bao giờ đổi Trạng thái.
 */

function doGet(e) {
  const thamSo = e && e.parameter ? e.parameter : {};
  const viec = thamSo.action || thamSo.viec || '';
  if (viec === 'ping') {
    return traJson_(ping_());
  }
  if (viec === 'daGo') {
    return traJson_(xuLyAnToan_({ v: CAU_HINH.dinhDang, viec: 'daGo', maMay: thamSo.maMay, phienBan: thamSo.phienBan }));
  }
  return traJson_(xuLyAnToan_({ v: CAU_HINH.dinhDang, viec: 'phaiDungPost' }));
}

function doPost(e) {
  const than = e && e.postData && typeof e.postData.contents === 'string' ? e.postData.contents : '';
  if (than.length > CAU_HINH.doDaiThanYeuCau) {
    return traJson_(traLoiLoi_({}, 'QUA_DAI', Date.now()));
  }
  let tho;
  try {
    tho = JSON.parse(than);
  } catch (loi) {
    return traJson_(traLoiLoi_({}, 'YEU_CAU_HONG', Date.now()));
  }
  return traJson_(xuLyAnToan_(tho));
}

function traJson_(doiTuong) {
  return ContentService.createTextOutput(JSON.stringify(doiTuong)).setMimeType(ContentService.MimeType.JSON);
}

/** Kiểm yêu cầu, làm việc, bắt mọi lỗi (không để lỗi lọt ra thành trang HTML của Google). */
function xuLyAnToan_(tho) {
  const bayGio = Date.now();
  let kiem = {};
  try {
    kiem = kiemYeuCau(tho);
    if (kiem.maLoi) {
      return traLoiLoi_(kiem, kiem.maLoi, bayGio);
    }
    if (kiem.yeuCau.viec === 'ping') {
      return ping_();
    }
    return xuLyViec_(kiem.yeuCau, bayGio);
  } catch (loi) {
    console.error('Lỗi máy chủ: ' + (loi && loi.stack ? loi.stack : loi));
    const maLoi = loi && loi.maLoi ? loi.maLoi : 'LOI_MAY_CHU';
    return traLoiLoi_(kiem.yeuCau ? kiem.yeuCau : kiem, maLoi, bayGio);
  }
}

function xuLyViec_(yeuCau, bayGio) {
  if (yeuCau.viec === 'trangThai') {
    return hoiTrangThai_(yeuCau, bayGio);
  }
  if (yeuCau.viec === 'xinKichHoat') {
    return xinKichHoat_(yeuCau, bayGio);
  }
  if (yeuCau.viec === 'nhapKey') {
    return nhapKey_(yeuCau, bayGio);
  }
  if (yeuCau.viec === 'xinCaiDat') {
    return xinCaiDat_(yeuCau, bayGio);
  }
  if (yeuCau.viec === 'keyCaiDat') {
    return keyCaiDat_(yeuCau, bayGio);
  }
  if (yeuCau.viec === 'goiSkill') {
    return goiSkill_(yeuCau, bayGio);
  }
  return daGo_(yeuCau, bayGio);
}

// ---------- Trả lời ----------

/** Ký nội dung thành phong bì; không ký được (thiếu hay hỏng khóa riêng) thì trả lỗi không ký. */
function dongHoacLoi_(noiDung) {
  const khoaRieng = docKhoaRieng_();
  if (khoaRieng === null) {
    return { v: CAU_HINH.dinhDang, loi: { maLoi: 'CHUA_CAU_HINH', lucMayChu: noiDung.lucMayChu } };
  }
  try {
    return dongPhongBi(noiDung, khoaRieng);
  } catch (loi) {
    console.error('Không ký được: ' + loi);
    return { v: CAU_HINH.dinhDang, loi: { maLoi: 'KHOA_RIENG_HONG', lucMayChu: noiDung.lucMayChu } };
  }
}

/** Trả lời lỗi: phong bì có ký (ketQua "loi"); "ngữ cảnh" là những gì đọc được của yêu cầu (viec, maMay, nonce). */
function traLoiLoi_(nguCanh, maLoi, bayGio, may) {
  const viec = nguCanh && CAC_VIEC.indexOf(nguCanh.viec) >= 0 ? nguCanh.viec : null;
  return dongHoacLoi_(dungNoiDung(viec, nguCanh && nguCanh.maMay ? nguCanh.maMay : null,
    nguCanh && nguCanh.nonce ? nguCanh.nonce : null, bayGio, 'loi', maLoi, may === undefined ? null : may));
}

function traLoiOk_(yeuCau, bayGio, may, them) {
  return dongHoacLoi_(dungNoiDung(yeuCau.viec, yeuCau.maMay, yeuCau.nonce, bayGio, 'ok', null, may, them));
}

/** ?action=ping: máy chủ đã đủ cấu hình chưa. Không ký, không có dữ liệu máy nào. */
function ping_() {
  const thieu = [];
  const khoaRieng = docKhoaRieng_();
  if (khoaRieng === null) {
    thieu.push(CAU_HINH.thuocTinh.khoaRieng);
  } else {
    try {
      kyChuoiAscii('ping', khoaRieng);
    } catch (loi) {
      thieu.push(CAU_HINH.thuocTinh.khoaRieng + ' (không ký được)');
    }
  }
  if (docBiMatKey_() === null) {
    thieu.push(CAU_HINH.thuocTinh.biMatKey);
  }
  try {
    docTrangThietBi_();
  } catch (loi) {
    thieu.push('Sheet (chạy kiemTraMayChu)');
  }
  return { v: CAU_HINH.dinhDang, ready: thieu.length === 0, lucMayChu: vietIsoUtc(Date.now()),
    banMayChu: CAU_HINH.banMayChu, thieu: thieu };
}

// ---------- Dòng máy ----------

/**
 * Tính việc ghi và phần "may" cho dòng chính của một máy: { chiSo, ghi, nhatKy, may, dong (đã gộp việc ghi) }.
 * Thêm vào việc ghi: đánh dấu đã gửi tin nhắn.
 */
function tinhChoMay_(bang, cacDong, yeuCau, bayGio, tongQuan) {
  const cacTrangThai = cacDong.map(function (i) { return bang.hang[i][bang.cot.trangThai]; });
  const chiSo = cacDong[chonDongChinh(cacTrangThai)];
  const dong = docDongMay_(bang, chiSo);
  const viec = tinhViecGhiKhiHoi(dong, yeuCau, bayGio);
  const dongMoi = Object.assign({}, dong, viec.ghi);
  // Phần D: danh sách skill Admin chỉ đọc khi máy Active (máy khác không nhận skill).
  const dsSkill = docTrangThaiO(dongMoi.trangThai) === 'active' ? danhSachSkillChoMay_(yeuCau.maMay) : undefined;
  // Quyền tính năng: trang Tính năng chỉ đọc khi máy Active (máy khác gửi null).
  const tinhNang = docTrangThaiO(dongMoi.trangThai) === 'active' ? quyenTinhNangChoMay_(yeuCau.maMay) : undefined;
  const may = dungPhanMay(dongMoi, tongQuan, bayGio, sha256Hex, dsSkill, tinhNang);
  if (may.tinNhan && chuoiTuO_(dongMoi.thongBaoDaGuiLuc) === '') {
    viec.ghi.thongBaoDaGuiLuc = vietNgayGio(bayGio);
    dongMoi.thongBaoDaGuiLuc = viec.ghi.thongBaoDaGuiLuc;
    viec.nhatKy.push(['Đã gửi tin nhắn', may.tinNhan.noiDung.substring(0, 100)]);
  }
  return { chiSo: chiSo, ghi: viec.ghi, nhatKy: viec.nhatKy, may: may, dong: dongMoi, soDong: cacDong.length };
}

/** Ghi các ô và Nhật ký đã tính; ghi các sự kiện lặp tối đa 6 giờ một lần. */
function apDung_(bang, yeuCau, kq) {
  if (Object.keys(kq.ghi).length > 0) {
    ghiCacO_(bang, kq.chiSo, kq.ghi);
  }
  if (kq.ghi.tenMay !== undefined) {
    capNhatTenMayTinhNang_(yeuCau.maMay, kq.ghi.tenMay);
  }
  kq.nhatKy.forEach(function (dong) {
    ghiNhatKy(yeuCau.maMay, dong[0], dong[1]);
  });
  ghiSuKienLap_(yeuCau.maMay, kq);
}

function ghiSuKienLap_(maMay, kq) {
  if (kq.soDong > 1) {
    ghiNhatKyMotLan(maMay, 'Mã máy có nhiều dòng', kq.soDong + ' dòng; một dòng Disabled là khóa', '');
  }
  if (kq.may.daHetHan) {
    ghiNhatKyMotLan(maMay, 'Hết thời hạn', 'Hết hạn ' + chuoiTuO_(kq.dong.hetHan), kq.may.hetHan);
  }
  if (kq.may.capNhat) {
    ghiNhatKyMotLan(maMay, 'Báo phiên bản', kq.may.capNhat.loai + ' ' + kq.may.capNhat.ban, kq.may.capNhat.ban);
  }
}

/** Lấy khóa LockService; không được trong CAU_HINH.choKhoaMs thì trả null. */
function layKhoa_() {
  const khoa = LockService.getScriptLock();
  return khoa.tryLock(CAU_HINH.choKhoaMs) ? khoa : null;
}

/** Lỗi có mã để xuLyAnToan_ trả về. */
function loiCoMa_(maLoi) {
  const loi = new Error(maLoi);
  loi.maLoi = maLoi;
  return loi;
}

// ---------- Các việc ----------

/** Hỏi trạng thái. Máy chưa có dòng: trả Chờ duyệt, không thêm dòng. Khóa bận: vẫn trả lời, bỏ qua việc ghi. */
function hoiTrangThai_(yeuCau, bayGio) {
  const tongQuan = docTongQuan_();
  let bang = docTrangThietBi_();
  let cacDong = timCacDongMay_(bang, yeuCau.maMay);
  if (cacDong.length === 0) {
    return traLoiOk_(yeuCau, bayGio, dungPhanMay(null, tongQuan, bayGio, sha256Hex));
  }
  let kq = tinhChoMay_(bang, cacDong, yeuCau, bayGio, tongQuan);
  if (Object.keys(kq.ghi).length > 0 || kq.nhatKy.length > 0) {
    const khoa = layKhoa_();
    if (khoa) {
      try {
        bang = docTrangThietBi_();
        cacDong = timCacDongMay_(bang, yeuCau.maMay);
        if (cacDong.length > 0) {
          kq = tinhChoMay_(bang, cacDong, yeuCau, bayGio, tongQuan);
          apDung_(bang, yeuCau, kq);
        }
      } finally {
        khoa.releaseLock();
      }
    }
  } else {
    ghiSuKienLap_(yeuCau.maMay, kq);
  }
  return traLoiOk_(yeuCau, bayGio, kq.may);
}

/** Gửi yêu cầu kích hoạt: máy mới thì thêm dòng Chờ duyệt (tối đa 30 máy mới mỗi giờ) và email chủ dự án. */
function xinKichHoat_(yeuCau, bayGio) {
  const khoa = layKhoa_();
  if (!khoa) {
    throw loiCoMa_('BAN');
  }
  try {
    const tongQuan = docTongQuan_();
    const bang = docTrangThietBi_();
    let cacDong = timCacDongMay_(bang, yeuCau.maMay);
    if (cacDong.length === 0) {
      if (!demTrongCuaSo(CacheService.getScriptCache(), 'mayMoi', CAU_HINH.email.mayMoiMoiGio, 3600, bayGio)) {
        ghiNhatKyMotLan('', 'Từ chối máy mới: đủ số máy mới trong giờ', String(CAU_HINH.email.mayMoiMoiGio), 'mayMoi');
        return traLoiLoi_(yeuCau, 'QUA_GIOI_HAN', bayGio, dungPhanMay(null, tongQuan, bayGio, sha256Hex));
      }
      themDongMay_(bang, {
        maMay: yeuCau.maMay,
        tenMay: yeuCau.tenMay,
        userWindows: yeuCau.userWindows,
        ngayXin: vietNgayGio(bayGio),
        trangThai: CAU_HINH.chuTrangThai.choDuyet,
      });
      ghiNhatKy(yeuCau.maMay, 'Máy mới xin kích hoạt', yeuCau.tenMay + ' / ' + yeuCau.userWindows);
      cacDong = timCacDongMay_(bang, yeuCau.maMay);
    }
    const kq = tinhChoMay_(bang, cacDong, yeuCau, bayGio, tongQuan);
    if (kq.may.trangThai === 'choDuyet' && chuoiTuO_(kq.dong.ngayXin) === '') {
      kq.ghi.ngayXin = vietNgayGio(bayGio);
      kq.dong.ngayXin = kq.ghi.ngayXin;
      kq.may.daXinLuc = vietIsoUtc(docNgayGio(kq.ghi.ngayXin));
    }
    apDung_(bang, yeuCau, kq);
    let daGuiEmail = false;
    if (kq.may.trangThai === 'choDuyet') {
      daGuiEmail = guiEmailXinKichHoat_(kq.dong, bayGio);
    }
    return traLoiOk_(yeuCau, bayGio, kq.may, { daGuiEmail: daGuiEmail });
  } finally {
    khoa.releaseLock();
  }
}

/** Nhập key: đúng thì Active ngay (máy chưa có dòng thì thêm); Disabled thắng key; sai thì không lộ gì. */
function nhapKey_(yeuCau, bayGio) {
  const biMat = docBiMatKey_();
  if (biMat === null) {
    return traLoiLoi_(yeuCau, 'CHUA_CAU_HINH', bayGio);
  }
  const key = chuanHoaKey(yeuCau.key);
  if (key === null) {
    return traLoiLoi_(yeuCau, 'KEY_SAI_DINH_DANG', bayGio);
  }
  const khoa = layKhoa_();
  if (!khoa) {
    throw loiCoMa_('BAN');
  }
  try {
    if (!demTrongCuaSo(CacheService.getScriptCache(), 'key:' + yeuCau.maMay, CAU_HINH.nhapKeyToiDaMoiGio, 3600, bayGio)) {
      return traLoiLoi_(yeuCau, 'QUA_GIOI_HAN', bayGio);
    }
    if (!soSanhDeuThoiGian(key, tinhKey(yeuCau.maMay, biMat))) {
      return traLoiLoi_(yeuCau, 'KEY_SAI', bayGio);
    }
    const tongQuan = docTongQuan_();
    const bang = docTrangThietBi_();
    let cacDong = timCacDongMay_(bang, yeuCau.maMay);
    if (cacDong.length === 0) {
      themDongMay_(bang, {
        maMay: yeuCau.maMay,
        tenMay: yeuCau.tenMay === '' ? '(kích hoạt bằng key)' : yeuCau.tenMay,
        userWindows: yeuCau.userWindows,
        ngayXin: vietNgayGio(bayGio),
        trangThai: CAU_HINH.chuTrangThai.active,
        ngayKichHoat: vietNgayGio(bayGio),
      });
      ghiNhatKy(yeuCau.maMay, 'Kích hoạt bằng key', 'Máy chưa xin trước; ' + yeuCau.tenMay + ' / ' + yeuCau.userWindows);
      cacDong = timCacDongMay_(bang, yeuCau.maMay);
    }
    let kq = tinhChoMay_(bang, cacDong, yeuCau, bayGio, tongQuan);
    if (kq.may.trangThai === 'disabled') {
      apDung_(bang, yeuCau, kq);
      return traLoiLoi_(yeuCau, 'MAY_BI_KHOA', bayGio, kq.may);
    }
    if (kq.may.trangThai === 'choDuyet') {
      ghiCacO_(bang, kq.chiSo, { trangThai: CAU_HINH.chuTrangThai.active });
      ghiNhatKy(yeuCau.maMay, 'Kích hoạt bằng key', yeuCau.tenMay);
      kq = tinhChoMay_(bang, cacDong, yeuCau, bayGio, tongQuan);
    }
    apDung_(bang, yeuCau, kq);
    return traLoiOk_(yeuCau, bayGio, kq.may);
  } finally {
    khoa.releaseLock();
  }
}

// ---------- Key lúc cài đặt ----------
// Hai việc của bộ cài. Trả lời luôn có may: null (add-in không đổi trạng thái đã lưu theo phong bì này). Không đụng cột
// Phiên bản add-in, Lần cuối dùng, Đã gỡ lúc, tin nhắn của dòng đã có: bộ cài chưa phải là add-in đang chạy.

/** Đọc trang Thiết bị cho hai việc này. Sheet chưa có cột mới (chưa chạy kiemTraMayChu) thì báo CHUA_DUNG_SHEET. */
function docTrangChoKeyCai_() {
  const bang = docTrangThietBi_();
  if (bang.cot.keyCaiLuc === undefined) {
    throw loiCoMa_('CHUA_DUNG_SHEET');
  }
  return bang;
}

/** Trạng thái chung của một mã máy (một dòng Disabled là khóa) và chỉ số dòng chính; chưa có dòng: null, -1. */
function dongChinhCuaMay_(bang, cacDong) {
  if (cacDong.length === 0) {
    return { chiSo: -1, trangThai: null };
  }
  const chiSo = cacDong[chonDongChinh(cacDong.map(function (i) { return bang.hang[i][bang.cot.trangThai]; }))];
  return { chiSo: chiSo, trangThai: docTrangThaiO(bang.hang[chiSo][bang.cot.trangThai]) };
}

/** Thêm dòng Chờ duyệt cho máy lần đầu gặp ở bộ cài. */
function themDongMayCai_(bang, yeuCau, bayGio, tenMacDinh) {
  themDongMay_(bang, {
    maMay: yeuCau.maMay,
    tenMay: yeuCau.tenMay === '' ? tenMacDinh : yeuCau.tenMay,
    userWindows: yeuCau.userWindows,
    ngayXin: vietNgayGio(bayGio),
    trangThai: CAU_HINH.chuTrangThai.choDuyet,
    doiRevit: vietDoiRevit(yeuCau.doiRevit),
    phienBan: yeuCau.phienBan,
  });
}

/**
 * Bộ cài hỏi "máy này có cần key không" và (guiEmail) xin key. Disabled: MAY_BI_KHOA, không gửi gì. Active hoặc đã từng
 * nhập key cài đúng: không cần key. Còn lại: cần key; máy mới thêm dòng Chờ duyệt (chung giới hạn máy mới mỗi giờ).
 */
function xinCaiDat_(yeuCau, bayGio) {
  const khoa = layKhoa_();
  if (!khoa) {
    throw loiCoMa_('BAN');
  }
  try {
    const bang = docTrangChoKeyCai_();
    const cacDong = timCacDongMay_(bang, yeuCau.maMay);
    const chinh = dongChinhCuaMay_(bang, cacDong);
    if (chinh.trangThai === 'disabled') {
      return traLoiLoi_(yeuCau, 'MAY_BI_KHOA', bayGio);
    }
    const daNhapKey = cacDong.some(function (i) { return chuoiTuO_(bang.hang[i][bang.cot.keyCaiLuc]) !== ''; });
    if (chinh.trangThai === 'active' || daNhapKey) {
      return traLoiOk_(yeuCau, bayGio, null, { caiDat: { canKey: false, email: null } });
    }
    const biMat = docBiMatKey_();
    if (biMat === null) {
      return traLoiLoi_(yeuCau, 'CHUA_CAU_HINH', bayGio);
    }
    if (chinh.trangThai === null) {
      if (!demTrongCuaSo(CacheService.getScriptCache(), 'mayMoi', CAU_HINH.email.mayMoiMoiGio, 3600, bayGio)) {
        ghiNhatKyMotLan('', 'Từ chối máy mới: đủ số máy mới trong giờ', String(CAU_HINH.email.mayMoiMoiGio), 'mayMoi');
        return traLoiLoi_(yeuCau, 'QUA_GIOI_HAN', bayGio);
      }
      themDongMayCai_(bang, yeuCau, bayGio, '');
    } else if (chuoiTuO_(bang.hang[chinh.chiSo][bang.cot.ngayXin]) === '') {
      ghiCacO_(bang, chinh.chiSo, { ngayXin: vietNgayGio(bayGio) });
    }
    let email;
    if (yeuCau.guiEmail) {
      email = guiEmailXinCaiDat_({ maMay: yeuCau.maMay, tenMay: yeuCau.tenMay, userWindows: yeuCau.userWindows,
        doiRevit: vietDoiRevit(yeuCau.doiRevit), phienBan: yeuCau.phienBan }, biMat, bayGio);
    } else {
      email = daTungGuiKeyCai_(yeuCau.maMay) ? 'daGuiTruocDo' : null;
    }
    return traLoiOk_(yeuCau, bayGio, null, { caiDat: { canKey: true, email: email } });
  } finally {
    khoa.releaseLock();
  }
}

/**
 * Kiểm key cài đặt. Đúng: ghi "Nhập key cài lúc" (máy chưa có dòng thì thêm dòng Chờ duyệt). KHÔNG BAO GIỜ đổi Trạng
 * thái. Disabled thắng key; key sai không lộ gì.
 */
function keyCaiDat_(yeuCau, bayGio) {
  const biMat = docBiMatKey_();
  if (biMat === null) {
    return traLoiLoi_(yeuCau, 'CHUA_CAU_HINH', bayGio);
  }
  const key = chuanHoaKeyCaiDat(yeuCau.key);
  if (key === null) {
    return traLoiLoi_(yeuCau, 'KEY_SAI_DINH_DANG', bayGio);
  }
  const khoa = layKhoa_();
  if (!khoa) {
    throw loiCoMa_('BAN');
  }
  try {
    if (!demTrongCuaSo(CacheService.getScriptCache(), 'keyCai:' + yeuCau.maMay, CAU_HINH.keyCaiDatToiDaMoiGio, 3600, bayGio)) {
      // Chỉ ghi cho máy đã có dòng: mã máy bịa không làm đầy Nhật ký được.
      if (timCacDongMay_(docTrangThietBi_(), yeuCau.maMay).length > 0) {
        ghiNhatKyMotLan(yeuCau.maMay, 'Key cài sai nhiều lần', 'Quá ' + CAU_HINH.keyCaiDatToiDaMoiGio + ' lần trong một giờ', '');
      }
      return traLoiLoi_(yeuCau, 'QUA_GIOI_HAN', bayGio);
    }
    if (!soSanhDeuThoiGian(key, tinhKeyCaiDat(yeuCau.maMay, biMat))) {
      return traLoiLoi_(yeuCau, 'KEY_SAI', bayGio);
    }
    const bang = docTrangChoKeyCai_();
    let cacDong = timCacDongMay_(bang, yeuCau.maMay);
    if (cacDong.length === 0) {
      themDongMayCai_(bang, yeuCau, bayGio, '(nhập key lúc cài)');
      cacDong = timCacDongMay_(bang, yeuCau.maMay);
    }
    const chinh = dongChinhCuaMay_(bang, cacDong);
    if (chinh.trangThai === 'disabled') {
      return traLoiLoi_(yeuCau, 'MAY_BI_KHOA', bayGio);
    }
    ghiCacO_(bang, chinh.chiSo, { keyCaiLuc: vietNgayGio(bayGio) });
    ghiNhatKy(yeuCau.maMay, 'Nhập key cài đúng', yeuCau.tenMay);
    return traLoiOk_(yeuCau, bayGio, null);
  } finally {
    khoa.releaseLock();
  }
}

/** Báo đã gỡ cài đặt: chỉ ghi chú vào dòng đã có (không đổi trạng thái, không thêm dòng). Không trả trạng thái máy. */
function daGo_(yeuCau, bayGio) {
  const boNho = CacheService.getScriptCache();
  const khoaChongTrung = 'daGo:' + yeuCau.maMay;
  if (!lanDauTrongKhoang(boNho, khoaChongTrung, CAU_HINH.daGoChongTrungPhut * 60)) {
    return traLoiOk_(yeuCau, bayGio, null);
  }
  if (timCacDongMay_(docTrangThietBi_(), yeuCau.maMay).length === 0) {
    return traLoiOk_(yeuCau, bayGio, null);
  }
  const khoa = layKhoa_();
  if (!khoa) {
    // Chưa ghi được: bỏ dấu chống trùng để lần báo lại (nếu có) không bị bỏ qua.
    boNho.remove(khoaChongTrung);
    throw loiCoMa_('BAN');
  }
  try {
    const bang = docTrangThietBi_();
    const cacDong = timCacDongMay_(bang, yeuCau.maMay);
    if (cacDong.length > 0) {
      const cacTrangThai = cacDong.map(function (i) { return bang.hang[i][bang.cot.trangThai]; });
      const chiSo = cacDong[chonDongChinh(cacTrangThai)];
      const ban = yeuCau.phienBan === '' ? '' : ' (' + yeuCau.phienBan + ')';
      ghiCacO_(bang, chiSo, { daGoLuc: vietNgayGio(bayGio) + ban });
      ghiNhatKy(yeuCau.maMay, 'Đã gỡ cài đặt', yeuCau.phienBan);
    }
  } finally {
    khoa.releaseLock();
  }
  return traLoiOk_(yeuCau, bayGio, null);
}
