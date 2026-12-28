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
