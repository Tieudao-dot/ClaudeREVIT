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
