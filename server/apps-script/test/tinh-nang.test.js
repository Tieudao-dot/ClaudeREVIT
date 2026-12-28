'use strict';
// Quyền tính năng theo máy (trang "Tính năng", may.tinhNang). Mọi giá trị là giá trị giả.
const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const { napMaMayChu, khoaThu, thuocTinhDu, BI_MAT_THU, moPhongBi, goiPost, keyNhuMayChu } = require('./nap-ma');
const { FILE_GOP } = require('./tao-mot-file');

const MA_MAY = 'RVT-78ED-5F4C-DB8A';
const MA_MAY_2 = 'RVT-0000-1111-2222';
const NONCE = 'nonce-tinh-nang-0123456789';

function mayChuMoi(them) {
  const may = napMaMayChu(Object.assign({ thuocTinh: thuocTinhDu() }, them || {}));
  may.goi('kiemTraMayChu');
  may.tt.email = [];
  return may;
}

function yeuCau(viec, them) {
  return Object.assign({ v: 1, viec, maMay: MA_MAY, nonce: NONCE, tenMay: 'MAY-THU', userWindows: 'thu',
    phienBan: '0.1.0', doiRevit: ['2024'], doiRevitDangChay: '2024' }, them || {});
}

function hoi(may, viec, them) {
  const nd = moPhongBi(goiPost(may, yeuCau(viec, them)).json, khoaThu().khoaCongKhai);
  assert.ok(nd, 'phải là phong bì có chữ ký đúng');
  return nd;
}

const trang = (may, ten) => may.tt.bangTinh.getSheetByName(ten);
const tinhNang = (may) => trang(may, 'Tính năng');

/** Ô (vùng) theo tiêu đề và số dòng trên Sheet. */
function o(may, tenTrang, tieuDe, dong) {
  const t = trang(may, tenTrang);
  const cot = t.giaTri()[0].indexOf(tieuDe) + 1;
  assert.ok(cot > 0, 'không có cột ' + tieuDe);
  return t.getRange(dong, cot);
}

/** Chủ dự án sửa một ô rồi bộ kích hoạt chạy. */
function sua(may, tenTrang, tieuDe, dong, giaTri) {
  const vung = o(may, tenTrang, tieuDe, dong);
  vung.setValue(giaTri);
  may.goi('khiSuaO', { range: vung, value: String(giaTri).toUpperCase() });
}

const nhatKy = (may, suKien) => trang(may, 'Nhật ký').giaTri().filter((d) => d[2] === suKien);

function kichHoat(may) {
  hoi(may, 'xinKichHoat');
  sua(may, 'Thiết bị', 'Trạng thái', 2, 'Active');
}

test('dựng mới: trang Tính năng có bốn cột, không ô tick nào ở dòng trống', () => {
  const may = mayChuMoi();
  assert.deepEqual(tinhNang(may).giaTri(), [['Mã máy', 'Tên máy', 'Thư mục dự án', 'Ghi chú']]);
  assert.equal(tinhNang(may).getLastRow(), 1);
  assert.equal(tinhNang(may).getRange(2, 3).getDataValidation(), null);
  assert.equal(tinhNang(may).getRange(500, 1).getNumberFormat(), '@');
});

test('máy xin kích hoạt: thêm đúng một dòng, ô tick chưa đánh dấu, đúng dòng đó mới có ô tick', () => {
  const may = mayChuMoi();
  hoi(may, 'xinKichHoat');
  hoi(may, 'xinKichHoat');
  assert.deepEqual(tinhNang(may).giaTri().slice(1), [[MA_MAY, 'MAY-THU', false, '']]);
  assert.ok(tinhNang(may).getRange(2, 3).getDataValidation());
  assert.equal(tinhNang(may).getRange(3, 3).getDataValidation(), null);
});

test('máy mới hỏi trạng thái (chưa xin): không thêm dòng, tinhNang null', () => {
  const may = mayChuMoi();
  assert.equal(hoi(may, 'trangThai').may.tinhNang, null);
  assert.equal(tinhNang(may).getLastRow(), 1);
});

test('Active chưa tick: không được cấp; tick thì được; bỏ tick thì thôi; Disabled / Chờ duyệt gửi null', () => {
  const may = mayChuMoi();
  hoi(may, 'xinKichHoat');
  assert.equal(hoi(may, 'trangThai').may.tinhNang, null, 'chờ duyệt');
  sua(may, 'Thiết bị', 'Trạng thái', 2, 'Active');
  assert.deepEqual(hoi(may, 'trangThai').may.tinhNang, { thuMucDuAn: false });
  sua(may, 'Tính năng', 'Thư mục dự án', 2, true);
  assert.deepEqual(hoi(may, 'trangThai').may.tinhNang, { thuMucDuAn: true });
  sua(may, 'Tính năng', 'Thư mục dự án', 2, false);
  assert.deepEqual(hoi(may, 'trangThai').may.tinhNang, { thuMucDuAn: false });
  sua(may, 'Tính năng', 'Thư mục dự án', 2, true);
  sua(may, 'Thiết bị', 'Trạng thái', 2, 'Disabled');
  assert.equal(hoi(may, 'trangThai').may.tinhNang, null);
});

test('chỉ ô tick thật mới được cấp: chữ gõ tay, số đều không', () => {
  const may = mayChuMoi();
  kichHoat(may);
  for (const giaTri of ["'TRUE", "'x", 'có', 1, '']) {
    o(may, 'Tính năng', 'Thư mục dự án', 2).setValue(giaTri);
    assert.deepEqual(hoi(may, 'trangThai').may.tinhNang, { thuMucDuAn: false }, JSON.stringify(giaTri));
  }
});

test('nhiều dòng cùng mã máy: một dòng chưa tick là không cấp; tick hết thì cấp', () => {
  const may = mayChuMoi();
  kichHoat(may);
  sua(may, 'Tính năng', 'Thư mục dự án', 2, true);
  tinhNang(may).getRange(3, 1).setValue(MA_MAY);
  assert.deepEqual(hoi(may, 'trangThai').may.tinhNang, { thuMucDuAn: false });
  o(may, 'Tính năng', 'Thư mục dự án', 3).setValue(true);
  assert.deepEqual(hoi(may, 'trangThai').may.tinhNang, { thuMucDuAn: true });
});

test('không có dòng, không có cột hay không có trang: theo mặc định tắt', () => {
  const may = mayChuMoi();
  kichHoat(may);
  sua(may, 'Tính năng', 'Thư mục dự án', 2, true);
  tinhNang(may).deleteRow(2);
  assert.deepEqual(hoi(may, 'trangThai').may.tinhNang, { thuMucDuAn: false });
  may.tt.bangTinh.deleteSheet(tinhNang(may));
  assert.deepEqual(hoi(may, 'trangThai').may.tinhNang, { thuMucDuAn: false });
});

test('cột tìm theo tiêu đề: chủ dự án chèn cột riêng vẫn đọc và thêm dòng đúng', () => {
  const may = mayChuMoi();
  const t = tinhNang(may);
  t.getRange(1, 1, 1, 5).setValues([['Khách hàng', 'Ghi chú', 'Thư mục dự án', 'Mã máy', 'Tên máy']]);
  kichHoat(may);
  assert.deepEqual(t.giaTri()[1], ['', '', false, MA_MAY, 'MAY-THU']);
  o(may, 'Tính năng', 'Thư mục dự án', 2).setValue(true);
  assert.deepEqual(hoi(may, 'trangThai').may.tinhNang, { thuMucDuAn: true });
});

test('dungSheet trên Sheet đã có máy: thêm dòng cho máy cũ; chạy lại không đổi ô tick, Ghi chú', () => {
  const may = mayChuMoi();
  kichHoat(may);
  hoi(may, 'xinKichHoat', { maMay: MA_MAY_2, tenMay: 'MAY-HAI' });
  // Sheet dựng bằng máy chủ bản cũ: chưa có trang Tính năng.
  may.tt.bangTinh.deleteSheet(tinhNang(may));
  const viec = may.json(may.goi('dungSheet'));
  assert.ok(viec.some((v) => v.startsWith('Trang Tính năng: thêm 2 dòng')), viec.join('\n'));
  assert.deepEqual(tinhNang(may).giaTri().slice(1), [[MA_MAY, 'MAY-THU', false, ''], [MA_MAY_2, 'MAY-HAI', false, '']]);
  o(may, 'Tính năng', 'Thư mục dự án', 2).setValue(true);
  o(may, 'Tính năng', 'Ghi chú', 2).setValue('khách A');
  const truoc = tinhNang(may).giaTri();
  may.goi('dungSheet');
  may.goi('kiemTraMayChu');
  assert.deepEqual(tinhNang(may).giaTri(), truoc);
});

test('cột bị chèn ô tick cả loạt: máy mới vẫn vào ngay dưới máy cuối', () => {
  const may = mayChuMoi();
  tinhNang(may).getRange(2, 3, 200, 1).insertCheckboxes();
  hoi(may, 'xinKichHoat');
  assert.equal(tinhNang(may).giaTri()[1][0], MA_MAY);
});

test('nhập key và mã ngoại tuyến cũng thêm dòng; mã ngoại tuyến mang tinhNang', () => {
  const may = mayChuMoi();
  const nd = hoi(may, 'nhapKey', { key: keyNhuMayChu(MA_MAY, BI_MAT_THU) });
  assert.deepEqual(nd.may.tinhNang, { thuMucDuAn: false });
  assert.equal(tinhNang(may).giaTri()[1][0], MA_MAY);

  const tq = trang(may, 'Tổng quan');
  const dong = tq.giaTri().findIndex((d) => d[0] === 'Mã máy cần mã ngoại tuyến') + 1;
  tq.getRange(dong, 2).setValue(MA_MAY_2);
  may.goi('khiSuaO', { range: tq.getRange(dong, 2), value: MA_MAY_2 });
  const ma = may.goi('taoMaNgoaiTuyen');
  assert.equal(tinhNang(may).giaTri()[2][0], MA_MAY_2);
  const giai = JSON.parse(Buffer.from(ma.split('.')[1], 'base64').toString('utf8'));
  assert.deepEqual(giai.may.tinhNang, { thuMucDuAn: false });
});

test('tên máy đổi ở trang Thiết bị thì chép sang trang Tính năng, không đụng ô tick', () => {
  const may = mayChuMoi();
  kichHoat(may);
  o(may, 'Tính năng', 'Thư mục dự án', 2).setValue(true);
  hoi(may, 'trangThai', { tenMay: '=TEN-MOI' });
  assert.equal(o(may, 'Tính năng', 'Tên máy', 2).getValue(), o(may, 'Thiết bị', 'Tên máy', 2).getValue());
  assert.equal(o(may, 'Tính năng', 'Tên máy', 2).getFormula(), '');
  assert.equal(o(may, 'Tính năng', 'Thư mục dự án', 2).getValue(), true);
});

test('Nhật ký "Đổi quyền tính năng": ghi khi sửa ô tick, không ghi khi sửa Ghi chú', () => {
  const may = mayChuMoi();
  kichHoat(may);
  sua(may, 'Tính năng', 'Thư mục dự án', 2, true);
  sua(may, 'Tính năng', 'Thư mục dự án', 2, false);
  sua(may, 'Tính năng', 'Ghi chú', 2, 'ghi');
  const dong = nhatKy(may, 'Đổi quyền tính năng');
  assert.deepEqual(dong.map((d) => [d[1], d[3]]), [[MA_MAY, 'Thư mục dự án: bật'], [MA_MAY, 'Thư mục dự án: tắt']]);
});

test('yêu cầu gửi lên không tự cấp quyền được', () => {
  const may = mayChuMoi();
  kichHoat(may);
  const nd = hoi(may, 'trangThai', { tinhNang: { thuMucDuAn: true }, thuMucDuAn: true });
  assert.deepEqual(nd.may.tinhNang, { thuMucDuAn: false });
});

test('bản gộp một file: có trang Tính năng và gửi tinhNang; ping báo bản 1.1.0', () => {
  const may = mayChuMoi({ maGop: fs.readFileSync(FILE_GOP, 'utf8') });
  kichHoat(may);
  sua(may, 'Tính năng', 'Thư mục dự án', 2, true);
  assert.deepEqual(hoi(may, 'trangThai').may.tinhNang, { thuMucDuAn: true });
  assert.equal(goiPost(may, { v: 1, viec: 'ping' }).json.banMayChu, '1.1.0');
});

// ---------- test độc lập (quyen-tinh-nang-test) ----------

test('ô tick cũ còn sót ở dòng đã xoá mã máy: máy mới rơi vào dòng đó KHÔNG được thừa hưởng quyền', () => {
  const may = mayChuMoi();
  kichHoat(may);
  sua(may, 'Tính năng', 'Thư mục dự án', 2, true);
  // Chủ dự án xoá Mã máy, Tên máy của dòng (chọn hai ô rồi bấm Delete), ô tick vẫn đánh dấu.
  tinhNang(may).getRange(2, 1, 1, 2).clearContent();
  const nd = hoi(may, 'xinKichHoat', { maMay: MA_MAY_2, tenMay: 'MAY-HAI' });
  assert.equal(nd.ketQua, 'ok');
  assert.equal(o(may, 'Tính năng', 'Mã máy', 2).getValue(), MA_MAY_2);
  assert.equal(o(may, 'Tính năng', 'Thư mục dự án', 2).getValue(), false);
});

test('dòng tick sẵn chưa có mã máy (chủ dự án tick nhầm dòng trống): máy mới vẫn chưa được cấp', () => {
  const may = mayChuMoi();
  const t = tinhNang(may);
  t.getRange(2, 3).insertCheckboxes();
  t.getRange(2, 3).setValue(true);
  kichHoat(may);
  assert.deepEqual(hoi(may, 'trangThai').may.tinhNang, { thuMucDuAn: false });
});

test('gõ công thức hay chữ lạ vào Mã máy của trang Tính năng không làm hỏng việc hỏi trạng thái', () => {
  const may = mayChuMoi();
  kichHoat(may);
  tinhNang(may).getRange(3, 1).setValue("'=1+1");
  tinhNang(may).getRange(4, 1).setValue(123);
  assert.deepEqual(hoi(may, 'trangThai').may.tinhNang, { thuMucDuAn: false });
});

test('mã máy gõ tay chữ thường ở trang Tính năng vẫn khớp; hai cột trùng tiêu đề thì cột đầu quyết', () => {
  const may = mayChuMoi();
  kichHoat(may);
  o(may, 'Tính năng', 'Mã máy', 2).setValue(MA_MAY.toLowerCase());
  o(may, 'Tính năng', 'Thư mục dự án', 2).setValue(true);
  assert.deepEqual(hoi(may, 'trangThai').may.tinhNang, { thuMucDuAn: true });
});
