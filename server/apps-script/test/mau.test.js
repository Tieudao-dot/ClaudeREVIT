'use strict';
// File mẫu thử chéo cho phía C# (test/mau/phong-bi-mau.json) tự khớp: chữ ký kiểm được bằng khóa công khai thử trong
// file, phong bì sai bị từ chối, mã máy và key tính lại ra đúng số; tài liệu giao-thuc.md ghi đúng các ví dụ số này.
const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const { napMaMayChu, moPhongBi, kiemChuKyNhuAddin, maMayTuMachineGuid, keyNhuMayChu } = require('./nap-ma');
const { FILE_MAU } = require('./tao-mau');

const mau = JSON.parse(fs.readFileSync(FILE_MAU, 'utf8'));
const GIAO_THUC = fs.readFileSync(path.join(__dirname, '..', '..', '..', 'docs', 'quan-ly-thiet-bi', 'giao-thuc.md'), 'utf8');
const may = napMaMayChu();

test('file mẫu ghi rõ là khóa thử, không có khóa riêng', () => {
  assert.match(mau.canhBao, /^KHÓA THỬ, KHÔNG PHẢI KHÓA THẬT/);
  const tho = fs.readFileSync(FILE_MAU, 'utf8');
  assert.ok(!/PRIVATE KEY/.test(tho));
  assert.ok(!/"(d|p|q|dp|dq|qi|D|P|Q|DP|DQ|InverseQ)"\s*:/.test(tho), 'không có thành phần khóa riêng');
  assert.equal(mau.khoaCongKhaiThu.Exponent, 'AQAB');
  assert.equal(Buffer.from(mau.khoaCongKhaiThu.Modulus, 'base64').length, 256, 'modulus 256 byte, không có byte 0 đứng đầu');
});

test('mọi phong bì mẫu kiểm được chữ ký và giải ra đúng nội dung ghi kèm', () => {
  assert.ok(mau.phongBi.length >= 6);
  for (const muc of mau.phongBi) {
    assert.deepEqual(moPhongBi(muc.phongBi, mau.khoaCongKhaiThu), muc.noiDungGiai, muc.moTa);
    assert.ok(muc.noiDungGiai.nonce === null || muc.noiDungGiai.nonce === mau.nonceDaGui);
  }
});

test('phong bì phải từ chối đều kiểm sai', () => {
  for (const muc of mau.phongBiPhaiTuChoi) {
    assert.equal(kiemChuKyNhuAddin(muc.phongBi.noiDung, muc.phongBi.chuKy, mau.khoaCongKhaiThu), false, muc.moTa);
  }
});

test('lỗi không ký: chỉ có v và loi', () => {
  assert.deepEqual(Object.keys(mau.loiKhongKy.traLoi), ['v', 'loi']);
});

test('mã ngoại tuyến mẫu kiểm được', () => {
  const [tienTo, nd, ck, thua] = mau.maNgoaiTuyen.ma.split('.');
  assert.equal(tienTo, 'AICR1');
  assert.equal(thua, undefined);
  assert.ok(kiemChuKyNhuAddin(nd, ck, mau.khoaCongKhaiThu));
  assert.deepEqual(JSON.parse(Buffer.from(nd, 'base64').toString('utf8')), mau.maNgoaiTuyen.noiDungGiai);
});

test('ví dụ số mã máy, key, dấu vân tay tính lại ra đúng', () => {
  assert.equal(maMayTuMachineGuid(mau.maMay.machineGuid), mau.maMay.maMay);
  assert.equal(mau.maMay.sha256Hex.substring(0, 12).toUpperCase(), mau.maMay.maMay.replace(/^RVT-|-/g, ''));
  assert.equal(keyNhuMayChu(mau.key.maMay, mau.key.biMatThu), mau.key.key);
  assert.equal(may.goi('vietKeyTuByte', Array.from(Buffer.from(mau.key.hmacSha256Hex, 'hex'))), mau.key.key);
  const voiUtilities = napMaMayChu();
  assert.equal(voiUtilities.goi('dauVanTayKhoa', mau.khoaCongKhaiThu), mau.dauVanTayKhoaThu);
});

test('giao-thuc.md ghi đúng các ví dụ số của file mẫu', () => {
  for (const chu of [mau.maMay.machineGuid, mau.maMay.chuoiBam, mau.maMay.sha256Hex, mau.maMay.maMay, mau.key.biMatThu,
    mau.key.hmacSha256Hex, mau.key.key]) {
    assert.ok(GIAO_THUC.includes(chu), 'giao-thuc.md thiếu: ' + chu);
  }
});
