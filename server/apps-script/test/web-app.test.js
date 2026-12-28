'use strict';
// Ứng dụng web từ đầu tới cuối: doPost / doGet với bản giả của các dịch vụ Google. Mỗi trả lời được mở như add-in mở
// (kiểm chữ ký bằng khóa công khai thử, kiểm mã máy và nonce).
const test = require('node:test');
const assert = require('node:assert/strict');
const { napMaMayChu, khoaThu, thuocTinhDu, BI_MAT_THU, moPhongBi, keyNhuMayChu, goiPost, goiGet } = require('./nap-ma');

const MA_MAY = 'RVT-78ED-5F4C-DB8A';
const NONCE = 'nonce-thu-0123456789';
const PHUT = 60000;

/** Máy chủ đã chạy kiemTraMayChu (Sheet dựng xong), có khóa thử. */
function mayChuMoi(tuyChon) {
  const may = napMaMayChu(Object.assign({ thuocTinh: thuocTinhDu() }, tuyChon || {}));
  if (!tuyChon || tuyChon.khongDung !== true) {
    may.goi('kiemTraMayChu');
    may.tt.email = [];
  }
  return may;
}

function yeuCau(viec, them) {
  return Object.assign({ v: 1, viec, maMay: MA_MAY, nonce: NONCE, tenMay: 'NGUYENVANA-PC', userWindows: 'anguyen',
    phienBan: '0.1.0', doiRevit: ['2024', '2026'], doiRevitDangChay: '2026', banClaudeCode: '2.1.340' }, them || {});
}

/** Gửi POST, mở phong bì như add-in; kiểm chung: có ký, đúng mã máy, đúng nonce, không còn giữ khóa. */
function hoi(may, than) {
  const { tho, json } = goiPost(may, than);
  assert.equal(tho.getMimeType(), 'JSON');
  assert.equal(may.tt.dangGiuKhoa, 0, 'phải nhả khóa LockService');
  const nd = moPhongBi(json, khoaThu().khoaCongKhai);
  assert.ok(nd, 'trả lời phải là phong bì có chữ ký đúng: ' + JSON.stringify(json));
  if (than && typeof than === 'object' && than.maMay && nd.maMay !== null) {
    assert.equal(nd.maMay, than.maMay.toUpperCase());
  }
  if (than && typeof than === 'object' && than.nonce && nd.nonce !== null) {
    assert.equal(nd.nonce, than.nonce);
  }
  return nd;
}

function trangThietBi(may) {
  const tv = may.tt.bangTinh.getSheetByName('Thiết bị').giaTri();
  const tieuDe = tv[0];
  return tv.slice(1).map((dong) => Object.fromEntries(tieuDe.map((h, i) => [h, dong[i]])));
}

function suKienNhatKy(may) {
  return may.tt.bangTinh.getSheetByName('Nhật ký').giaTri().slice(1).map((d) => d[2]);
}

/** Chủ dự án sửa một ô trang Thiết bị (ghi ô rồi gọi khiSuaO như bộ kích hoạt). */
function suaO(may, soDongMay, tieuDe, giaTri) {
  const trang = may.tt.bangTinh.getSheetByName('Thiết bị');
  const cot = trang.giaTri()[0].indexOf(tieuDe) + 1;
  const vung = trang.getRange(soDongMay + 1, cot);
  const cu = vung.getValue();
  vung.setValue(giaTri);
  may.goi('khiSuaO', { range: vung, value: giaTri, oldValue: cu === '' ? undefined : String(cu) });
}

test('ping: GET ?action=ping và POST viec=ping trả ready khi đủ cấu hình; không ký, không có dữ liệu máy', () => {
  const may = mayChuMoi();
  const get = goiGet(may, { action: 'ping' }).json;
  assert.equal(get.ready, true);
  assert.deepEqual(get.thieu, []);
  assert.equal(get.v, 1);
  assert.match(get.lucMayChu, /^\d{4}-\d\d-\d\dT\d\d:\d\d:\d\dZ$/);
  assert.equal(goiPost(may, { v: 1, viec: 'ping' }).json.ready, true);
  const thieu = napMaMayChu();
  const p = goiGet(thieu, { action: 'ping' }).json;
  assert.equal(p.ready, false);
  assert.deepEqual(p.thieu, ['KHOA_RIENG_RSA', 'BI_MAT_KEY', 'Sheet (chạy kiemTraMayChu)']);
});

test('máy chưa có dòng hỏi trạng thái: Chờ duyệt, không thêm dòng, không ghi gì', () => {
  const may = mayChuMoi();
  const nd = hoi(may, yeuCau('trangThai'));
  assert.equal(nd.ketQua, 'ok');
  assert.equal(nd.loai, 'trangThai');
  assert.equal(nd.may.trangThai, 'choDuyet');
  assert.equal(nd.may.daXinLuc, null);
  assert.equal(nd.may.duocDung, false);
  assert.equal(nd.lucMayChu, '2026-12-09T03:00:00Z');
  assert.equal(trangThietBi(may).length, 0);
  assert.deepEqual(suKienNhatKy(may), []);
});

test('vòng đời: xin → email có key → chủ dự án đổi Active → máy được dùng → Disabled thì khóa', () => {
  const may = mayChuMoi();
  const xin = hoi(may, yeuCau('xinKichHoat'));
  assert.equal(xin.ketQua, 'ok');
  assert.equal(xin.daGuiEmail, true);
  assert.equal(xin.may.trangThai, 'choDuyet');
  assert.equal(xin.may.daXinLuc, '2026-12-09T03:00:00Z');
  const dong = trangThietBi(may);
  assert.equal(dong.length, 1);
  assert.equal(dong[0]['Mã máy'], MA_MAY);
  assert.equal(dong[0]['Trạng thái'], 'Chờ duyệt');
  assert.equal(dong[0]['Ngày xin'], '09/12/2026 10:00');
  assert.equal(dong[0]['Đời Revit'], '2024, 2026');
  assert.equal(dong[0]['Đời Revit gần nhất'], '2026');
  assert.equal(dong[0]['Bản Claude Code'], '2.1.340');
  assert.equal(may.tt.email.length, 1);
  assert.match(may.tt.email[0].body, new RegExp('Key kích hoạt dự phòng \\(chỉ dùng cho add-in còn nút "Nhập key", tới bản 26\\.12\\.10\\): ' + keyNhuMayChu(MA_MAY, BI_MAT_THU)));
  assert.match(may.tt.email[0].body, /NGUYENVANA-PC/);
  assert.deepEqual(suKienNhatKy(may), ['Máy mới xin kích hoạt', 'Đã gửi email xin kích hoạt']);

  suaO(may, 1, 'Trạng thái', 'Active');
  assert.equal(trangThietBi(may)[0]['Ngày kích hoạt'], '09/12/2026 10:00');
  assert.ok(suKienNhatKy(may).includes('Sửa Trạng thái'));
  may.tt.gio += 5 * PHUT;
  const active = hoi(may, yeuCau('trangThai'));
  assert.equal(active.may.trangThai, 'active');
  assert.equal(active.may.duocDung, true);
  assert.equal(active.may.hetHan, null, 'chưa đặt hạn = vĩnh viễn (Đ12)');
  assert.equal(active.may.kichHoatLuc, '2026-12-09T03:00:00Z');

  suaO(may, 1, 'Trạng thái', 'Disabled');
  const khoa = hoi(may, yeuCau('trangThai'));
  assert.equal(khoa.may.trangThai, 'disabled');
  assert.equal(khoa.may.duocDung, false);
  // Xin lại khi Disabled: không gửi email.
  may.tt.gio += 31 * PHUT;
  const xinLai = hoi(may, yeuCau('xinKichHoat'));
  assert.equal(xinLai.daGuiEmail, false);
  assert.equal(xinLai.may.trangThai, 'disabled');
  assert.equal(may.tt.email.length, 1);
});

test('email xin: một máy tối đa một email mỗi 30 phút; tối đa 10 mỗi giờ; tối đa 40 mỗi ngày; 30 máy mới mỗi giờ', () => {
  const may = mayChuMoi();
  hoi(may, yeuCau('xinKichHoat'));
  may.tt.gio += 10 * PHUT;
  assert.equal(hoi(may, yeuCau('xinKichHoat')).daGuiEmail, false, 'chống trùng 30 phút');
  may.tt.gio += 21 * PHUT;
  assert.equal(hoi(may, yeuCau('xinKichHoat')).daGuiEmail, true, 'quá 30 phút thì gửi lại');
  assert.equal(may.tt.email.length, 2);

  const nhieu = mayChuMoi();
  nhieu.tt.gio = Date.parse('2026-12-09T03:00:00Z'); // 10:00 giờ Việt Nam
  let daGui = 0;
  let tuChoi = 0;
  for (let i = 0; i < 35; i++) {
    const ma = 'RVT-0000-0000-' + String(i).padStart(4, '0');
    const nd = hoi(nhieu, yeuCau('xinKichHoat', { maMay: ma, tenMay: 'PC' + i }));
    if (nd.ketQua === 'loi') {
      assert.equal(nd.maLoi, 'QUA_GIOI_HAN');
      assert.equal(nd.may.trangThai, 'choDuyet');
      tuChoi++;
    } else if (nd.daGuiEmail) {
      daGui++;
    }
  }
  assert.equal(daGui, 10, 'tối đa 10 email mỗi giờ');
  assert.equal(tuChoi, 5, 'tối đa 30 máy mới mỗi giờ');
  assert.equal(trangThietBi(nhieu).length, 30);

  // Qua các giờ trong ngày: tổng tối đa 40 email.
  for (let gio = 1; gio <= 6; gio++) {
    nhieu.tt.gio = Date.parse('2026-12-09T03:00:00Z') + gio * 3600000;
    for (let i = 0; i < 12; i++) {
      const ma = 'RVT-0000-' + String(gio).padStart(4, '0') + '-' + String(i).padStart(4, '0');
      if (hoi(nhieu, yeuCau('xinKichHoat', { maMay: ma })).daGuiEmail) {
        daGui++;
      }
    }
  }
  assert.equal(daGui, 40, 'tối đa 40 email mỗi ngày');
  // Hôm sau đếm lại.
  nhieu.tt.gio = Date.parse('2026-12-10T03:00:00Z');
  assert.equal(hoi(nhieu, yeuCau('xinKichHoat', { maMay: 'RVT-0000-1111-0000' })).daGuiEmail, true);
});

test('email xin: còn ít hạn mức gửi mail của Google thì không gửi', () => {
  const may = mayChuMoi({ hanMucMail: 12 });
  may.tt.hanMucMail = 9;
  assert.equal(hoi(may, yeuCau('xinKichHoat')).daGuiEmail, false);
  assert.equal(may.tt.email.length, 0);
});

test('chuỗi máy gửi lên: ghi chữ thuần (chống công thức), cắt độ dài; trường lạ không vào Sheet', () => {
  const may = mayChuMoi();
  hoi(may, yeuCau('xinKichHoat', { tenMay: '=HYPERLINK("http://x","bấm")', userWindows: '+cmd', phienBan: '@0.1',
    banClaudeCode: '-1+1', taiKhoanClaude: 'khach@example.invalid', goiClaude: 'Max' }));
  const trang = may.tt.bangTinh.getSheetByName('Thiết bị');
  const tv = trang.giaTri();
  const dong = tv[1];
  assert.ok(dong.includes('=HYPERLINK("http://x","bấm")'), 'lưu đúng chữ, không thành công thức');
  // Không ô nào thành công thức (trừ cột Còn lại do máy chủ đặt).
  const cotConLai = tv[0].indexOf('Còn lại (ngày)');
  trang.o[1].forEach((o, c) => { if (c !== cotConLai) { assert.equal(o.f, '', 'ô ' + tv[0][c]); } });
  const toanBo = JSON.stringify(tv) + JSON.stringify(may.tt.bangTinh.getSheetByName('Nhật ký').giaTri());
  assert.ok(!toanBo.includes('khach@example.invalid'));
  assert.ok(!toanBo.includes('Max'));
  // Ngày giờ ghi dạng chữ (không để Sheet tự đổi thành ngày).
  assert.equal(typeof dong[tv[0].indexOf('Ngày xin')], 'string');

  const dai = mayChuMoi();
  hoi(dai, yeuCau('xinKichHoat', { tenMay: 'X'.repeat(500) }));
  assert.equal(trangThietBi(dai)[0]['Tên máy'].length, 100);
});

test('Lần cuối dùng ghi tối đa 30 phút một lần; đổi user, đổi tên, đời Revit mới thì ghi ngay và ghi Nhật ký', () => {
  const may = mayChuMoi();
  hoi(may, yeuCau('xinKichHoat'));
  suaO(may, 1, 'Trạng thái', 'Active');
  const soNhatKy = suKienNhatKy(may).length;
  may.tt.gio += 10 * PHUT;
  hoi(may, yeuCau('trangThai'));
  assert.equal(trangThietBi(may)[0]['Lần cuối dùng'], '09/12/2026 10:00');
  may.tt.gio += 25 * PHUT;
  hoi(may, yeuCau('trangThai'));
  assert.equal(trangThietBi(may)[0]['Lần cuối dùng'], '09/12/2026 10:35');
  assert.equal(suKienNhatKy(may).length, soNhatKy);
  may.tt.gio += 1 * PHUT;
  hoi(may, yeuCau('trangThai', { userWindows: 'bnguyen', doiRevit: ['2024', '2026', '2027'], doiRevitDangChay: '2027' }));
  const dong = trangThietBi(may)[0];
  assert.equal(dong['User Windows'], 'bnguyen');
  assert.equal(dong['Đời Revit'], '2024, 2026, 2027');
  assert.equal(dong['Đời Revit gần nhất'], '2027');
  assert.equal(dong['Lần cuối dùng'], '09/12/2026 10:36');
  assert.deepEqual(suKienNhatKy(may).slice(soNhatKy), ['User Windows đổi', 'Đời Revit mới trên máy']);
});

test('thời hạn: chọn 30 ngày → Ngày bắt đầu, Hết hạn; máy nhận hạn và mốc báo trước; quá hạn thì không được dùng', () => {
  const may = mayChuMoi();
  hoi(may, yeuCau('xinKichHoat'));
  suaO(may, 1, 'Trạng thái', 'Active');
  suaO(may, 1, 'Thời hạn', '30 ngày');
  let dong = trangThietBi(may)[0];
  assert.equal(dong['Ngày bắt đầu'], '09/12/2026 10:00');
  assert.equal(dong['Hết hạn'], '08/01/2027 10:00');
  const nd = hoi(may, yeuCau('trangThai'));
  assert.equal(nd.may.hetHan, '2027-01-08T03:00:00Z');
  assert.equal(nd.may.thoiHanNgay, 30);
  assert.deepEqual(nd.may.baoTruocNgay, [7, 3, 1]);
  assert.equal(nd.may.duocDung, true);

  may.tt.gio = Date.parse('2027-01-08T03:00:00Z');
  const het = hoi(may, yeuCau('trangThai'));
  assert.equal(het.may.daHetHan, true);
  assert.equal(het.may.duocDung, false);
  assert.equal(het.may.trangThai, 'active', 'ô Trạng thái không đổi');
  assert.equal(suKienNhatKy(may).filter((s) => s === 'Hết thời hạn').length, 1);
  hoi(may, yeuCau('trangThai'));
  assert.equal(suKienNhatKy(may).filter((s) => s === 'Hết thời hạn').length, 1, 'ghi một lần');

  // Gia hạn: chọn lại đúng mốc = tính lại từ hôm nay.
  suaO(may, 1, 'Thời hạn', '30 ngày');
  dong = trangThietBi(may)[0];
  assert.equal(dong['Ngày bắt đầu'], '08/01/2027 10:00');
  assert.equal(hoi(may, yeuCau('trangThai')).may.duocDung, true);

  // Sửa tay Ngày bắt đầu → Hết hạn tính lại; xóa Thời hạn → vĩnh viễn.
  suaO(may, 1, 'Ngày bắt đầu', '01/01/2027 08:00');
  assert.equal(trangThietBi(may)[0]['Hết hạn'], '31/01/2027 08:00');
  suaO(may, 1, 'Thời hạn', '');
  dong = trangThietBi(may)[0];
  assert.equal(dong['Hết hạn'], '');
  assert.equal(hoi(may, yeuCau('trangThai')).may.hetHan, null);
});

test('thời hạn chọn mà bộ kích hoạt sửa ô bị sót: máy chủ tự đặt Ngày bắt đầu ở lần hỏi kế tiếp', () => {
  const may = mayChuMoi();
  hoi(may, yeuCau('xinKichHoat'));
  const trang = may.tt.bangTinh.getSheetByName('Thiết bị');
  const tieuDe = trang.giaTri()[0];
  trang.getRange(2, tieuDe.indexOf('Trạng thái') + 1).setValue('Active');
  trang.getRange(2, tieuDe.indexOf('Thời hạn') + 1).setValue('7 ngày');
  const nd = hoi(may, yeuCau('trangThai'));
  assert.equal(nd.may.hetHan, '2026-12-16T03:00:00Z');
  const dong = trangThietBi(may)[0];
  assert.equal(dong['Ngày bắt đầu'], '09/12/2026 10:00');
  assert.equal(dong['Ngày kích hoạt'], '09/12/2026 10:00');
});

test('tin nhắn: chỉ máy Active nhận; ghi "Thông báo đã gửi lúc" một lần; sửa nội dung = tin mới', () => {
  const may = mayChuMoi();
  hoi(may, yeuCau('xinKichHoat'));
  suaO(may, 1, 'Thông báo', 'Chào cậu');
  assert.equal(hoi(may, yeuCau('trangThai')).may.tinNhan, null, 'Chờ duyệt không nhận');
  suaO(may, 1, 'Trạng thái', 'Active');
  const nd = hoi(may, yeuCau('trangThai'));
  assert.equal(nd.may.tinNhan.noiDung, 'Chào cậu');
  assert.match(nd.may.tinNhan.ma, /^[0-9a-f]{16}$/);
  assert.equal(trangThietBi(may)[0]['Thông báo đã gửi lúc'], '09/12/2026 10:00');
  may.tt.gio += 40 * PHUT;
  const lan2 = hoi(may, yeuCau('trangThai'));
  assert.equal(lan2.may.tinNhan.ma, nd.may.tinNhan.ma, 'vẫn gửi kèm, cùng mã (add-in hiện một lần)');
  assert.equal(trangThietBi(may)[0]['Thông báo đã gửi lúc'], '09/12/2026 10:00');
  assert.equal(suKienNhatKy(may).filter((s) => s === 'Đã gửi tin nhắn').length, 1);
  suaO(may, 1, 'Thông báo', 'Tin mới');
  assert.equal(trangThietBi(may)[0]['Thông báo đã gửi lúc'], '');
  const lan3 = hoi(may, yeuCau('trangThai'));
  assert.notEqual(lan3.may.tinNhan.ma, nd.may.tinNhan.ma);
  assert.equal(trangThietBi(may)[0]['Thông báo đã gửi lúc'], '09/12/2026 10:40');
  suaO(may, 1, 'Thông báo', '');
  assert.equal(hoi(may, yeuCau('trangThai')).may.tinNhan, null);
});

test('báo phiên bản theo ô Tổng quan và cột của máy', () => {
  const may = mayChuMoi();
  hoi(may, yeuCau('xinKichHoat'));
  suaO(may, 1, 'Trạng thái', 'Active');
  const tq = may.tt.bangTinh.getSheetByName('Tổng quan');
  const dongNhan = (nhan) => tq.giaTri().findIndex((d) => d[0] === nhan) + 1;
  tq.getRange(dongNhan('Bản mới nhất'), 2).setValue('0.2.0');
  may.goi('khiSuaO', { range: tq.getRange(dongNhan('Bản mới nhất'), 2), value: '0.2.0' });
  assert.deepEqual(hoi(may, yeuCau('trangThai')).may.capNhat, { ban: '0.2.0', loai: 'banMoi', nutTaiVe: true });
  suaO(may, 1, 'Kiểu thông báo', 'Chỉ báo');
  assert.deepEqual(hoi(may, yeuCau('trangThai')).may.capNhat, { ban: '0.2.0', loai: 'banMoi', nutTaiVe: false });
  tq.getRange(dongNhan('Phiên bản tối thiểu'), 2).setValue('0.1.5');
  may.goi('khiSuaO', { range: tq.getRange(dongNhan('Phiên bản tối thiểu'), 2), value: '0.1.5' });
  assert.deepEqual(hoi(may, yeuCau('trangThai')).may.capNhat, { ban: '0.2.0', loai: 'canCapNhat', nutTaiVe: false });
  assert.equal(hoi(may, yeuCau('trangThai', { phienBan: '0.2.0' })).may.capNhat, null);
  assert.equal(trangThietBi(may)[0]['Phiên bản add-in'], '0.2.0');
});

test('nhập key: sai không lộ gì; đúng thì Active ngay; Disabled thắng key; không gỡ được hạn; giới hạn 10 lần mỗi giờ', () => {
  const may = mayChuMoi();
  const key = keyNhuMayChu(MA_MAY, BI_MAT_THU);
  const sai = hoi(may, yeuCau('nhapKey', { key: 'ABCD-EFGH-JKLM-NPQR' }));
  assert.equal(sai.ketQua, 'loi');
  assert.equal(sai.maLoi, 'KEY_SAI');
  assert.equal(sai.may, null);
  assert.equal(trangThietBi(may).length, 0, 'key sai không thêm dòng');
  assert.equal(hoi(may, yeuCau('nhapKey', { key: 'abc' })).maLoi, 'KEY_SAI_DINH_DANG');

  // Máy chưa xin, nhập key đúng (chữ thường, thiếu gạch): thêm dòng Active.
  const dung = hoi(may, yeuCau('nhapKey', { key: key.toLowerCase().replace(/-/g, ' ') }));
  assert.equal(dung.ketQua, 'ok');
  assert.equal(dung.may.trangThai, 'active');
  assert.equal(dung.may.duocDung, true);
  const dong = trangThietBi(may)[0];
  assert.equal(dong['Trạng thái'], 'Active');
  assert.equal(dong['Ngày kích hoạt'], '09/12/2026 10:00');
  assert.ok(suKienNhatKy(may).includes('Kích hoạt bằng key'));

  // Máy khác: xin trước rồi nhập key.
  const MA2 = 'RVT-1111-2222-3333';
  hoi(may, yeuCau('xinKichHoat', { maMay: MA2 }));
  const kq2 = hoi(may, yeuCau('nhapKey', { maMay: MA2, key: keyNhuMayChu(MA2, BI_MAT_THU) }));
  assert.equal(kq2.may.trangThai, 'active');
  assert.equal(trangThietBi(may)[1]['Trạng thái'], 'Active');
  // Key của máy này không mở được máy khác.
  assert.equal(hoi(may, yeuCau('nhapKey', { maMay: 'RVT-1111-2222-4444', key })).maLoi, 'KEY_SAI');

  // Disabled thắng key.
  suaO(may, 1, 'Trạng thái', 'Disabled');
  const biKhoa = hoi(may, yeuCau('nhapKey', { key }));
  assert.equal(biKhoa.maLoi, 'MAY_BI_KHOA');
  assert.equal(biKhoa.may.trangThai, 'disabled');
  assert.equal(trangThietBi(may)[0]['Trạng thái'], 'Disabled');

  // Hết hạn: nhập lại key đúng không gỡ được hạn.
  suaO(may, 2, 'Thời hạn', '7 ngày');
  may.tt.gio += 8 * 86400000;
  const hetHan = hoi(may, yeuCau('nhapKey', { maMay: MA2, key: keyNhuMayChu(MA2, BI_MAT_THU) }));
  assert.equal(hetHan.ketQua, 'ok');
  assert.equal(hetHan.may.daHetHan, true);
  assert.equal(hetHan.may.duocDung, false);

  // Giới hạn số lần nhập mỗi máy mỗi giờ.
  const MA3 = 'RVT-9999-9999-9999';
  const ketQua = [];
  for (let i = 0; i < 12; i++) {
    ketQua.push(hoi(may, yeuCau('nhapKey', { maMay: MA3, key: 'ABCD-EFGH-JKLM-NPQR' })).maLoi);
  }
  assert.deepEqual(ketQua.slice(0, 10), new Array(10).fill('KEY_SAI'));
  assert.deepEqual(ketQua.slice(10), ['QUA_GIOI_HAN', 'QUA_GIOI_HAN']);
  const dungMa3 = hoi(may, yeuCau('nhapKey', { maMay: MA3, key: keyNhuMayChu(MA3, BI_MAT_THU) }));
  assert.equal(dungMa3.maLoi, 'QUA_GIOI_HAN', 'đủ lượt thì cả key đúng cũng chờ giờ sau');
  may.tt.gio += 3600000;
  assert.equal(hoi(may, yeuCau('nhapKey', { maMay: MA3, key: keyNhuMayChu(MA3, BI_MAT_THU) })).ketQua, 'ok');
});

test('nhập key khi máy chủ chưa có chuỗi bí mật: lỗi CHUA_CAU_HINH có ký', () => {
  const thuocTinh = thuocTinhDu();
  delete thuocTinh.BI_MAT_KEY;
  const may = mayChuMoi({ thuocTinh });
  assert.equal(hoi(may, yeuCau('nhapKey', { key: 'ABCD-EFGH-JKLM-NPQR' })).maLoi, 'CHUA_CAU_HINH');
});

test('báo gỡ cài đặt: chỉ ghi chú vào dòng đã có; POST và GET; không trả trạng thái; máy dùng lại thì xóa ghi chú', () => {
  const may = mayChuMoi();
  const khongCo = hoi(may, { v: 1, viec: 'daGo', maMay: MA_MAY, phienBan: '0.1.0' });
  assert.equal(khongCo.ketQua, 'ok');
  assert.equal(khongCo.may, null);
  assert.equal(trangThietBi(may).length, 0, 'không thêm dòng');
  hoi(may, yeuCau('xinKichHoat'));
  suaO(may, 1, 'Trạng thái', 'Active');
  may.tt.gio += 11 * PHUT;
  const get = goiGet(may, { viec: 'daGo', maMay: MA_MAY.toLowerCase(), phienBan: '0.1.0' }).json;
  const nd = moPhongBi(get, khoaThu().khoaCongKhai);
  assert.equal(nd.ketQua, 'ok');
  assert.equal(nd.may, null);
  let dong = trangThietBi(may)[0];
  assert.equal(dong['Đã gỡ lúc'], '09/12/2026 10:11 (0.1.0)');
  assert.equal(dong['Trạng thái'], 'Active', 'không đổi trạng thái');
  assert.ok(suKienNhatKy(may).includes('Đã gỡ cài đặt'));
  // Gọi dồn dập: ghi tối đa một lần mỗi 10 phút.
  const truoc = suKienNhatKy(may).length;
  for (let i = 0; i < 5; i++) {
    hoi(may, { v: 1, viec: 'daGo', maMay: MA_MAY });
  }
  assert.equal(suKienNhatKy(may).length, truoc);
  may.tt.gio += 1 * PHUT;
  hoi(may, yeuCau('trangThai'));
  dong = trangThietBi(may)[0];
  assert.equal(dong['Đã gỡ lúc'], '');
});

test('một mã máy nhiều dòng: một dòng Disabled là khóa; Nhật ký ghi một lần', () => {
  const may = mayChuMoi();
  hoi(may, yeuCau('xinKichHoat'));
  suaO(may, 1, 'Trạng thái', 'Active');
  const trang = may.tt.bangTinh.getSheetByName('Thiết bị');
  const tieuDe = trang.giaTri()[0];
  const dong = new Array(tieuDe.length).fill('');
  dong[tieuDe.indexOf('Mã máy')] = MA_MAY;
  dong[tieuDe.indexOf('Trạng thái')] = 'Disabled';
  trang.getRange(3, 1, 1, tieuDe.length).setValues([dong]);
  const nd = hoi(may, yeuCau('trangThai'));
  assert.equal(nd.may.trangThai, 'disabled');
  hoi(may, yeuCau('trangThai'));
  assert.equal(suKienNhatKy(may).filter((s) => s === 'Mã máy có nhiều dòng').length, 1);
});

test('xóa dòng: máy về Chờ duyệt ở lần hỏi kế tiếp', () => {
  const may = mayChuMoi();
  hoi(may, yeuCau('xinKichHoat'));
  suaO(may, 1, 'Trạng thái', 'Active');
  may.tt.bangTinh.getSheetByName('Thiết bị').deleteRows(2, 1);
  const nd = hoi(may, yeuCau('trangThai'));
  assert.equal(nd.may.trangThai, 'choDuyet');
  assert.equal(nd.may.daXinLuc, null);
});

test('yêu cầu hỏng: mã lỗi có ký, giữ mã máy / nonce đọc được', () => {
  const may = mayChuMoi();
  const hong = hoi(may, '{không phải json');
  assert.equal(hong.maLoi, 'YEU_CAU_HONG');
  assert.equal(hong.loai, null);
  assert.equal(hong.may, null);
  assert.equal(hoi(may, { v: 1, viec: 'xoaHet' }).maLoi, 'VIEC_LA');
  assert.equal(hoi(may, yeuCau('trangThai', { maMay: 'RVT-ZZZZ' })).maLoi, 'MA_MAY_SAI');
  const thieuNonce = hoi(may, yeuCau('trangThai', { nonce: 'ngan' }));
  assert.equal(thieuNonce.maLoi, 'NONCE_SAI');
  assert.equal(thieuNonce.maMay, MA_MAY);
  assert.equal(thieuNonce.nonce, null);
  assert.equal(hoi(may, JSON.stringify(yeuCau('trangThai', { tenMay: 'x'.repeat(9000) }))).maLoi, 'QUA_DAI');
  assert.equal(hoi(may, { v: 2, viec: 'trangThai' }).maLoi, 'YEU_CAU_HONG');
  // GET khác ping / daGo: không nhận (dữ liệu máy chỉ đi trong thân POST).
  const getLa = moPhongBi(goiGet(may, { viec: 'trangThai', maMay: MA_MAY }).json, khoaThu().khoaCongKhai);
  assert.equal(getLa.maLoi, 'VIEC_LA');
});

test('khóa LockService bận: trangThai vẫn trả lời (bỏ qua ghi); xinKichHoat, nhapKey, daGo trả BAN', () => {
  const may = mayChuMoi();
  hoi(may, yeuCau('xinKichHoat'));
  suaO(may, 1, 'Trạng thái', 'Active');
  may.tt.gio += 31 * PHUT;
  may.tt.khoaBan = true;
  const nd = hoi(may, yeuCau('trangThai'));
  assert.equal(nd.ketQua, 'ok');
  assert.equal(nd.may.trangThai, 'active');
  assert.equal(trangThietBi(may)[0]['Lần cuối dùng'], '09/12/2026 10:00', 'không ghi khi không có khóa');
  assert.equal(hoi(may, yeuCau('xinKichHoat')).maLoi, 'BAN');
  assert.equal(hoi(may, yeuCau('nhapKey', { key: keyNhuMayChu(MA_MAY, BI_MAT_THU) })).maLoi, 'BAN');
  assert.equal(hoi(may, { v: 1, viec: 'daGo', maMay: MA_MAY }).maLoi, 'BAN');
});

test('chưa dựng Sheet: lỗi CHUA_DUNG_SHEET có ký; thiếu khóa riêng: lỗi không ký', () => {
  const chuaDung = mayChuMoi({ khongDung: true });
  assert.equal(hoi(chuaDung, yeuCau('trangThai')).maLoi, 'CHUA_DUNG_SHEET');
  const khongKhoa = napMaMayChu({ thuocTinh: { BI_MAT_KEY: BI_MAT_THU } });
  khongKhoa.goi('dungSheet');
  const ra = goiPost(khongKhoa, yeuCau('trangThai')).json;
  assert.deepEqual(Object.keys(ra), ['v', 'loi']);
  assert.equal(ra.loi.maLoi, 'CHUA_CAU_HINH');
  assert.equal(moPhongBi(ra, khoaThu().khoaCongKhai), null);
  const khoaHong = napMaMayChu({ thuocTinh: { KHOA_RIENG_RSA: '-----BEGIN PRIVATE KEY-----\n' + 'A'.repeat(200) + '\n-----END PRIVATE KEY-----' } });
  khoaHong.goi('dungSheet');
  assert.equal(goiPost(khoaHong, yeuCau('trangThai')).json.loi.maLoi, 'KHOA_RIENG_HONG');
});

test('doPost không đọc ghi Script Properties để đếm (giới hạn 50.000 lần mỗi ngày)', () => {
  const may = mayChuMoi();
  const ghiTruoc = may.tt.soLanGhiThuocTinh;
  const docTruoc = may.tt.soLanDocThuocTinh;
  for (let i = 0; i < 20; i++) {
    hoi(may, yeuCau('xinKichHoat', { maMay: 'RVT-0000-0000-' + String(i).padStart(4, '0') }));
  }
  assert.equal(may.tt.soLanGhiThuocTinh, ghiTruoc, 'không ghi Script Properties');
  // Mỗi lượt chỉ đọc vài thuộc tính cố định (khóa riêng, bí mật), không tăng theo số lượt đếm.
  assert.ok((may.tt.soLanDocThuocTinh - docTruoc) / 20 <= 3);
});

test('mọi trả lời đều là JSON; nội dung không bao giờ chứa link tải', () => {
  const may = mayChuMoi();
  hoi(may, yeuCau('xinKichHoat'));
  suaO(may, 1, 'Trạng thái', 'Active');
  const tq = may.tt.bangTinh.getSheetByName('Tổng quan');
  const dong = tq.giaTri().findIndex((d) => d[0] === 'Bản mới nhất') + 1;
  tq.getRange(dong, 2).setValue('0.2.0');
  may.goi('khiSuaO', { range: tq.getRange(dong, 2), value: '0.2.0' });
  const nd = hoi(may, yeuCau('trangThai'));
  assert.ok(nd.may.capNhat);
  assert.ok(!/https?:/.test(JSON.stringify(nd)));
});
