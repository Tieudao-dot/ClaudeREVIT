'use strict';
// Logic thuần (ThuVien.js): làm sạch chuỗi, chống công thức, mã máy, key, ngày giờ, trạng thái, thời hạn, giới hạn số lần.
const test = require('node:test');
const assert = require('node:assert/strict');
const { napMaMayChu } = require('./nap-ma');

const may = napMaMayChu();
const g = may.goi;
const VN = (chu) => g('docNgayGio', chu);

test('lamSachChuoi: bỏ ký tự điều khiển và ký tự đảo chiều, cắt khoảng trắng, cắt độ dài theo ký tự', () => {
  assert.equal(g('lamSachChuoi', '  NGUYEN\u0000VAN\tA-PC \r\n', 100), 'NGUYENVANA-PC');
  assert.equal(g('lamSachChuoi', 'abc‮gpj.exe', 100), 'abcgpj.exe');
  assert.equal(g('lamSachChuoi', 'x'.repeat(150), 100).length, 100);
  // Không cắt đôi ký tự ngoài BMP.
  assert.equal(g('lamSachChuoi', '😀😀😀', 2), '😀😀');
  assert.equal(g('lamSachChuoi', 'dòng 1\ndòng 2', 100, true), 'dòng 1\ndòng 2');
  assert.equal(g('lamSachChuoi', 'dòng 1\ndòng 2', 100), 'dòng 1dòng 2');
  assert.equal(g('lamSachChuoi', 2026, 10), '2026');
  assert.equal(g('lamSachChuoi', { a: 1 }, 10), '');
  assert.equal(g('lamSachChuoi', null, 10), '');
  // Chữ tiếng Việt dựng sẵn và tổ hợp được đưa về một dạng (NFC).
  assert.equal(g('lamSachChuoi', 'Nguyễn', 100), 'Nguyễn');
});

test('chongCongThuc: chuỗi bắt đầu bằng = + - @ được thêm dấu nháy đơn', () => {
  for (const s of ['=HYPERLINK("http://x")', '+1+1', '-2+3', '@SUM(A1)', "=cmd|' /C calc'!A0"]) {
    assert.equal(g('chongCongThuc', s), "'" + s);
  }
  for (const s of ['NGUYENVANA-PC', '0.1.0', '2024, 2026', ' =x', '']) {
    assert.equal(g('chongCongThuc', s), s);
  }
  assert.equal(g('chuoiTuO_', "'=x"), '=x');
});

test('chuanHoaMaMay và kiemNonce', () => {
  assert.equal(g('chuanHoaMaMay', ' rvt-78ed-5f4c-db8a '), 'RVT-78ED-5F4C-DB8A');
  for (const sai of ['RVT-78ED-5F4C', 'RVT-78ED-5F4C-DB8G', 'ABC-78ED-5F4C-DB8A', '', null, 12, 'RVT-78ED-5F4C-DB8A-0000']) {
    assert.equal(g('chuanHoaMaMay', sai), null, String(sai));
  }
  assert.equal(g('kiemNonce', 'abcdefghijklmnop'), 'abcdefghijklmnop');
  assert.equal(g('kiemNonce', 'A'.repeat(64)), 'A'.repeat(64));
  for (const sai of ['ngan', 'A'.repeat(65), 'có dấu cách 123456', 'abc/def+ghi=jklmn', undefined]) {
    assert.equal(g('kiemNonce', sai), null, String(sai));
  }
});

test('chuanHoaKey: chữ thường, thiếu gạch, có khoảng trắng đều nhận; sai chữ hay sai độ dài thì null', () => {
  assert.equal(g('chuanHoaKey', '4lhr-7ltw-tlt5-sxqq'), '4LHR-7LTW-TLT5-SXQQ');
  assert.equal(g('chuanHoaKey', '4LHR7LTWTLT5SXQQ'), '4LHR-7LTW-TLT5-SXQQ');
  assert.equal(g('chuanHoaKey', ' 4LHR 7LTW_TLT5.SXQQ\n'), '4LHR-7LTW-TLT5-SXQQ');
  for (const sai of ['4LHR-7LTW-TLT5-SXQ', '4LHR-7LTW-TLT5-SXQQQ', '0LHR-7LTW-TLT5-SXQQ', 'ILHR-7LTW-TLT5-SXQQ',
    'OLHR-7LTW-TLT5-SXQQ', '1LHR-7LTW-TLT5-SXQQ', 'x'.repeat(65), 42]) {
    assert.equal(g('chuanHoaKey', sai), null, String(sai));
  }
});

test('vietKeyTuByte: 80 bit đầu, nhóm 5 bit, bảng chữ 32 ký tự; nhận byte có dấu kiểu Java', () => {
  assert.equal(g('vietKeyTuByte', new Array(10).fill(0)), '2222-2222-2222-2222');
  assert.equal(g('vietKeyTuByte', new Array(10).fill(255)), 'ZZZZ-ZZZZ-ZZZZ-ZZZZ');
  assert.equal(g('vietKeyTuByte', new Array(10).fill(-1)), 'ZZZZ-ZZZZ-ZZZZ-ZZZZ');
  // 0x08 0x42 ... : bit 00001 00001 00001 00001 … → chữ thứ 1 của bảng là "3".
  const byte = Buffer.from('0842108421084210842108', 'hex');
  assert.equal(g('vietKeyTuByte', Array.from(byte)), '3333-3333-3333-3333');
});

test('soSanhDeuThoiGian', () => {
  assert.equal(g('soSanhDeuThoiGian', 'ABCD', 'ABCD'), true);
  assert.equal(g('soSanhDeuThoiGian', 'ABCD', 'ABCE'), false);
  assert.equal(g('soSanhDeuThoiGian', 'ABCD', 'ABC'), false);
  assert.equal(g('soSanhDeuThoiGian', null, 'ABC'), false);
});

test('ngày giờ: viết và đọc theo giờ Việt Nam; ISO UTC', () => {
  const ms = Date.parse('2026-12-09T17:30:00Z');
  assert.equal(g('vietNgayGio', ms), '10/12/2026 00:30');
  assert.equal(VN('10/12/2026 00:30'), ms);
  assert.equal(VN("'10/12/2026 00:30"), ms);
  assert.equal(VN('1/2/2027'), Date.parse('2027-01-31T17:00:00Z'));
  assert.equal(VN('31/02/2026 10:00'), null);
  assert.equal(VN('13/13/2026'), null);
  assert.equal(VN('2026-12-09'), null);
  assert.equal(VN(''), null);
  assert.equal(VN(new Date(ms)), ms);
  assert.equal(g('vietIsoUtc', ms), '2026-12-09T17:30:00Z');
});

test('docTrangThaiO và chonDongChinh: Disabled thắng, rồi Active, gõ sai = Chờ duyệt', () => {
  assert.equal(g('docTrangThaiO', 'Active'), 'active');
  assert.equal(g('docTrangThaiO', ' active '), 'active');
  assert.equal(g('docTrangThaiO', 'DISABLED'), 'disabled');
  assert.equal(g('docTrangThaiO', 'Actve'), 'choDuyet');
  assert.equal(g('docTrangThaiO', ''), 'choDuyet');
  assert.equal(g('chonDongChinh', ['Chờ duyệt', 'Active', 'Disabled']), 2);
  assert.equal(g('chonDongChinh', ['Chờ duyệt', 'Active', 'Active']), 1);
  assert.equal(g('chonDongChinh', ['x', 'y']), 0);
});

test('docThoiHan, mocBaoTruoc: mốc đã duyệt (mục 6 #1, #2)', () => {
  const j = may.json;
  assert.deepEqual(j(g('docThoiHan', '')), { loai: 'vinhVien' });
  assert.deepEqual(j(g('docThoiHan', 'Vĩnh viễn')), { loai: 'vinhVien' });
  assert.deepEqual(j(g('docThoiHan', '30 ngày')), { loai: 'ngay', soNgay: 30 });
  assert.deepEqual(j(g('docThoiHan', '15 ngày')), { loai: 'ngay', soNgay: 15 });
  assert.deepEqual(j(g('docThoiHan', '0 ngày')), { loai: 'khongHieu' });
  assert.deepEqual(j(g('docThoiHan', 'một tháng')), { loai: 'khongHieu' });
  assert.deepEqual(j(g('mocBaoTruoc', 365)), [30, 7, 1]);
  assert.deepEqual(j(g('mocBaoTruoc', 90)), [15, 7, 1]);
  assert.deepEqual(j(g('mocBaoTruoc', 30)), [7, 3, 1]);
  assert.deepEqual(j(g('mocBaoTruoc', 7)), [3, 1]);
  assert.deepEqual(j(g('mocBaoTruoc', 15)), [7, 3, 1]);
  assert.deepEqual(j(g('mocBaoTruoc', 3)), [1]);
  const cauHinh = may.lay('CAU_HINH');
  assert.deepEqual(j(cauHinh.mocThoiHan.map((m) => m.soNgay)), [7, 30, 90, 365]);
});

test('tinhHan, chuHetHan', () => {
  const bd = '01/12/2026 08:00';
  const han = g('tinhHan', '30 ngày', bd);
  assert.equal(han.hetHanMs, VN(bd) + 30 * 86400000);
  assert.equal(g('chuHetHan', han), '31/12/2026 08:00');
  assert.equal(g('tinhHan', '', bd).vinhVien, true);
  assert.equal(g('chuHetHan', g('tinhHan', '', bd)), '');
  assert.equal(g('tinhHan', '30 ngày', '').thieuBatDau, true);
  assert.equal(g('tinhHan', 'abc', bd).khongHieu, true);
  assert.match(g('chuHetHan', g('tinhHan', 'abc', bd)), /không hợp lệ/);
});

test('soSanhPhienBan', () => {
  const ss = (a, b) => g('soSanhPhienBan', a, b);
  assert.equal(ss('0.1.0', '0.1.0'), 0);
  assert.equal(ss('0.1', '0.1.0'), 0);
  assert.equal(ss('v0.2.0', '0.1.9'), 1);
  assert.equal(ss('0.10.0', '0.9.0'), 1);
  assert.equal(ss('1.0.0', '1.0.0.1'), -1);
  assert.equal(ss('0.2.0-thu1', '0.2.0'), -1);
  assert.equal(ss('0.2.0-thu2', '0.2.0-thu1'), 1);
  assert.equal(ss('abc', '0.1.0'), null);
  assert.equal(ss('', '0.1.0'), null);
  // Cách đánh số YY.M.N (15/12/2026): bản mới hơn bản 0.0.1 cũ; so từng phần số, không so chữ.
  assert.equal(ss('26.12.3', '0.0.1'), 1);
  assert.equal(ss('26.12.3', '26.12.10'), -1);
  assert.equal(ss('26.12.3', '26.2.9'), 1);
  assert.equal(ss('27.1.1', '26.12.99'), 1);
});

test('kiemYeuCau: trường bắt buộc, mã lỗi, bỏ trường lạ (không giữ gì về tài khoản Claude)', () => {
  const j = may.json;
  const dung = { v: 1, viec: 'trangThai', maMay: 'rvt-78ed-5f4c-db8a', nonce: 'abcdefghijklmnop',
    tenMay: ' PC ', userWindows: 'a', phienBan: '0.1.0', doiRevit: ['2026', '2024', '2026', 'abcd', '20277'],
    doiRevitDangChay: 2026, banClaudeCode: '2.1.340', taiKhoanClaude: 'ai@example.invalid', email: 'x@y', goi: 'Max' };
  const kq = j(g('kiemYeuCau', dung));
  assert.deepEqual(kq.yeuCau, { viec: 'trangThai', maMay: 'RVT-78ED-5F4C-DB8A', nonce: 'abcdefghijklmnop', tenMay: 'PC',
    userWindows: 'a', phienBan: '0.1.0', doiRevit: ['2024', '2026'], doiRevitDangChay: '2026', banClaudeCode: '2.1.340' });
  assert.equal(j(g('kiemYeuCau', null)).maLoi, 'YEU_CAU_HONG');
  assert.equal(j(g('kiemYeuCau', [])).maLoi, 'YEU_CAU_HONG');
  assert.equal(j(g('kiemYeuCau', Object.assign({}, dung, { v: 2 }))).maLoi, 'YEU_CAU_HONG');
  assert.equal(j(g('kiemYeuCau', Object.assign({}, dung, { viec: 'xoaHet' }))).maLoi, 'VIEC_LA');
  assert.equal(j(g('kiemYeuCau', Object.assign({}, dung, { maMay: 'RVT-1' }))).maLoi, 'MA_MAY_SAI');
  const thieuNonce = j(g('kiemYeuCau', Object.assign({}, dung, { nonce: undefined })));
  assert.equal(thieuNonce.maLoi, 'NONCE_SAI');
  assert.equal(thieuNonce.maMay, 'RVT-78ED-5F4C-DB8A');
  // daGo không cần nonce (bộ cài không kiểm được chữ ký).
  assert.ok(j(g('kiemYeuCau', { v: '1', viec: 'daGo', maMay: 'RVT-78ED-5F4C-DB8A' })).yeuCau);
  assert.equal(j(g('kiemYeuCau', Object.assign({}, dung, { viec: 'nhapKey' }))).maLoi, 'KEY_SAI_DINH_DANG');
  assert.equal(j(g('kiemYeuCau', Object.assign({}, dung, { viec: 'nhapKey', key: 'abcd' }))).yeuCau.key, 'abcd');
  assert.deepEqual(j(g('kiemYeuCau', { v: 1, viec: 'ping' })), { yeuCau: { viec: 'ping' } });
});

test('tinhViecGhiKhiHoi: chỉ ghi cột máy chủ, ghi Lần cuối dùng tối đa 30 phút một lần, ghi Nhật ký khi đổi', () => {
  const j = may.json;
  const bayGio = Date.parse('2026-12-09T03:00:00Z');
  const yc = { tenMay: 'PC-MOI', userWindows: 'b', phienBan: '0.1.0', doiRevit: ['2024', '2027'], doiRevitDangChay: '2027',
    banClaudeCode: '2.1.340' };
  const dong = { tenMay: 'PC-CU', userWindows: 'a', phienBan: '0.1.0', doiRevit: '2024', doiRevitGanNhat: '2024',
    banClaudeCode: '2.1.340', lanCuoiDung: '09/12/2026 09:50', trangThai: 'Active', ngayKichHoat: '01/12/2026 08:00',
    thoiHan: '', ngayBatDau: '', hetHan: '', daGoLuc: '', thongBao: 'không được đụng', ghiChu: 'không được đụng' };
  const kq = j(g('tinhViecGhiKhiHoi', dong, yc, bayGio));
  assert.deepEqual(kq.ghi, { tenMay: 'PC-MOI', userWindows: 'b', doiRevit: '2024, 2027', doiRevitGanNhat: '2027',
    lanCuoiDung: '09/12/2026 10:00' });
  assert.deepEqual(kq.nhatKy.map((n) => n[0]), ['Mã máy có nhiều tên máy', 'User Windows đổi', 'Đời Revit mới trên máy']);

  // Không có gì đổi, lần cuối cách 10 phút: không ghi gì.
  const yen = Object.assign({}, dong, { tenMay: 'PC-MOI', userWindows: 'b', doiRevit: '2024, 2027', doiRevitGanNhat: '2027' });
  assert.deepEqual(j(g('tinhViecGhiKhiHoi', yen, yc, bayGio)), { ghi: {}, nhatKy: [] });
  // Cách 30 phút: ghi Lần cuối dùng.
  assert.deepEqual(j(g('tinhViecGhiKhiHoi', yen, yc, bayGio + 20 * 60000)).ghi, { lanCuoiDung: '09/12/2026 10:20' });
  // Ô Đã gỡ lúc có chữ: xóa khi máy dùng lại.
  const daGo = Object.assign({}, yen, { daGoLuc: '08/12/2026 10:00 (0.1.0)' });
  assert.equal(j(g('tinhViecGhiKhiHoi', daGo, yc, bayGio)).ghi.daGoLuc, '');
});

test('tinhViecGhiTheoO: Ngày kích hoạt, Ngày bắt đầu thiếu, Hết hạn lệch', () => {
  const j = may.json;
  const bayGio = Date.parse('2026-12-09T03:00:00Z');
  assert.deepEqual(j(g('tinhViecGhiTheoO', { trangThai: 'Active', ngayKichHoat: '', thoiHan: '30 ngày', ngayBatDau: '',
    hetHan: '' }, bayGio)), { ngayKichHoat: '09/12/2026 10:00', ngayBatDau: '09/12/2026 10:00', hetHan: '08/01/2027 10:00' });
  assert.deepEqual(j(g('tinhViecGhiTheoO', { trangThai: 'Chờ duyệt', ngayKichHoat: '', thoiHan: 'Vĩnh viễn', ngayBatDau: 'x',
    hetHan: 'cũ' }, bayGio)), { hetHan: '' });
});

test('dungPhanMay: trạng thái, hạn, được dùng, tin nhắn chỉ cho máy Active', () => {
  const j = may.json;
  const bam = (s) => require('node:crypto').createHash('sha256').update(s, 'utf8').digest('hex');
  const tq = { banMoiNhat: '', banToiThieu: '' };
  const bayGio = Date.parse('2026-12-09T03:00:00Z');
  assert.deepEqual(j(g('dungPhanMay', null, tq, bayGio, bam)), { trangThai: 'choDuyet', daXinLuc: null, kichHoatLuc: null,
    hetHan: null, thoiHanNgay: null, baoTruocNgay: [], daHetHan: false, duocDung: false, capNhat: null, tinNhan: null, skill: null,
    phienBanMoiNhat: null, tinhNang: null });
  const dong = { trangThai: 'Active', ngayXin: '01/12/2026 08:00', ngayKichHoat: '01/12/2026 09:00', thoiHan: '7 ngày',
    ngayBatDau: '02/12/2026 10:00', thongBao: '  Chào cậu\ngia hạn nhé  ', phienBan: '0.1.0', capNhatLenBan: '', kieuThongBao: '' };
  const m = j(g('dungPhanMay', dong, tq, bayGio, bam));
  assert.equal(m.trangThai, 'active');
  assert.equal(m.daXinLuc, '2026-12-01T01:00:00Z');
  assert.equal(m.hetHan, '2026-12-09T03:00:00Z');
  assert.equal(m.thoiHanNgay, 7);
  assert.deepEqual(m.baoTruocNgay, [3, 1]);
  assert.equal(m.daHetHan, true, 'đúng lúc hết hạn là hết hạn');
  assert.equal(m.duocDung, false);
  assert.deepEqual(m.tinNhan, { noiDung: 'Chào cậu\ngia hạn nhé', ma: bam('Chào cậu\ngia hạn nhé').substring(0, 16) });
  const truoc = j(g('dungPhanMay', dong, tq, bayGio - 1000, bam));
  assert.equal(truoc.duocDung, true);
  const disabled = j(g('dungPhanMay', Object.assign({}, dong, { trangThai: 'Disabled' }), tq, bayGio - 1000, bam));
  assert.equal(disabled.duocDung, false);
  assert.equal(disabled.tinNhan, null);
  // Tin nhắn dài hơn 500 ký tự (mục 6 #16) bị cắt.
  const dai = j(g('dungPhanMay', Object.assign({}, dong, { thongBao: 'a'.repeat(600) }), tq, bayGio - 1000, bam));
  assert.equal(dai.tinNhan.noiDung.length, 500);
});

test('hanMaNgoaiTuyen: tối đa 30 ngày (mục 6 #24), không quá Hết hạn', () => {
  const bayGio = Date.parse('2026-12-09T03:00:00Z');
  const ngay = 86400000;
  assert.equal(g('hanMaNgoaiTuyen', null, bayGio), bayGio + 30 * ngay);
  assert.equal(g('hanMaNgoaiTuyen', bayGio + 365 * ngay, bayGio), bayGio + 30 * ngay);
  assert.equal(g('hanMaNgoaiTuyen', bayGio + 5 * ngay, bayGio), bayGio + 5 * ngay);
});

test('demTrongCuaSo, lanDauTrongKhoang: đếm theo cửa sổ, hết cửa sổ thì đếm lại', () => {
  const kho = new Map();
  const boNho = { get: (k) => (kho.has(k) ? kho.get(k) : null), put: (k, v) => kho.set(k, v) };
  const t0 = Date.parse('2026-12-09T03:00:00Z');
  for (let i = 0; i < 3; i++) {
    assert.equal(g('demTrongCuaSo', boNho, 'x', 3, 3600, t0 + i), true);
  }
  assert.equal(g('demTrongCuaSo', boNho, 'x', 3, 3600, t0 + 10), false);
  assert.equal(g('demTrongCuaSo', boNho, 'y', 3, 3600, t0 + 10), true, 'tên khác đếm riêng');
  assert.equal(g('demTrongCuaSo', boNho, 'x', 3, 3600, t0 + 3600 * 1000), true, 'giờ sau đếm lại');
  assert.equal(g('lanDauTrongKhoang', boNho, 'k', 60), true);
  assert.equal(g('lanDauTrongKhoang', boNho, 'k', 60), false);
});

test('chuCot và công thức Sheet', () => {
  assert.equal(g('chuCot', 1), 'A');
  assert.equal(g('chuCot', 26), 'Z');
  assert.equal(g('chuCot', 27), 'AA');
  assert.equal(g('chuCot', 52), 'AZ');
  assert.equal(g('chuCot', 703), 'AAA');
  const ct = g('congThucConLai', 'T', 5);
  assert.match(ct, /^=IF\(T5="","",IFERROR\(/);
  assert.match(ct, /"Hết hạn"/);
  assert.match(ct, /ROUNDUP\(/);
  assert.ok(!/T6|T4/.test(ct));
  assert.match(g('congThucLauKhongDung', 'G', 7), /^=AND\(LEN\(\$G2\)>=16,IFERROR\(NOW\(\)-.*>7,FALSE\)\)$/);
});
