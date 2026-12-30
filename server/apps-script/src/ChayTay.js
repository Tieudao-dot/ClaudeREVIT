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
