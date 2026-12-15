'use strict';
// 15/12/2026: liên hệ không còn đi qua Sheet. Hai ô cũ "Tên liên hệ" và "Zalo / số điện thoại" của trang Tổng quan được mã
// tự xóa NỘI DUNG khi chạy kiemTraMayChu (dungSheet), rất chặt: chỉ nhãn khớp nguyên văn ở cột A, chỉ dòng đó, không dòng
// nào dịch chỗ. Mọi giá trị trong file này là giá trị giả.
const test = require('node:test');
const assert = require('node:assert/strict');
const { napMaMayChu, thuocTinhDu } = require('./nap-ma');

function mayChuMoi() {
  const may = napMaMayChu({ thuocTinh: thuocTinhDu() });
  may.goi('kiemTraMayChu');
  may.tt.email = [];
  return may;
}

function tongQuan(may) {
  return may.tt.bangTinh.getSheetByName('Tổng quan');
}

/** Thêm một dòng (A, B, C) ở cuối trang Tổng quan; trả số dòng. */
function themDong(may, a, b, c) {
  const tq = tongQuan(may);
  const dong = tq.getLastRow() + 1;
  tq.getRange(dong, 1, 1, 3).setValues([[a, b, c]]);
  return dong;
}

function chupAnh(may) {
  return JSON.stringify(tongQuan(may).giaTri());
}

function ketQuaDungSheet(may) {
  return may.json(may.goi('dungSheet'));
}

test('có cả hai ô cũ: nội dung hai dòng đó được xóa, dòng khác và dòng ngay trên / dưới còn nguyên, có một dòng báo mỗi ô', () => {
  const may = mayChuMoi();
  const tren = themDong(may, 'Ghi chú riêng của cậu', 'giữ nguyên', 'ghi chú C');
  const ten = themDong(may, 'Tên liên hệ', 'Tên Giả', 'ghi chú cũ');
  const so = themDong(may, 'Zalo / số điện thoại', '0900000000', 'ghi chú cũ');
  const duoi = themDong(may, 'Dòng dưới', 'giá trị dưới', 'ghi chú dưới');
  const tq = tongQuan(may);
  tq.getRange(ten, 4).setValue('cột D bên cạnh');
  const truoc = tq.giaTri();
  const viec = ketQuaDungSheet(may);
  const sau = tq.giaTri();
  assert.deepEqual(sau[tren - 1], truoc[tren - 1]);
  assert.deepEqual(sau[duoi - 1], truoc[duoi - 1]);
  assert.deepEqual(sau[ten - 1].slice(0, 3), ['', '', '']);
  assert.deepEqual(sau[so - 1].slice(0, 3), ['', '', '']);
  assert.equal(sau[ten - 1][3], 'cột D bên cạnh', 'cột D bên cạnh không bị đụng');
  assert.equal(sau.length, truoc.length, 'không dòng nào bị xóa hay dịch chỗ');
  assert.equal(viec.filter((v) => /đã xóa nội dung ô cũ/.test(v)).length, 2);
  assert.ok(viec.some((v) => v.includes('"Tên liên hệ"')));
  assert.ok(viec.some((v) => v.includes('"Zalo / số điện thoại"')));
});

test('chỉ có một ô cũ: chỉ ô đó bị xóa, báo đúng một dòng', () => {
  const may = mayChuMoi();
  const so = themDong(may, 'Zalo / số điện thoại', '0900000000', '');
  const khac = themDong(may, 'Tên liên hệ của người khác', 'x', 'y');
  const viec = ketQuaDungSheet(may);
  const sau = tongQuan(may).giaTri();
  assert.deepEqual(sau[so - 1].slice(0, 3), ['', '', '']);
  assert.deepEqual(sau[khac - 1].slice(0, 3), ['Tên liên hệ của người khác', 'x', 'y']);
  assert.equal(viec.filter((v) => /đã xóa nội dung ô cũ/.test(v)).length, 1);
});

test('không có ô cũ: không làm gì, không dòng báo, trang không đổi', () => {
  const may = mayChuMoi();
  themDong(may, 'Dòng của cậu', 'abc', 'def');
  const truoc = chupAnh(may);
  const viec = ketQuaDungSheet(may);
  assert.equal(chupAnh(may), truoc);
  assert.ok(!viec.some((v) => /đã xóa nội dung ô cũ/.test(v)));
});

test('nhãn gần giống thì KHÔNG xóa: khoảng trắng thừa, khác hoa thường, thêm chữ, nhãn ở cột B', () => {
  const may = mayChuMoi();
  themDong(may, 'Tên liên hệ ', 'a', 'b');
  themDong(may, ' Tên liên hệ', 'a', 'b');
  themDong(may, 'tên liên hệ', 'a', 'b');
  themDong(may, 'Zalo / số điện thoại (cũ)', 'a', 'b');
  themDong(may, 'Zalo/số điện thoại', 'a', 'b');
  themDong(may, 'Số điện thoại', 'a', 'b');
  themDong(may, 'Khác', 'Tên liên hệ', 'Zalo / số điện thoại');
  const truoc = chupAnh(may);
  const viec = ketQuaDungSheet(may);
  assert.equal(chupAnh(may), truoc);
  assert.ok(!viec.some((v) => /đã xóa nội dung ô cũ/.test(v)));
});

test('nhãn trùng hai lần: chỉ dòng đầu tiên khớp bị xóa nội dung', () => {
  const may = mayChuMoi();
  const d1 = themDong(may, 'Tên liên hệ', 'một', 'c');
  const d2 = themDong(may, 'Tên liên hệ', 'hai', 'c');
  ketQuaDungSheet(may);
  const sau = tongQuan(may).giaTri();
  assert.deepEqual(sau[d1 - 1].slice(0, 3), ['', '', '']);
  assert.deepEqual(sau[d2 - 1].slice(0, 3), ['Tên liên hệ', 'hai', 'c']);
});

test('chạy hai lần liên tiếp: lần hai không đổi gì và không báo xóa nữa; kiemTraMayChu cũng ghi dòng báo ở lần đầu', () => {
  const may = mayChuMoi();
  themDong(may, 'Tên liên hệ', 'Tên Giả', 'x');
  themDong(may, 'Zalo / số điện thoại', '0900000000', 'y');
  const lanDau = may.json(may.goi('kiemTraMayChu'));
  assert.equal(lanDau.filter((v) => /đã xóa nội dung ô cũ/.test(v)).length, 2);
  const truoc = chupAnh(may);
  const lanHai = may.json(may.goi('kiemTraMayChu'));
  assert.equal(chupAnh(may), truoc);
  assert.ok(!lanHai.some((v) => /đã xóa nội dung ô cũ/.test(v)));
});

test('chỉ trang Tổng quan bị động tới: trang khác có cùng nhãn ở cột A giữ nguyên', () => {
  const may = mayChuMoi();
  const nhatKy = may.tt.bangTinh.getSheetByName('Nhật ký');
  nhatKy.getRange(5, 1, 1, 3).setValues([['Tên liên hệ', 'x', 'y']]);
  const thietBi = may.tt.bangTinh.getSheetByName('Thiết bị');
  thietBi.getRange(7, 1, 1, 2).setValues([['Zalo / số điện thoại', 'z']]);
  ketQuaDungSheet(may);
  assert.deepEqual(nhatKy.giaTri()[4].slice(0, 3), ['Tên liên hệ', 'x', 'y']);
  assert.deepEqual(thietBi.giaTri()[6].slice(0, 2), ['Zalo / số điện thoại', 'z']);
});

test('máy chủ không còn đọc hai nhãn cũ: giá trị còn sót trong ô cũ không vào phong bì', () => {
  const may = mayChuMoi();
  const tq = tongQuan(may);
  const ten = themDong(may, 'Tên liên hệ', 'Tên Giả', '');
  // Không chạy dungSheet: ô còn nguyên giá trị, mà docTongQuan_ vẫn không trả khoá liên hệ.
  const doc = may.json(may.goi('docTongQuan_'));
  assert.deepEqual(Object.keys(doc).sort(), ['banMoiNhat', 'banToiThieu', 'maMayNgoaiTuyen', 'nguonLatest']);
  assert.equal(tq.giaTri()[ten - 1][1], 'Tên Giả');
});
