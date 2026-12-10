'use strict';
// Kiểm mã nguồn máy chủ: dán được vào Apps Script (không require / module, không cú pháp mới dễ vướng), không trùng
// tên hàm giữa các file, nạp được theo thứ tự bất kỳ, không chứa bí mật, đủ các con số đã duyệt ở một khối cấu hình.
const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const { napMaMayChu, cacFileMa, THU_MUC_MA } = require('./nap-ma');

const docMa = (ten) => fs.readFileSync(path.join(THU_MUC_MA, ten), 'utf8');
/** Bỏ chú thích và chuỗi để kiểm cú pháp (đủ dùng cho mã của thư mục này). */
const boChuThich = (ma) => ma.replace(/\/\*[\s\S]*?\*\//g, '').replace(/\/\/.*$/gm, '')
  .replace(/'(?:[^'\\\n]|\\.)*'/g, "''").replace(/"(?:[^"\\\n]|\\.)*"/g, '""');

test('mỗi file mở đầu bằng tên file trong trình sửa Apps Script', () => {
  for (const ten of cacFileMa()) {
    const tenTrongTrinhSua = ten.replace(/\.js$/, '');
    assert.match(docMa(ten), new RegExp('Tên file trong trình sửa Apps Script: ' + tenTrongTrinhSua + '\\b'), ten);
  }
});

test('không dùng require / module / import / cú pháp ?. ?? / số BigInt viết liền', () => {
  for (const ten of cacFileMa()) {
    const ma = boChuThich(docMa(ten));
    assert.ok(!/\brequire\s*\(|\bmodule\.exports|^\s*import\s|^\s*export\s/m.test(ma), ten + ': require / module / import');
    assert.ok(!/\?\.|\?\?/.test(ma), ten + ': ?. hoặc ??');
    assert.ok(!/\b\d+n\b/.test(ma), ten + ': số BigInt viết liền (lỗi cú pháp nơi không có BigInt)');
    assert.ok(!/\bclass\s+\w+[^{]*{[^}]*#/.test(ma), ten + ': trường riêng #');
  }
});

test('tên hàm và hằng mức ngoài cùng không trùng giữa các file (Apps Script dùng chung một phạm vi)', () => {
  const daCo = new Map();
  for (const ten of cacFileMa()) {
    const ma = docMa(ten);
    const tenKhai = [...ma.matchAll(/^(?:function\s+([\w$]+)|const\s+([\w$]+)|let\s+([\w$]+)|var\s+([\w$]+))/gm)]
      .map((m) => m[1] || m[2] || m[3] || m[4]);
    for (const t of tenKhai) {
      assert.ok(!daCo.has(t), t + ' khai ở cả ' + daCo.get(t) + ' và ' + ten);
      daCo.set(t, ten);
    }
  }
  for (const canCo of ['doGet', 'doPost', 'kiemTraMayChu', 'dungSheet', 'taoMaNgoaiTuyen', 'khiSuaO', 'docBanMoi', 'onOpen']) {
    assert.ok(daCo.has(canCo), 'thiếu hàm ' + canCo);
  }
});

test('nạp được theo thứ tự ngược (không file nào chạy mã của file khác lúc nạp)', () => {
  const may = napMaMayChu({ thuTu: cacFileMa().reverse() });
  assert.equal(typeof may.ctx.doPost, 'function');
});

test('mã máy chủ không chứa bí mật, địa chỉ email hay link web app', () => {
  for (const ten of cacFileMa().concat(['appsscript.json'])) {
    const ma = docMa(ten);
    assert.ok(!/-----BEGIN [A-Z ]*PRIVATE KEY-----\s*[A-Za-z0-9+/]{20}/.test(ma), ten + ': có khóa riêng');
    assert.ok(!/[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[a-z]{2,}/.test(boChuThich(ma)) || ten === 'appsscript.json', ten + ': có email');
    assert.ok(!/script\.google\.com\/macros\/s\//.test(ma), ten + ': có link web app');
  }
});

test('appsscript.json: múi giờ Việt Nam, V8, web app chạy dưới tài khoản chủ dự án, ai cũng gọi được', () => {
  const kk = JSON.parse(docMa('appsscript.json'));
  assert.equal(kk.timeZone, 'Asia/Ho_Chi_Minh');
  assert.equal(kk.runtimeVersion, 'V8');
  assert.deepEqual(kk.webapp, { executeAs: 'USER_DEPLOYING', access: 'ANYONE_ANONYMOUS' });
  assert.equal(kk.oauthScopes, undefined, 'để Apps Script tự suy quyền');
});

test('CAU_HINH: đủ các con số mục 6 đã duyệt 09/12/2026 theo cột "Đề xuất"', () => {
  const c = napMaMayChu().lay('CAU_HINH');
  const j = (x) => JSON.parse(JSON.stringify(x));
  assert.deepEqual(j(c.mocThoiHan), [{ chu: '7 ngày', soNgay: 7 }, { chu: '30 ngày', soNgay: 30 },
    { chu: '90 ngày', soNgay: 90 }, { chu: '365 ngày', soNgay: 365 }]); // #1
  assert.equal(c.chuVinhVien, 'Vĩnh viễn'); // #1, #3
  assert.deepEqual(j(c.baoTruocHan), { 7: [3, 1], 30: [7, 3, 1], 90: [15, 7, 1], 365: [30, 7, 1] }); // #2
  assert.equal(c.ghiLanCuoiDungPhut, 30); // #12
  assert.equal(c.toVangSauNgay, 7); // #13
  assert.equal(c.toDoSauNgay, 30); // #13
  assert.equal(c.toCamConLaiNgay, 7); // #14
  assert.equal(c.doDaiTinNhan, 500); // #16
  assert.deepEqual([c.email.chongTrungPhut, c.email.toiDaMoiGio, c.email.toiDaMoiNgay, c.email.mayMoiMoiGio], [30, 10, 40, 30]); // #20
  assert.equal(c.soDongNhatKy, 5000); // #22
  assert.equal(c.chuKyDocBanGio, 6); // #23
  assert.equal(c.maNgoaiTuyenToiDaNgay, 30); // #24
  assert.deepEqual(j(c.mucHai), { nguongLauKhongDungNgay: 7, nguongSapHetHanNgay: 7,
    emailTuan: 'Thứ Hai, khoảng 8–9 giờ' }); // #15, #21
  // Phần D (skill Admin, 09/12/2026): #17, #18, #19 theo cột "Đề xuất".
  assert.deepEqual([c.skill.soSkillMoiMay, c.skill.doDaiSkill, c.skill.tongGoiSkillKB], [20, 40000, 400]);
  assert.equal(c.tenBangTinh, 'AIchatREVIT — Quản lý thiết bị');
  assert.equal(c.muiGio, 'Asia/Ho_Chi_Minh');
  assert.ok(Object.isFrozen(c));
});
