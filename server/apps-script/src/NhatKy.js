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
