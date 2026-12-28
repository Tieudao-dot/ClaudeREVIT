'use strict';
// Thử phá bổ sung (bước test 15/12/2026) cho mã xóa hẳn hai dòng liên hệ cũ ở trang Tổng quan: nhãn trông giống, ký tự vô hình,
// dòng xa, trang đổi tên, hai dòng liền kề, dòng kề giữ dữ liệu. Mọi giá trị là giá trị giả.
const test = require('node:test');
const assert = require('node:assert/strict');
const { napMaMayChu, thuocTinhDu } = require('./nap-ma');

function mayChuMoi() {
  const may = napMaMayChu({ thuocTinh: thuocTinhDu() });
  may.goi('kiemTraMayChu');
  may.tt.email = [];
  return may;
}
const tq = (may) => may.tt.bangTinh.getSheetByName('Tổng quan');
function themDong(may, a, b, c) {
  const t = tq(may);
  const dong = t.getLastRow() + 1;
  t.getRange(dong, 1, 1, 3).setValues([[a, b, c]]);
  return dong;
}
const daXoa = (viec) => viec.filter((v) => /đã xóa hẳn dòng ô cũ/.test(v));

test('nhãn có ký tự vô hình hoặc trông giống thì không bị xóa dòng (NBSP, rộng bằng 0, toàn chiều rộng, chữ Kirin, dấu gạch chéo khác, BOM, dấu tổ hợp rời)', () => {
  const may = mayChuMoi();
  [
    'Tên liên hệ', 'Tên liên​ hệ', 'Tên　liên hệ', 'Tеn liên hệ', 'Zalo ∕ số điện thoại',
    'Zalo / số điện thoại​', '﻿Tên liên hệ', 'Ten liên hệ', 'Tên liên hệ',
  ].forEach((n) => themDong(may, n, 'giữ', 'giữ'));
  const truoc = JSON.stringify(tq(may).giaTri());
  const viec = may.json(may.goi('dungSheet'));
  assert.equal(JSON.stringify(tq(may).giaTri()), truoc);
  assert.equal(daXoa(viec).length, 0);
});

test('dòng xa (399 – 402): chỉ hai dòng nhãn bị xóa, dòng kề giữ nguyên và dịch lên đúng hai dòng', () => {
  const may = mayChuMoi();
  const t = tq(may);
  t.getRange(399, 1, 1, 3).setValues([['Dòng 399', 'a', 'b']]);
  t.getRange(400, 1, 1, 3).setValues([['Tên liên hệ', 'Tên Giả', 'c']]);
  t.getRange(401, 1, 1, 3).setValues([['Zalo / số điện thoại', '0900000000', 'd']]);
  t.getRange(402, 1, 1, 3).setValues([['Dòng 402', 'e', 'f']]);
  const truoc = t.giaTri();
  const viec = may.json(may.goi('dungSheet'));
  const g = t.giaTri();
  assert.equal(g.length, truoc.length - 2);
  assert.deepEqual(g[398].slice(0, 3), ['Dòng 399', 'a', 'b']);
  assert.deepEqual(g[399].slice(0, 3), ['Dòng 402', 'e', 'f']);
  assert.equal(daXoa(viec).length, 2);
  // Số dòng báo là số dòng TRƯỚC khi xóa.
  assert.ok(viec.some((v) => v.includes('"Tên liên hệ"') && v.includes('dòng 400')));
  assert.ok(viec.some((v) => v.includes('"Zalo / số điện thoại"') && v.includes('dòng 401')));
});

test('trang Tổng quan đổi tên (dấu cách thừa): trang cũ giữ nguyên hai dòng cũ, mã không đụng', () => {
  const may = mayChuMoi();
  const t = tq(may);
  const d = themDong(may, 'Tên liên hệ', 'Tên Giả', 'c');
  t.setName('Tổng quan ');
  const viec = may.json(may.goi('dungSheet'));
  assert.equal(daXoa(viec).length, 0);
  assert.deepEqual(t.giaTri()[d - 1].slice(0, 3), ['Tên liên hệ', 'Tên Giả', 'c']);
});

test('dòng kề giữ dữ liệu quan trọng ở cột B và C: không bị xóa nhầm, giá trị Bản mới nhất đã gõ vẫn đọc đúng sau khi dòng dịch', () => {
  const may = mayChuMoi();
  const t = tq(may);
  const g0 = t.giaTri();
  const dong = g0.findIndex((h) => h[0] === 'Bản mới nhất');
  assert.ok(dong >= 0);
  t.getRange(dong + 1, 2).setValue('0.2.0');
  const tren = themDong(may, 'Tên liên hệ', 'Tên Giả', '');
  const ke = themDong(may, 'Dòng kề', 'DỮ LIỆU QUAN TRỌNG', 'ghi chú');
  may.goi('dungSheet');
  const g = t.giaTri();
  assert.equal(g[dong][1], '0.2.0');
  assert.deepEqual(g[tren - 1].slice(0, 3), ['Dòng kề', 'DỮ LIỆU QUAN TRỌNG', 'ghi chú']);
  assert.ok(!g.some((h) => h[0] === 'Tên liên hệ'));
  void ke;
});

test('công thức ở cột A trả chuỗi rỗng, cột A rỗng, ô lỗi (#REF!, #N/A) hay số: không xóa dòng nào, không dòng báo', () => {
  const may = mayChuMoi();
  const t = tq(may);
  const d1 = themDong(may, 'x', 'b1', 'c');
  t.getRange(d1, 1).setFormula('=""', '');
  themDong(may, '', 'b2', 'c');
  const d3 = themDong(may, 'x', 'b3', 'c');
  t.getRange(d3, 1).setFormula('=#REF!', '#REF!');
  const d4 = themDong(may, 'x', 'b4', 'c');
  t.getRange(d4, 1).setFormula('=NA()', '#N/A');
  const d5 = themDong(may, 'x', 'b5', 'c');
  t.getRange(d5, 1).setFormula('=1+1', 2);
  const truoc = JSON.stringify(t.giaTri());
  const viec = may.json(may.goi('dungSheet'));
  assert.equal(JSON.stringify(t.giaTri()), truoc);
  assert.equal(daXoa(viec).length, 0);
});

test('dòng có công thức bị xóa vẫn không làm lệch dòng khác: hai dòng, một công thức một giá trị, nhãn thứ hai nằm trên nhãn thứ nhất', () => {
  const may = mayChuMoi();
  const t = tq(may);
  const z = themDong(may, 'x', 'z', 'c');
  t.getRange(z, 1).setFormula('="Zalo / số điện thoại"', 'Zalo / số điện thoại');
  themDong(may, 'Giữa', 'giữ', 'giữ');
  themDong(may, 'Tên liên hệ', 'ten', 'c');
  const viec = may.json(may.goi('dungSheet'));
  const g = t.giaTri();
  assert.ok(g.some((h) => h[0] === 'Giữa' && h[1] === 'giữ'));
  assert.ok(!g.some((h) => h[0] === 'Tên liên hệ' || h[0] === 'Zalo / số điện thoại'));
  assert.equal(daXoa(viec).length, 2);
});
