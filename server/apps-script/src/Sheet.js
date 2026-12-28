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
