'use strict';
// Dựng Sheet, bộ kích hoạt sửa ô, kiemTraMayChu, taoMaNgoaiTuyen, docBanMoi.
const test = require('node:test');
const assert = require('node:assert/strict');
const crypto = require('node:crypto');
const { napMaMayChu, khoaThu, thuocTinhDu, BI_MAT_THU, moPhongBi, kiemChuKyNhuAddin, keyNhuMayChu, goiPost } =
  require('./nap-ma');

const MA_MAY = 'RVT-78ED-5F4C-DB8A';

function tieuDeThietBi(may) {
  return may.tt.bangTinh.getSheetByName('Thiết bị').giaTri()[0];
}

test('dungSheet: đủ bảy trang (bốn trang mức 1, Tính năng, Skill, Gán skill), 21 cột theo spec và cột Nhập key cài lúc, danh sách chọn, định dạng chữ, 4 quy tắc tô màu, đổi tên và múi giờ', () => {
  const may = napMaMayChu({ thuocTinh: thuocTinhDu() });
  may.goi('dungSheet');
  const bt = may.tt.bangTinh;
  assert.equal(bt.getName(), 'AIchatREVIT — Quản lý thiết bị');
  assert.equal(bt.muiGio, 'Asia/Ho_Chi_Minh');
  assert.deepEqual(bt.getSheets().map((t) => t.getName()).sort(),
    ['Gán skill', 'Nhật ký', 'Phiên bản', 'Skill', 'Thiết bị', 'Tính năng', 'Tổng quan']);
  assert.deepEqual(tieuDeThietBi(may), ['Mã máy', 'Tên máy', 'User Windows', 'Ngày xin', 'Ngày kích hoạt', 'Trạng thái',
    'Lần cuối dùng', 'Phiên bản add-in', 'Đời Revit', 'Đời Revit gần nhất', 'Bản Claude Code', 'Ghi chú', 'Cập nhật lên bản',
    'Kiểu thông báo', 'Thông báo', 'Thông báo đã gửi lúc', 'Đã gỡ lúc', 'Thời hạn', 'Ngày bắt đầu', 'Hết hạn', 'Còn lại (ngày)',
    'Nhập key cài lúc']);
  const tb = bt.getSheetByName('Thiết bị');
  assert.equal(tb.dongCo, 1);
  const danhSach = (cot) => tb.getRange(2, cot).getDataValidation().loiGoi
    .map(([ten, ts]) => [ten, ten === 'requireValueInList' ? may.json(ts) : null]);
  assert.deepEqual(danhSach(6)[0], ['requireValueInList', [['Chờ duyệt', 'Active', 'Disabled'], true]]);
  assert.deepEqual(danhSach(14)[0], ['requireValueInList', [['Không báo', 'Chỉ báo', 'Báo + nút Tải về'], true]]);
  assert.deepEqual(danhSach(18)[0], ['requireValueInList', [['7 ngày', '30 ngày', '90 ngày', '365 ngày', 'Vĩnh viễn'], true]]);
  assert.equal(danhSach(13)[0][0], 'requireValueInRange');
  assert.equal(tb.getRange(500, 1).getNumberFormat(), '@', 'cột chữ định dạng văn bản');
  assert.equal(tb.getRange(500, 4).getNumberFormat(), '@');
  const quyTac = tb.getConditionalFormatRules().map((q) => q.loiGoi);
  assert.equal(quyTac.length, 4);
  assert.match(quyTac[0][0][1][0], /="Hết hạn"$/);
  assert.match(quyTac[1][0][1][0], /<=7\)$/, 'tô cam khi còn ≤ 7 ngày (mục 6 #14)');
  assert.match(quyTac[2][0][1][0], />30,FALSE\)\)$/, 'đỏ nhạt sau 30 ngày (mục 6 #13)');
  assert.match(quyTac[3][0][1][0], />7,FALSE\)\)$/, 'vàng sau 7 ngày (mục 6 #13)');
  const tq = bt.getSheetByName('Tổng quan').giaTri().map((d) => d[0]);
  for (const nhan of ['Phiên bản tối thiểu', 'Bản mới nhất', 'Link latest.json', 'Mã máy cần mã ngoại tuyến']) {
    assert.ok(tq.includes(nhan), nhan);
  }
  assert.deepEqual(bt.getSheetByName('Nhật ký').giaTri()[0], ['Lúc', 'Mã máy', 'Sự kiện', 'Chi tiết']);
  assert.deepEqual(bt.getSheetByName('Phiên bản').giaTri()[0], ['Phiên bản', 'Ghi chú']);
  assert.equal(may.tt.thuocTinh.ID_BANG_TINH, 'id-bang-tinh-gia');
});

test('dungSheet chạy lại: giữ dữ liệu, giữ cột riêng của chủ dự án, thêm cột thiếu vào cuối, không nhân đôi ô Tổng quan', () => {
  const may = napMaMayChu({ thuocTinh: thuocTinhDu() });
  may.goi('dungSheet');
  goiPost(may, { v: 1, viec: 'xinKichHoat', maMay: MA_MAY, nonce: 'abcdefghijklmnop', tenMay: 'PC' });
  const tb = may.tt.bangTinh.getSheetByName('Thiết bị');
  // Chủ dự án xóa cột "Bản Claude Code" (cột 11) bằng cách xóa tiêu đề, thêm cột riêng "Khách hàng".
  tb.getRange(1, 11).setValue('Khách hàng');
  tb.getRange(2, 11).setValue('Công ty A');
  const viec = may.goi('dungSheet');
  assert.ok(viec.includes('Trang Thiết bị: thêm cột Bản Claude Code'));
  const tieuDe = tieuDeThietBi(may);
  assert.equal(tieuDe[10], 'Khách hàng');
  assert.equal(tieuDe[tieuDe.length - 1], 'Bản Claude Code');
  assert.equal(tb.giaTri()[1][0], MA_MAY);
  assert.equal(tb.giaTri()[1][10], 'Công ty A');
  // Máy chủ ghi đúng cột theo tiêu đề mới.
  goiPost(may, { v: 1, viec: 'trangThai', maMay: MA_MAY, nonce: 'abcdefghijklmnop', banClaudeCode: '2.1.340' });
  assert.equal(tb.giaTri()[1][tieuDe.length - 1], '2.1.340');
  assert.equal(tb.giaTri()[1][10], 'Công ty A');
  const tq = may.tt.bangTinh.getSheetByName('Tổng quan').giaTri().map((d) => d[0]);
  assert.equal(tq.filter((n) => n === 'Bản mới nhất').length, 1);
});

test('dungSheet: trang không trống có tên lạ không bị xóa', () => {
  const may = napMaMayChu({ thuocTinh: thuocTinhDu() });
  may.tt.bangTinh.getSheetByName('Trang tính1').getRange(1, 1).setValue('ghi chú của cậu');
  may.goi('dungSheet');
  assert.ok(may.tt.bangTinh.getSheetByName('Trang tính1'));
});

test('khiSuaO: sửa tiêu đề, sửa nhiều ô, cột không theo dõi, trang khác', () => {
  const may = napMaMayChu({ thuocTinh: thuocTinhDu() });
  may.goi('dungSheet');
  for (let i = 0; i < 3; i++) {
    goiPost(may, { v: 1, viec: 'xinKichHoat', maMay: 'RVT-0000-0000-000' + i, nonce: 'abcdefghijklmnop' });
  }
  const tb = may.tt.bangTinh.getSheetByName('Thiết bị');
  const nk = () => may.tt.bangTinh.getSheetByName('Nhật ký').giaTri().slice(1).map((d) => d[2] + '|' + d[3]);
  const truoc = nk().length;
  may.goi('khiSuaO', { range: tb.getRange(1, 2), value: 'Tên' });
  assert.match(nk()[truoc], /^Sửa tiêu đề cột\|B1/);
  // Dán Thời hạn cho 3 dòng một lần: ghi "Sửa nhiều ô", mỗi dòng có Ngày bắt đầu và Hết hạn.
  const vung = tb.getRange(2, 18, 3, 1);
  vung.setValues([['7 ngày'], ['30 ngày'], ['Vĩnh viễn']]);
  may.goi('khiSuaO', { range: vung });
  assert.match(nk()[truoc + 1], /^Sửa nhiều ô\|R2:R4/);
  const tv = tb.giaTri();
  assert.deepEqual(tv.slice(1).map((d) => [d[18], d[19]]),
    [['09/12/2026 10:00', '16/12/2026 10:00'], ['09/12/2026 10:00', '08/01/2027 10:00'], ['', '']]);
  // Cột Ghi chú: không ghi Nhật ký.
  const n = nk().length;
  tb.getRange(2, 12).setValue('khách quen');
  may.goi('khiSuaO', { range: tb.getRange(2, 12), value: 'khách quen' });
  assert.equal(nk().length, n);
  // Sửa ở trang Nhật ký: bỏ qua.
  may.goi('khiSuaO', { range: may.tt.bangTinh.getSheetByName('Nhật ký').getRange(2, 1), value: 'x' });
  assert.equal(nk().length, n);
  assert.equal(may.tt.dangGiuKhoa, 0);
  // Ngày bắt đầu gõ sai: giữ chữ đã gõ, ô Hết hạn báo lỗi.
  tb.getRange(3, 19).setValue('hôm qua');
  may.goi('khiSuaO', { range: tb.getRange(3, 19), value: 'hôm qua', oldValue: '09/12/2026 10:00' });
  assert.equal(tb.giaTri()[2][18], 'hôm qua');
  assert.match(tb.giaTri()[2][19], /không đọc được/);
  assert.match(nk()[nk().length - 1], /^Sửa Ngày bắt đầu\|09\/12\/2026 10:00 → hôm qua$/);
});

test('kiemTraMayChu: đủ cấu hình thì không có dòng LỖI; cài đúng hai bộ kích hoạt kể cả chạy hai lần; email thử', () => {
  const may = napMaMayChu({ thuocTinh: thuocTinhDu(), coGiaoDien: true });
  may.goi('kiemTraMayChu');
  const dong = may.goi('kiemTraMayChu');
  assert.ok(!dong.some((d) => d.startsWith('LỖI')), dong.join('\n'));
  assert.ok(dong.some((d) => d.includes('cùng một cặp')));
  assert.deepEqual(may.tt.boKichHoat.map((b) => b.moTa), [
    { ham: 'khiSuaO', loai: ['onEdit'] },
    { ham: 'docBanMoi', loai: ['timeBased', 'everyHours:6'] },
  ]);
  assert.equal(may.tt.email.length, 2);
  assert.equal(may.tt.hopThoai.length, 2, 'hiện hộp thông báo trong Sheet');
  assert.ok(!JSON.stringify(may.tt.hopThoai).includes('PRIVATE KEY'), 'không in khóa riêng');
  assert.ok(!JSON.stringify(may.tt.hopThoai).includes(BI_MAT_THU), 'không in chuỗi bí mật');
});

test('kiemTraMayChu: phát hiện khóa riêng và khóa công khai không cùng cặp, thiếu thuộc tính, chuỗi bí mật ngắn', () => {
  const khac = crypto.generateKeyPairSync('rsa', { modulusLength: 2048 }).publicKey.export({ format: 'jwk' });
  const thuocTinh = Object.assign(thuocTinhDu(), {
    KHOA_CONG_KHAI: JSON.stringify({ Modulus: Buffer.from(khac.n, 'base64url').toString('base64'), Exponent: 'AQAB' }),
    BI_MAT_KEY: 'ngan',
  });
  const dong = napMaMayChu({ thuocTinh }).goi('kiemTraMayChu');
  assert.ok(dong.some((d) => d.startsWith('LỖI') && d.includes('KHÔNG cùng một cặp')), dong.join('\n'));
  assert.ok(dong.some((d) => d.startsWith('LỖI') && d.includes('quá ngắn')));
  assert.match(dong[dong.length - 1], /^CÒN LỖI/);

  const thieu = napMaMayChu().goi('kiemTraMayChu');
  assert.ok(thieu.some((d) => d.includes('KHOA_RIENG_RSA')));
  assert.ok(thieu.some((d) => d.includes('KHOA_CONG_KHAI')));
  assert.ok(thieu.some((d) => d.includes('BI_MAT_KEY')));

  // Khóa PKCS#1 dán mất xuống dòng: vẫn ký được và khớp cặp.
  const pkcs1 = Object.assign(thuocTinhDu(), { KHOA_RIENG_RSA: khoaThu().khoaRiengPkcs1Pem.replace(/\n/g, ' ') });
  const d2 = napMaMayChu({ thuocTinh: pkcs1 }).goi('kiemTraMayChu');
  assert.ok(d2.some((d) => d.includes('PKCS#1')));
  assert.ok(!d2.some((d) => d.startsWith('LỖI')), d2.join('\n'));
});

test('kiemTraMayChu: máy chủ không có BigInt thì báo CHÚ Ý, không báo sai', () => {
  const may = napMaMayChu({ thuocTinh: thuocTinhDu() });
  may.lay('BigInt = undefined');
  const dong = may.goi('kiemTraMayChu');
  assert.ok(dong.some((d) => d.startsWith('CHÚ Ý') && d.includes('BigInt')), dong.join('\n'));
  assert.ok(!dong.some((d) => d.startsWith('LỖI')));
});

function datO(may, nhan, giaTri) {
  const tq = may.tt.bangTinh.getSheetByName('Tổng quan');
  const dong = tq.giaTri().findIndex((d) => d[0] === nhan) + 1;
  tq.getRange(dong, 2).setValue(giaTri);
  may.goi('khiSuaO', { range: tq.getRange(dong, 2), value: giaTri });
}

test('taoMaNgoaiTuyen: máy chưa có dòng → thêm Active; email có key và mã; add-in kiểm được; hạn tối đa 30 ngày', () => {
  const may = napMaMayChu({ thuocTinh: thuocTinhDu() });
  may.goi('kiemTraMayChu');
  may.tt.email = [];
  datO(may, 'Mã máy cần mã ngoại tuyến', MA_MAY.toLowerCase());
  const ma = may.goi('taoMaNgoaiTuyen');
  assert.match(ma, /^AICR1\./);
  const [, nd, ck] = ma.split('.');
  assert.ok(kiemChuKyNhuAddin(nd, ck, khoaThu().khoaCongKhai));
  const noiDung = JSON.parse(Buffer.from(nd, 'base64').toString('utf8'));
  assert.equal(noiDung.loai, 'ngoaiTuyen');
  assert.equal(noiDung.maMay, MA_MAY);
  assert.equal(noiDung.nonce, null);
  assert.equal(noiDung.may.trangThai, 'active');
  assert.equal(noiDung.may.duocDung, true);
  assert.equal(noiDung.may.tinNhan, null);
  assert.equal(noiDung.hieuLucDen, '2027-01-08T03:00:00Z');
  assert.equal(may.tt.email.length, 1);
  assert.ok(may.tt.email[0].body.includes(ma));
  assert.ok(may.tt.email[0].body.includes('Key: ' + keyNhuMayChu(MA_MAY, BI_MAT_THU)));
  const tb = may.tt.bangTinh.getSheetByName('Thiết bị').giaTri();
  assert.equal(tb[1][0], MA_MAY);
  assert.equal(tb[1][5], 'Active');
  assert.equal(tb[1][6], '', 'không ghi Lần cuối dùng');
  // Ô mã máy được xóa sau khi tạo.
  assert.equal(may.tt.bangTinh.getSheetByName('Tổng quan').giaTri().find((d) => d[0] === 'Mã máy cần mã ngoại tuyến')[1], '');
  // Thời hạn 7 ngày: mã hết hiệu lực cùng lúc hết hạn.
  const cotThoiHan = tieuDeThietBi(may).indexOf('Thời hạn') + 1;
  const vung = may.tt.bangTinh.getSheetByName('Thiết bị').getRange(2, cotThoiHan);
  vung.setValue('7 ngày');
  may.goi('khiSuaO', { range: vung, value: '7 ngày' });
  datO(may, 'Mã máy cần mã ngoại tuyến', MA_MAY);
  const ma7 = may.goi('taoMaNgoaiTuyen');
  const nd7 = JSON.parse(Buffer.from(ma7.split('.')[1], 'base64').toString('utf8'));
  assert.equal(nd7.hieuLucDen, '2026-12-16T03:00:00Z');
  assert.equal(nd7.may.hetHan, '2026-12-16T03:00:00Z');
});

test('taoMaNgoaiTuyen: từ chối khi mã máy sai, máy Disabled, máy đã hết hạn', () => {
  const may = napMaMayChu({ thuocTinh: thuocTinhDu(), coGiaoDien: true });
  may.goi('kiemTraMayChu');
  datO(may, 'Mã máy cần mã ngoại tuyến', 'RVT-SAI');
  assert.equal(may.goi('taoMaNgoaiTuyen'), null);
  goiPost(may, { v: 1, viec: 'xinKichHoat', maMay: MA_MAY, nonce: 'abcdefghijklmnop' });
  const tb = may.tt.bangTinh.getSheetByName('Thiết bị');
  tb.getRange(2, 6).setValue('Disabled');
  datO(may, 'Mã máy cần mã ngoại tuyến', MA_MAY);
  assert.equal(may.goi('taoMaNgoaiTuyen'), null);
  assert.match(may.tt.hopThoai[may.tt.hopThoai.length - 1].noiDung, /Disabled/);
  tb.getRange(2, 6).setValue('Active');
  tb.getRange(2, 18).setValue('7 ngày');
  tb.getRange(2, 19).setValue('01/11/2026 08:00');
  assert.equal(may.goi('taoMaNgoaiTuyen'), null);
  assert.match(may.tt.hopThoai[may.tt.hopThoai.length - 1].noiDung, /hết thời hạn/);
  assert.equal(may.tt.dangGiuKhoa, 0);
});

test('docBanMoi: ô link trống thì không đọc; có link thì điền Bản mới nhất và thêm dòng trang Phiên bản (một lần)', () => {
  const may = napMaMayChu({ thuocTinh: thuocTinhDu(), latest: { ma: 200, noiDung: '{"v":1,"phienBan":"v0.2.0","tenFile":"x"}' } });
  may.goi('dungSheet');
  assert.equal(may.goi('docBanMoi'), null);
  datO(may, 'Link latest.json', 'http://khong-https.example/latest.json');
  assert.equal(may.goi('docBanMoi'), null);
  datO(may, 'Link latest.json', 'https://github.com/vi-du/phat-hanh/releases/latest/download/latest.json');
  assert.equal(may.goi('docBanMoi'), '0.2.0');
  assert.equal(may.goi('docBanMoi'), '0.2.0');
  const pb = may.tt.bangTinh.getSheetByName('Phiên bản').giaTri();
  assert.equal(pb.length, 2);
  assert.equal(pb[1][0], '0.2.0');
  assert.equal(may.tt.bangTinh.getSheetByName('Tổng quan').giaTri().find((d) => d[0] === 'Bản mới nhất')[1], '0.2.0');
  may.tt.latest = { ma: 404, noiDung: 'Not Found' };
  may.tt.boNho.clear();
  assert.equal(may.goi('docBanMoi'), null);
  may.tt.latest = { ma: 200, noiDung: '{"phienBan":"không phải số"}' };
  assert.equal(may.goi('docBanMoi'), null);
  assert.equal(may.goi('docLatestJson', '{"v":1,"phienBan":"1.2.3"}'), '1.2.3');
  assert.equal(may.goi('docLatestJson', 'hỏng'), null);
});

test('Nhật ký giữ 5.000 dòng mới nhất (mục 6 #22)', () => {
  const may = napMaMayChu({ thuocTinh: thuocTinhDu() });
  may.goi('dungSheet');
  for (let i = 0; i < 5250; i++) {
    may.goi('ghiNhatKy', '', 'Sự kiện thử', String(i));
  }
  const nk = may.tt.bangTinh.getSheetByName('Nhật ký').giaTri();
  assert.ok(nk.length - 1 <= 5000 + 200, 'không vượt quá 5.000 + 200 dòng');
  assert.ok(nk.length - 1 >= 5000);
  assert.equal(nk[0][0], 'Lúc', 'giữ dòng tiêu đề');
  assert.equal(nk[nk.length - 1][3], '5249', 'giữ dòng mới nhất');
});

test('phong bì trả về sau khi dựng bằng PKCS#1 vẫn mở được', () => {
  const may = napMaMayChu({ thuocTinh: Object.assign(thuocTinhDu(), { KHOA_RIENG_RSA: khoaThu().khoaRiengPkcs1Pem }) });
  may.goi('dungSheet');
  const ra = goiPost(may, { v: 1, viec: 'trangThai', maMay: MA_MAY, nonce: 'abcdefghijklmnop' }).json;
  assert.equal(moPhongBi(ra, khoaThu().khoaCongKhai).may.trangThai, 'choDuyet');
});
