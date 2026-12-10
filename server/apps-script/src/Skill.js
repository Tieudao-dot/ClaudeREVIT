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
