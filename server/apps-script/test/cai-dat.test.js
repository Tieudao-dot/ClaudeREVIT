'use strict';
// Key lúc cài đặt (máy chủ 1.2.0): hai việc xinCaiDat, keyCaiDat và menu "Gửi lại key cài đặt". Khoá và chuỗi bí mật đều là
// đồ thử sinh lúc chạy.
const test = require('node:test');
const assert = require('node:assert/strict');
const crypto = require('node:crypto');
const fs = require('node:fs');
const path = require('node:path');
const { napMaMayChu, khoaThu, thuocTinhDu, BI_MAT_THU, moPhongBi, keyNhuMayChu, goiPost, goiGet } = require('./nap-ma');
const { FILE_GOP } = require('./tao-mot-file');

const MA_MAY = 'RVT-78ED-5F4C-DB8A';
const NONCE = 'nonce-cai-0123456789';
const PHUT = 60000;
const GIO = 60 * PHUT;

function mayChuMoi(tuyChon) {
  const may = napMaMayChu(Object.assign({ thuocTinh: thuocTinhDu() }, tuyChon || {}));
  may.goi('kiemTraMayChu');
  may.tt.email = [];
  return may;
}

function yeuCau(viec, them) {
  return Object.assign({ v: 1, viec, maMay: MA_MAY, nonce: NONCE, tenMay: 'MAY-CAI-01', userWindows: 'nguoicai',
    phienBan: '26.12.11', doiRevit: ['2026', '2024'], doiRevitDangChay: '', banClaudeCode: '' }, them || {});
}

/** Gửi POST, kiểm phong bì như bộ cài: chữ ký, mã máy, nonce, loại việc; may luôn null; đã nhả khóa. */
function hoi(may, viec, them) {
  const than = yeuCau(viec, them);
  const nd = moPhongBi(goiPost(may, than).json, khoaThu().khoaCongKhai);
  assert.equal(may.tt.dangGiuKhoa, 0, 'phải nhả khóa LockService');
  assert.ok(nd, 'trả lời phải là phong bì có chữ ký đúng');
  assert.equal(nd.loai, viec);
  assert.equal(nd.maMay, than.maMay.toUpperCase());
  assert.equal(nd.nonce, than.nonce);
  assert.equal(nd.may, null, 'việc của bộ cài không mang trạng thái máy');
  return nd;
}

/** Key cài tính độc lập bằng node:crypto. */
function keyCai(maMay, biMat) {
  return 'CD-' + keyNhuMayChu('cai-dat|' + maMay, biMat || BI_MAT_THU);
}

function hang(may, tenTrang) {
  const tv = may.tt.bangTinh.getSheetByName(tenTrang || 'Thiết bị').giaTri();
  return tv.slice(1).map((dong) => Object.fromEntries(tv[0].map((h, i) => [h, dong[i]])));
}

function suKien(may, ten) {
  return hang(may, 'Nhật ký').filter((d) => d['Sự kiện'] === ten);
}

function datThietBi(may, soDong, tieuDe, giaTri) {
  const trang = may.tt.bangTinh.getSheetByName('Thiết bị');
  trang.getRange(soDong + 1, trang.giaTri()[0].indexOf(tieuDe) + 1).setNumberFormat('@').setValue(giaTri);
}

function datMaGuiLai(may, giaTri) {
  const tq = may.tt.bangTinh.getSheetByName('Tổng quan');
  const dong = tq.giaTri().findIndex((d) => d[0] === 'Mã máy cần gửi lại key cài đặt') + 1;
  assert.ok(dong > 0);
  tq.getRange(dong, 2).setValue(giaTri);
  return () => tq.getRange(dong, 2).getValue();
}

test('xin lần đầu: cần key, thêm dòng Chờ duyệt, email có key cài (không phải key kích hoạt), nhật ký', () => {
  const may = mayChuMoi();
  const nd = hoi(may, 'xinCaiDat');
  assert.equal(nd.ketQua, 'ok');
  assert.deepEqual(nd.caiDat, { canKey: true, email: 'daGui' });
  const [dong] = hang(may);
  assert.equal(hang(may).length, 1);
  assert.equal(dong['Trạng thái'], 'Chờ duyệt');
  assert.equal(dong['Ngày xin'], '09/12/2026 10:00');
  assert.equal(dong['Tên máy'], 'MAY-CAI-01');
  assert.equal(dong['Đời Revit'], '2024, 2026');
  assert.equal(dong['Phiên bản add-in'], '26.12.11');
  assert.equal(dong['Nhập key cài lúc'], '');
  assert.equal(hang(may, 'Tính năng').length, 1);
  assert.equal(may.tt.email.length, 1);
  const thu = may.tt.email[0];
  assert.equal(thu.subject, '[AIchatREVIT] Xin key cài đặt: MAY-CAI-01');
  for (const chu of ['Tên máy: MAY-CAI-01', 'User Windows: nguoicai', 'Mã máy: ' + MA_MAY, 'Đời Revit: 2024, 2026',
    'Phiên bản bộ cài: 26.12.11', 'Lúc: 09/12/2026 10:00 (giờ Việt Nam)', 'KEY CÀI ĐẶT: ' + keyCai(MA_MAY),
    'Key này chỉ cho cài. Muốn khách chat được: đổi ô Trạng thái của dòng này thành Active.', 'docs.google.com']) {
    assert.ok(thu.body.includes(chu), 'email thiếu: ' + chu);
  }
  assert.ok(!thu.body.includes(keyNhuMayChu(MA_MAY, BI_MAT_THU)), 'email không được có key kích hoạt');
  assert.equal(suKien(may, 'Xin key cài đặt').length, 1);
});

test('guiEmail=false: chỉ hỏi, không email; đã từng gửi (kể cả quá 6 giờ) thì daGuiTruocDo', () => {
  const may = mayChuMoi();
  assert.deepEqual(hoi(may, 'xinCaiDat', { guiEmail: false }).caiDat, { canKey: true, email: null });
  assert.equal(may.tt.email.length, 0);
  assert.equal(hang(may)[0]['Trạng thái'], 'Chờ duyệt');
  assert.equal(hoi(may, 'xinCaiDat').caiDat.email, 'daGui');
  may.tt.gio += 7 * GIO;
  assert.equal(hoi(may, 'xinCaiDat', { guiEmail: false }).caiDat.email, 'daGuiTruocDo');
  assert.equal(may.tt.email.length, 1);
});

test('guiEmail: chỉ boolean false mới tắt email; thiếu hay kiểu khác là gửi', () => {
  for (const giaTri of [undefined, null, 'false', 0, true]) {
    const may = mayChuMoi();
    assert.equal(hoi(may, 'xinCaiDat', { guiEmail: giaTri }).caiDat.email, 'daGui', String(giaTri));
  }
});

test('chống trùng 30 phút tính riêng từng loại email', () => {
  const may = mayChuMoi();
  assert.equal(hoi(may, 'xinCaiDat').caiDat.email, 'daGui');
  may.tt.gio += 29 * PHUT;
  assert.equal(hoi(may, 'xinCaiDat').caiDat.email, 'daGuiTruocDo');
  const xin = moPhongBi(goiPost(may, yeuCau('xinKichHoat')).json, khoaThu().khoaCongKhai);
  assert.equal(xin.daGuiEmail, true, 'email kích hoạt không bị email cài chặn');
  may.tt.gio += 2 * PHUT;
  assert.equal(hoi(may, 'xinCaiDat').caiDat.email, 'daGui');
  assert.equal(may.tt.email.length, 3);
  assert.equal(hang(may).length, 1);
});

const maThu = (i) => 'RVT-0000-0000-' + i.toString(16).toUpperCase().padStart(4, '0');

test('hạn mức 10 email mỗi giờ và 40 mỗi ngày dùng chung với email kích hoạt: quá thì chuaGui, dòng vẫn có', () => {
  const may = mayChuMoi({ gio: Date.parse('2026-12-09T00:00:00Z') });
  let i = 0;
  for (let gio = 0; gio < 4; gio++) {
    for (let j = 0; j < 10; j++, i++) {
      if (j % 2 === 0) {
        assert.equal(hoi(may, 'xinCaiDat', { maMay: maThu(i) }).caiDat.email, 'daGui');
      } else {
        goiPost(may, yeuCau('xinKichHoat', { maMay: maThu(i) }));
      }
    }
    assert.equal(hoi(may, 'xinCaiDat', { maMay: maThu(1000 + gio) }).caiDat.email, 'chuaGui');
    may.tt.gio += GIO;
  }
  assert.equal(may.tt.email.length, 40);
  assert.equal(hoi(may, 'xinCaiDat', { maMay: maThu(2000) }).caiDat.email, 'chuaGui', 'đủ 40 trong ngày');
  assert.ok(hang(may).some((d) => d['Mã máy'] === maThu(2000)));
});

test('gửi mail lỗi hay sắp hết hạn mức Google: chuaGui, không chống trùng, lần sau gửi được', () => {
  const may = mayChuMoi();
  may.tt.hanMucMail = 5;
  assert.equal(hoi(may, 'xinCaiDat').caiDat.email, 'chuaGui');
  may.tt.hanMucMail = 100;
  assert.equal(hoi(may, 'xinCaiDat').caiDat.email, 'daGui');
});

test('giới hạn 30 máy mới mỗi giờ chung với xinKichHoat; máy đã có dòng không bị tính', () => {
  const may = mayChuMoi();
  for (let i = 0; i < 15; i++) {
    goiPost(may, yeuCau('xinKichHoat', { maMay: maThu(i) }));
  }
  for (let i = 15; i < 30; i++) {
    assert.equal(hoi(may, 'xinCaiDat', { maMay: maThu(i), guiEmail: false }).ketQua, 'ok');
  }
  const qua = hoi(may, 'xinCaiDat', { maMay: maThu(30) });
  assert.equal(qua.maLoi, 'QUA_GIOI_HAN');
  assert.equal(qua.caiDat, undefined);
  assert.equal(hang(may).length, 30);
  assert.equal(hoi(may, 'xinCaiDat', { maMay: maThu(0) }).ketQua, 'ok');
});

test('máy Disabled (kể cả một trong nhiều dòng): MAY_BI_KHOA, không email, không ghi gì', () => {
  const may = mayChuMoi();
  hoi(may, 'xinCaiDat', { guiEmail: false });
  datThietBi(may, 1, 'Trạng thái', 'Disabled');
  const truoc = JSON.stringify(hang(may));
  assert.equal(hoi(may, 'xinCaiDat', { tenMay: 'KHAC' }).maLoi, 'MAY_BI_KHOA');
  assert.equal(hoi(may, 'keyCaiDat', { key: keyCai(MA_MAY) }).maLoi, 'MAY_BI_KHOA');
  assert.equal(hoi(may, 'keyCaiDat', { key: keyCai('RVT-0000-0000-0001') }).maLoi, 'KEY_SAI', 'key sai không lộ là máy bị khóa');
  assert.equal(may.tt.email.length, 0);
  assert.equal(JSON.stringify(hang(may)), truoc);
});

test('máy Active: không cần key, không email, không đổi dòng', () => {
  const may = mayChuMoi();
  hoi(may, 'xinCaiDat', { guiEmail: false });
  datThietBi(may, 1, 'Trạng thái', 'Active');
  datThietBi(may, 1, 'Đã gỡ lúc', '01/12/2026 09:00');
  datThietBi(may, 1, 'Thông báo', 'tin chưa đọc');
  const truoc = JSON.stringify(hang(may));
  may.tt.gio += GIO;
  assert.deepEqual(hoi(may, 'xinCaiDat', { tenMay: 'KHAC' }).caiDat, { canKey: false, email: null });
  assert.equal(may.tt.email.length, 0);
  assert.equal(JSON.stringify(hang(may)), truoc);
});

test('key đúng: ghi Nhập key cài lúc, KHÔNG thành Active; lần xin sau không cần key; add-in vẫn chờ duyệt', () => {
  const may = mayChuMoi();
  hoi(may, 'xinCaiDat');
  may.tt.gio += 5 * PHUT;
  const go = ' ' + keyCai(MA_MAY).toLowerCase().replace(/-/g, ' . , _ ') + ' ';
  const nd = hoi(may, 'keyCaiDat', { key: go.length <= 64 ? go : keyCai(MA_MAY).toLowerCase().replace(/-/g, ',') });
  assert.equal(nd.ketQua, 'ok');
  const [dong] = hang(may);
  assert.equal(dong['Trạng thái'], 'Chờ duyệt');
  assert.equal(dong['Ngày kích hoạt'], '');
  assert.equal(dong['Nhập key cài lúc'], '09/12/2026 10:05');
  assert.equal(suKien(may, 'Nhập key cài đúng').length, 1);
  assert.deepEqual(hoi(may, 'xinCaiDat').caiDat, { canKey: false, email: null });
  assert.equal(may.tt.email.length, 1);
  const trangThai = moPhongBi(goiPost(may, yeuCau('trangThai')).json, khoaThu().khoaCongKhai);
  assert.equal(trangThai.may.trangThai, 'choDuyet');
  assert.equal(trangThai.may.duocDung, false);
});

test('key đúng khi chưa có dòng (bộ cài chưa xin): thêm dòng Chờ duyệt', () => {
  const may = mayChuMoi();
  assert.equal(hoi(may, 'keyCaiDat', { key: keyCai(MA_MAY), tenMay: '' }).ketQua, 'ok');
  const [dong] = hang(may);
  assert.equal(dong['Trạng thái'], 'Chờ duyệt');
  assert.equal(dong['Tên máy'], '(nhập key lúc cài)');
  assert.equal(dong['Nhập key cài lúc'], '09/12/2026 10:00');
});

test('key hai loại không thay được cho nhau', () => {
  const may = mayChuMoi();
  const kichHoat = keyNhuMayChu(MA_MAY, BI_MAT_THU);
  const cai = keyCai(MA_MAY);
  assert.notEqual(cai.substring(3), kichHoat);
  assert.equal(may.goi('tinhKeyCaiDat', MA_MAY, BI_MAT_THU), cai);
  assert.equal(hoi0(may, 'nhapKey', { key: cai }).maLoi, 'KEY_SAI_DINH_DANG');
  assert.equal(hoi0(may, 'nhapKey', { key: cai.substring(3) }).maLoi, 'KEY_SAI');
  assert.equal(hoi(may, 'keyCaiDat', { key: kichHoat }).maLoi, 'KEY_SAI_DINH_DANG');
  assert.equal(hoi(may, 'keyCaiDat', { key: 'CD-' + kichHoat }).maLoi, 'KEY_SAI');
  assert.equal(hang(may).length, 0, 'không dòng nào được thêm, không máy nào Active');
});

/** Như hoi nhưng cho việc cũ (may có thể khác null). */
function hoi0(may, viec, them) {
  return moPhongBi(goiPost(may, yeuCau(viec, them)).json, khoaThu().khoaCongKhai);
}

test('key sai dạng: KEY_SAI_DINH_DANG và không tính vào số lần', () => {
  const may = mayChuMoi();
  const sai = ['', 'CD', keyCai(MA_MAY) + 'A', keyCai(MA_MAY).slice(0, -1), 'CE' + keyCai(MA_MAY).substring(2),
    'CD-0000-0000-0000-0000', keyCai(MA_MAY).replace('CD', 'ＣＤ'), 'x'.repeat(65), 12345, null, ['CD'], undefined];
  for (let lan = 0; lan < 2; lan++) {
    for (const key of sai) {
      assert.equal(hoi(may, 'keyCaiDat', { key }).maLoi, 'KEY_SAI_DINH_DANG', String(key));
    }
  }
  assert.equal(hoi(may, 'keyCaiDat', { key: keyCai(MA_MAY) }).ketQua, 'ok');
});

test('tối đa 10 lần mỗi máy mỗi giờ, đếm riêng với nhapKey; quá thì key đúng cũng bị chặn; nhật ký một lần', () => {
  const may = mayChuMoi();
  hoi(may, 'xinCaiDat', { guiEmail: false });
  const saiCai = keyCai('RVT-0000-0000-0001');
  for (let i = 0; i < 10; i++) {
    assert.equal(hoi(may, 'keyCaiDat', { key: saiCai }).maLoi, 'KEY_SAI');
  }
  assert.equal(hoi(may, 'keyCaiDat', { key: keyCai(MA_MAY) }).maLoi, 'QUA_GIOI_HAN');
  assert.equal(hoi(may, 'keyCaiDat', { key: saiCai }).maLoi, 'QUA_GIOI_HAN');
  assert.equal(suKien(may, 'Key cài sai nhiều lần').length, 1);
  assert.equal(hoi0(may, 'nhapKey', { key: 'AAAA-AAAA-AAAA-AAAA' }).maLoi, 'KEY_SAI', 'nhapKey còn đủ lượt');
  may.tt.gio += GIO;
  assert.equal(hoi(may, 'keyCaiDat', { key: keyCai(MA_MAY) }).ketQua, 'ok');
  // Mã máy bịa (không có dòng) không làm đầy Nhật ký.
  for (let i = 0; i < 12; i++) {
    hoi(may, 'keyCaiDat', { maMay: maThu(77), key: saiCai });
  }
  assert.equal(suKien(may, 'Key cài sai nhiều lần').length, 1);
  assert.ok(!hang(may).some((d) => d['Mã máy'] === maThu(77)));
});

test('10 lần sai nhapKey không ăn vào lượt của keyCaiDat', () => {
  const may = mayChuMoi();
  for (let i = 0; i < 11; i++) {
    hoi0(may, 'nhapKey', { key: 'AAAA-AAAA-AAAA-AAAA' });
  }
  assert.equal(hoi(may, 'keyCaiDat', { key: keyCai(MA_MAY) }).ketQua, 'ok');
});

test('chuỗi công thức từ bộ cài được giữ là chữ, ở cả dòng mới lẫn email', () => {
  const may = mayChuMoi();
  hoi(may, 'xinCaiDat', { tenMay: '=HYPERLINK("x")', userWindows: '+1\n2', phienBan: '@a', doiRevit: ['=1', '2024'] });
  const trang = may.tt.bangTinh.getSheetByName('Thiết bị');
  assert.ok(trang.getRange(2, 1, 1, 8).getFormulas()[0].every((f) => f === ''));
  const [dong] = hang(may);
  assert.equal(dong['Tên máy'], '=HYPERLINK("x")');
  assert.equal(dong['Đời Revit'], '2024');
  assert.ok(may.tt.email[0].body.includes('User Windows: +12'));
});

test('yêu cầu thiếu nonce, mã máy sai, GET, khóa bận', () => {
  const may = mayChuMoi();
  for (const viec of ['xinCaiDat', 'keyCaiDat']) {
    const thieu = moPhongBi(goiPost(may, yeuCau(viec, { nonce: 'ngan' })).json, khoaThu().khoaCongKhai);
    assert.equal(thieu.maLoi, 'NONCE_SAI');
    const sai = moPhongBi(goiPost(may, yeuCau(viec, { maMay: 'x' })).json, khoaThu().khoaCongKhai);
    assert.equal(sai.maLoi, 'MA_MAY_SAI');
    const get = moPhongBi(goiGet(may, { viec, maMay: MA_MAY }).json, khoaThu().khoaCongKhai);
    assert.equal(get.maLoi, 'VIEC_LA');
  }
  may.tt.khoaBan = true;
  assert.equal(hoi(may, 'xinCaiDat').maLoi, 'BAN');
  assert.equal(hoi(may, 'keyCaiDat', { key: keyCai(MA_MAY) }).maLoi, 'BAN');
  assert.equal(hang(may).length, 0);
});

test('thiếu chuỗi bí mật: CHUA_CAU_HINH, không thêm dòng', () => {
  const thuocTinh = thuocTinhDu();
  delete thuocTinh.BI_MAT_KEY;
  const may = napMaMayChu({ thuocTinh });
  may.goi('dungSheet');
  assert.equal(hoi(may, 'xinCaiDat').maLoi, 'CHUA_CAU_HINH');
  assert.equal(hoi(may, 'keyCaiDat', { key: keyCai(MA_MAY) }).maLoi, 'CHUA_CAU_HINH');
  assert.equal(hang(may).length, 0);
});

test('Sheet cũ thiếu cột: CHUA_DUNG_SHEET, việc cũ vẫn chạy; dungSheet thêm cột ở cuối, giữ dữ liệu', () => {
  const may = mayChuMoi();
  goiPost(may, yeuCau('xinKichHoat'));
  may.tt.email = [];
  const trang = may.tt.bangTinh.getSheetByName('Thiết bị');
  const cot = trang.giaTri()[0].indexOf('Nhập key cài lúc') + 1;
  assert.equal(cot, trang.getLastColumn());
  trang.getRange(1, cot).setValue('');
  assert.equal(hoi(may, 'xinCaiDat').maLoi, 'CHUA_DUNG_SHEET');
  assert.equal(hoi(may, 'keyCaiDat', { key: keyCai(MA_MAY) }).maLoi, 'CHUA_DUNG_SHEET');
  assert.equal(may.tt.email.length, 0);
  assert.equal(hoi0(may, 'trangThai').ketQua, 'ok');
  const viec = may.goi('dungSheet');
  assert.ok(viec.includes('Trang Thiết bị: thêm cột Nhập key cài lúc'));
  assert.equal(hang(may)[0]['Mã máy'], MA_MAY);
  assert.equal(hoi(may, 'keyCaiDat', { key: keyCai(MA_MAY) }).ketQua, 'ok');
  assert.equal(hang(may)[0]['Nhập key cài lúc'], '09/12/2026 10:00');
});

test('menu Gửi lại key cài đặt: gửi vào email, xoá ô, không đổi trạng thái, không thêm dòng', () => {
  const may = mayChuMoi({ coGiaoDien: true });
  hoi(may, 'xinCaiDat', { guiEmail: false });
  const o = datMaGuiLai(may, MA_MAY.toLowerCase());
  const truoc = JSON.stringify(hang(may));
  assert.equal(may.goi('guiLaiKeyCaiDat'), keyCai(MA_MAY));
  assert.equal(may.tt.email.length, 1);
  assert.ok(may.tt.email[0].body.includes('KEY CÀI ĐẶT: ' + keyCai(MA_MAY)));
  assert.ok(may.tt.email[0].body.includes('Tên máy: MAY-CAI-01'));
  assert.equal(o(), '');
  assert.equal(JSON.stringify(hang(may)), truoc);
  assert.equal(suKien(may, 'Gửi lại key cài đặt').length, 1);
  assert.equal(hoi(may, 'xinCaiDat', { guiEmail: false }).caiDat.email, 'daGuiTruocDo');

  datMaGuiLai(may, maThu(5));
  assert.equal(may.goi('guiLaiKeyCaiDat'), keyCai(maThu(5)));
  assert.equal(hang(may).length, 1);
  assert.ok(may.tt.hopThoai.at(-1).noiDung.includes('chưa có dòng'));

  datThietBi(may, 1, 'Trạng thái', 'Disabled');
  datMaGuiLai(may, MA_MAY);
  assert.equal(may.goi('guiLaiKeyCaiDat'), null);
  datMaGuiLai(may, 'sai');
  assert.equal(may.goi('guiLaiKeyCaiDat'), null);
  assert.equal(may.tt.email.length, 2);
});

test('việc cũ không đổi: nhapKey vẫn kích hoạt, ping 1.2.0, xinKichHoat không trả caiDat', () => {
  const may = mayChuMoi();
  const xin = hoi0(may, 'xinKichHoat');
  assert.equal(xin.caiDat, undefined);
  assert.equal(xin.daGuiEmail, true);
  assert.equal(hoi0(may, 'nhapKey', { key: keyNhuMayChu(MA_MAY, BI_MAT_THU) }).may.trangThai, 'active');
  assert.equal(goiGet(may, { action: 'ping' }).json.banMayChu, '1.2.0');
});

test('bản gộp một file: hai việc mới chạy được', () => {
  const may = mayChuMoi({ maGop: fs.readFileSync(FILE_GOP, 'utf8') });
  assert.equal(hoi(may, 'xinCaiDat').caiDat.email, 'daGui');
  assert.equal(hoi(may, 'keyCaiDat', { key: keyCai(MA_MAY) }).ketQua, 'ok');
});

test('giao-thuc.md ghi đúng ví dụ key cài đặt (chuỗi bí mật THỬ)', () => {
  const tai = fs.readFileSync(path.join(__dirname, '..', '..', '..', 'docs', 'quan-ly-thiet-bi', 'giao-thuc.md'), 'utf8');
  const mac = crypto.createHmac('sha256', BI_MAT_THU).update('cai-dat|' + MA_MAY).digest('hex');
  for (const chu of ['cai-dat|' + MA_MAY, mac, keyCai(MA_MAY)]) {
    assert.ok(tai.includes(chu), 'giao-thuc.md thiếu: ' + chu);
  }
  console.log(mac, keyCai(MA_MAY));
});
