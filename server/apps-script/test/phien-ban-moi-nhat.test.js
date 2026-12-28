'use strict';
// Phiên bản mới nhất nằm trên Sheet, đi trong phong bì có chữ ký để add-in dựng lời chào. Liên hệ không còn đi qua Sheet
// (15/12/2026, đã gỡ). Mọi giá trị trong file này là giá trị giả.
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

test('trang Tổng quan có ô Bản mới nhất và không còn hai ô liên hệ', () => {
  const may = mayChuMoi();
  const tq = may.tt.bangTinh.getSheetByName('Tổng quan');
  assert.ok(tq.giaTri().some((d) => d[0] === 'Bản mới nhất'));
  for (const nhan of ['Tên liên hệ', 'Zalo / số điện thoại']) {
    assert.ok(!tq.giaTri().some((d) => d[0] === nhan), nhan);
  }
});

test('chưa điền gì: phienBanMoiNhat là null, ở mọi trạng thái', () => {
  const may = mayChuMoi();
  const chuaCoDong = hoi(may, yeuCau('trangThai'));
  assert.ok(!('lienHe' in chuaCoDong.may), 'máy chủ mới không còn khóa lienHe');
  assert.equal(chuaCoDong.may.phienBanMoiNhat, null);
});

test('điền ô Bản mới nhất thì máy nhận ngay, kể cả máy chờ duyệt và máy bị khóa; phong bì không còn lienHe', () => {
  const may = mayChuMoi();
  goOTongQuan(may, 'Bản mới nhất', 'v0.2.0');
  const choDuyet = hoi(may, yeuCau('trangThai'));
  assert.equal(choDuyet.may.phienBanMoiNhat, '0.2.0', 'bỏ chữ v đầu');
  assert.ok(!('lienHe' in choDuyet.may));
  const xin = hoi(may, yeuCau('xinKichHoat'));
  assert.equal(xin.may.phienBanMoiNhat, '0.2.0');
  const dong = may.tt.bangTinh.getSheetByName('Thiết bị');
  const cot = dong.giaTri()[0].indexOf('Trạng thái') + 1;
  dong.getRange(2, cot).setValue('Disabled');
  may.goi('khiSuaO', { range: dong.getRange(2, cot), value: 'Disabled' });
  const khoa = hoi(may, yeuCau('trangThai'));
  assert.equal(khoa.may.trangThai, 'disabled');
  assert.equal(khoa.may.phienBanMoiNhat, '0.2.0');
  assert.ok(!('lienHe' in khoa.may));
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
    'duocDung', 'hetHan', 'kichHoatLuc', 'phienBanMoiNhat', 'skill', 'thoiHanNgay', 'tinNhan', 'tinhNang', 'trangThai']);
});
