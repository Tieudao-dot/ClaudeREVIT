'use strict';
// Thử lách máy chủ quản lý thiết bị (bước test, nhánh rvt/qltb-may-chu-test): mỗi ca là một cách người lạ, khách hay
// một máy khác có thể thử để được dùng mà không được duyệt, làm bẩn Sheet, dò key hay đọc bí mật. Phía "add-in" ở đây
// làm ĐỦ các bước kiểm của giao-thuc.md mục 4.1 và mục 8 (không chỉ kiểm chữ ký), viết độc lập bằng node:crypto.
const test = require('node:test');
const assert = require('node:assert/strict');
const crypto = require('node:crypto');
const { napMaMayChu, khoaThu, thuocTinhDu, BI_MAT_THU, kiemChuKyNhuAddin, keyNhuMayChu, goiPost, goiGet } =
  require('./nap-ma');

const MA_A = 'RVT-78ED-5F4C-DB8A';
const MA_B = 'RVT-1111-2222-3333';
const PHUT = 60000;
const NGAY = 86400000;
let demNonce = 0;
const nonceMoi = () => 'nonce-lach-' + String(++demNonce).padStart(8, '0');

function mayChuMoi(tuyChon) {
  const may = napMaMayChu(Object.assign({ thuocTinh: thuocTinhDu() }, tuyChon || {}));
  may.goi('kiemTraMayChu');
  may.tt.email = [];
  return may;
}

function yeuCau(viec, them) {
  return Object.assign({ v: 1, viec, maMay: MA_A, nonce: nonceMoi(), tenMay: 'MAY-THU', userWindows: 'nguoithu',
    phienBan: '0.1.0', doiRevit: ['2026'], doiRevitDangChay: '2026', banClaudeCode: '2.1.340' }, them || {});
}

// ---------- Phía add-in theo giao-thuc.md ----------

/**
 * Mục 4.1, đủ 6 bước. ky: { maMay, nonce, viec } là lời gọi vừa gửi (nonce null với daGo). Trả { noiDung } hoặc
 * { loiKhongKy } hoặc { bo: lý do }.
 */
function moNhuAddin(traLoi, ky, khoaCongKhai) {
  const khoa = khoaCongKhai || khoaThu().khoaCongKhai;
  if (traLoi && typeof traLoi === 'object' && traLoi.loi !== undefined && traLoi.noiDung === undefined) {
    return { loiKhongKy: true };
  }
  if (!traLoi || traLoi.v !== 1 || typeof traLoi.noiDung !== 'string' || typeof traLoi.chuKy !== 'string' ||
      !/^[A-Za-z0-9+/]*={0,2}$/.test(traLoi.noiDung)) {
    return { bo: 'dang' };
  }
  if (!kiemChuKyNhuAddin(traLoi.noiDung, traLoi.chuKy, khoa)) {
    return { bo: 'chuKy' };
  }
  let nd;
  try {
    nd = JSON.parse(new TextDecoder('utf-8', { fatal: true }).decode(Buffer.from(traLoi.noiDung, 'base64')));
  } catch (loi) {
    return { bo: 'giai' };
  }
  if (nd.v !== 1 || nd.maMay !== ky.maMay) {
    return { bo: 'maMay' };
  }
  if (ky.nonce !== null && (nd.nonce !== ky.nonce || nd.loai !== ky.viec)) {
    return { bo: 'nonce' };
  }
  return { noiDung: nd };
}

/** Gửi POST như add-in rồi mở bằng moNhuAddin. */
function hoi(may, than) {
  const { json } = goiPost(may, than);
  assert.equal(may.tt.dangGiuKhoa, 0, 'phải nhả khóa LockService');
  const kq = moNhuAddin(json, { maMay: than.maMay, nonce: than.nonce === undefined ? null : than.nonce, viec: than.viec });
  return Object.assign({ json }, kq);
}

/** Mục 8: kiểm mã ngoại tuyến như add-in. daLuu: lucMayChu (ISO) của trạng thái đã lưu, hoặc null. */
function kiemMaNgoaiTuyen(chu, maMay, bayGioMs, daLuu) {
  const phan = chu.replace(/\s+/g, '').split('.');
  if (phan.length !== 3 || phan[0] !== 'AICR1') {
    return 'dang';
  }
  const mo = moNhuAddin({ v: 1, noiDung: phan[1], chuKy: phan[2] }, { maMay, nonce: null, viec: 'ngoaiTuyen' });
  if (!mo.noiDung) {
    return mo.bo || 'khongKy';
  }
  const nd = mo.noiDung;
  if (nd.loai !== 'ngoaiTuyen' || nd.nonce !== null) {
    return 'loai';
  }
  if (!(bayGioMs < Date.parse(nd.hieuLucDen))) {
    return 'hetHieuLuc';
  }
  if (daLuu !== null && !(Date.parse(nd.lucMayChu) > Date.parse(daLuu))) {
    return 'cu';
  }
  return 'dat';
}

function trangThietBi(may) {
  const tv = may.tt.bangTinh.getSheetByName('Thiết bị').giaTri();
  return tv.slice(1).map((dong) => Object.fromEntries(tv[0].map((h, i) => [h, dong[i]])));
}

function suKien(may) {
  return may.tt.bangTinh.getSheetByName('Nhật ký').giaTri().slice(1).map((d) => d[2]);
}

function suaO(may, soDongMay, tieuDe, giaTri) {
  const trang = may.tt.bangTinh.getSheetByName('Thiết bị');
  const vung = trang.getRange(soDongMay + 1, trang.giaTri()[0].indexOf(tieuDe) + 1);
  vung.setValue(giaTri);
  may.goi('khiSuaO', { range: vung, value: giaTri });
}

function datOTongQuan(may, nhan, giaTri) {
  const tq = may.tt.bangTinh.getSheetByName('Tổng quan');
  const dong = tq.giaTri().findIndex((d) => d[0] === nhan) + 1;
  tq.getRange(dong, 2).setValue(giaTri);
  may.goi('khiSuaO', { range: tq.getRange(dong, 2), value: giaTri });
}

/** Mọi ô có công thức trên mọi trang (trừ công thức Còn lại máy chủ tự đặt). */
function cacCongThucLa(may) {
  const ra = [];
  may.tt.bangTinh.getSheets().forEach((trang) => {
    trang.o.forEach((dong, d) => dong.forEach((o, c) => {
      if (o.f !== '' && !(trang.ten === 'Thiết bị' && o.f.startsWith('=IF('))) {
        ra.push(trang.ten + '!' + (d + 1) + ':' + (c + 1) + ' ' + o.f);
      }
    }));
  });
  return ra;
}

// ---------- 1. Chữ ký ----------

test('lách chữ ký: không chữ ký, chữ ký rỗng, sửa một ký tự nội dung hay một byte chữ ký, base64 kiểu link, khóa khác', () => {
  const may = mayChuMoi();
  const yc = yeuCau('xinKichHoat');
  const goc = hoi(may, yc);
  assert.ok(goc.noiDung, 'phong bì thật phải mở được');
  const ky = { maMay: yc.maMay, nonce: yc.nonce, viec: yc.viec };
  const thu = (traLoi) => moNhuAddin(traLoi, ky);

  assert.equal(thu({ v: 1, noiDung: goc.json.noiDung }).bo, 'dang');
  assert.equal(thu({ v: 1, noiDung: goc.json.noiDung, chuKy: '' }).bo, 'chuKy');
  assert.equal(thu(Object.assign({}, goc.json, { v: 2 })).bo, 'dang');
  // Đổi từng ký tự base64 ở vài vị trí của nội dung.
  for (const viTri of [0, 10, 57, goc.json.noiDung.length - 5]) {
    const kyTu = goc.json.noiDung[viTri];
    const noiDung = goc.json.noiDung.substring(0, viTri) + (kyTu === 'A' ? 'B' : 'A') + goc.json.noiDung.substring(viTri + 1);
    assert.equal(thu({ v: 1, noiDung, chuKy: goc.json.chuKy }).bo, 'chuKy', 'đổi ký tự ' + viTri);
  }
  // Sửa một byte chữ ký, và thêm byte.
  for (const viTri of [0, 128, 255]) {
    const b = Buffer.from(goc.json.chuKy, 'base64');
    b[viTri] ^= 0x01;
    assert.equal(thu({ v: 1, noiDung: goc.json.noiDung, chuKy: b.toString('base64') }).bo, 'chuKy');
  }
  assert.equal(thu({ v: 1, noiDung: goc.json.noiDung,
    chuKy: Buffer.concat([Buffer.from(goc.json.chuKy, 'base64'), Buffer.from([0])]).toString('base64') }).bo, 'chuKy');
  // Nội dung viết lại bằng base64 kiểu link hay có khoảng trắng: bước 2 loại.
  assert.equal(thu({ v: 1, noiDung: goc.json.noiDung.replace(/\+/g, '-').replace(/\//g, '_') + '-', chuKy: goc.json.chuKy }).bo, 'dang');
  assert.equal(thu({ v: 1, noiDung: ' ' + goc.json.noiDung, chuKy: goc.json.chuKy }).bo, 'dang');
  // Kẻ giả tự ký bằng khóa của mình một nội dung "active".
  const khoaGia = crypto.generateKeyPairSync('rsa', { modulusLength: 2048 });
  const noiDungGia = Object.assign({}, goc.noiDung, { may: Object.assign({}, goc.noiDung.may, { trangThai: 'active', duocDung: true }) });
  const ndGia = Buffer.from(JSON.stringify(noiDungGia), 'utf8').toString('base64');
  const ckGia = crypto.sign('sha256', Buffer.from(ndGia, 'ascii'), { key: khoaGia.privateKey, padding: crypto.constants.RSA_PKCS1_PADDING });
  assert.equal(thu({ v: 1, noiDung: ndGia, chuKy: ckGia.toString('base64') }).bo, 'chuKy');
  // Lỗi không ký giả làm "active": add-in chỉ coi là "chưa sẵn sàng", không đọc gì trong đó.
  assert.deepEqual(thu({ v: 1, loi: { maLoi: 'CHUA_CAU_HINH' }, may: { trangThai: 'active' } }), { loiKhongKy: true });
});

test('lách mã máy và phát lại: phong bì của máy khác, phong bì cũ, phong bì của việc khác đều bị bỏ', () => {
  const may = mayChuMoi();
  // Máy B được Active; khách máy A chép trả lời của máy B.
  hoi(may, yeuCau('nhapKey', { maMay: MA_B, key: keyNhuMayChu(MA_B, BI_MAT_THU) }));
  const ycB = yeuCau('trangThai', { maMay: MA_B });
  const traLoiB = goiPost(may, ycB).json;
  assert.equal(moNhuAddin(traLoiB, { maMay: MA_B, nonce: ycB.nonce, viec: 'trangThai' }).noiDung.may.trangThai, 'active');
  assert.equal(moNhuAddin(traLoiB, { maMay: MA_A, nonce: ycB.nonce, viec: 'trangThai' }).bo, 'maMay', 'chép trả lời của máy khác');

  // Máy A Active, lưu một phong bì; chủ dự án khóa máy; khách phát lại phong bì cũ cho lần hỏi mới.
  hoi(may, yeuCau('nhapKey', { key: keyNhuMayChu(MA_A, BI_MAT_THU) }));
  const ycCu = yeuCau('trangThai');
  const cu = goiPost(may, ycCu).json;
  assert.equal(moNhuAddin(cu, { maMay: MA_A, nonce: ycCu.nonce, viec: 'trangThai' }).noiDung.may.duocDung, true);
  suaO(may, 2, 'Trạng thái', 'Disabled');
  may.tt.gio += 61 * PHUT;
  const ycMoi = yeuCau('trangThai');
  assert.equal(moNhuAddin(cu, { maMay: MA_A, nonce: ycMoi.nonce, viec: 'trangThai' }).bo, 'nonce', 'phát lại phong bì cũ');
  const moi = hoi(may, ycMoi);
  assert.equal(moi.noiDung.may.trangThai, 'disabled');
  // Phong bì của việc khác (xinKichHoat) cùng nonce: sai loai.
  const ycXin = yeuCau('xinKichHoat');
  const traLoiXin = goiPost(may, ycXin).json;
  assert.equal(moNhuAddin(traLoiXin, { maMay: MA_A, nonce: ycXin.nonce, viec: 'trangThai' }).bo, 'nonce');
  // Mã máy gửi chữ thường: máy chủ trả mã chuẩn chữ hoa, add-in (luôn gửi chữ hoa) so khớp.
  const ycThuong = yeuCau('trangThai', { maMay: MA_A.toLowerCase() });
  const traLoiThuong = goiPost(may, ycThuong).json;
  assert.ok(moNhuAddin(traLoiThuong, { maMay: MA_A, nonce: ycThuong.nonce, viec: 'trangThai' }).noiDung);
});

// ---------- 2. Giờ ----------

test('lách giờ: trường giờ, trạng thái, hạn khách tự gửi lên bị bỏ; hạn tính theo đồng hồ máy chủ; đúng lúc hết hạn là hết', () => {
  const may = mayChuMoi();
  const gia = hoi(may, yeuCau('trangThai', { lucMayChu: '2099-01-01T00:00:00Z', trangThai: 'active', hetHan: null,
    duocDung: true, thoiHan: 'Vĩnh viễn', may: { trangThai: 'active' }, ketQua: 'ok' }));
  assert.equal(gia.noiDung.lucMayChu, '2026-12-09T03:00:00Z');
  assert.equal(gia.noiDung.may.trangThai, 'choDuyet');
  assert.equal(gia.noiDung.may.duocDung, false);
  assert.equal(trangThietBi(may).length, 0);

  hoi(may, yeuCau('xinKichHoat', { trangThai: 'Active', thoiHan: 'Vĩnh viễn', ngayBatDau: '01/01/2099 00:00' }));
  const dong = trangThietBi(may)[0];
  assert.equal(dong['Trạng thái'], 'Chờ duyệt');
  assert.equal(dong['Thời hạn'], '');
  assert.equal(dong['Ngày bắt đầu'], '');
  suaO(may, 1, 'Trạng thái', 'Active');
  suaO(may, 1, 'Thời hạn', '7 ngày');
  may.tt.gio += 7 * NGAY - 1000;
  assert.equal(hoi(may, yeuCau('trangThai')).noiDung.may.duocDung, true);
  may.tt.gio += 1000;
  const het = hoi(may, yeuCau('trangThai', { lucMayChu: '2026-12-01T00:00:00Z' }));
  assert.equal(het.noiDung.lucMayChu, '2026-12-16T03:00:00Z');
  assert.equal(het.noiDung.may.hetHan, '2026-12-16T03:00:00Z');
  assert.equal(het.noiDung.may.daHetHan, true, 'đúng lúc hết hạn là hết hạn');
  assert.equal(het.noiDung.may.duocDung, false);
});

test('khóa bận và Ngày bắt đầu còn trống: trả hạn tính từ lúc này, không trả "vĩnh viễn"', () => {
  const may = mayChuMoi();
  hoi(may, yeuCau('nhapKey', { key: keyNhuMayChu(MA_A, BI_MAT_THU) }));
  // Chủ dự án chọn Thời hạn mà bộ kích hoạt sửa ô không chạy (Ngày bắt đầu trống), và lượt hỏi không lấy được khóa.
  const trang = may.tt.bangTinh.getSheetByName('Thiết bị');
  trang.getRange(2, trang.giaTri()[0].indexOf('Thời hạn') + 1).setValue('30 ngày');
  may.tt.khoaBan = true;
  const kq = hoi(may, yeuCau('trangThai'));
  assert.equal(kq.noiDung.ketQua, 'ok');
  assert.equal(kq.noiDung.may.hetHan, '2027-01-08T03:00:00Z');
  assert.equal(kq.noiDung.may.thoiHanNgay, 30);
  assert.deepEqual(kq.noiDung.may.baoTruocNgay, [7, 3, 1]);
  assert.equal(trangThietBi(may)[0]['Ngày bắt đầu'], '', 'khóa bận: không ghi');
  may.tt.khoaBan = false;
  const lanSau = hoi(may, yeuCau('trangThai'));
  assert.equal(lanSau.noiDung.may.hetHan, '2027-01-08T03:00:00Z');
  assert.equal(trangThietBi(may)[0]['Ngày bắt đầu'], '09/12/2026 10:00');
});

// ---------- 3. Key ----------

test('lách key: key sai, key máy khác, gõ biến thể, chữ dễ nhầm, chữ toàn khổ, kiểu sai; không thêm dòng, không ghi key', () => {
  const may = mayChuMoi();
  const keyA = keyNhuMayChu(MA_A, BI_MAT_THU);
  const keyB = keyNhuMayChu(MA_B, BI_MAT_THU);
  const maLoi = (key, them) => hoi(may, yeuCau('nhapKey', Object.assign({ key }, them || {}))).noiDung.maLoi;
  assert.equal(maLoi(keyB), 'KEY_SAI', 'key của máy khác');
  // Một chữ sai.
  const motChuSai = keyA.substring(0, 18) + (keyA[18] === 'Z' ? 'Y' : 'Z');
  assert.equal(maLoi(motChuSai), 'KEY_SAI');
  // Sai dạng: chữ 0 / O / 1 / I không có trong bảng, thiếu chữ, thừa chữ, chữ toàn khổ, kiểu không phải chuỗi, quá dài.
  for (const k of [keyA.replace(/[2-9A-Z]/, '0'), keyA.replace(/[2-9A-Z]/, 'O'), keyA.replace(/[2-9A-Z]/, 'I'),
    keyA.replace(/[2-9A-Z]/, '1'), keyA.substring(0, 18), keyA + 'A', keyA.replace(/[A-Z2-9]/g, (c) => String.fromCharCode(c.charCodeAt(0) + 0xfee0)),
    12345678, null, ['ABCD'], { key: keyA }, 'A'.repeat(65), '=' + keyA, keyA.replace(/-/g, '/')]) {
    assert.equal(maLoi(k), 'KEY_SAI_DINH_DANG', JSON.stringify(k));
  }
  assert.equal(trangThietBi(may).length, 0, 'key sai không thêm dòng');
  assert.ok(!suKien(may).length, 'key sai không ghi Nhật ký');
  // Gõ biến thể của key đúng: đều nhận (máy chủ chuẩn hóa).
  const bienThe = [keyA.toLowerCase(), keyA.replace(/-/g, ''), ' ' + keyA.replace(/-/g, ' ') + ' ', keyA.replace(/-/g, '.'),
    keyA.replace(/-/g, '_'), keyA.toLowerCase().replace(/-/g, ' - ')];
  for (const k of bienThe) {
    const kq = hoi(may, yeuCau('nhapKey', { maMay: 'RVT-ABCD-0000-' + String(bienThe.indexOf(k)).padStart(4, '0'), key: k }));
    assert.equal(kq.noiDung.maLoi, 'KEY_SAI', 'key máy A không mở máy khác: ' + k);
  }
  for (const k of bienThe) {
    assert.equal(maLoi(k), null, 'biến thể ' + JSON.stringify(k));
  }
  assert.equal(trangThietBi(may).length, 1);
  assert.equal(trangThietBi(may)[0]['Trạng thái'], 'Active');
  // Không ô nào, không dòng Nhật ký nào chứa key.
  const tatCa = JSON.stringify(may.tt.bangTinh.getSheets().map((t) => t.giaTri()));
  assert.ok(!tatCa.includes(keyA) && !tatCa.includes(keyA.replace(/-/g, '')), 'Sheet không chứa key');
});

test('dò key liên tục: 10 lần mỗi máy mỗi giờ; sai dạng không tính lượt; máy khác không bị ảnh hưởng; giờ sau dùng lại được', () => {
  const may = mayChuMoi();
  const keyA = keyNhuMayChu(MA_A, BI_MAT_THU);
  for (let i = 0; i < 20; i++) {
    assert.equal(hoi(may, yeuCau('nhapKey', { key: 'x' + i })).noiDung.maLoi, 'KEY_SAI_DINH_DANG');
  }
  const bang = '23456789ABCDEFGHJKLMNPQRSTUVWXYZ';
  const ketQua = [];
  for (let i = 0; i < 15; i++) {
    const doan = bang[i] + bang[i] + bang[i] + bang[i];
    ketQua.push(hoi(may, yeuCau('nhapKey', { key: [doan, doan, doan, doan].join('-') })).noiDung.maLoi);
  }
  assert.deepEqual(ketQua, new Array(10).fill('KEY_SAI').concat(new Array(5).fill('QUA_GIOI_HAN')));
  assert.equal(hoi(may, yeuCau('nhapKey', { key: keyA })).noiDung.maLoi, 'QUA_GIOI_HAN', 'hết lượt: key đúng cũng chờ');
  assert.equal(hoi(may, yeuCau('nhapKey', { maMay: MA_B, key: keyNhuMayChu(MA_B, BI_MAT_THU) })).noiDung.maLoi, null);
  assert.equal(trangThietBi(may).length, 1, 'chỉ máy B có dòng');
  may.tt.gio += 60 * PHUT;
  assert.equal(hoi(may, yeuCau('nhapKey', { key: keyA })).noiDung.may.trangThai, 'active');
});

// ---------- 4. Gọi dồn dập ----------

test('gọi dồn dập: một máy xin 50 lần = một dòng, một email mỗi 30 phút; 31 máy mới trong giờ thì máy thứ 31 bị từ chối', () => {
  const may = mayChuMoi();
  for (let i = 0; i < 50; i++) {
    const kq = hoi(may, yeuCau('xinKichHoat'));
    assert.equal(kq.noiDung.ketQua, 'ok');
    assert.equal(kq.noiDung.daGuiEmail, i === 0);
  }
  assert.equal(trangThietBi(may).length, 1);
  assert.equal(may.tt.email.length, 1);
  for (let i = 1; i < 30; i++) {
    hoi(may, yeuCau('xinKichHoat', { maMay: 'RVT-0000-0000-' + String(i).padStart(4, '0') }));
  }
  assert.equal(trangThietBi(may).length, 30);
  assert.equal(may.tt.email.length, 10, 'tối đa 10 email mỗi giờ');
  const thu31 = hoi(may, yeuCau('xinKichHoat', { maMay: 'RVT-0000-0000-9999' }));
  assert.equal(thu31.noiDung.maLoi, 'QUA_GIOI_HAN');
  assert.equal(thu31.noiDung.may.trangThai, 'choDuyet');
  assert.equal(thu31.noiDung.may.daXinLuc, null, 'chưa có dòng: thẻ không ghi "Đã gửi yêu cầu"');
  assert.equal(trangThietBi(may).length, 30);
  // Máy đã có dòng vẫn xin lại được khi đủ 30 máy mới.
  assert.equal(hoi(may, yeuCau('xinKichHoat')).noiDung.ketQua, 'ok');
});

test('gọi dồn dập báo gỡ cài đặt: một dòng Nhật ký mỗi 10 phút mỗi máy; máy lạ không thêm dòng; không đổi trạng thái', () => {
  const may = mayChuMoi();
  hoi(may, yeuCau('nhapKey', { key: keyNhuMayChu(MA_A, BI_MAT_THU) }));
  const truoc = suKien(may).length;
  for (let i = 0; i < 30; i++) {
    goiPost(may, { v: 1, viec: 'daGo', maMay: MA_A, phienBan: '0.1.0' });
    goiGet(may, { viec: 'daGo', maMay: MA_A, phienBan: '0.1.0' });
    goiGet(may, { viec: 'daGo', maMay: 'RVT-0000-0000-' + String(i).padStart(4, '0') });
  }
  assert.equal(suKien(may).length - truoc, 1);
  assert.equal(trangThietBi(may).length, 1);
  assert.equal(trangThietBi(may)[0]['Trạng thái'], 'Active');
  assert.match(trangThietBi(may)[0]['Đã gỡ lúc'], /^09\/12\/2026 10:00/);
});

test('báo gỡ lúc khóa bận: trả BAN và lần báo lại ngay sau đó vẫn được ghi (không bị chống trùng nuốt)', () => {
  const may = mayChuMoi();
  hoi(may, yeuCau('nhapKey', { key: keyNhuMayChu(MA_A, BI_MAT_THU) }));
  may.tt.khoaBan = true;
  const ban = hoi(may, { v: 1, viec: 'daGo', maMay: MA_A, phienBan: '0.1.0' });
  assert.equal(ban.noiDung.maLoi, 'BAN');
  assert.equal(trangThietBi(may)[0]['Đã gỡ lúc'], '');
  may.tt.khoaBan = false;
  may.tt.gio += PHUT;
  hoi(may, { v: 1, viec: 'daGo', maMay: MA_A, phienBan: '0.1.0' });
  assert.equal(trangThietBi(may)[0]['Đã gỡ lúc'], '09/12/2026 10:01 (0.1.0)');
});

test('gửi email lỗi (hết hạn mức của Google giữa chừng): vẫn trả lời ok có ký, dòng đã có, Nhật ký ghi lỗi', () => {
  const may = mayChuMoi();
  may.ctx.MailApp.sendEmail = () => { throw new Error('Service invoked too many times for one day: email.'); };
  const kq = hoi(may, yeuCau('xinKichHoat'));
  assert.equal(kq.noiDung.ketQua, 'ok');
  assert.equal(kq.noiDung.daGuiEmail, false);
  assert.equal(kq.noiDung.may.trangThai, 'choDuyet');
  assert.equal(trangThietBi(may).length, 1);
  assert.ok(suKien(may).includes('Không gửi được email xin kích hoạt'));
  assert.ok(!suKien(may).includes('Đã gửi email xin kích hoạt'));
});

// ---------- 5. Chống công thức, chuỗi lạ ----------

test('chống công thức: = + - @, tab, xuống dòng, ký tự đảo chiều, BOM, nửa cặp UTF-16 ở mọi trường chữ; không ô nào thành công thức', () => {
  const may = mayChuMoi();
  const doc = [
    ['=HYPERLINK("http://ke-xau.invalid","XSS")', '=HYPERLINK("http://ke-xau.invalid","XSS")'],
    ['+1+1', '+1+1'], ['-1+1', '-1+1'], ['@SUM(A1:A2)', '@SUM(A1:A2)'],
    ['\t=1+1', '=1+1'], ['\n=1+1', '=1+1'], ['\r\n+cmd', '+cmd'], ['  =IMPORTXML("http://ke-xau.invalid")', '=IMPORTXML("http://ke-xau.invalid")'],
    ['\u202e=1+1', '=1+1'], ['\ufeff=1+1', '=1+1'], ['\u2028=1+1', '=1+1'], ['ab\ud800cd', 'abcd'],
    ['Máy\u0000Kế\u0007Toán', 'MáyKếToán'], ['Ma\u0301y', 'M\u00e1y'], ['😀'.repeat(150), '😀'.repeat(100)],
  ];
  doc.forEach(([vao, mongDoi], i) => {
    const maMay = 'RVT-0000-0000-' + String(i).padStart(4, '0');
    const kq = hoi(may, yeuCau('xinKichHoat', { maMay, tenMay: vao, userWindows: vao, phienBan: vao, banClaudeCode: vao,
      doiRevit: [vao, '2026'], doiRevitDangChay: vao }));
    assert.equal(kq.noiDung.ketQua, 'ok', JSON.stringify(vao));
    const dong = trangThietBi(may).find((d) => d['Mã máy'] === maMay);
    assert.equal(dong['Tên máy'], mongDoi, 'Tên máy ' + JSON.stringify(vao));
    assert.equal(dong['User Windows'], mongDoi, 'User Windows ' + JSON.stringify(vao));
    assert.equal(dong['Đời Revit'], '2026');
    assert.equal(dong['Đời Revit gần nhất'], '');
  });
  assert.deepEqual(cacCongThucLa(may), []);
  const tatCa = JSON.stringify(may.tt.bangTinh.getSheets().map((t) => t.giaTri()));
  assert.ok(!/[\u0000-\u0009\u000b-\u001f\u202e\ufeff\u2028]/.test(tatCa.replace(/\\[nrt"\\/]/g, '')), 'không còn ký tự điều khiển');
  // Email cho chủ dự án: tiêu đề một dòng.
  may.tt.email.forEach((thu) => assert.ok(!/[\r\n]/.test(thu.subject), thu.subject));
});

test('chuỗi quá dài, thân quá dài: cắt ở 100 / 32 ký tự; thân trên 8.192 ký tự bị từ chối, không thêm dòng', () => {
  const may = mayChuMoi();
  const kq = hoi(may, yeuCau('xinKichHoat', { tenMay: 'T'.repeat(3000), userWindows: 'U'.repeat(3000), phienBan: '9'.repeat(500) }));
  assert.equal(kq.noiDung.ketQua, 'ok');
  const dong = trangThietBi(may)[0];
  assert.equal(dong['Tên máy'].length, 100);
  assert.equal(dong['User Windows'].length, 100);
  assert.equal(dong['Phiên bản add-in'].length, 32);
  const than = JSON.stringify(yeuCau('xinKichHoat', { maMay: MA_B, tenMay: 'X'.repeat(8200) }));
  const quaDai = goiPost(may, than).json;
  const mo = moNhuAddin(quaDai, { maMay: null, nonce: null, viec: null });
  assert.equal(mo.noiDung.maLoi, 'QUA_DAI');
  assert.equal(trangThietBi(may).length, 1);
});

// ---------- 6. Yêu cầu hỏng ----------

test('JSON hỏng, thiếu trường, kiểu sai, trường lạ: lỗi có ký, không thêm dòng, không làm hỏng máy chủ', () => {
  const may = mayChuMoi();
  const loi = (than) => {
    const { json } = goiPost(may, than);
    assert.equal(may.tt.dangGiuKhoa, 0);
    const mo = moNhuAddin(json, { maMay: null, nonce: null, viec: null });
    // Lỗi không đọc được mã máy: phong bì có ký, maMay null (add-in không nhận qua bước 5, chỉ ghi nhật ký).
    if (mo.bo === 'maMay') {
      const nd = JSON.parse(Buffer.from(json.noiDung, 'base64').toString('utf8'));
      assert.ok(kiemChuKyNhuAddin(json.noiDung, json.chuKy, khoaThu().khoaCongKhai));
      return nd.maLoi;
    }
    assert.ok(mo.noiDung, JSON.stringify(json));
    return mo.noiDung.maLoi;
  };
  for (const than of ['', ' ', 'null', '[]', '"x"', '123', 'true', '{"v":1', '{hỏng', '\u0000', '{"v":1,"viec":"trangThai"}}']) {
    assert.equal(loi(than), 'YEU_CAU_HONG', JSON.stringify(than));
  }
  const yc = (them) => Object.assign({ v: 1, viec: 'xinKichHoat', maMay: MA_A, nonce: 'abcdefghijklmnop' }, them);
  for (const v of [2, 0, '01', [1], ['1'], true, null, undefined, { v: 1 }, 1.5]) {
    assert.equal(loi(yc({ v })), 'YEU_CAU_HONG', 'v = ' + JSON.stringify(v));
  }
  assert.equal(loi(yc({ v: '1', viec: 'trangThai' })), null, 'v = "1" được nhận');
  for (const viec of [undefined, '', 'TRANGTHAI', 'xinkichhoat', 1, ['trangThai'], 'toString', '__proto__', 'constructor']) {
    assert.equal(loi(yc({ viec })), 'VIEC_LA', 'viec = ' + JSON.stringify(viec));
  }
  for (const maMay of [undefined, '', 123, ['RVT-78ED-5F4C-DB8A'], 'RVT-78ED-5F4C-DB8', 'RVT-78ED-5F4C-DB8AA', 'RVT-GGGG-5F4C-DB8A',
    'RVT 78ED 5F4C DB8A', 'rvt78ed5f4cdb8a', 'RVT-\uff17\uff18ED-5F4C-DB8A', 'RVT-78ED-5F4C-DB8A\u0000']) {
    assert.equal(loi(yc({ maMay })), 'MA_MAY_SAI', 'maMay = ' + JSON.stringify(maMay));
  }
  // Khoảng trắng hai đầu và chữ thường: máy chủ chuẩn hóa (giao-thuc.md mục 2.1), phong bì mang mã chuẩn.
  assert.equal(JSON.parse(Buffer.from(goiPost(may, yc({ v: 1, viec: 'trangThai', maMay: ' rvt-78ed-5f4c-db8a\n' })).json.noiDung,
    'base64').toString('utf8')).maMay, MA_A);
  for (const nonce of [undefined, '', 'ngan', 'a'.repeat(15), 'a'.repeat(65), 'có dấu-0123456789', 'a b c d e f g h i', 1234567890123456789,
    ['abcdefghijklmnop']]) {
    assert.equal(loi(yc({ nonce })), 'NONCE_SAI', 'nonce = ' + JSON.stringify(nonce));
  }
  assert.equal(trangThietBi(may).length, 0, 'không yêu cầu hỏng nào thêm dòng');
  // Trường lạ và trường kiểu sai: bỏ qua, không vào Sheet; __proto__ trong JSON không đổi gì.
  const lạ = '{"v":1,"viec":"xinKichHoat","maMay":"' + MA_A + '","nonce":"abcdefghijklmnop","__proto__":{"trangThai":"Active",' +
    '"viec":"nhapKey"},"constructor":{"prototype":{"x":1}},"taiKhoanClaude":"ai@example.invalid","trangThai":"Active",' +
    '"tenMay":{"toString":"=1+1"},"userWindows":["=1+1"],"doiRevit":{"0":"2024"},"doiRevitDangChay":["2026"],"phienBan":true}';
  const kq = hoi(may, Object.assign(JSON.parse(lạ), {}));
  assert.equal(kq.noiDung.ketQua, 'ok');
  const kqTho = goiPost(may, lạ).json;
  assert.ok(kqTho.noiDung);
  const dong = trangThietBi(may);
  assert.equal(dong.length, 1);
  assert.equal(dong[0]['Trạng thái'], 'Chờ duyệt');
  assert.equal(dong[0]['Tên máy'], '');
  assert.equal(dong[0]['User Windows'], '');
  assert.equal(dong[0]['Phiên bản add-in'], '');
  assert.ok(!JSON.stringify(may.tt.bangTinh.getSheets().map((t) => t.giaTri())).includes('ai@example.invalid'));
  assert.equal(({}).trangThai, undefined, 'không làm bẩn Object.prototype');
  assert.deepEqual(cacCongThucLa(may), []);
});

// ---------- 7. Người lạ ----------

test('người lạ: hỏi trạng thái, báo gỡ, key sai, GET việc khác không thêm dòng và không đổi trạng thái của máy đã có', () => {
  const may = mayChuMoi();
  hoi(may, yeuCau('trangThai', { maMay: MA_B }));
  goiPost(may, { v: 1, viec: 'daGo', maMay: MA_B });
  hoi(may, yeuCau('nhapKey', { maMay: MA_B, key: 'ABCD-EFGH-JKLM-NPQR' }));
  for (const viec of ['xinKichHoat', 'nhapKey', 'trangThai']) {
    // GET chỉ cho ping và daGo: việc khác trả VIEC_LA (có ký, maMay null), dữ liệu trên link bị bỏ.
    const kq = moNhuAddin(goiGet(may, { viec, maMay: MA_B, nonce: 'abcdefghijklmnop', key: 'x' }).json, { maMay: null, nonce: null, viec: null });
    assert.equal(kq.noiDung.maLoi, 'VIEC_LA');
    assert.equal(kq.noiDung.maMay, null);
    assert.equal(moNhuAddin(goiGet(may, { viec, maMay: MA_B }).json, { maMay: MA_B, nonce: null, viec }).bo, 'maMay');
  }
  assert.equal(trangThietBi(may).length, 0);
  assert.deepEqual(suKien(may), []);

  // Máy đã Active: người lạ xin kích hoạt, báo gỡ, nhập key sai cho máy đó → vẫn Active, không về Chờ duyệt.
  hoi(may, yeuCau('nhapKey', { key: keyNhuMayChu(MA_A, BI_MAT_THU) }));
  hoi(may, yeuCau('xinKichHoat'));
  goiPost(may, { v: 1, viec: 'daGo', maMay: MA_A });
  hoi(may, yeuCau('nhapKey', { key: 'ABCD-EFGH-JKLM-NPQR' }));
  assert.equal(trangThietBi(may)[0]['Trạng thái'], 'Active');
  // Máy Disabled: xin lại không về Chờ duyệt, không email.
  suaO(may, 1, 'Trạng thái', 'Disabled');
  may.tt.gio += 31 * PHUT;
  const xin = hoi(may, yeuCau('xinKichHoat'));
  assert.equal(xin.noiDung.may.trangThai, 'disabled');
  assert.equal(xin.noiDung.daGuiEmail, false);
  assert.equal(trangThietBi(may)[0]['Trạng thái'], 'Disabled');
  assert.equal(may.tt.email.length, 0);
});

test('Disabled thắng key kể cả khi máy có thêm một dòng Active; máy hết hạn không mở lại bằng key', () => {
  const may = mayChuMoi();
  hoi(may, yeuCau('nhapKey', { key: keyNhuMayChu(MA_A, BI_MAT_THU) }));
  // Chủ dự án chép dòng (dòng trên Active, dòng dưới Disabled).
  const trang = may.tt.bangTinh.getSheetByName('Thiết bị');
  const tv = trang.giaTri();
  trang.getRange(3, 1, 1, tv[1].length).setValues([tv[1].map((x, i) => (tv[0][i] === 'Trạng thái' ? 'Disabled' : x))]);
  const kq = hoi(may, yeuCau('nhapKey', { key: keyNhuMayChu(MA_A, BI_MAT_THU) }));
  assert.equal(kq.noiDung.maLoi, 'MAY_BI_KHOA');
  assert.equal(kq.noiDung.may.trangThai, 'disabled');
  assert.equal(kq.noiDung.may.duocDung, false);
  assert.deepEqual(trangThietBi(may).map((d) => d['Trạng thái']), ['Active', 'Disabled']);

  hoi(may, yeuCau('nhapKey', { maMay: MA_B, key: keyNhuMayChu(MA_B, BI_MAT_THU) }));
  suaO(may, 3, 'Thời hạn', '7 ngày');
  may.tt.gio += 8 * NGAY;
  for (let i = 0; i < 3; i++) {
    const lai = hoi(may, yeuCau('nhapKey', { maMay: MA_B, key: keyNhuMayChu(MA_B, BI_MAT_THU) }));
    assert.equal(lai.noiDung.may.daHetHan, true);
    assert.equal(lai.noiDung.may.duocDung, false);
  }
  assert.equal(trangThietBi(may)[2]['Hết hạn'], '16/12/2026 10:00', 'key không đổi hạn');
});

// ---------- 8. Mã ngoại tuyến ----------

test('mã ngoại tuyến: máy khác, hết hiệu lực, mã cũ hơn trạng thái đã lưu, sửa một ký tự, trả lời trực tuyến đóng giả đều bị từ chối', () => {
  const may = mayChuMoi();
  datOTongQuan(may, 'Mã máy cần mã ngoại tuyến', MA_A);
  const ma = may.goi('taoMaNgoaiTuyen');
  const bayGio = may.tt.gio;
  assert.equal(kiemMaNgoaiTuyen(ma, MA_A, bayGio, null), 'dat');
  // Email ngắt dòng: vẫn đọc được.
  assert.equal(kiemMaNgoaiTuyen(ma.replace(/(.{76})/g, '$1\r\n'), MA_A, bayGio, null), 'dat');
  assert.equal(kiemMaNgoaiTuyen(ma, MA_B, bayGio, null), 'maMay', 'mã của máy khác');
  assert.equal(kiemMaNgoaiTuyen(ma, MA_A, bayGio + 30 * NGAY, null), 'hetHieuLuc', 'đúng lúc hết hiệu lực');
  assert.equal(kiemMaNgoaiTuyen(ma, MA_A, bayGio, '2026-12-09T03:00:00Z'), 'cu', 'không dán lại mã cũ (cùng giờ)');
  assert.equal(kiemMaNgoaiTuyen(ma, MA_A, bayGio, '2026-12-08T03:00:00Z'), 'dat');
  assert.equal(kiemMaNgoaiTuyen(ma.replace('AICR1.', 'AICR2.'), MA_A, bayGio, null), 'dang');
  assert.equal(kiemMaNgoaiTuyen(ma + '.x', MA_A, bayGio, null), 'dang');
  const [, nd, ck] = ma.split('.');
  const ndSua = nd.substring(0, 40) + (nd[40] === 'A' ? 'B' : 'A') + nd.substring(41);
  assert.equal(kiemMaNgoaiTuyen('AICR1.' + ndSua + '.' + ck, MA_A, bayGio, null), 'chuKy');
  // Trả lời trực tuyến có ký (loai trangThai, có nonce) đóng thành mã ngoại tuyến: bị loại.
  const yc = yeuCau('trangThai');
  const tl = goiPost(may, yc).json;
  assert.notEqual(kiemMaNgoaiTuyen('AICR1.' + tl.noiDung + '.' + tl.chuKy, MA_A, bayGio, null), 'dat');
  // Ngược lại: nội dung mã ngoại tuyến không dùng làm trả lời trực tuyến được (nonce null).
  assert.equal(moNhuAddin({ v: 1, noiDung: nd, chuKy: ck }, { maMay: MA_A, nonce: yc.nonce, viec: 'trangThai' }).bo, 'nonce');
  // Máy hết hạn: máy chủ không tạo mã; máy Chờ duyệt đã hết hạn giữ nguyên Chờ duyệt.
  hoi(may, yeuCau('xinKichHoat', { maMay: MA_B }));
  suaO(may, 2, 'Thời hạn', '7 ngày');
  may.tt.gio += 8 * NGAY;
  datOTongQuan(may, 'Mã máy cần mã ngoại tuyến', MA_B);
  assert.equal(may.goi('taoMaNgoaiTuyen'), null);
  assert.equal(trangThietBi(may)[1]['Trạng thái'], 'Chờ duyệt');
  assert.equal(may.tt.dangGiuKhoa, 0);
});

// ---------- 9. Không lộ thông tin ----------

test('không lộ: key đúng, chuỗi bí mật, khóa riêng, email và link Sheet của chủ dự án không có trong trả lời nào, kể cả lỗi', () => {
  const may = mayChuMoi();
  const keyA = keyNhuMayChu(MA_A, BI_MAT_THU);
  const cacTraLoi = [];
  const goi = (than) => cacTraLoi.push(goiPost(may, than).json);
  goi(yeuCau('trangThai'));
  goi(yeuCau('xinKichHoat'));
  goi(yeuCau('nhapKey', { key: 'ABCD-EFGH-JKLM-NPQR' }));
  goi(yeuCau('nhapKey', { key: 'x' }));
  goi(yeuCau('daGo'));
  goi('{hỏng');
  goi({ v: 1, viec: 'ping' });
  cacTraLoi.push(goiGet(may, { action: 'ping' }).json);
  may.tt.khoaBan = true;
  goi(yeuCau('xinKichHoat'));
  may.tt.khoaBan = false;
  for (let i = 0; i < 12; i++) {
    goi(yeuCau('nhapKey', { key: 'ABCD-EFGH-JKLM-NPQ' + 'RSTUVWXYZ2345'[i] }));
  }
  // Lỗi bất ngờ bên trong (thông điệp lỗi có chữ nhạy cảm): trả LOI_MAY_CHU, không kèm thông điệp.
  const thatGoc = may.ctx.SpreadsheetApp.getActiveSpreadsheet;
  may.ctx.SpreadsheetApp.getActiveSpreadsheet = () => ({ getSheetByName: () => { throw new Error('noi bo ' + BI_MAT_THU + ' chu-du-an@example.invalid'); } });
  goi(yeuCau('trangThai'));
  may.ctx.SpreadsheetApp.getActiveSpreadsheet = thatGoc;
  // Thiếu chuỗi bí mật, thiếu khóa riêng.
  delete may.tt.thuocTinh.BI_MAT_KEY;
  goi(yeuCau('nhapKey', { key: keyA }));
  delete may.tt.thuocTinh.KHOA_RIENG_RSA;
  goi(yeuCau('trangThai'));

  const giai = cacTraLoi.map((tl) => (tl.noiDung ? Buffer.from(tl.noiDung, 'base64').toString('utf8') : '') + JSON.stringify(tl));
  const tatCa = giai.join('\n');
  for (const bi of [BI_MAT_THU, keyA, keyA.replace(/-/g, ''), 'chu-du-an@example.invalid', 'PRIVATE KEY', 'id-bang-tinh-gia',
    'docs.google.com', 'noi bo', khoaThu().khoaRiengPem.split('\n')[1]]) {
    assert.ok(!tatCa.includes(bi), 'lộ: ' + bi.substring(0, 20));
  }
  const maLoi = cacTraLoi.map((tl) => (tl.noiDung ? JSON.parse(Buffer.from(tl.noiDung, 'base64').toString('utf8')).maLoi : (tl.loi ? tl.loi.maLoi : null)));
  assert.ok(maLoi.includes('LOI_MAY_CHU') || maLoi.includes('CHUA_DUNG_SHEET'));
  assert.ok(maLoi.includes('CHUA_CAU_HINH'));
  assert.ok(maLoi.includes('QUA_GIOI_HAN'));
});
