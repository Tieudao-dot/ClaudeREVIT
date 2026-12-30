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
