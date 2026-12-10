'use strict';
// Chữ ký, key, mã ngoại tuyến: máy chủ (Ky.js, chạy với Utilities giả trên node:crypto) đối chiếu với phía "add-in"
// viết độc lập bằng node:crypto theo đúng giao-thuc.md. Khóa thử sinh lúc chạy, chỉ trong bộ nhớ.
const test = require('node:test');
const assert = require('node:assert/strict');
const crypto = require('node:crypto');
const { napMaMayChu, khoaThu, thuocTinhDu, BI_MAT_THU, kiemChuKyNhuAddin, moPhongBi, maMayTuMachineGuid, keyNhuMayChu } =
  require('./nap-ma');

const may = napMaMayChu({ thuocTinh: thuocTinhDu() });
const g = may.goi;
const khoa = khoaThu();

test('Utilities giả ký đúng như RSASSA-PKCS1-v1_5 SHA-256 (đối chiếu với crypto.sign)', () => {
  const chu = 'eyJ2IjoxfQ==';
  const byteJava = may.lay('Utilities').computeRsaSha256Signature(chu, khoa.khoaRiengPem);
  assert.ok(byteJava.every((b) => b >= -128 && b <= 127), 'byte kiểu Java');
  assert.ok(byteJava.some((b) => b < 0));
  const thuong = crypto.sign('sha256', Buffer.from(chu, 'ascii'), { key: khoa.khoaRiengPem, padding: crypto.constants.RSA_PKCS1_PADDING });
  assert.deepEqual(Buffer.from(byteJava.map((b) => b & 0xff)), thuong);
});

test('dongPhongBi: noiDung là base64 chuẩn của JSON UTF-8; chuKy ký đúng chuỗi noiDung; add-in kiểm được', () => {
  const noiDung = { v: 1, loai: 'trangThai', maMay: 'RVT-78ED-5F4C-DB8A', tinNhan: { noiDung: 'Chào cậu, gia hạn nhé — ✓' } };
  const pb = may.json(g('dongPhongBi', noiDung, khoa.khoaRiengPem));
  assert.deepEqual(Object.keys(pb), ['v', 'noiDung', 'chuKy']);
  assert.equal(pb.v, 1);
  assert.match(pb.noiDung, /^[A-Za-z0-9+/]+={0,2}$/);
  assert.match(pb.chuKy, /^[A-Za-z0-9+/]+={0,2}$/);
  assert.equal(Buffer.from(pb.chuKy, 'base64').length, 256, 'RSA 2048 bit');
  assert.equal(Buffer.from(pb.noiDung, 'base64').toString('utf8'), JSON.stringify(noiDung));
  assert.ok(kiemChuKyNhuAddin(pb.noiDung, pb.chuKy, khoa.khoaCongKhai));
  assert.deepEqual(moPhongBi(pb, khoa.khoaCongKhai), noiDung);
});

test('phong bì bị sửa một byte (nội dung hay chữ ký) thì kiểm sai', () => {
  const pb = may.json(g('dongPhongBi', { v: 1, trangThai: 'choDuyet' }, khoa.khoaRiengPem));
  const noiDungByte = Buffer.from(pb.noiDung, 'base64');
  for (let i = 0; i < noiDungByte.length; i += 3) {
    const sua = Buffer.from(noiDungByte);
    sua[i] ^= 0x01;
    assert.equal(kiemChuKyNhuAddin(sua.toString('base64'), pb.chuKy, khoa.khoaCongKhai), false, 'byte nội dung ' + i);
  }
  const chuKyByte = Buffer.from(pb.chuKy, 'base64');
  for (const i of [0, 1, 100, 255]) {
    const sua = Buffer.from(chuKyByte);
    sua[i] ^= 0x80;
    assert.equal(kiemChuKyNhuAddin(pb.noiDung, sua.toString('base64'), khoa.khoaCongKhai), false, 'byte chữ ký ' + i);
  }
  // Khóa công khai khác: kiểm sai.
  const khac = crypto.generateKeyPairSync('rsa', { modulusLength: 2048 }).publicKey.export({ format: 'jwk' });
  const khoaKhac = { Modulus: Buffer.from(khac.n, 'base64url').toString('base64'), Exponent: 'AQAB' };
  assert.equal(kiemChuKyNhuAddin(pb.noiDung, pb.chuKy, khoaKhac), false);
});

test('kiemChuKy (BigInt, dùng trong kiemTraMayChu) khớp với crypto.verify', () => {
  const chu = 'kiemTraMayChu-123';
  const chuKy = g('kyChuoiAscii', chu, khoa.khoaRiengPem);
  assert.equal(g('kiemChuKy', chu, chuKy, khoa.khoaCongKhai), true);
  assert.equal(g('kiemChuKy', chu + 'x', chuKy, khoa.khoaCongKhai), false);
  const sua = Buffer.from(chuKy, 'base64');
  sua[10] ^= 1;
  assert.equal(g('kiemChuKy', chu, sua.toString('base64'), khoa.khoaCongKhai), false);
  // Modulus có byte 0 đứng đầu (kiểu số có dấu) vẫn kiểm được.
  const coSo0 = { Modulus: Buffer.concat([Buffer.from([0]), Buffer.from(khoa.khoaCongKhai.Modulus, 'base64')]).toString('base64'),
    Exponent: khoa.khoaCongKhai.Exponent };
  assert.equal(g('kiemChuKy', chu, chuKy, coSo0), true);
});

test('kyChuoiAscii từ chối chuỗi không phải ASCII (chỉ ký chuỗi base64)', () => {
  assert.throws(() => g('kyChuoiAscii', 'có dấu', khoa.khoaRiengPem));
});

test('chuanHoaPem: nhận khóa mất xuống dòng, có "\\n" viết bằng chữ, PKCS#1; từ chối chuỗi lạ', () => {
  const pem = khoa.khoaRiengPem;
  assert.equal(g('chuanHoaPem', pem), pem);
  const motDong = pem.replace(/\n/g, ' ');
  assert.equal(g('chuanHoaPem', motDong), pem);
  const vietChu = pem.replace(/\n/g, '\\n');
  assert.equal(g('chuanHoaPem', vietChu), pem);
  const khongXuongDong = pem.replace(/\n/g, '');
  assert.equal(g('chuanHoaPem', khongXuongDong), pem);
  const pkcs1 = g('chuanHoaPem', khoa.khoaRiengPkcs1Pem.replace(/\n/g, ' '));
  assert.match(pkcs1, /^-----BEGIN RSA PRIVATE KEY-----\n/);
  // Bản PKCS#1 ký ra cùng chữ ký (cùng khóa).
  assert.equal(g('kyChuoiAscii', 'abc', pkcs1), g('kyChuoiAscii', 'abc', pem));
  for (const sai of ['', 'abc', '-----BEGIN PUBLIC KEY-----\nAAAA\n-----END PUBLIC KEY-----', null,
    '-----BEGIN PRIVATE KEY-----\nngắn\n-----END PRIVATE KEY-----']) {
    assert.equal(g('chuanHoaPem', sai), null, String(sai));
  }
});

test('tinhKey khớp HMAC-SHA256 tính độc lập; mỗi máy một key', () => {
  const maMay = 'RVT-78ED-5F4C-DB8A';
  const key = g('tinhKey', maMay, BI_MAT_THU);
  assert.match(key, /^[2-9A-HJ-NP-Z]{4}-[2-9A-HJ-NP-Z]{4}-[2-9A-HJ-NP-Z]{4}-[2-9A-HJ-NP-Z]{4}$/);
  assert.equal(key, keyNhuMayChu(maMay, BI_MAT_THU));
  assert.notEqual(g('tinhKey', 'RVT-0000-0000-0001', BI_MAT_THU), key);
  assert.notEqual(g('tinhKey', maMay, BI_MAT_THU + 'x'), key);
  assert.equal(g('chuanHoaKey', key.toLowerCase().replace(/-/g, '')), key);
});

test('mã máy từ MachineGuid: chuẩn hóa ngoặc, khoảng trắng, chữ hoa thường', () => {
  const mm = maMayTuMachineGuid('3f2504e0-4f89-11d3-9a0c-0305e82c3301');
  assert.match(mm, /^RVT-[0-9A-F]{4}-[0-9A-F]{4}-[0-9A-F]{4}$/);
  assert.equal(maMayTuMachineGuid(' {3F2504E0-4F89-11D3-9A0C-0305E82C3301}\r\n'), mm);
  assert.notEqual(maMayTuMachineGuid('3f2504e0-4f89-11d3-9a0c-0305e82c3302'), mm);
  assert.equal(g('chuanHoaMaMay', mm), mm);
});

test('mã ngoại tuyến: AICR1.<noiDung>.<chuKy>, add-in tách và kiểm được, dán có xuống dòng vẫn đọc được', () => {
  const noiDung = { v: 1, loai: 'ngoaiTuyen', maMay: 'RVT-78ED-5F4C-DB8A', hieuLucDen: '2027-01-08T03:00:00Z' };
  const ma = g('vietMaNgoaiTuyen', noiDung, khoa.khoaRiengPem);
  assert.match(ma, /^AICR1\.[A-Za-z0-9+/]+={0,2}\.[A-Za-z0-9+/]+={0,2}$/);
  // Email có thể ngắt dòng: add-in bỏ mọi khoảng trắng trước khi tách.
  const dan = ma.replace(/(.{70})/g, '$1\r\n  ');
  const gon = dan.replace(/\s+/g, '');
  const [tienTo, nd, ck] = gon.split('.');
  assert.equal(tienTo, 'AICR1');
  assert.ok(kiemChuKyNhuAddin(nd, ck, khoa.khoaCongKhai));
  assert.deepEqual(JSON.parse(Buffer.from(nd, 'base64').toString('utf8')), noiDung);
});

test('dauVanTayKhoa: 16 hex đầu của SHA-256 byte modulus, nhóm 4', () => {
  const vanTay = g('dauVanTayKhoa', khoa.khoaCongKhai);
  const mong = crypto.createHash('sha256').update(Buffer.from(khoa.khoaCongKhai.Modulus, 'base64')).digest('hex')
    .substring(0, 16).toUpperCase().match(/.{4}/g).join('-');
  assert.equal(vanTay, mong);
});
