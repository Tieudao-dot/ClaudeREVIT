'use strict';
// 15/12/2026: liên hệ không còn đi qua Sheet. Hai ô cũ "Tên liên hệ" và "Zalo / số điện thoại" của trang Tổng quan được mã
// tự XÓA HẲN DÒNG khi chạy kiemTraMayChu (dungSheet), rất chặt: chỉ nhãn khớp nguyên văn ở cột A, chỉ dòng đó, xóa từ dưới lên;
// các dòng dưới dịch lên. Mọi giá trị trong file này là giá trị giả.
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

test('có cả hai ô cũ: hai dòng bị xóa hẳn, mọi ô còn lại giữ nguyên nội dung và chỉ dịch lên, có một dòng báo mỗi ô (nhãn + số dòng trước khi xóa)', () => {
  const may = mayChuMoi();
  const tren = themDong(may, 'Ghi chú riêng của cậu', 'giữ nguyên', 'ghi chú C');
  const ten = themDong(may, 'Tên liên hệ', 'Tên Giả', 'ghi chú cũ');
  const so = themDong(may, 'Zalo / số điện thoại', '0900000000', 'ghi chú cũ');
  const duoi = themDong(may, 'Dòng dưới', 'giá trị dưới', 'ghi chú dưới');
  const tq = tongQuan(may);
  tq.getRange(duoi, 4).setValue('cột D cạnh dòng dưới');
  const truoc = tq.giaTri();
  const viec = ketQuaDungSheet(may);
  const sau = tq.giaTri();
  // Mọi dòng trừ hai dòng cũ, theo đúng thứ tự cũ, nguyên nội dung (cả cột D), chỉ dịch lên.
  const conLai = truoc.filter((_, i) => i + 1 !== ten && i + 1 !== so);
  assert.deepEqual(sau, conLai);
  assert.equal(sau.length, truoc.length - 2);
  assert.deepEqual(sau[tren - 1], truoc[tren - 1]);
  assert.deepEqual(sau[duoi - 3], truoc[duoi - 1], 'dòng dưới dịch lên đúng hai dòng');
  assert.ok(!sau.some((d) => d[0] === 'Tên liên hệ' || d[0] === 'Zalo / số điện thoại'));
  const bao = viec.filter((v) => /đã xóa hẳn dòng ô cũ/.test(v));
  assert.equal(bao.length, 2);
  assert.ok(bao.some((v) => v.includes('"Tên liên hệ"') && v.includes('dòng ' + ten + ' ')));
  assert.ok(bao.some((v) => v.includes('"Zalo / số điện thoại"') && v.includes('dòng ' + so + ' ')));
});

test('xóa hai dòng đúng thứ tự từ dưới lên (dòng lớn trước), kể cả khi nhãn thứ hai nằm TRÊN nhãn thứ nhất', () => {
  for (const daoNguoc of [false, true]) {
    const may = mayChuMoi();
    const tq = tongQuan(may);
    const goi = [];
    const goc = tq.deleteRow.bind(tq);
    tq.deleteRow = (d) => { goi.push(d); return goc(d); };
    const nhan = daoNguoc ? ['Zalo / số điện thoại', 'Tên liên hệ'] : ['Tên liên hệ', 'Zalo / số điện thoại'];
    const d1 = themDong(may, nhan[0], 'a', 'b');
    themDong(may, 'Giữa', 'g', 'h');
    const d2 = themDong(may, nhan[1], 'c', 'd');
    const cuoi = themDong(may, 'Cuối', 'x', 'y');
    ketQuaDungSheet(may);
    assert.deepEqual(goi, [d2, d1]);
    const sau = tq.giaTri();
    assert.deepEqual(sau[cuoi - 3].slice(0, 3), ['Cuối', 'x', 'y']);
    assert.deepEqual(sau[d1 - 1].slice(0, 3), ['Giữa', 'g', 'h']);
  }
});

test('sau khi xóa, mọi giá trị cấu hình vẫn đọc đúng theo nhãn qua đường thật của mã máy chủ (docTongQuan_), cả khi nằm dưới hai dòng cũ', () => {
  const may = mayChuMoi();
  themDong(may, 'Tên liên hệ', 'Tên Giả', '');
  themDong(may, 'Zalo / số điện thoại', '0900000000', '');
  const tq = tongQuan(may);
  // Điền các ô cấu hình thật (dungSheet đã tạo nhãn) bằng giá trị giả, rồi xóa hai dòng cũ bằng đường thật.
  const nhan = tq.getRange(1, 1, tq.getLastRow(), 1).getValues().map((h) => h[0]);
  const dat = (n, giaTri) => { tq.getRange(nhan.indexOf(n) + 1, 2).setNumberFormat('@').setValue(giaTri); };
  dat('Phiên bản tối thiểu', '0.1.5');
  dat('Bản mới nhất', '0.2.0');
  dat('Link latest.json', 'https://example.invalid/latest.json');
  dat('Mã máy cần mã ngoại tuyến', 'RVT-AAAA-BBBB-CCCC');
  may.goi('kiemTraMayChu');
  may.tt.boNho.clear();
  const doc = may.json(may.goi('docTongQuan_'));
  assert.deepEqual(doc, { banToiThieu: '0.1.5', banMoiNhat: '0.2.0', nguonLatest: 'https://example.invalid/latest.json', maMayNgoaiTuyen: 'RVT-AAAA-BBBB-CCCC', maMayKeyCai: '' });
  // Đường ghi theo nhãn (ghiOTongQuan_) cũng đúng dòng sau khi dịch.
  may.goi('ghiOTongQuan_', 'banMoiNhat', '0.3.0');
  may.tt.boNho.clear();
  assert.equal(may.json(may.goi('docTongQuan_')).banMoiNhat, '0.3.0');
  assert.equal(may.json(may.goi('docTongQuan_')).banToiThieu, '0.1.5');
});

test('định dạng chữ của ô giá trị (số 0 đầu) ở các dòng khác không mất khi dòng dịch lên', () => {
  const may = mayChuMoi();
  const tq = tongQuan(may);
  themDong(may, 'Tên liên hệ', 'Tên Giả', '');
  const duoi = themDong(may, 'Số 0 đầu', '', '');
  tq.getRange(duoi, 2).setNumberFormat('@').setValue('0900000000');
  const truoc = tq.getRange(duoi, 2).getNumberFormat();
  assert.equal(truoc, '@');
  ketQuaDungSheet(may);
  assert.equal(tq.getRange(duoi - 1, 2).getNumberFormat(), '@');
  assert.equal(tq.getRange(duoi - 1, 2).getValue(), '0900000000');
  // Các ô cấu hình do dungSheet tạo cũng còn định dạng chữ.
  const nhan = tq.getRange(1, 1, tq.getLastRow(), 1).getValues().map((h) => h[0]);
  assert.equal(tq.getRange(nhan.indexOf('Mã máy cần mã ngoại tuyến') + 1, 2).getNumberFormat(), '@');
});

test('chỉ có một ô cũ: chỉ dòng đó bị xóa hẳn, báo đúng một dòng', () => {
  const may = mayChuMoi();
  const so = themDong(may, 'Zalo / số điện thoại', '0900000000', '');
  const khac = themDong(may, 'Tên liên hệ của người khác', 'x', 'y');
  const viec = ketQuaDungSheet(may);
  const sau = tongQuan(may).giaTri();
  assert.deepEqual(sau[so - 1].slice(0, 3), ['Tên liên hệ của người khác', 'x', 'y'], 'dòng dưới dịch lên đúng chỗ dòng đã xóa');
  assert.equal(sau.length, khac - 1, 'đúng một dòng bị xóa');
  assert.equal(viec.filter((v) => /đã xóa hẳn dòng ô cũ/.test(v)).length, 1);
});

test('không có ô cũ: không làm gì, không dòng báo, trang không đổi', () => {
  const may = mayChuMoi();
  themDong(may, 'Dòng của cậu', 'abc', 'def');
  const truoc = chupAnh(may);
  const viec = ketQuaDungSheet(may);
  assert.equal(chupAnh(may), truoc);
  assert.ok(!viec.some((v) => /đã xóa hẳn dòng ô cũ/.test(v)));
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
  assert.ok(!viec.some((v) => /đã xóa hẳn dòng ô cũ/.test(v)));
});

test('nhãn trùng hai lần: chỉ dòng đầu tiên khớp bị xóa hẳn', () => {
  const may = mayChuMoi();
  const d1 = themDong(may, 'Tên liên hệ', 'một', 'c');
  const d2 = themDong(may, 'Tên liên hệ', 'hai', 'c');
  ketQuaDungSheet(may);
  const sau = tongQuan(may).giaTri();
  assert.equal(sau.length, d2 - 1, 'đúng một dòng bị xóa');
  assert.deepEqual(sau[d1 - 1].slice(0, 3), ['Tên liên hệ', 'hai', 'c'], 'dòng trùng thứ hai là của chủ dự án, còn nguyên, dịch lên');
});

test('chạy hai lần liên tiếp: lần hai không đổi gì và không báo xóa nữa; kiemTraMayChu cũng ghi dòng báo ở lần đầu', () => {
  const may = mayChuMoi();
  themDong(may, 'Tên liên hệ', 'Tên Giả', 'x');
  themDong(may, 'Zalo / số điện thoại', '0900000000', 'y');
  const lanDau = may.json(may.goi('kiemTraMayChu'));
  assert.equal(lanDau.filter((v) => /đã xóa hẳn dòng ô cũ/.test(v)).length, 2);
  const truoc = chupAnh(may);
  const lanHai = may.json(may.goi('kiemTraMayChu'));
  assert.equal(chupAnh(may), truoc);
  assert.ok(!lanHai.some((v) => /đã xóa hẳn dòng ô cũ/.test(v)));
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
  assert.deepEqual(Object.keys(doc).sort(), ['banMoiNhat', 'banToiThieu', 'maMayKeyCai', 'maMayNgoaiTuyen', 'nguonLatest']);
  assert.equal(tq.giaTri()[ten - 1][1], 'Tên Giả');
});

test('dòng có công thức VẪN bị xóa hẳn (cột A là công thức tính ra đúng nhãn, hoặc ô khác của dòng có công thức), dòng báo có ghi chú; công thức tính ra khác nhãn thì không xóa', () => {
  const may = mayChuMoi();
  const tq = tongQuan(may);
  const a = themDong(may, 'x', 'y', 'z');
  tq.getRange(a, 1).setFormula('="Tên liên hệ"', 'Tên liên hệ');
  const b = themDong(may, 'Zalo / số điện thoại', 'giá trị', '');
  tq.getRange(b, 2).setFormula('=1+1', 'giá trị');
  const c = themDong(may, 'Giữ', 'g', 'h');
  tq.getRange(c, 1).setFormula('="Tên liên hệ "', 'Tên liên hệ ');
  const viec = ketQuaDungSheet(may);
  assert.equal(tq.getRange(a, 2).getDisplayValues()[0][0], 'g', 'hai dòng công thức đã bị xóa, dòng dưới dịch lên');
  const sau = tq.giaTri();
  assert.ok(!sau.some((d) => d[0] === 'Zalo / số điện thoại'));
  assert.equal(sau.length, c - 2);
  assert.equal(tq.getRange(c - 2, 1, 1, 1).getFormulas()[0][0], '="Tên liên hệ "', 'công thức tính ra nhãn lệch (thừa dấu cách) không bị xóa');
  const bao = viec.filter((v) => /đã xóa hẳn dòng ô cũ/.test(v));
  assert.equal(bao.length, 2);
  assert.ok(bao.every((v) => /dòng có công thức, liên hệ/.test(v)));
});

test('dòng không có công thức: dòng báo KHÔNG có ghi chú "dòng có công thức"', () => {
  const may = mayChuMoi();
  themDong(may, 'Tên liên hệ', 'a', 'b');
  const viec = ketQuaDungSheet(may);
  const bao = viec.filter((v) => /đã xóa hẳn dòng ô cũ/.test(v));
  assert.equal(bao.length, 1);
  assert.ok(!/công thức/.test(bao[0]));
});

test('nhãn trùng, dòng đầu khớp có công thức: chỉ dòng đầu bị xóa, dòng thứ hai (giá trị thật) còn nguyên và dịch lên', () => {
  const may = mayChuMoi();
  const tq = tongQuan(may);
  const d1 = themDong(may, 'x', 'một', 'c');
  tq.getRange(d1, 1).setFormula('="Tên liên hệ"', 'Tên liên hệ');
  const d2 = themDong(may, 'Tên liên hệ', 'hai', 'c');
  const viec = ketQuaDungSheet(may);
  const sau = tq.giaTri();
  assert.equal(sau.length, d2 - 1);
  assert.deepEqual(sau[d1 - 1].slice(0, 3), ['Tên liên hệ', 'hai', 'c']);
  assert.equal(viec.filter((v) => /đã xóa hẳn dòng ô cũ/.test(v)).length, 1);
  assert.ok(viec.some((v) => v.includes('dòng ' + d1 + ' trước khi xóa, dòng có công thức')));
});
