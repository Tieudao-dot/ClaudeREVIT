'use strict';
// Phần D: skill Admin gán theo máy. Hàm thuần (kiểm tên, nội dung, danh sách, chia gói) và đường thật doPost với bản giả
// của các dịch vụ Google; mỗi trả lời được mở như add-in mở (kiểm chữ ký bằng khóa công khai thử, mã máy, nonce) và nội
// dung skill được băm lại độc lập bằng node:crypto.
const test = require('node:test');
const assert = require('node:assert/strict');
const crypto = require('node:crypto');
const { napMaMayChu, khoaThu, thuocTinhDu, moPhongBi, goiPost } = require('./nap-ma');

const MA_MAY = 'RVT-78ED-5F4C-DB8A';
const MAY_KHAC = 'RVT-0000-1111-2222';
const NONCE = 'nonce-skill-0123456789';
const PHUT = 60000;
const bam = (s) => crypto.createHash('sha256').update(s, 'utf8').digest('hex');

function skillMd(ten, than, moTa) {
  return '---\nname: ' + ten + '\ndescription: ' + (moTa || 'Dùng khi vẽ ' + ten + '.') + '\n---\n\n' + than + '\n';
}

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
  assert.equal(may.tt.dangGiuKhoa, 0, 'phải nhả khóa LockService');
  const nd = moPhongBi(json, khoaThu().khoaCongKhai);
  assert.ok(nd, 'phải là phong bì có chữ ký đúng: ' + JSON.stringify(json).substring(0, 200));
  return { nd, json };
}

function trang(may, ten) {
  return may.tt.bangTinh.getSheetByName(ten);
}

/** Chủ dự án gõ một ô (ghi rồi gọi khiSuaO như bộ kích hoạt). */
function goO(may, tenTrang, soDong, tieuDe, giaTri) {
  const t = trang(may, tenTrang);
  const cot = t.giaTri()[0].indexOf(tieuDe) + 1;
  assert.ok(cot > 0, 'không có cột ' + tieuDe);
  const vung = t.getRange(soDong, cot);
  const cu = vung.getValue();
  vung.setValue(giaTri);
  may.goi('khiSuaO', { range: vung, value: giaTri, oldValue: cu === '' ? undefined : String(cu) });
}

function themSkill(may, soDong, ten, noiDung) {
  goO(may, 'Skill', soDong, 'Tên', ten);
  goO(may, 'Skill', soDong, 'Nội dung SKILL.md', noiDung);
}

function gan(may, soDong, maMay, ten, hanhDong) {
  goO(may, 'Gán skill', soDong, 'Mã máy', maMay);
  goO(may, 'Gán skill', soDong, 'Tên skill', ten);
  goO(may, 'Gán skill', soDong, 'Hành động', hanhDong);
}

/** Máy MA_MAY đã Active. */
function mayActive(may, maMay) {
  hoi(may, yeuCau('xinKichHoat', { maMay: maMay || MA_MAY }));
  const tb = trang(may, 'Thiết bị');
  const soDong = tb.giaTri().findIndex((d) => d[0] === (maMay || MA_MAY)) + 1;
  goO(may, 'Thiết bị', soDong, 'Trạng thái', 'Active');
}

const g = (may, ten, ...ts) => may.json(may.goi(ten, ...ts));

// ---------- Hàm thuần ----------

test('kiemTenSkill: đúng luật tên của add-in (chữ thường, số, gạch nối giữa, ≤ 64, không tên thiết bị Windows)', () => {
  const may = napMaMayChu();
  for (const dung of ['nha-pho', 'a', 'mai-ton-2', 'x'.repeat(64), 'con-meo']) {
    assert.equal(may.goi('kiemTenSkill', dung), null, dung);
  }
  for (const sai of ['', 'Nha-pho', 'nhà-phố', 'nha pho', '-nha', 'nha-', 'nha--pho', 'x'.repeat(65), 'con', 'com1',
    'lpt9', 'nul', '../thoat', 'a/b', 'a\\b', '=HYPERLINK("x")', null, 5]) {
    assert.notEqual(may.goi('kiemTenSkill', sai), null, String(sai));
  }
});

test('doDaiUtf8 khớp Buffer.byteLength, kể cả chữ Việt, biểu tượng cảm xúc, nửa cặp lẻ', () => {
  const may = napMaMayChu();
  for (const s of ['', 'abc', 'Nhà phố 5 tầng ệ', '😀 x', 'a\ud800b', '\udc00', '€'.repeat(1000)]) {
    assert.equal(may.goi('doDaiUtf8', s), Buffer.byteLength(s, 'utf8'), JSON.stringify(s));
  }
});

test('kiemNoiDungSkill: cần phần đầu name trùng Tên, description, thân; giới hạn 40.000 ký tự; không ký tự lạ', () => {
  const may = napMaMayChu();
  const k = (ten, nd) => may.goi('kiemNoiDungSkill', ten, may.goi('chuanHoaNoiDungSkill', nd));
  assert.equal(k('nha-pho', skillMd('nha-pho', 'Vẽ tường 220.')), null);
  assert.equal(k('nha-pho', '---\r\nname: "nha-pho"\r\ndescription: Nhà phố\r\n---\r\nThân\r\n'), null);
  assert.match(k('nha-pho', ''), /trống/);
  assert.match(k('nha-pho', 'Không có phần đầu'), /---/);
  assert.match(k('nha-pho', '---\nname: nha-pho\ndescription: x\n'), /chưa đóng/);
  assert.match(k('nha-pho', skillMd('khac', 'x')), /trùng cột Tên/);
  assert.match(k('nha-pho', '---\nname: nha-pho\n---\nThân'), /description/);
  assert.equal(k('nha-pho', skillMd('nha-pho', 'x', 'm'.repeat(1024))), null);
  assert.match(k('nha-pho', skillMd('nha-pho', 'x', 'm'.repeat(1025))), /quá giới hạn 1024/);
  assert.match(k('nha-pho', '---\nname: nha-pho\ndescription: x\n---\n\n  \n'), /hướng dẫn/);
  assert.match(k('nha-pho', skillMd('nha-pho', 'a\u0007b')), /điều khiển/);
  assert.match(k('nha-pho', skillMd('nha-pho', 'a\ud800b')), /hỏng/);
  const dau = skillMd('nha-pho', '');
  assert.equal(k('nha-pho', dau + 'x'.repeat(40000 - dau.length)), null);
  assert.match(k('nha-pho', dau + 'x'.repeat(40001 - dau.length)), /quá giới hạn 40000/);
});

test('ganSkillChoMay: dòng dưới thắng, Xóa và dòng gõ sai không vào, đúng máy, giữ thứ tự gán', () => {
  const may = napMaMayChu();
  const dong = [
    { maMay: MA_MAY, tenSkill: 'b', hanhDong: 'Thêm' },
    { maMay: ' rvt-78ed-5f4c-db8a ', tenSkill: 'a', hanhDong: '' },
    { maMay: MAY_KHAC, tenSkill: 'c', hanhDong: 'Thêm' },
    { maMay: MA_MAY, tenSkill: 'd', hanhDong: 'Thêm' },
    { maMay: MA_MAY, tenSkill: 'd', hanhDong: 'Xóa' },
    { maMay: MA_MAY, tenSkill: 'e', hanhDong: 'Ẩn' },
    { maMay: MA_MAY, tenSkill: 'Sai Ten', hanhDong: 'Thêm' },
    { maMay: MA_MAY, tenSkill: 'f', hanhDong: 'Bật' },
    { maMay: MA_MAY, tenSkill: 'b', hanhDong: 'ẩn' },
  ];
  assert.deepEqual(g(may, 'ganSkillChoMay', dong, MA_MAY),
    [{ ten: 'b', hanhDong: 'an' }, { ten: 'a', hanhDong: 'them' }, { ten: 'e', hanhDong: 'an' }]);
  assert.deepEqual(g(may, 'ganSkillChoMay', dong, MAY_KHAC), [{ ten: 'c', hanhDong: 'them' }]);
});

test('dungDanhSachSkill: bỏ skill không có / lỗi, tối đa 20 skill, tổng tối đa 400 KB (skill gán trước được giữ)', () => {
  const may = napMaMayChu();
  const tv = { ok: { sha256: 'a'.repeat(64), byte: 100, loi: null }, hong: { sha256: '', byte: 0, loi: 'x' } };
  const r = g(may, 'dungDanhSachSkill', [{ ten: 'ok', hanhDong: 'an' }, { ten: 'hong', hanhDong: 'them' },
    { ten: 'khong-co', hanhDong: 'them' }], tv);
  assert.deepEqual(r.ds, [{ ten: 'ok', sha256: 'a'.repeat(64), byte: 100, an: true }]);
  assert.deepEqual(r.boQua.map((b) => b.ten), ['hong', 'khong-co']);

  const nhieu = {};
  const ganNhieu = [];
  for (let i = 0; i < 25; i++) {
    nhieu['s' + i] = { sha256: 'b'.repeat(64), byte: 1000, loi: null };
    ganNhieu.push({ ten: 's' + i, hanhDong: 'them' });
  }
  const r20 = g(may, 'dungDanhSachSkill', ganNhieu, nhieu);
  assert.equal(r20.ds.length, 20);
  assert.equal(r20.ds[19].ten, 's19');
  assert.equal(r20.boQua.length, 5);

  const to = {};
  const ganTo = [];
  for (let i = 0; i < 8; i++) {
    to['t' + i] = { sha256: 'c'.repeat(64), byte: 60 * 1024, loi: null };
    ganTo.push({ ten: 't' + i, hanhDong: 'them' });
  }
  to.nho = { sha256: 'd'.repeat(64), byte: 30 * 1024, loi: null };
  ganTo.push({ ten: 'nho', hanhDong: 'them' });
  const rTo = g(may, 'dungDanhSachSkill', ganTo, to);
  assert.deepEqual(rTo.ds.map((d) => d.ten), ['t0', 't1', 't2', 't3', 't4', 't5', 'nho'], '6 × 60 KB + 30 KB ≤ 400 KB');
  assert.ok(rTo.ds.reduce((s, d) => s + d.byte, 0) <= 400 * 1024);
});

test('chiaGoiSkill: chỉ skill có trong danh sách và không Ẩn, bỏ nội dung đã đổi, chia theo cỡ, luôn gửi ít nhất một', () => {
  const may = napMaMayChu();
  const noiDung = { a: 'A'.repeat(100 * 1024), b: 'B'.repeat(100 * 1024), c: 'c', an: 'an', doi: 'mới' };
  const ds = ['a', 'b', 'c', 'an', 'doi'].map((ten) => ({ ten, sha256: ten === 'doi' ? bam('cũ') : bam(noiDung[ten]),
    byte: 1, an: ten === 'an' }));
  const lay = (ten) => noiDung[ten];
  const r = g(may, 'chiaGoiSkill', ['a', 'b', 'c', 'an', 'doi', 'la'], ds, lay, bam);
  assert.deepEqual(r.goiSkill.map((s) => s.ten), ['a', 'c']);
  assert.deepEqual(r.conLai, ['b']);
  assert.equal(r.goiSkill[0].sha256, bam(noiDung.a));
  const motCaiTo = g(may, 'chiaGoiSkill', ['b'], ds, lay, bam);
  assert.deepEqual(motCaiTo.goiSkill.map((s) => s.ten), ['b']);
});

test('kiemYeuCau goiSkill: cần nonce; tên lạ, trùng, không phải mảng bị bỏ; tối đa 20 tên', () => {
  const may = napMaMayChu();
  assert.equal(g(may, 'kiemYeuCau', { v: 1, viec: 'goiSkill', maMay: MA_MAY }).maLoi, 'NONCE_SAI');
  const ten = ['a', 'a', '../x', 'B', 7].concat(Array.from({ length: 30 }, (_, i) => 'n' + i));
  const r = g(may, 'kiemYeuCau', { v: 1, viec: 'goiSkill', maMay: MA_MAY, nonce: NONCE, ten });
  assert.equal(r.yeuCau.ten.length, 20);
  assert.deepEqual(r.yeuCau.ten.slice(0, 3), ['a', 'n0', 'n1']);
  assert.deepEqual(g(may, 'kiemYeuCau', { v: 1, viec: 'goiSkill', maMay: MA_MAY, nonce: NONCE, ten: 'a' }).yeuCau.ten, []);
});

// ---------- Đường thật: Sheet → phong bì → goiSkill ----------

test('dungSheet: trang Skill và Gán skill đủ cột, danh sách chọn Hành động; chạy lại không nhân đôi', () => {
  const may = mayChuMoi();
  assert.deepEqual(trang(may, 'Skill').giaTri()[0], ['Tên', 'Phiên bản', 'Nội dung SKILL.md', 'Ghi chú']);
  assert.deepEqual(trang(may, 'Gán skill').giaTri()[0], ['Mã máy', 'Tên skill', 'Hành động', 'Ghi chú']);
  const kiem = trang(may, 'Gán skill').getRange(2, 3).getDataValidation();
  assert.ok(kiem, 'cột Hành động có danh sách chọn');
  may.goi('dungSheet');
  assert.equal(trang(may, 'Skill').giaTri()[0].length, 4);
});

test('vòng đời: chủ dự án thêm và gán skill → máy Active nhận danh sách → goiSkill trả đúng nội dung có ký', () => {
  const may = mayChuMoi();
  mayActive(may);
  const nd1 = skillMd('nha-pho', 'Tường ngoài 220, tường trong 110. Nhà phố 5 tầng.');
  themSkill(may, 2, 'nha-pho', nd1);
  const skill = trang(may, 'Skill').giaTri()[1];
  assert.equal(skill[1], '1', 'Phiên bản bắt đầu từ 1');
  assert.match(skill[3], /^OK/);
  gan(may, 2, MA_MAY, 'nha-pho', 'Thêm');
  assert.equal(trang(may, 'Gán skill').giaTri()[1][3], '', 'dòng gán đúng không có ghi chú lỗi');

  may.tt.gio += 5 * PHUT;
  const { nd } = hoi(may, yeuCau('trangThai'));
  assert.deepEqual(nd.may.skill, [{ ten: 'nha-pho', sha256: bam(nd1), byte: Buffer.byteLength(nd1, 'utf8'), an: false }]);

  const nhatKyTruoc = trang(may, 'Nhật ký').giaTri().length;
  const thietBiTruoc = JSON.stringify(trang(may, 'Thiết bị').giaTri());
  const goi = hoi(may, { v: 1, viec: 'goiSkill', maMay: MA_MAY, nonce: NONCE, ten: ['nha-pho'] }).nd;
  assert.equal(goi.loai, 'goiSkill');
  assert.equal(goi.ketQua, 'ok');
  assert.equal(goi.nonce, NONCE);
  assert.equal(goi.maMay, MA_MAY);
  assert.equal(goi.may, null, 'goiSkill không thay trạng thái đã lưu của add-in');
  assert.equal(goi.goiSkill.length, 1);
  assert.equal(goi.goiSkill[0].noiDung, nd1);
  assert.equal(bam(goi.goiSkill[0].noiDung), goi.goiSkill[0].sha256);
  assert.deepEqual(goi.conLai, []);
  assert.equal(trang(may, 'Nhật ký').giaTri().length, nhatKyTruoc, 'goiSkill không ghi Nhật ký');
  assert.equal(JSON.stringify(trang(may, 'Thiết bị').giaTri()), thietBiTruoc, 'goiSkill không ghi trang Thiết bị');

  // Chủ dự án sửa nội dung: Phiên bản tăng, máy thấy sha256 mới.
  const nd2 = skillMd('nha-pho', 'Tường ngoài 200.');
  goO(may, 'Skill', 2, 'Nội dung SKILL.md', nd2);
  assert.equal(trang(may, 'Skill').giaTri()[1][1], '2');
  assert.ok(trang(may, 'Nhật ký').giaTri().some((d) => d[2] === 'Sửa nội dung skill' && d[3] === 'nha-pho'));
  assert.equal(hoi(may, yeuCau('trangThai')).nd.may.skill[0].sha256, bam(nd2));

  // Ẩn: vẫn trong danh sách (an: true) nhưng goiSkill không gửi nội dung.
  goO(may, 'Gán skill', 2, 'Hành động', 'Ẩn');
  assert.deepEqual(hoi(may, yeuCau('trangThai')).nd.may.skill.map((s) => [s.ten, s.an]), [['nha-pho', true]]);
  assert.deepEqual(hoi(may, { v: 1, viec: 'goiSkill', maMay: MA_MAY, nonce: NONCE, ten: ['nha-pho'] }).nd.goiSkill, []);

  // Xóa: không còn trong danh sách (add-in xóa file).
  goO(may, 'Gán skill', 2, 'Hành động', 'Xóa');
  assert.deepEqual(hoi(may, yeuCau('trangThai')).nd.may.skill, []);
});

test('máy chưa Active, Disabled, máy khác: không có danh sách skill, goiSkill không trả nội dung', () => {
  const may = mayChuMoi();
  themSkill(may, 2, 'rieng', skillMd('rieng', 'Bí quyết riêng của máy A.'));
  gan(may, 2, MA_MAY, 'rieng', 'Thêm');
  const xin = hoi(may, yeuCau('xinKichHoat')).nd;
  assert.equal(xin.may.trangThai, 'choDuyet');
  assert.equal(xin.may.skill, null);
  assert.deepEqual(hoi(may, { v: 1, viec: 'goiSkill', maMay: MA_MAY, nonce: NONCE, ten: ['rieng'] }).nd.goiSkill, []);

  mayActive(may, MAY_KHAC);
  const khac = hoi(may, yeuCau('trangThai', { maMay: MAY_KHAC })).nd;
  assert.deepEqual(khac.may.skill, [], 'máy khác không thấy skill gán cho máy A');
  const lay = hoi(may, { v: 1, viec: 'goiSkill', maMay: MAY_KHAC, nonce: NONCE, ten: ['rieng'] }).nd;
  assert.deepEqual(lay.goiSkill, [], 'máy khác xin đích danh cũng không được');
  assert.ok(!JSON.stringify(lay).includes('Bí quyết'));

  const dongKhac = trang(may, 'Thiết bị').giaTri().findIndex((d) => d[0] === MAY_KHAC) + 1;
  goO(may, 'Thiết bị', dongKhac, 'Trạng thái', 'Disabled');
  assert.equal(hoi(may, yeuCau('trangThai', { maMay: MAY_KHAC })).nd.may.skill, null);
  // Máy chưa có dòng nào.
  assert.deepEqual(hoi(may, { v: 1, viec: 'goiSkill', maMay: 'RVT-ABCD-ABCD-ABCD', nonce: NONCE, ten: ['rieng'] }).nd.goiSkill, []);
});

test('Ghi chú báo lỗi: skill sai, trùng tên, gán mã máy sai, skill không có, hành động gõ sai; skill lỗi không gửi', () => {
  const may = mayChuMoi();
  mayActive(may);
  themSkill(may, 2, 'tot', skillMd('tot', 'Tốt.'));
  themSkill(may, 3, 'Sai Ten', skillMd('Sai Ten', 'x'));
  themSkill(may, 4, 'tot', skillMd('tot', 'Bản trùng.'));
  themSkill(may, 5, 'thieu', '---\nname: thieu\n---\nThân');
  const ghiChu = trang(may, 'Skill').giaTri().slice(1).map((d) => d[3]);
  assert.match(ghiChu[0], /^OK/);
  assert.match(ghiChu[1], /^LỖI: Tên chỉ được/);
  assert.match(ghiChu[2], /^LỖI: Trùng tên với dòng 2/);
  assert.match(ghiChu[3], /^LỖI: Thiếu dòng description/);
  gan(may, 2, 'RVT-12', 'tot', 'Thêm');
  gan(may, 3, MA_MAY, 'khong-co', 'Thêm');
  gan(may, 4, MA_MAY, 'tot', 'Bật lên');
  gan(may, 5, MA_MAY, 'thieu', 'Thêm');
  gan(may, 6, MA_MAY, 'tot', 'Thêm');
  const gc = trang(may, 'Gán skill').giaTri().slice(1).map((d) => d[3]);
  assert.match(gc[0], /Mã máy/);
  assert.match(gc[1], /Không có skill/);
  assert.match(gc[2], /Hành động/);
  assert.match(gc[3], /Không gửi: Skill đang lỗi/);
  assert.equal(gc[4], '');
  const ds = hoi(may, yeuCau('trangThai')).nd.may.skill;
  assert.deepEqual(ds.map((s) => s.ten), ['tot']);
  assert.equal(ds[0].sha256, bam(skillMd('tot', 'Tốt.')), 'dòng trên của tên trùng thắng');
});

test('gói lớn: 400 KB mỗi máy, mỗi trả lời goiSkill dưới 256 KB, add-in lấy đủ bằng nhiều lần xin', () => {
  const may = mayChuMoi();
  mayActive(may);
  const noiDung = {};
  for (let i = 0; i < 8; i++) {
    const ten = 'lon-' + i;
    const dau = skillMd(ten, '');
    noiDung[ten] = dau + 'ệ'.repeat(Math.floor((40000 - dau.length) / 2)) + 'Ặ'.repeat(Math.floor((40000 - dau.length) / 2));
    assert.ok(noiDung[ten].length <= 40000);
    themSkill(may, i + 2, ten, noiDung[ten]);
    gan(may, i + 2, MA_MAY, ten, 'Thêm');
  }
  const ds = hoi(may, yeuCau('trangThai')).nd.may.skill;
  const tong = ds.reduce((s, d) => s + d.byte, 0);
  assert.ok(tong <= 400 * 1024, 'tổng ' + tong);
  assert.equal(ds.length, 3, 'mỗi skill khoảng 117 KB: ba skill vừa 400 KB');
  assert.match(trang(may, 'Gán skill').giaTri()[4][3], /quá 400 KB/);

  let xin = ds.map((d) => d.ten);
  const nhan = {};
  for (let lan = 0; lan < 10 && xin.length > 0; lan++) {
    const { nd, json } = hoi(may, { v: 1, viec: 'goiSkill', maMay: MA_MAY, nonce: NONCE, ten: xin });
    assert.ok(JSON.stringify(json).length < 256 * 1024, 'trả lời ' + JSON.stringify(json).length + ' ký tự');
    assert.ok(nd.goiSkill.length >= 1);
    nd.goiSkill.forEach((s) => { nhan[s.ten] = s.noiDung; });
    xin = nd.conLai;
  }
  assert.deepEqual(Object.keys(nhan).sort(), ds.map((d) => d.ten).sort());
  ds.forEach((d) => assert.equal(bam(nhan[d.ten]), d.sha256));
});

test('bộ nhớ tạm: sửa trang Skill, Gán skill có hiệu lực ngay; quá 100 KB thì không nhớ mà vẫn chạy', () => {
  const may = mayChuMoi();
  mayActive(may);
  themSkill(may, 2, 'mot', skillMd('mot', 'Một.'));
  gan(may, 2, MA_MAY, 'mot', 'Thêm');
  assert.equal(hoi(may, yeuCau('trangThai')).nd.may.skill.length, 1);
  gan(may, 3, MA_MAY, 'mot', 'Xóa');
  assert.deepEqual(hoi(may, yeuCau('trangThai')).nd.may.skill, [], 'dòng dưới (Xóa) thắng ngay, không chờ hết nhớ tạm');
  // 900 dòng tên dài: bảng gán quá 90.000 ký tự nên không vào bộ nhớ tạm; máy vẫn nhận đúng danh sách.
  for (let i = 0; i < 900; i++) {
    trang(may, 'Gán skill').getRange(i + 4, 1, 1, 3).setValues([[MAY_KHAC, 'x'.repeat(120), 'Thêm']]);
  }
  may.goi('kiemTraSkill');
  assert.deepEqual(hoi(may, yeuCau('trangThai')).nd.may.skill, []);
  assert.equal(may.tt.boNho.has('ganSkill'), false, 'bảng gán quá lớn không được nhớ tạm');
  gan(may, 904, MA_MAY, 'mot', 'Thêm');
  assert.equal(hoi(may, yeuCau('trangThai')).nd.may.skill.length, 1);
});

test('mã nguồn: goiSkill không gửi link, không gửi file nào ngoài nội dung SKILL.md', () => {
  const may = mayChuMoi();
  mayActive(may);
  themSkill(may, 2, 'link', skillMd('link', 'Xem https://example.com/x để biết thêm.'));
  gan(may, 2, MA_MAY, 'link', 'Thêm');
  hoi(may, yeuCau('trangThai'));
  const goi = hoi(may, { v: 1, viec: 'goiSkill', maMay: MA_MAY, nonce: NONCE, ten: ['link'] }).nd;
  assert.deepEqual(Object.keys(goi.goiSkill[0]).sort(), ['noiDung', 'sha256', 'ten']);
  assert.deepEqual(Object.keys(goi).sort(), ['conLai', 'goiSkill', 'ketQua', 'loai', 'lucMayChu', 'maLoi', 'maMay', 'may',
    'nonce', 'v']);
});

// ---------- Bước test phần D (agent khác agent đã viết): chỗ cấy lỗi chưa có test bắt ----------

test('dungPhanMay: danh sách skill chỉ cho máy Active, kể cả khi bị truyền nhầm danh sách', () => {
  const may = napMaMayChu();
  const tq = { banMoiNhat: '', banToiThieu: '' };
  const bayGio = Date.parse('2026-12-09T03:00:00Z');
  const ds = [{ ten: 'nha-pho', sha256: bam('x'), byte: 1, an: false }];
  const dong = { trangThai: 'Active', ngayXin: '01/12/2026 08:00', ngayKichHoat: '01/12/2026 09:00', thoiHan: '',
    ngayBatDau: '02/12/2026 10:00', thongBao: '', phienBan: '0.1.0', capNhatLenBan: '', kieuThongBao: '' };
  assert.deepEqual(g(may, 'dungPhanMay', dong, tq, bayGio, bam, ds).skill, ds);
  assert.equal(g(may, 'dungPhanMay', dong, tq, bayGio, bam).skill, null, 'không truyền danh sách: null như bản 1');
  for (const trangThai of ['Disabled', 'Chờ duyệt', '']) {
    assert.equal(g(may, 'dungPhanMay', Object.assign({}, dong, { trangThai }), tq, bayGio, bam, ds).skill, null, trangThai);
  }
  assert.equal(g(may, 'dungPhanMay', null, tq, bayGio, bam, ds).skill, null);
});

test('kiemNoiDungSkill: nửa cặp UTF-16 lẻ ở mọi chỗ (cả nửa sau đứng một mình, nửa đầu ở cuối) là ký tự hỏng', () => {
  const may = napMaMayChu();
  const k = (nd) => may.goi('kiemNoiDungSkill', 'nha-pho', nd);
  assert.match(k(skillMd('nha-pho', 'a\udc00b')), /hỏng/);
  assert.match(k(skillMd('nha-pho', 'a').replace(/\n$/, '') + '\ud83d'), /hỏng/);
  assert.equal(k(skillMd('nha-pho', 'Mái 🏠 tôn')), null);
});

test('bộ nhớ tạm: bảng gán 90–100 KB (vừa giới hạn Google) vẫn không nhớ, theo ngưỡng 90.000 ký tự', () => {
  const may = mayChuMoi();
  mayActive(may);
  const mot = { maMay: MAY_KHAC, tenSkill: 'x'.repeat(120), hanhDong: 'Thêm' };
  const n = Math.ceil(93000 / (JSON.stringify(mot).length + 1));
  const mang = [];
  for (let i = 0; i < n; i++) {
    trang(may, 'Gán skill').getRange(i + 2, 1, 1, 3).setValues([[mot.maMay, mot.tenSkill, mot.hanhDong]]);
    mang.push(mot);
  }
  const chuoi = JSON.stringify(mang);
  assert.ok(chuoi.length >= 90000 && Buffer.byteLength(chuoi, 'utf8') < 100 * 1024, 'cỡ bảng thử: ' + chuoi.length);
  may.goi('kiemTraSkill');
  assert.deepEqual(hoi(may, yeuCau('trangThai')).nd.may.skill, []);
  assert.equal(may.tt.boNho.has('ganSkill'), false, 'quá 90.000 ký tự thì không nhớ tạm');
});
