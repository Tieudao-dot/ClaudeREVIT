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
