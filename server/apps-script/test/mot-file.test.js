'use strict';
// Bản gộp một file (mot-file/MayChu.js) cho chủ dự án dán một lần: phải đúng bằng src/ hiện tại, và chạy y như các file
// riêng (dựng Sheet, Kiểm tra máy chủ, trả lời add-in có chữ ký).
const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const { napMaMayChu, thuocTinhDu, khoaThu, moPhongBi, goiPost, maMayTuMachineGuid } = require('./nap-ma');
const { gopMotFile, FILE_GOP } = require('./tao-mot-file');

const docGop = () => fs.readFileSync(FILE_GOP, 'utf8').replace(/\r\n/g, '\n');

test('bản gộp một file khớp src/ (sinh lại bằng: node server/apps-script/test/tao-mot-file.js)', () => {
  assert.equal(docGop(), gopMotFile());
});

test('bản gộp không chứa bí mật, email hay link web app', () => {
  const ma = docGop();
  assert.ok(!/-----BEGIN [A-Z ]*PRIVATE KEY-----\s*[A-Za-z0-9+/]{20}/.test(ma));
  assert.ok(!/script\.google\.com\/macros\/s\//.test(ma));
  assert.ok(!ma.includes(JSON.stringify(khoaThu().khoaCongKhai.Modulus)));
});

test('bản gộp: dựng Sheet và Kiểm tra máy chủ chạy như bản nhiều file', () => {
  const may = napMaMayChu({ thuocTinh: thuocTinhDu(), coGiaoDien: true, maGop: docGop() });
  const dong = may.goi('kiemTraMayChu');
  assert.ok(!dong.some((d) => d.startsWith('LỖI')), dong.join('\n'));
  assert.ok(dong.some((d) => d.includes('cùng một cặp')));
  for (const ham of ['doPost', 'doGet', 'dungSheet', 'kiemTraMayChu', 'taoMaNgoaiTuyen', 'khiSuaO', 'docBanMoi', 'onOpen']) {
    assert.equal(typeof may.ctx[ham], 'function', ham);
  }
});

test('bản gộp: máy hỏi trạng thái nhận phong bì có chữ ký đúng khóa công khai', () => {
  const may = napMaMayChu({ thuocTinh: thuocTinhDu(), maGop: docGop() });
  may.goi('kiemTraMayChu');
  const maMay = maMayTuMachineGuid('3f2504e0-4f89-11d3-9a0c-0305e82c3301');
  const { json } = goiPost(may, { v: 1, viec: 'trangThai', maMay, nonce: 'motfile0123456789', tenMay: 'MAY-THU-01',
    userWindows: 'nguoidungthu', phienBan: '0.1.0', doiRevit: ['2026'], doiRevitDangChay: '2026', banClaudeCode: '2.1.340' });
  const nd = moPhongBi(json, khoaThu().khoaCongKhai);
  assert.ok(nd, 'phong bì phải có chữ ký đúng');
  assert.equal(nd.maMay, maMay);
  assert.equal(nd.nonce, 'motfile0123456789');
  assert.equal(nd.may.trangThai, 'choDuyet');
});
