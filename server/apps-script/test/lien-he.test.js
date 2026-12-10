'use strict';
// Đợt cải thiện UX: khối liên hệ (tên, Zalo / số điện thoại) và phiên bản mới nhất nằm trên Sheet, đi trong phong bì có
// chữ ký để add-in dựng lời chào và thông báo hết thời hạn. Mọi giá trị trong file này là giá trị giả.
const test = require('node:test');
const assert = require('node:assert/strict');
const { napMaMayChu, khoaThu, thuocTinhDu, moPhongBi, goiPost } = require('./nap-ma');

const MA_MAY = 'RVT-78ED-5F4C-DB8A';
const NONCE = 'nonce-lien-he-0123456789';

function mayChuMoi() {
  const may = napMaMayChu({ thuocTinh: thuocTinhDu() });
  may.goi('kiemTraMayChu');
  may.tt.email = [];
  return may;
}

function yeuCau(viec, them) {
  return Object.assign({ v: 1, viec, maMay: MA_MAY, nonce: NONCE, tenMay: 'MAY-THU', userWindows: 'thu',
    phienBan: '0.1.0', doiRevit: ['2026'], doiRevitDangChay: '2026' }, them || {});
}

function hoi(may, than) {
  const { json } = goiPost(may, than);
  const nd = moPhongBi(json, khoaThu().khoaCongKhai);
  assert.ok(nd, 'phải là phong bì có chữ ký đúng');
  return nd;
}

function goOTongQuan(may, nhan, giaTri) {
  const tq = may.tt.bangTinh.getSheetByName('Tổng quan');
  const dong = tq.giaTri().findIndex((d) => d[0] === nhan) + 1;
  assert.ok(dong > 0, 'không có ô ' + nhan);
  tq.getRange(dong, 2).setValue(giaTri);
  may.goi('khiSuaO', { range: tq.getRange(dong, 2), value: giaTri });
}

test('trang Tổng quan có ô Tên liên hệ và Zalo / số điện thoại, ô số để dạng chữ (giữ số 0 đầu)', () => {
  const may = mayChuMoi();
  const tq = may.tt.bangTinh.getSheetByName('Tổng quan');
  for (const nhan of ['Tên liên hệ', 'Zalo / số điện thoại', 'Bản mới nhất']) {
    assert.ok(tq.giaTri().some((d) => d[0] === nhan), nhan);
  }
});

test('chưa điền gì: lienHe và phienBanMoiNhat là null, ở mọi trạng thái', () => {
  const may = mayChuMoi();
  const chuaCoDong = hoi(may, yeuCau('trangThai'));
  assert.equal(chuaCoDong.may.lienHe, null);
  assert.equal(chuaCoDong.may.phienBanMoiNhat, null);
});

test('điền ô Sheet thì máy nhận ngay, kể cả máy chờ duyệt và máy bị khóa (cần liên hệ để xin / gia hạn)', () => {
  const may = mayChuMoi();
  goOTongQuan(may, 'Tên liên hệ', 'Tên Giả');
  goOTongQuan(may, 'Zalo / số điện thoại', '0900000000');
  goOTongQuan(may, 'Bản mới nhất', 'v0.2.0');
  const choDuyet = hoi(may, yeuCau('trangThai'));
  assert.deepEqual(choDuyet.may.lienHe, { ten: 'Tên Giả', so: '0900000000' });
  assert.equal(choDuyet.may.phienBanMoiNhat, '0.2.0', 'bỏ chữ v đầu');
  const xin = hoi(may, yeuCau('xinKichHoat'));
  assert.deepEqual(xin.may.lienHe, { ten: 'Tên Giả', so: '0900000000' });
  const dong = may.tt.bangTinh.getSheetByName('Thiết bị');
  const cot = dong.giaTri()[0].indexOf('Trạng thái') + 1;
  dong.getRange(2, cot).setValue('Disabled');
  may.goi('khiSuaO', { range: dong.getRange(2, cot), value: 'Disabled' });
  const khoa = hoi(may, yeuCau('trangThai'));
  assert.equal(khoa.may.trangThai, 'disabled');
  assert.deepEqual(khoa.may.lienHe, { ten: 'Tên Giả', so: '0900000000' });
  assert.equal(khoa.may.phienBanMoiNhat, '0.2.0');
});

test('chỉ điền một trong hai ô liên hệ: ô kia là chuỗi rỗng, không phải null', () => {
  const may = mayChuMoi();
  goOTongQuan(may, 'Zalo / số điện thoại', '0900000000');
  assert.deepEqual(hoi(may, yeuCau('trangThai')).may.lienHe, { ten: '', so: '0900000000' });
});

test('chữ liên hệ được làm sạch: bỏ ký tự điều khiển và ký tự đảo chiều, một dòng, cắt độ dài', () => {
  const may = mayChuMoi();
  goOTongQuan(may, 'Tên liên hệ', 'Tên\n‮Giả\u0007 ' + 'x'.repeat(100));
  goOTongQuan(may, 'Zalo / số điện thoại', '  09‎00 000 000  ');
  const lh = hoi(may, yeuCau('trangThai')).may.lienHe;
  assert.ok(!/[\u0000-\u001f‮‎]/.test(lh.ten + lh.so));
  assert.equal(Array.from(lh.ten).length, 60);
  assert.ok(lh.ten.startsWith('TênGiả '));
  assert.equal(lh.so, '0900 000 000');
});

test('phienBanMoiNhat chỉ nhận đúng dạng x.y.z; dạng khác thì null (máy coi là chưa biết)', () => {
  const may = mayChuMoi();
  for (const [vao, ra] of [['1.2.3', '1.2.3'], ['v1.2.3', '1.2.3'], ['0.2', null], ['1.2.3.4', null], ['0.2.0-thu1', null],
    ['mới nhất', null], ['1.2.x', null], ['', null], ['1234567.0.0', null]]) {
    goOTongQuan(may, 'Bản mới nhất', vao);
    assert.equal(hoi(may, yeuCau('trangThai')).may.phienBanMoiNhat, ra, JSON.stringify(vao));
  }
});

test('ThuVien không thêm dạng phong bì khác: các khóa của may đúng danh sách giao thức', () => {
  const may = mayChuMoi();
  assert.deepEqual(Object.keys(hoi(may, yeuCau('trangThai')).may).sort(), ['baoTruocNgay', 'capNhat', 'daHetHan', 'daXinLuc',
    'duocDung', 'hetHan', 'kichHoatLuc', 'lienHe', 'phienBanMoiNhat', 'skill', 'thoiHanNgay', 'tinNhan', 'trangThai']);
});
