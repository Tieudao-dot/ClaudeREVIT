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
